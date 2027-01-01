using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tuckshine {
    // A seeded team of 30 collections (12 drawings each), plus 6 special editions.
    // Shuffle within each collection, then deal one drawing per collection per round.
    // The deck belongs to the profile, not to a calendar year.
    internal sealed class StyleCycle {
        internal const int Size=Journal.StyleCount;
        internal readonly int Seed;
        internal readonly int[] Deck;
        static void Shuffle(int[] a,int start,int count,Random rng) {
            for(int i=start+count-1;i>start;i--) {
                int k=start+rng.Next(i-start+1),t=a[i];a[i]=a[k];a[k]=t;
            }
        }
        internal StyleCycle(int seed) {
            // Keep the exact order and number of RNG calls used by existing journals.
            Seed=seed;var rng=new Random(seed);
            var cards=new int[Size];var lineup=new int[31];
            for(int i=0;i<Size;i++)cards[i]=i;
            for(int i=0;i<Size;i+=12)Shuffle(cards,i,Math.Min(12,Size-i),rng);
            Deck=new int[Size];int filled=0;
            for(int round=0;round<12;round++) {
                int count=round%2==0?31:30;
                for(int i=0;i<count;i++)lineup[i]=i;
                Shuffle(lineup,0,count,rng);
                if(round>0 && lineup[0]==Deck[filled-1]/12) {
                    int t=lineup[0];lineup[0]=lineup[1];lineup[1]=t;
                }
                if(round==11 && lineup[29]==Deck[0]/12) {
                    int t=lineup[29];lineup[29]=lineup[28];lineup[28]=t;
                }
                for(int i=0;i<count;i++) {
                    int family=lineup[i];
                    Deck[filled++]=cards[family*12+(family==30?round/2:round)];
                }
            }
        }
        internal static StyleCycle ForDraw(StyleCycle active,int savedSeed) {
            if(active!=null && (savedSeed==0 || active.Seed==savedSeed))return active;
            int seed=savedSeed!=0?savedSeed:1+(int)(BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(),0)%2147483646u);
            return new StyleCycle(seed);
        }
        internal int NextOffset(DateTime today,int savedSeed,int offset,int design) {
            int next=(offset+(savedSeed==0?0:1))%Size;
            if(design>0 && Index(today,next)/12==(design-1)/12)next=(next+1)%Size;
            return next;
        }
        internal int Index(DateTime localDay,int offset=0) {
            return Deck[(int)((localDay.Date.Ticks/TimeSpan.TicksPerDay+offset)%Size)];
        }
    }

    // Keep journal-specific prefetch out of the standalone artwork compiler.
    internal static partial class StyleLibrary {
        // On a restart with an illustrated skin the design is already known.
        // Build that one picture in parallel with the window, without waiting
        // for a worker or touching UI-owned dictionaries off the dispatcher.
        internal static Action PrepareInitial(Skin selected) {
            int key=selected.Design;
            if(Paintings.ContainsKey(key) || Environment.ProcessorCount<2)return null;
            DrawingImage picture=null;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate {
                try {System.Threading.Volatile.Write(ref picture,Draw(selected));}
                catch(Exception) { /* The UI will use the normal synchronous path. */ }
            });
            return delegate {
                var ready=System.Threading.Volatile.Read(ref picture);
                if(ready!=null && !Paintings.ContainsKey(key))KeepArt(key,ready);
            };
        }
        internal sealed class Preview {
            readonly DateTime day;
            readonly int seed,offset,design;
            int index;
            DrawingImage picture;
            Brush background;
            internal volatile bool Finished;
            internal StyleCycle Cycle {get;private set;}
            internal Preview(DateTime date,Journal journal,int shown,StyleCycle cycle) {
                day=date;seed=journal.StyleSeed;offset=journal.StyleOffset;design=shown;
                if(seed!=0)Cycle=cycle;
            }
            internal bool Matches(DateTime date,Journal j,int shown) {
                return day==date && seed==j.StyleSeed && offset==j.StyleOffset && design==shown;
            }
            internal void Render(object unused) {
                try {
                    Cycle=StyleCycle.ForDraw(Cycle,seed);
                    index=Cycle.Index(day,Cycle.NextOffset(day,seed,offset,design));
                    var next=Describe(index);
                    picture=Draw(next);
                    background=DrawBanner(next);
                } catch(Exception) {
                    // Optional work. A click can always take the normal drawing path.
                    picture=null;
                } finally {Finished=true;}
            }
            internal void Accept(int i) {
                if(!Finished || index!=i || picture==null || background==null)return;
                int key=i+1;
                if(!Paintings.ContainsKey(key))KeepArt(key,picture);
                if(!Textures.ContainsKey(key))KeepBanner(key,background);
            }
        }
    }

    internal partial class Note {
        StyleCycle daily;
        internal Skin ResolveStyle(DateTime date) {
            if(j.DailyStyle) {
                if(daily==null || daily.Seed!=j.StyleSeed)daily=new StyleCycle(j.StyleSeed);
                return StyleLibrary.Get(daily.Index(date,j.StyleOffset));
            }
            int number;
            if(j.Theme!=null && j.Theme.StartsWith("day.",StringComparison.Ordinal) &&
                int.TryParse(j.Theme.Substring(4),out number) && number>=1 && number<=StyleLibrary.Count)return StyleLibrary.Get(number-1);
            return skins.FirstOrDefault(o=>o.Id==j.Theme)??skins[0];
        }
        void ApplyStyle(Skin choice) {
            preview=null;
            bool keep=j.DailyStyle && choice.Id==skin.Id;
            j.DailyStyle=false;
            j.Theme=choice.Id;skin=choice;
            if(!Save())return;
            Today();Toast((keep?"已固定「":"已使用「")+choice.Name+"」");
        }
        // One speculative drawing per window. Opening a page must not change a
        // journal or consume a draw. Publish only frozen artwork on a matching click.
        StyleLibrary.Preview preview;
        void PrepareStyle() {
            if(!IsVisible || WindowState==WindowState.Minimized)return;
            var today=DateTime.Today;
            if(preview!=null && (!preview.Finished || preview.Matches(today,j,skin.Design)))return;
            preview=new StyleLibrary.Preview(today,j,skin.Design,daily);
            System.Threading.ThreadPool.QueueUserWorkItem(preview.Render);
        }
        void RandomizeDaily() {
            var today=DateTime.Today;
            var ready=preview;
            if(ready!=null && (!ready.Finished || !ready.Matches(today,j,skin.Design)))ready=null;
            var existing=j.StyleSeed==0?null:daily;
            daily=StyleCycle.ForDraw(ready!=null?ready.Cycle:existing,j.StyleSeed);
            j.StyleOffset=daily.NextOffset(today,j.StyleSeed,j.StyleOffset,skin.Design);
            j.StyleSeed=daily.Seed;
            j.DailyStyle=true;
            int index=daily.Index(today,j.StyleOffset);
            if(ready!=null)ready.Accept(index);
            preview=null;
            skin=StyleLibrary.Get(index);
            j.Theme=skin.Id;
            if(!Save())return;
            Today();
            Toast("已换为「"+skin.Name+"」 · 零点自动换新");
        }
        Button DailyStyleButton() {
            var button=LabelBtn("每日随机风格",RandomizeDaily,j.DailyStyle,"shuffle");
            System.Windows.Automation.AutomationProperties.SetItemStatus(button,j.DailyStyle?"每日轮换中":"已固定");
            System.Windows.Automation.AutomationProperties.SetHelpText(button,"立即换一款不同的皮肤，每天零点自动换新。");
            return button;
        }
        // One illustration per idle dispatch. A search, page change or leaving
        // the view invalidates outstanding work before it can allocate again.
        void WarmPage(Grid host,int[] positions,int first,int index,int ticket) {
            if(index>=6 || first+index>=positions.Length || !IsVisible)return;
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate {
                if(ticket!=skinPageTicket || !host.IsVisible || WindowState==WindowState.Minimized)return;
                var item=StyleLibrary.Get(positions[first+index]);
                StyleLibrary.Art(item);StyleLibrary.Banner(item);
                WarmPage(host,positions,first,index+1,ticket);
            }));
        }
        int skinPageTicket;
        void SelectStylePage(bool custom,int page,string query) {
            PrepareStyle();
            var g=Page("更换皮肤");
            At(g,DailyStyleButton(),206,7,165,36);
            Fit(g,"当前 · "+skin.Name+(j.DailyStyle?"    每天 00:00 换新":"    点击右上角随机换一款"),19,51,j.DailyStyle?255:352,23,12,skin.Muted,false);
            if(j.DailyStyle)At(g,LabelBtn("固定当前",delegate{ApplyStyle(skin);}),279,48,92,28);
            At(g,LabelBtn("366 款",delegate{SelectStylePage(false,0,"");},!custom),18,83,82,35);
            At(g,LabelBtn("经典与导入",delegate{SelectStylePage(true,0,"");},custom),106,83,101,35);
            var input=Field(g,query,32,215,80,157);
            input.FontSize=13;
            var hint=L(g,"搜索名称或编号",227,92,140,12,skin.Muted);
            hint.IsHitTestVisible=false;
            var host=At(g,Frame(354,388),18,125);
            int previousPage=page;
            Action render=null;
            render=delegate {
                host.Children.Clear();
                string key=input.Text.Trim();
                hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
                int number;
                bool numeric=int.TryParse(key,out number);
                var options=Enumerable.Range(0,custom?skins.Count:StyleLibrary.Count).Where(i=>key.Length==0 ||
                    (custom?skins[i].Name.IndexOf(key,StringComparison.OrdinalIgnoreCase)>=0:
                    ((numeric && number==i+1) || StyleLibrary.Name(i).Contains(key) || StyleLibrary.Collection(i).Contains(key)))).ToArray();
                int pages=Math.Max(1,(options.Length+5)/6);
                page=Math.Max(0,Math.Min(pages-1,page));
                int near=page<previousPage?page-1:page+1;
                previousPage=page;
                int ticket=++skinPageTicket;
                if(options.Length==0)L(host,"没有匹配的皮肤，试试其他名称。",0,137,354,14,skin.Muted).TextAlignment=TextAlignment.Center;
                for(int k=0;k<6 && page*6+k<options.Length;k++) {
                    int index=options[page*6+k];
                    var s=custom?skins[index]:StyleLibrary.Get(index);
                    bool active=s.Id==skin.Id;
                    var tile=Frame(169,99);
                    var top=At(tile,Hero(s,Math.Min(11,s.Radius)),0,0,169,71);
                    top.CornerRadius=new CornerRadius(Math.Min(11,s.Radius),Math.Min(11,s.Radius),0,0);
                    Art(tile,s,32,0,105);
                    if(active)At(tile,Box(s.Accent,9,Icon("check",s.OnAccent,13,2.6)),144,6,19,19);
                    var caption=Fit(tile,s.Name,8,73,119,23,13,s.Ink,true);
                    caption.FontFamily=TypefaceFor(s.Font);caption.ToolTip=s.Name;
                    string id=!custom?s.Design.ToString("000"):index>=4?"导入":"经典";
                    Fit(tile,id,126,74,36,20,11,s.Accent,false,true);
                    var button=Btn(tile,"应用 "+s.Name,delegate{ApplyStyle(s);},s.Card,Math.Min(12,s.Radius),active?skin.Accent:s.Line);
                    At(host,button,k%2*182,4+109*(k/2),171,101);
                }
                var prev=At(host,Btn(Icon("prev",skin.Accent), "上一页",delegate{--page;render();},skin.Tint,8),0,334,44,38);
                var next=At(host,Btn(Icon("next",skin.Accent), "下一页",delegate{++page;render();},skin.Tint,8),310,334,44,38);
                EnabledFace(prev,page>0);EnabledFace(next,page<pages-1);
                if(!custom && near>=0 && near<pages)WarmPage(host,options,near*6,0,ticket);
                var title=custom?"经典与导入":key!=""?"找到 "+options.Length+" 款":StyleLibrary.Collection(options[page*6]);
                var pageLabel=title+"   "+(page+1)+" / "+pages;
                if(custom)L(host,pageLabel,48,342,258,13,skin.Muted,true).TextAlignment=TextAlignment.Center;
                else {
                    var jump=Frame(244,34);
                    Fit(jump,pageLabel,4,4,153,25,13,skin.Muted,true);
                    L(jump,"目录",173,7,39,13,skin.Accent,true);
                    At(jump,Icon("next",skin.Accent,15),215,10);
                    At(host,Btn(jump,"系列目录",delegate{CollectionIndex(page,input.Text);},skin.Tint,9),54,334,246,38);
                }
            };
            input.TextChanged+=delegate {page=0;render();};
            render();
            At(g,LabelBtn("返回今天",Today),18,524,147,41);
            At(g,LabelBtn("导入 XML",ImportSkin,true,"plus"),175,524,197,41);
            redraw=delegate{SelectStylePage(custom,page,input.Text);};
        }
        void CollectionIndex(int page,string query) {
            Action back=delegate{SelectStylePage(false,page,query);};
            var g=Page("皮肤目录",back,"返回皮肤");
            L(g,"点击系列查看皮肤。下方色条可预览三款配色。",19,58,354,13,skin.Muted);
            int count=(StyleLibrary.Count+11)/12;
            for(int k=0;k<count;k++) {
                int first=k*12;
                string name=StyleLibrary.Collection(first);
                var face=Frame(81,48);
                var text=T(name,13,skin.Ink,true);
                var nameBox=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=text,
                    HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                var line=At(face,Frame(75,22),3,4);line.Children.Add(nameBox);
                for(int m=0;m<3;m++) {
                    var item=StyleLibrary.Get(first+m*2);
                    At(face,Box(m==1?item.Accent2:item.Accent,4),17+m*16,32,14,6);
                }
                var itemButton=Btn(face,"系列 "+name,delegate{SelectStylePage(false,first/6,"");},
                    skin.Card,Math.Min(10,skin.Radius),skin.Design>=first+1 && skin.Design<=first+12?skin.Accent:skin.Line);
                At(g,itemButton,18+90*(k%4),91+58*(k/4),84,51);
            }
            At(g,LabelBtn("全部",delegate{SelectStylePage(false,0,"");}),288,497,84,51);
            redraw=delegate{CollectionIndex(page,query);};
        }
        internal void Skins() {SelectStylePage(false,skin.Design==0?0:(skin.Design-1)/6,"");}
    }
}
