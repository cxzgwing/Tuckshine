using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
namespace Tuckshine {
    internal partial class Note {
        internal bool withReading=true;
        bool IncludeReading {get{return j.ReadingStats && withReading;}}
        internal string ShareText() {
            var text=new StringBuilder();
            text.AppendLine(Brand.Full+"  ·  "+ScopeTitle);
            var items=BoardPlans;
            text.AppendLine(PlanTitle+"    已完成 "+items.Count(p=>j.Find(p,day)!=null)+" / "+items.Count+" 项");
            foreach(var p in items) {
                var entry=j.Find(p,day);
                var item=entry??p;
                text.AppendLine((entry==null?"□  ":"✓  ")+item.Name+(period==0?"    "+item.Minutes+" 分钟":"    "+Stats.Kinds[item.Kind])+(item.Levels==""?"":"    "+item.Levels));
            }
            if(IncludeReading) {
                text.AppendLine();
                text.AppendLine("累计阅读 "+Stats.Duration(j.ReadMinutes)+"，按 "+j.Speed+" 字/分钟估算，约 "+Stats.Number(j.Words)+" 字。");
                text.AppendLine("阅读量约相当于 "+Stats.BooksRead(j.Words,0)+" 本《小王子》。");
            }
            return text.ToString();
        }
        internal Grid Card() {
            int index=0;
            var items=BoardPlans;
            int height=219+57*items.Count+(IncludeReading?110:0);
            var g=Frame(432,height);
            g.Background=B(skin.Paper);
            At(g,Hero(skin,0),0,0,432,163);
            At(g,Brand.Pocket(30),22,18);
            Fit(g,Brand.Full,59,12,152,23,14,skin.Ink,true);
            Fit(g,ScopeTitle,59,34,151,17,12,skin.Muted,false);
            Head(g,PlanTitle,23,58,213,29);
            L(g,"已完成 "+items.Count(p=>j.Find(p,day)!=null)+" / "+items.Count+" 项",25,109,201,17,skin.Accent,true);
            Art(g,skin,212,14,202);
            foreach(var p in items) {
                var entry=j.Find(p,day); var shown=entry??p;
                int y=177+(index++)*57;
                var row=At(g,Frame(388,51),22,y);
                row.Children.Add(Box(skin.Card,skin.Radius));
                At(row,Icon(shown.IconKind.ToString(),skin.TileInk(shown.IconKind),21),13,15);
                var name=T(shown.Name,16,skin.Ink,true);
                name.TextWrapping=TextWrapping.Wrap;
                name.LineHeight=21;
                At(row,new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=new Grid{Width=213,Height=47,Children={name}}},47,2,213,47);
                bool rated=shown.Levels!="";
                Fit(row,period==0?shown.Minutes+" 分钟":Stats.Kinds[shown.Kind],260,rated?5:14,79,22,14,skin.Muted,false,true);
                if(rated)Fit(row,shown.Levels,258,27,81,18,11,skin.Accent,true,true);
                At(row,Box(entry==null?null:skin.Good,skin.CheckCorner,entry==null?null:Icon("check",skin.CheckInk,17,2.8),entry==null?skin.Muted:null),349,14,23,23);
            }
            if(IncludeReading) {
                var stats=At(g,Frame(388,94),22,186+57*index);
                stats.Children.Add(Box(skin.Tint,skin.Radius));
                L(stats,"累计阅读  "+Stats.Duration(j.ReadMinutes),14,10,355,16,skin.Accent,true);
                Fit(stats,"约 "+Stats.Number(j.Words)+" 字  ·  相当于 "+Stats.BooksRead(j.Words,0)+" 本《小王子》",14,37,360,22,14,skin.Ink,true);
                L(stats,"按每分钟 "+j.Speed+" 字估算",14,65,355,12,skin.Muted);
            }
            L(g,"每天，留一点时间给自己。",20,height-31,392,13,skin.Muted).TextAlignment=TextAlignment.Center;
            return g;
        }
        internal static void Render(FrameworkElement face,Stream output,double scale) {
            double w=face.Width,h=face.Height;
            face.Measure(new Size(w,h));face.Arrange(new Rect(0,0,w,h));face.UpdateLayout();
            var bitmap=new RenderTargetBitmap((int)Math.Ceiling(w*scale),(int)Math.Ceiling(h*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            bitmap.Render(face);
            var enc=new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bitmap));enc.Save(output);
        }
        internal void Share() {
            var g=Page("分享便签");sharing=true;
            var view=Card();
            Smooth(At(g,new ScrollViewer{Content=new Viewbox{Child=view,Width=294,Stretch=Stretch.Uniform},VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Background=B(skin.Line)},16,60,358,381),65);
            if(j.ReadingStats) {
                var check=new CheckBox{Content="附上累计阅读量",Foreground=B(skin.Ink),IsChecked=withReading,FontSize=14,VerticalContentAlignment=VerticalAlignment.Center};
                check.Click+=delegate {withReading=check.IsChecked==true;Share();};
                At(g,check,21,451,187,30);
            } else L(g,"仅分享当前计划",21,456,187,12,skin.Muted);
            if(period!=0)L(g,"不含计划备注",218,456,149,12,skin.Muted).TextAlignment=TextAlignment.Right;
            At(g,LabelBtn("复制文字",delegate {
                if(Journal.Day(DateTime.Today)!=day){CheckDay();return;}
                try {Clipboard.SetText(ShareText()); Toast("已复制，可以粘贴给朋友了。");}
                catch(Exception) {Toast("剪贴板正忙，请稍后重试。");}
            }),19,493,108,44);
            At(g,LabelBtn("导出 TXT",delegate {Export(false);}),136,493,108,44);
            At(g,LabelBtn("保存图片",delegate {Export(true);},true),253,493,118,44);
        }
        void Export(bool png) {
            if(Journal.Day(DateTime.Today)!=day){CheckDay();return;}
            var snapshotDay=day;
            var dlg=new SaveFileDialog{FileName="兜晴-"+(period==0?day:ScopeTitle+"-"+BoardName),Filter=png?"PNG 图片|*.png":"UTF-8 文本|*.txt",AddExtension=true,OverwritePrompt=true,DefaultExt=png?".png":".txt"};
            if(dlg.ShowDialog(this)!=true)return;
            if(snapshotDay!=Journal.Day(DateTime.Today)) {CheckDay();Toast("日期已变化，请确认预览后重新保存。");return;}
            try {
                string full=System.IO.Path.GetFullPath(dlg.FileName);
                string appData=System.IO.Path.GetFullPath(store.Folder).TrimEnd('\\')+"\\";
                if(full.StartsWith(appData,StringComparison.OrdinalIgnoreCase) || !string.Equals(System.IO.Path.GetExtension(full),png?".png":".txt",StringComparison.OrdinalIgnoreCase)) {
                    Toast("请选择数据目录以外的位置并保留扩展名。");return;
                }
                if(png) {
                    using(var stream=new MemoryStream()) {
                        var card=Card();Render(card,stream,Math.Min(2.5,12000.0/card.Height)); File.WriteAllBytes(dlg.FileName,stream.ToArray());
                    }
                } else File.WriteAllText(dlg.FileName,ShareText(),new UTF8Encoding(true));
                Toast(png?"分享图片已保存。":"文字便签已保存。");
            } catch(Exception ex) {MessageBox.Show(this,"保存失败，请选择其他位置。\n"+ex.Message,"兜晴");}
        }
    }
}
