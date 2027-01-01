using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
namespace Tuckshine {
    internal partial class Note {
        TextBox Field(Panel g,string value,int max,int x,int y,int w) {
            var text=new TextBox {Text=value,FontFamily=TypefaceFor(skin.Font),FontSize=16,MaxLength=max,BorderThickness=new Thickness(0),
                Background=B(skin.Card),Foreground=B(skin.Ink),CaretBrush=B(skin.Accent),VerticalContentAlignment=VerticalAlignment.Center,
                Padding=new Thickness(10,0,10,0)};
            At(g,Box(skin.Card,Math.Min(skin.Radius,10),text,skin.Line),x,y,w,42).Padding=new Thickness(4,3,4,3);
            return text;
        }
        internal void History() {HistoryPage(null,0);}
        Grid ReadingReport(string draft,out TextBox input) {
            var report=Frame(342,275);
            report.Children.Add(Box(skin.Tint,skin.Radius));
            L(report,"累计阅读",14,12,318,14,skin.Accent,true);
            Fit(report,Stats.Duration(j.ReadMinutes)+"  ·  约 "+Stats.Number(j.Words)+" 字",14,37,314,27,18,skin.Ink,true);
            for(int i=0;i<3;i++) {
                L(report,Stats.Books[i],9,79+28*i,116,14,skin.Ink,true);
                L(report,Stats.Number(Stats.Sizes[i])+" 字/本",125,80+28*i,105,12,skin.Muted);
                Fit(report,"约 "+Stats.BooksRead(j.Words,i)+" 本",227,78+28*i,100,22,14,skin.Accent,true,true);
            }
            L(report,"同一字数的三种折算，版本不同会有差异。",14,166,322,13,skin.Muted);
            L(report,"默读速度",14,205,76,14,skin.Ink,true);
            var speed=Field(report,draft??j.Speed.ToString(),4,87,194,83);
            input=speed;
            L(report,"字/分钟",180,206,60,13,skin.Muted);
            var apply=At(report,LabelBtn("更新",delegate {
                int n; if(!int.TryParse(speed.Text,out n)||n<1||n>3000) {Toast("请输入 1 到 3000 之间的整数。");return;}
                j.Speed=n;if(!Save())return;cards.Clear();History();Toast("已按新速度重新估算所有阅读记录。");
            },true),250,194,77,42);
            apply.IsDefault=true;
            L(report,"默认 390 字/分钟，按打勾时的计划时长估算。",14,245,322,12,skin.Muted);
            return report;
        }
        void HistoryPage(string draft,double scroll) {
            var g=Page("成长记录");
            var panel=new StackPanel{Width=342};
            var sc=At(g,new ScrollViewer{Content=panel,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,PanningMode=PanningMode.VerticalOnly},12,59,373,510);
            Smooth(sc,62);
            var report=new Border();
            panel.Children.Add(report);
            TextBox speed=null;
            Action<bool> show=delegate(bool enabled) {
                if(speed!=null)draft=speed.Text;
                speed=null;
                report.Child=enabled?ReadingReport(draft,out speed):null;
                sc.ScrollToTop();
            };
            show(j.ReadingStats);
            At(g,ReadingSwitch(true,show),237,5,132,38);
            var heading=Frame(342,52);
            Head(heading,"每日计划汇总",3,16,140,17);
            L(heading,j.Log.Select(l=>l.Date).Distinct().Count()+" 天  ·  共 "+j.Log.Count+" 次",122,20,216,13,skin.Muted).TextAlignment=TextAlignment.Right;
            panel.Children.Add(heading);
            Func<Plan,string> groupKey=p=>p.Id+":"+p.Kind;
            var groups=j.Log.GroupBy(l=>groupKey(l)).ToDictionary(gr=>gr.Key);
            var combined=j.Plans.Where(p=>p.Period==0).Concat(groups.Values.Where(gr=>gr.First().Period==0 && !j.Plans.Any(p=>groupKey(p)==gr.Key)).Select(gr=>(Plan)gr.Last()));
            foreach(var item in combined) {
                var row=Frame(342,48);panel.Children.Add(row);
                var marks=groups.ContainsKey(groupKey(item))?groups[groupKey(item)].ToArray():new CheckIn[0];
                At(row,Box(skin.Line,0),4,0,334,1);
                At(row,Icon(item.IconKind.ToString(),skin.TileInk(item.IconKind),19),4,14);
                L(row,item.Name+(item is CheckIn?(j.Plans.Any(p=>p.Id==item.Id)?"（原类别）":"（已移除）"):""),33,13,143,14,skin.Ink,true).ToolTip=item.Name;
                Fit(row,marks.Length+" 次   "+Stats.Duration(marks.Sum(m=>(long)m.Minutes)),180,12,158,23,13,skin.Muted,false,true);
            }
            var subtitle=Frame(342,50); panel.Children.Add(subtitle);
            Head(subtitle,"最近打勾",3,15,174,17);
            L(subtitle,"最近 30 条",215,17,120,13,skin.Muted).TextAlignment=TextAlignment.Right;
            if(j.Log.Count==0) panel.Children.Add(T("完成第一项计划后，这里就有记录啦。",14,skin.Muted));
            foreach(var entry in j.Log.AsEnumerable().Reverse().Take(30)) {
                var row=Frame(342,37);panel.Children.Add(row);
                L(row,entry.Date,3,7,98,13,skin.Muted);
                L(row,entry.Name,106,6,142,14,skin.Ink,true).ToolTip=entry.Name+" · "+Stats.Kinds[entry.Kind]+
                    (entry.Levels==""?"":" · "+entry.Levels)+(entry.SkipReading?"\n暂停期间的打卡，未计入阅读统计。":"");
                L(row,entry.Period==0?entry.Minutes+" 分钟":BoardNames[entry.Period],252,7,85,13,skin.Muted).TextAlignment=TextAlignment.Right;
            }
            sc.ScrollToVerticalOffset(scroll);
            redraw=delegate{HistoryPage(speed==null?draft:speed.Text,sc.VerticalOffset);};
        }
        void ImportSkin() {
            var dialog=new OpenFileDialog{Filter="兜晴皮肤 (*.xml)|*.xml",CheckFileExists=true,Multiselect=false};
            if(dialog.ShowDialog(this)!=true) return;
            try {
                var incoming=SkinFile.Read(dialog.FileName);
                if(skins.Any(o=>o.Id==incoming.Id) && MessageBox.Show(this,"已安装相同 ID 的皮肤。要替换现有版本吗？","兜晴",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
                var added=SkinFile.Install(dialog.FileName,store.Folder);
                skins.RemoveAll(o=>o.Id==added.Id);skins.Add(added);
                ApplyStyle(added);
            } catch(Exception ex) {MessageBox.Show(this,"无法导入皮肤。\n"+ex.Message,"兜晴");}
        }
    }
}
