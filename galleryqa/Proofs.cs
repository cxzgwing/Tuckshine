using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using System.Collections.Generic;

namespace Tuckshine {
    internal static class Proofs {
        static readonly CultureInfo cn=CultureInfo.GetCultureInfo("zh-CN");
        static Brush B(string color){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));}
        static void Label(DrawingContext d, string s, double x,double y, double pt, string color, bool bold,string font="Microsoft YaHei UI"){
            var face=new Typeface(new FontFamily(font),FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
            var t=new FormattedText(s,cn,FlowDirection.LeftToRight,face,pt,B(color),1.0);
            d.DrawText(t,new Point(x,y));
        }
        static DrawingGroup Card(Skin s) {
            var card=new DrawingGroup();
            using(var d=card.Open()){
                var shape=new RectangleGeometry(new Rect(1,1,210,148),Math.Min(s.Radius,13),Math.Min(s.Radius,13));
                d.PushClip(shape);
                d.DrawRectangle(B(s.Card),null,new Rect(0,0,212,150));
                d.DrawRectangle(StyleLibrary.Banner(s),null,new Rect(0,0,212,111));
                var illustration=StyleLibrary.Art(s);
                if(!illustration.IsFrozen || illustration.Width!=150 || illustration.Height!=100)
                    throw new Exception("Unexpected bounds "+s.Id+" "+illustration.Width+"×"+illustration.Height);
                d.DrawImage(illustration,new Rect(25,1,162,108));
                d.Pop();
                d.DrawGeometry(null,new Pen(B(s.Line),1),shape);
                Label(d,s.Design.ToString("000"),11,121,12,s.Accent,true,"Consolas");
                Label(d,s.Name,42,118,14,s.Ink,true,s.Font);
                int k=0;
                foreach(var c in new[]{s.Accent,s.Accent2,s.Good})
                    d.DrawEllipse(B(c),new Pen(B(s.Card),1.5),new Point(164+14*k++,130),7,7);
            }
            card.Freeze();return card;
        }
        static void Save(DrawingVisual v,string file,int w,int h,double scale){
            var bmp=new RenderTargetBitmap((int)(w*scale),(int)(h*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            bmp.Render(v);
            var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(bmp));
            using(var dest=File.Create(file))e.Save(dest);
            bmp.Clear();
        }
        [STAThread]
        static int Main(string[] args){
            try {
                var root=Path.GetFullPath(args[0]);Directory.CreateDirectory(root);
                var ids=new HashSet<string>();var swatches=new HashSet<string>();
                var timer=Stopwatch.StartNew();
                int start=int.Parse(args[1]),end=Math.Min((StyleLibrary.Count+11)/12,int.Parse(args[2]));
                bool prints=Boolean.Parse(args[3]);
                for(int group=start-1;group<end;group++) {
                    var page=new DrawingVisual();
                    int cols=group==30?3:4,rows=group==30?2:3;
                    using(var dc=page.RenderOpen()){
                        for(int c=0;c<rows*cols;c++){
                            var s=StyleLibrary.Get(group*12+c);
                            if(!ids.Add(s.Name) || !swatches.Add(s.Hero+s.Paper+s.Accent+s.Good))throw new Exception("Unexpected duplicate "+s.Id);
                            var art=Card(s);
                            if(prints){
                                var v=new DrawingVisual();
                                using(var d=v.RenderOpen())d.DrawDrawing(art);
                                Save(v,Path.Combine(root,s.Design.ToString("000")+".png"),212,150,2);
                            }
                            dc.PushTransform(new TranslateTransform(c%cols*222, c/cols*160));
                            dc.DrawDrawing(art);dc.Pop();
                        }
                    }
                    Save(page,Path.Combine(root,"group"+(group+1).ToString("00")+".png"),222*cols-10,160*rows-10,1);
                    Console.WriteLine("OK "+(group+1)+" "+StyleLibrary.Collection(group*12));
                    if(group%4==3){GC.Collect();GC.WaitForPendingFinalizers();}
                }
                Console.WriteLine("TOTAL "+ids.Count+" "+timer.ElapsedMilliseconds+"ms");return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
}
