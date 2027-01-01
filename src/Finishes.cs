using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Tuckshine {
    internal partial class Note {
        // The controls keep their hit areas. Only the painted surfaces change.
        int Cut {get{return (skin.Style-4+skin.Design%12)%8;}}
        CornerRadius Shape(double radius) {
            switch(Cut) {
                case 0:return new CornerRadius(radius);
                case 1:return new CornerRadius(2);
                case 2:return new CornerRadius(radius,3,radius,3);
                case 3:return new CornerRadius(4,radius,4,radius);
                case 4:return new CornerRadius(radius*.55);
                case 5:return new CornerRadius(3,radius,radius,3);
                case 6:return new CornerRadius(radius,radius,4,4);
                default:return new CornerRadius(Math.Min(radius,skin.Radius));
            }
        }
        Brush MainFill() {
            Color a=B(skin.Accent).Color;
            Color edge=StyleLibrary.Mix(a,skin.Dark?Colors.White:Colors.Black,.10+.025*(skin.Design%6));
            var b=new LinearGradientBrush(a,edge,15+(skin.Style%5)*25);
            if(Cut==2 || Cut==6)b.GradientStops.Add(new GradientStop(a,.66));
            b.Freeze();return b;
        }
        void Finish(Button b,bool primary) {
            if(skin.Design==0)return;
            var shell=(Border)b.Content;
            shell.CornerRadius=Shape(19);
            if(primary) {
                if(Cut!=1 && Cut!=5)shell.Background=MainFill();
            } else if(Cut==1 || Cut==6) {
                shell.Background=B(skin.Card);
                shell.BorderThickness=new Thickness(1);
                shell.BorderBrush=B(skin.Line);
            }
        }
        void FinishStats(Button b) {
            if(skin.Design==0)return;
            var panel=(Border)b.Content;
            panel.CornerRadius=Shape(17);
            var color=B(skin.Tint).Color;
            var end=StyleLibrary.Mix(color,B(skin.Hero).Color,.64);
            var brush=new LinearGradientBrush(color,end,skin.Design%2==1?5:175);
            brush.Freeze();panel.Background=brush;
            if(Cut==1 || Cut==5 || Cut==7) {
                panel.BorderBrush=B(skin.Accent);
                panel.BorderThickness=Cut==1?new Thickness(0,0,0,2):new Thickness(3,0,0,0);
            }
        }
        void FinishProgress(Border track,Border bar) {
            if(skin.Design==0)return;
            int height=5+skin.Design%5;
            track.Height=bar.Height=height;
            track.CornerRadius=bar.CornerRadius=Shape(height*.5);
            bar.Background=Blend(skin.Accent,skin.Good,0);
        }
        void ActiveTab(int i) {
            int x=29+i*80;
            if(skin.Design==0 || Cut==1 || Cut==7) {
                At(body,Box(skin.Accent,2),x,160,42,3).IsHitTestVisible=false;
            } else if(Cut==0 || Cut==4) {
                At(body,Box(skin.Good,3),x+9,158,5,5).IsHitTestVisible=false;
                At(body,Box(skin.Accent,3),x+17,158,16,5).IsHitTestVisible=false;
            } else {
                var stripe=At(body,Box(skin.Accent,2),x-6,159,54,3);
                stripe.IsHitTestVisible=false;stripe.Background=Blend(skin.Accent,skin.Good,0);
            }
        }
        void EmptyArt(double yOffset) {
            var v=new DrawingGroup();
            using(var d=v.Open()) {
                var ink=B(skin.Accent);var good=B(skin.Good);var pen=new Pen(ink,1.8){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
                d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,100,57));
                d.DrawEllipse(B(skin.Tint),null,new Point(48,31),38,21);
                d.PushTransform(new RotateTransform(-8,50,30));
                d.DrawRoundedRectangle(B(skin.Card),pen,new Rect(31,9,36,42),6,6);
                d.DrawRoundedRectangle(ink,null,new Rect(40,5,18,9),3,3);
                d.DrawGeometry(null,pen,Geometry.Parse("M38 24 L40 26 44 21 M49 24 H59 M38 34 L40 36 44 31 M49 34 H56 M38 43 H50"));
                d.Pop();
                d.DrawEllipse(good,null,new Point(67,40),13,13);
                var tick=new Pen(B(skin.CheckInk),2.7){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
                d.DrawGeometry(null,tick,Geometry.Parse("M61 40 L65 44 73 36"));
                d.DrawGeometry(ink,null,Geometry.Parse("M82 10 L84 16 90 18 84 20 82 26 80 20 74 18 80 16Z M13 16 L15 20 19 22 15 24 13 28 11 24 7 22 11 20Z"));
                d.DrawEllipse(good,null,new Point(21,44),2.6,2.6);
            }
            var picture=new DrawingImage(v);picture.Freeze();
            At(body,new Image{Source=picture,IsHitTestVisible=false},145,204+yOffset,100,57);
        }
    }
}
