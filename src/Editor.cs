using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Tuckshine {
    internal partial class Note {
        sealed class Draft {
            internal Plan Original;
            internal string Name,Value,Scope;
            internal int Kind,Symbol,Importance,Urgency;
        }
        internal void Edit(Plan current) {
            DrawEditor(new Draft {
                Original=current,Scope=Journal.ScopeOf(period,targetDate),
                Name=current==null?"":current.Name,Kind=current==null?4:current.Kind,
                Symbol=current==null?0:current.Symbol,Importance=current==null?0:current.Importance,Urgency=current==null?0:current.Urgency,
                Value=period==0?(current==null?"30":current.Minutes.ToString()):(current==null?"":current.Memo)
            });
        }
        void Rating(Grid g,string label,int y,int chosen,Action<int> change) {
            L(g,label,20,y+9,78,14,skin.Ink,true);
            var bar=At(g,Frame(260,38),111,y);
            bar.Children.Add(Box(skin.Card,Math.Min(10,skin.Radius),null,skin.Line));
            var buttons=new Button[4];
            var values=new[]{"默认","低","中","高"};
            Action<int> update=delegate(int selected) {
                for(int i=0;i<4;i++) {
                    var shell=(Border)buttons[i].Content;
                    bool on=selected==i;
                    shell.Background=B(on?skin.Accent:null);
                    var text=(TextBlock)shell.Child;
                    text.Foreground=B(on?skin.OnAccent:skin.Muted);
                    text.FontWeight=on?FontWeights.Bold:FontWeights.Normal;
                    System.Windows.Automation.AutomationProperties.SetItemStatus(buttons[i],on?"已选择":"");
                }
            };
            for(int i=0;i<4;i++) {
                int n=i;
                var text=T(values[i],13);
                text.HorizontalAlignment=HorizontalAlignment.Center;
                buttons[i]=At(bar,Btn(text,label+" "+values[i],delegate{change(n);update(n);},skin.Card,
                    Math.Min(skin.Radius,8)),3+64*i,3,62,32);
            }
            update(chosen);
        }
        void Choice(Grid g,int x,int idx,string caption,string hint,Action open) {
            var face=Frame(169,48);
            At(face,Icon(idx.ToString(),skin.TileInk(idx),21,1.9),12,13);
            Fit(face,caption,42,10,99,27,14,skin.Ink,true);
            At(face,Icon("next",skin.Muted,14),143,17);
            At(g,Btn(face,hint,open,skin.Card,Math.Min(skin.Radius,11),skin.Line),x,242,171,50);
        }
        void DrawEditor(Draft d) {
            Plan current=d.Original;
            var g=Page((current==null?"添加":"编辑")+(period==0?"计划":BoardName));
            L(g,period==0?"每天想做的事":ScopeTitle+" 的目标",20,55,330,14,skin.Ink,true);
            var name=Field(g,d.Name,24,19,80,352);
            name.TextChanged+=delegate{d.Name=name.Text;};
            L(g,period==0?"目标时长（分钟）":"备注（可选）",20,134,330,14,skin.Ink,true);
            var value=Field(g,d.Value,period==0?4:48,19,159,period==0?118:352);
            value.TextChanged+=delegate {d.Value=value.Text;};
            if(period==0) {
                foreach(int i in Enumerable.Range(0,3)) {
                    string n=new[]{"15","30","60"}[i];
                    At(g,LabelBtn(n+" 分",delegate{value.Text=n;}),148+i*77,159,69,42);
                }
            }
            L(g,"计划类别",20,216,168,14,skin.Ink,true);
            L(g,"计划图标",200,216,168,14,skin.Ink,true);
            Choice(g,19,d.Kind,Catalog.Names[d.Kind],"选择类别",delegate{Picker(d,false,d.Kind/20,"");});
            int symbol=d.Symbol==0?d.Kind:d.Symbol-1;
            Choice(g,200,symbol,d.Symbol==0?"跟随类别":Catalog.Names[symbol],"选择图标",delegate{Picker(d,true,symbol/20,"");});
            Rating(g,"重要程度",315,d.Importance,delegate(int n){d.Importance=n;});
            Rating(g,"紧急程度",365,d.Urgency,delegate(int n){d.Urgency=n;});
            string repeatHint=period!=0?"按实际打勾日期记录，不累计阅读时长。":
                j.ReadingStats?"每天自动重复，只有阅读类计入阅读汇总。":
                d.Kind==0?"阅读打卡照常记录，可在设置中开启阅读统计。":"每天自动重复，完成后可以打勾。";
            L(g,repeatHint,20,428,350,13,skin.Muted);
            L(g,current!=null && j.Find(current,day)!=null?"这项已完成，保留打勾时的原始记录。":
                "重要和紧急均可不填，不会改变计划顺序。",20,453,351,13,skin.Muted);
            if(current!=null) {
                At(g,LabelBtn("移除计划",delegate {
                    if(MessageBox.Show(this,"将从"+BoardName+"中移除「"+current.Name+"」。已完成记录仍保留在成长记录里。","移除计划",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)==MessageBoxResult.OK) {
                        j.Plans.Remove(current); if(!Save())return; cards.Clear();Today();Toast("已移除计划，历史记录已保留。");
                    }
                }),19,509,116,46);
            } else At(g,LabelBtn("取消",Today),19,509,116,46);
            var save=At(g,LabelBtn("保存计划",delegate {
                int n=0;var title=d.Name.Trim();
                if(title.Length<1 || title.Length>24 || title.Any(char.IsControl)) {Toast("请填写 1 到 24 个字符的计划名称。");return;}
                if(period==0 && (!int.TryParse(d.Value,out n)||n<1||n>1440)) {Toast("目标时长需要是 1 至 1440 的整数。");return;}
                if(period!=0 && d.Value.Any(char.IsControl)){Toast("备注请使用单行文字。");return;}
                var item=current??new Plan{Period=period,Scope=d.Scope};
                item.Memo=period==0?"":d.Value.Trim();
                item.Name=title;item.Minutes=n;item.Kind=d.Kind;item.Symbol=d.Symbol;
                item.Importance=d.Importance;item.Urgency=d.Urgency;
                if(period>0)followCurrent=d.Scope==Journal.ScopeOf(period,DateTime.Today);
                cards.Clear();
                if(current==null) {j.Plans.Add(item);offset=PlanStride*Math.Max(0,BoardPlans.Count-VisibleRows);}
                if(!Save())return;
                Today();Toast(period==0?"已保存，每天都给自己留点时间。":ScopeTitle+" 的目标已保存。");
            },true),145,509,226,46);
            save.IsDefault=true;
            redraw=delegate {
                bool focused=value.IsKeyboardFocusWithin;
                var field=focused?value:name;
                int start=field.SelectionStart,len=field.SelectionLength;
                DrawEditor(d);
                if(IsLoaded) {
                    var next=focused?editorValue:editorName;
                    next.Focus();next.Select(start,len);
                }
            };
            editorName=name;editorValue=value;
            if(IsLoaded) {name.Focus();name.SelectAll();}
        }
        TextBox editorName,editorValue;
        void Picker(Draft draft,bool symbols,int page,string query) {
            var g=Page(symbols?"选择图标":"选择类别",delegate{DrawEditor(draft);},"返回编辑");
            var limit=symbols?Catalog.SymbolCount:Catalog.KindCount;
            var headers=new[]{"常用与工作","学习与健康","居家与社交","兴趣与事务","更多图标"};
            string title=symbols?"个图标":"个类别";
            var input=Field(g,query,30,19,60,352);
            var hint=L(g,symbols?"搜索图标，如「火焰」「目标」":"搜索类别，如「开发」「跑步」",33,71,314,14,skin.Muted);
            hint.IsHitTestVisible=false;
            var host=At(g,Frame(354,391),18,110);
            Action render=null;
            render=delegate {
                host.Children.Clear();
                string key=input.Text.Trim();
                hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
                var hits=Enumerable.Range(0,limit).Where(k=>Catalog.Names[k].Contains(key)||Catalog.Keywords[k].Contains(key)).ToArray();
                int pages=Math.Max(1,(hits.Length+19)/20);
                page=Math.Max(0,Math.Min(pages-1,page));
                var prev=At(host,Btn(Icon("prev",skin.Accent,16,2.3),"上一组",delegate{--page;render();},skin.Tint,8),0,6,40,34);
                var next=At(host,Btn(Icon("next",skin.Accent,16,2.3),"下一组",delegate{++page;render();},skin.Tint,8),313,6,40,34);
                EnabledFace(prev,page>0);EnabledFace(next,page<pages-1);
                L(host,(key==""?headers[page]:"找到 "+hits.Length+" "+title)+"    "+(page+1)+" / "+pages,42,12,269,14,skin.Ink,true).TextAlignment=TextAlignment.Center;
                if(hits.Length==0)L(host,"没找到匹配项，换个关键词试试。",5,183,340,14,skin.Muted).TextAlignment=TextAlignment.Center;
                for(int i=0;i<20&&page*20+i<hits.Length;i++) {
                    int k=hits[page*20+i];
                    bool picked=symbols?draft.Symbol==k+1:draft.Kind==k;
                    var square=Frame(63,72);
                    At(square,Icon(k.ToString(),picked?skin.Accent:skin.TileInk(k),23),20,11);
                    L(square,Catalog.Names[k],1,40,61,13,picked?skin.Accent:skin.Ink,true).TextAlignment=TextAlignment.Center;
                    At(host,Btn(square,(symbols?"图标 ":"类别 ")+Catalog.Names[k],delegate {
                        if(symbols)draft.Symbol=k+1;else draft.Kind=k;
                        DrawEditor(draft);
                    },picked?skin.Tint:skin.Card,Math.Min(11,skin.Radius),picked?skin.Accent:skin.Line),i%5*72,53+i/5*84,65,74);
                }
            };
            input.TextChanged+=delegate{page=0;render();};
            render();
            L(g,"共 "+limit+" "+title,20,518,145,14,skin.Muted);
            if(symbols)At(g,LabelBtn("跟随类别",delegate {draft.Symbol=0;DrawEditor(draft);},true),217,507,154,43);
            else At(g,LabelBtn("返回编辑",delegate{DrawEditor(draft);}),217,507,154,43);
            redraw=delegate{Picker(draft,symbols,page,input.Text);};
        }
        static void EnabledFace(Button b,bool enabled) {b.IsEnabled=enabled;b.Opacity=enabled?1:.38;}
    }
}
