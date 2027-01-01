using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tuckshine {
    internal partial class FeatureChecks {
        static void Drain(){
            var loop=new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate {loop.Continue=false;}));
            Dispatcher.PushFrame(loop);
        }
        static double Luminance(string code) {
            var c=(Color)ColorConverter.ConvertFromString(code);
            Func<byte,double> v=b=>b<=10?b/3294.6:Math.Pow((b/255.0+.055)/1.055,2.4);
            return .2126*v(c.R)+.7152*v(c.G)+.0722*v(c.B);
        }
        static double Ratio(string a,string b){
            double l=.05+Luminance(a),r=.05+Luminance(b);return Math.Max(l/r,r/l);
        }
        static long Managed() {
            Drain();GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
            return GC.GetTotalMemory(true);
        }
        static void RenderDeck() {
            var config=new CacheFolders(PathOf("deck/Tuckshine"));var disk=config.Open();
            var j=Journal.Defaults();
            j.Plans.Add(new Plan{Name="晨间阅读",Kind=0,Importance=2,Minutes=30});
            j.Plans.Add(new Plan{Name="整理项目文档",Kind=13,Importance=3,Urgency=2,Symbol=81,Minutes=45});
            j.Plans.Add(new Plan{Name="游泳",Kind=33,Minutes=30});
            j.Plans.Add(new Plan{Name="复盘今天的收获",Kind=79,Urgency=1,Minutes=15});
            j.Toggle(j.Plans[0],Journal.Day(DateTime.Today));
            disk.Save(j);
            var w=new Note(disk,j,config);
            Layout(w);w.Skins();Layout(w);
            int count=StyleLibrary.Count;
            var times=new List<double>();int dark=0;
            var preflight=new Stopwatch();
            for(int pass=0;pass<2;pass++){
                times.Clear();
                for(int page=1;page<count/6;page++){
                    if(pass==0)preflight.Restart();
                    for(int k=0;k<6;k++){
                        var item=StyleLibrary.Get(page*6+k);
                        StyleLibrary.Art(item);StyleLibrary.Banner(item);
                    }
                    if(pass==1) {
                        var btn=Find(w,"下一页");preflight.Restart();
                        btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Layout(w);
                    }
                    preflight.Stop();times.Add(preflight.Elapsed.TotalMilliseconds);
                    if(page%8==0)Drain();
                }
                times.Sort();
                Console.WriteLine("COST {0} p50={1:F2}ms p95={2:F2}ms",pass==0?"6 artworks and banners":"warm WPF layout",times[times.Count/2],times[(int)(times.Count*.95)]);
            }
            times.Clear();w.Skins();Layout(w);
            var timer=new Stopwatch();long before=Managed();
            for(int page=1;page<(count+5)/6;page++){
                var next=Find(w,"下一页");
                timer.Restart();
                next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Layout(w);
                timer.Stop();times.Add(timer.Elapsed.TotalMilliseconds);
                if(Find(w,"应用 "+StyleLibrary.Name(6*page))==null)throw new InvalidDataException("Missing skin on page "+page);
                if(page%8==0)Drain();
            }
            long after=Managed();
            times.Sort();
            Console.WriteLine("GALLERY total={0} pages={1} next.layout.p50={2:F2}ms p95={3:F2}ms managed.delta={4:F2}MiB",
                count,times.Count+1,times[times.Count/2],times[(int)Math.Floor(times.Count*.95)],(after-before)/1048576.0);
            Check(!Find(w,"下一页").IsEnabled,"no extra pages after final skin");
            var examples=new[]{1,17,25,39,67,88,112,125,139,157,169,195,207,220,232,247,256,271,285,302,318,335,344,358,366};
            double lowest=100;
            for(int n=0;n<count;n++) {
                var s=StyleLibrary.Get(n);
                if(s.Dark)dark++;
                foreach(var bg in new[]{s.Hero,s.Card,s.Paper,s.Tint})
                    foreach(var fg in new[]{s.Ink,s.Muted,s.Accent,s.Good})lowest=Math.Min(lowest,Ratio(bg,fg));
                lowest=Math.Min(lowest,Math.Min(Ratio(s.OnAccent,s.Accent),Ratio(s.OnAccent,s.Good)));
                w.skin=s;w.Today();Layout(w);
                var art=StyleLibrary.Art(s);
                var menu=w.BuildTrayMenu();menu.Measure(new Size(menu.Width,510));menu.Height=menu.DesiredSize.Height;
                menu.Arrange(new Rect(0,0,menu.Width,menu.Height));menu.UpdateLayout();
                var card=w.Card();card.Measure(new Size(card.Width,card.Height));card.Arrange(new Rect(0,0,card.Width,card.Height));card.UpdateLayout();
                Color color=(Color)ColorConverter.ConvertFromString(s.Card);
                w.TitleBar.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right) {
                    RoutedEvent=UIElement.PreviewMouseRightButtonDownEvent
                });
                if(!new[]{menu,All<Grid>(w.root).Single(g=>g.ContextMenu!=null).ContextMenu,w.TabButton(DockEdge.Right).ContextMenu}
                    .All(m=>((SolidColorBrush)m.Background).Color==color && m.FontFamily.Source==s.Font))
                    throw new InvalidDataException("bad system menu "+s.Id);
                if(!new FrameworkElement[]{w.root,menu,card}.All(view=>All<Image>(view).Any(image=>image.Source==art)))
                    throw new InvalidDataException("missing theme artwork "+s.Id);
                if(examples.Contains(n+1)){
                    Shot(w,"skin"+s.Design.ToString("000"),1.5);
                    if(n==0 || n==24){
                        using(var f=File.Create(Path.Combine(output,"menu"+n+".png")))Note.Render(menu,f,1.5);
                        using(var f=File.Create(Path.Combine(output,"card"+n+".png")))Note.Render(card,f,1.5);
                    }
                }
                w.Settings();Layout(w);
                var toggle=Reading(w);var reset=Find(w,"恢复默认位置");
                if(toggle.ActualWidth<335 || toggle.IsChecked!=false || reset==null || reset.ActualWidth<120 ||
                    !menu.Items.OfType<MenuItem>().Any(m=>(string)m.Header=="恢复默认位置"))
                    throw new InvalidDataException("preference controls unavailable "+s.Id);
                if(n%12==0)Drain();
            }
            Console.WriteLine("THEMES "+count+" dark="+dark+" min.contrast="+lowest.ToString("F2"));
            Check(lowest>=4.5,"all text pairs above 4.5 on nominal solid backgrounds");
            Check(true,"themed home, tray, title, edge and share surfaces for "+count+" designs");
            Check(true,"reading switch off by default, position button and tray action on all "+count+" skins");
            foreach(var property in new[]{"Known","Paintings","Textures"}){
                var map=(System.Collections.IDictionary)typeof(StyleLibrary).GetField(property,BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
                Check(map.Count<=(property=="Paintings"?18:24),"bounded "+property+" cache");
            }
            w.writer.Finish();w.Close();
        }
        static partial void FullDeck() {
            var config=new CacheFolders(PathOf("clock/Tuckshine"));var disk=config.Open();
            var j=Journal.Defaults();j.Theme="day.366";var w=new Note(disk,j,config);Layout(w);
            Check(w.skin.Design==366,"last skin restored");
            Press(w,"更换皮肤");Press(w,"每日随机风格");
            int today=w.skin.Design;
            Check(j.DailyStyle && j.StyleSeed>0 && today!=366,"enable random style");
            var tomorrow=DateTime.Today.AddDays(1);int next=w.ResolveStyle(tomorrow).Design;
            w.writer.Finish();var saved=disk.Load();
            Check(new StyleCycle(saved.StyleSeed).Index(DateTime.Today,saved.StyleOffset)+1==today && saved.DailyStyle,"same style after restart");
            w.Skins();Shot(w,"automatic");w.Today();
            Press(w,"添加计划");Field(w).Text="过零点保留输入";Press(w,"重要程度 高");Press(w,"选择图标");Field(w).Text="灯塔";
            w.CheckDayAt(tomorrow);Layout(w);
            Check(Field(w).Text=="灯塔" && w.skin.Design==next && next!=today,"midnight changes skin while preserving picker search");
            w.CheckDayAt(DateTime.Today);Press(w,"图标 灯塔");
            Check(Field(w).Text=="过零点保留输入","draft preserved after rollover");
            Press(w,"保存计划");
            Check(j.Plans[0].Importance==3 && j.Plans[0].IconKind==86,"priority and icon retained over midnight");
            w.CheckDayAt(tomorrow);Check(w.skin.Design==next,"home rollover");
            w.CheckDayAt(DateTime.Today.AddDays(6));Check(w.skin.Design==w.ResolveStyle(DateTime.Today.AddDays(6)).Design,"skip slept days");
            w.CheckDayAt(DateTime.Today);w.Settings();Press(w,"每日随机风格");
            int second=w.skin.Design;
            Check(j.DailyStyle && second!=today && second==next,"settings rerolls instead of disabling the daily cycle");
            w.CheckDayAt(tomorrow);Check(w.skin.Design!=second && w.skin.Design!=today,"automatic rollover advances past a manual draw");
            w.CheckDayAt(DateTime.Today);w.Skins();Press(w,"固定当前");
            Check(!j.DailyStyle && j.Theme==w.skin.Id && w.skin.Design==second,"fix current skin stops rotation without changing skin");
            w.CheckDayAt(tomorrow);Check(w.skin.Design==second,"fixed style preserved");
            w.CheckDayAt(DateTime.Today);w.Skins();
            Check(Find(w,"固定当前")==null,"no redundant fix button when not rotating");
            Press(w,"每日随机风格");
            Check(j.DailyStyle && w.skin.Design!=second,"rerolling after fix changes again");
            w.Skins();Field(w).Text="366";Press(w,"应用 "+StyleLibrary.Name(365));
            Check(!j.DailyStyle && w.skin.Design==366,"manual selection turns off cycle");
            w.writer.Finish();w.Close();
            RepeatedDraws();
        }
        static void RepeatedDraws() {
            var config=new CacheFolders(PathOf("shuffle/Tuckshine"));
            var disk=config.Open();var when=DateTime.Today;
            var j=Journal.Defaults();j.StyleSeed=917333;j.DailyStyle=true;
            var cycle=new StyleCycle(j.StyleSeed);
            disk.Save(j);
            Check(!File.ReadAllText(disk.FileName).Contains("StyleOffset"),"zero advance remains compatible with old journal");
            j=disk.Load();var w=new Note(disk,j,config);Layout(w);
            Check(w.skin.Design==cycle.Index(when)+1,"rotation without an offset restores on the original date");
            int start=w.skin.Design;var seen=new HashSet<int>();
            for(int i=1;i<=366;i++) {
                int before=w.skin.Design;
                if(i%2==0)w.Skins();else w.Settings();
                Press(w,"每日随机风格");
                if(!j.DailyStyle || w.skin.Design<1 || (before-1)/12==(w.skin.Design-1)/12 ||
                    !seen.Add(w.skin.Design) || j.Theme!=w.skin.Id || j.StyleOffset!=i%366 ||
                    w.skin.Design!=cycle.Index(when,i%366)+1)throw new InvalidDataException("bad random click "+i);
                if(i==121 || i==365) {
                    int prior=w.skin.Design;
                    w.writer.Finish();w.Close();j=disk.Load();
                    w=new Note(disk,j,config);Layout(w);
                    Check(j.DailyStyle && w.skin.Design==prior && j.StyleOffset==i,"restart retains manual draw "+i);
                }
                if(i%12==0)Drain();
            }
            Check(seen.Count==366 && w.skin.Design==start,"366 real alternating button clicks without replacement, different adjacent collections and correct wrap");
            w.writer.Finish();
            Check(disk.Load().StyleOffset==0,"zero offset persists after a full round");
            // Deliberately fix the card that would have appeared next.
            int same=cycle.Index(when,1);
            w.Skins();Field(w).Text=(same+1).ToString();Press(w,"应用 "+StyleLibrary.Name(same));
            Check(!j.DailyStyle && w.skin.Design==same+1,"manual next-card collision prepared");
            w.Settings();Press(w,"每日随机风格");
            Check(j.DailyStyle && w.skin.Design!=same+1 && j.StyleOffset==2,"manual collision skips the same skin");
            var days=Enumerable.Range(0,366).Select(i=>w.ResolveStyle(when.AddDays(i)).Design).ToArray();
            Check(days.Distinct().Count()==366 && days[0]==w.skin.Design && w.ResolveStyle(when.AddDays(366)).Design==days[0],
                "366 consecutive automatic days remain distinct after reroll");
            w.writer.Finish();w.Close();
        }
    }
}
