using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Tuckshine {
    // Index by the 1-based printed number on the card. Descriptors and frozen
    // drawings are independent so a search never decodes every illustration.
    internal static partial class StyleLibrary {
        static readonly string[] Titles;
        static StyleLibrary(){Titles=Array.ConvertAll(Styles,line=>line.Substring(0,line.IndexOf(' ')));}
        static readonly int[] Corners={18,4,14,8,18,10,3,13,12,20,6,12,14,5,10,18,6,14,4,12,20,9,10,16,3,14,6,18,10,5,15,8};
        internal static string Name(int i){return Titles[i];}
        internal static string Collection(int i){return Collections[i/12];}
        internal static int Count {get{return Styles.Length;}}
        static readonly Dictionary<int,Skin> Known=new Dictionary<int,Skin>();
        static readonly Queue<int> Recent=new Queue<int>();
        internal static Skin Get(int i) {
            Skin s;
            if(Known.TryGetValue(i,out s))return s;
            s=Describe(i);
            if(Recent.Count>=24)Known.Remove(Recent.Dequeue());
            Known.Add(i,s);Recent.Enqueue(i);
            return s;
        }
        // The worker only reads the immutable catalogue. All cache mutations
        // stay on the window's dispatcher, including admission of a preview.
        static Skin Describe(int i) {
            var row=Styles[i].Split(' ');int style=int.Parse(row[1],CultureInfo.InvariantCulture);
            Func<int,string> color=k=>"#"+row[3].Substring(k*6,6);
            string font=(style==3 || style==12 || style==25)?"KaiTi, Microsoft YaHei UI":
                (style==10 || style==19 || style==26)?"SimSun, Microsoft YaHei UI":"Microsoft YaHei UI";
            return new Skin{Design=i+1,Id="day."+(i+1).ToString("000",CultureInfo.InvariantCulture),Name=row[0],
                Dark=row[2]=="1",Style=4+style,Radius=Corners[style],Font=font,Accent2=color(1),
                Paper=color(2),Hero=color(3),Card=color(4),Ink=color(5),Muted=color(6),Accent=color(7),
                OnAccent=color(8),Tint=color(9),Line=color(10),Good=color(11)};
        }
        static Color Read(string code) {
            uint n=uint.Parse(code.Substring(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
            return Color.FromRgb((byte)(n>>16),(byte)(n>>8),(byte)n);
        }
        internal static Color Mix(Color x,Color y,double t) {
            return Color.FromRgb((byte)(x.R+(y.R-x.R)*t),(byte)(x.G+(y.G-x.G)*t),(byte)(x.B+(y.B-x.B)*t));
        }
        static readonly Dictionary<int,DrawingImage> Paintings=new Dictionary<int,DrawingImage>();
        static readonly Queue<int> Cached=new Queue<int>();
        internal static DrawingImage Art(Skin s) {
            int key=s.Design;
            DrawingImage drawing;
            if(Paintings.TryGetValue(key,out drawing))return drawing;
            drawing=Draw(s);
            KeepArt(key,drawing);
            return drawing;
        }
        static void KeepArt(int key,DrawingImage drawing) {
            if(Cached.Count>=18)Paintings.Remove(Cached.Dequeue());
            Paintings[key]=drawing;Cached.Enqueue(key);
        }
        static DrawingImage Draw(Skin s) {
            var colors=Styles[s.Design-1].Split(' ')[3];
            var studio=new Plate(s,Read("#"+colors.Substring(0,6)),Read(s.Accent2));
            return studio.Build(Scene(s.Design));
        }
        // Header texture is drawn once for all surfaces using the same skin.
        static readonly Dictionary<int,Brush> Textures=new Dictionary<int,Brush>();
        internal static Brush Banner(Skin s) {
            Brush value;
            if(Textures.TryGetValue(s.Design,out value))return value;
            value=DrawBanner(s);
            KeepBanner(s.Design,value);
            return value;
        }
        static void KeepBanner(int key,Brush value) {
            if(Textures.Count>=24)Textures.Clear();
            Textures[key]=value;
        }
        static Brush DrawBanner(Skin s) {
            int mode=s.Style-4,n=s.Design;
            var drawing=new DrawingGroup();
            var main=Read(s.Hero);var paper=Read(s.Paper);var alt=Read(s.Tint);
            var end=Mix(main,Read(s.Accent2),s.Dark?.17:.22);
            var fade=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.10+(mode%3)*.17)};
            fade.GradientStops.Add(new GradientStop(mode%3==0?alt:main,0));
            fade.GradientStops.Add(new GradientStop(mode%2==0?Mix(paper,main,.62):main,.47));
            fade.GradientStops.Add(new GradientStop(end,1));
            using(var dc=drawing.Open()) {
                dc.PushClip(new RectangleGeometry(new Rect(0,0,390,162)));
                dc.DrawRectangle(fade,null,new Rect(0,0,390,162));
                var color=Read(s.Accent);
                color.A=(byte)(s.Dark?23:16);
                var brush=new SolidColorBrush(color);
                var pen=new Pen(brush,1);
                int step=12+n%9;
                switch(mode%10) {
                    case 0:
                        for(int k=0;k<7;k++)dc.DrawEllipse(null,pen,new Point(283,99),99+k*7,82+k*7);break;
                    case 1:
                        for(int k=0;k<420;k+=step)dc.DrawLine(pen,new Point(k,0),new Point(k,162));
                        for(int k=0;k<170;k+=step)dc.DrawLine(pen,new Point(0,k),new Point(390,k));break;
                    case 2:
                        for(int k=0;k<390;k+=step)for(int j=0;j<162;j+=step)
                            dc.DrawEllipse(brush,null,new Point(k+(j/step%2)*6,j),1.4,1.4);
                        break;
                    case 3:
                        for(int k=0;k<11;k++)dc.DrawEllipse(null,pen,new Point(72,215),110+k*16,61+k*6);break;
                    case 4:
                        for(int k=-150;k<390;k+=step)dc.DrawLine(pen,new Point(k+150,0),new Point(k,162));break;
                    case 5:
                        for(int k=0;k<5;k++)dc.DrawEllipse(brush,null,new Point(385-k*22,19+k*38),56,41);break;
                    case 6:
                        for(int k=0;k<180;k+=step)dc.DrawLine(pen,new Point(0,k),new Point(390,k));break;
                    case 7:
                        for(int k=0;k<390;k+=step)for(int j=0;j<162;j+=step)
                            if(((j+k)/step)%2==0)dc.DrawRectangle(brush,null,new Rect(k,j,step,step));
                        break;
                    case 8:
                        for(int k=0;k<9;k++)dc.DrawLine(pen,new Point(370,130),new Point(0,k*75-220));break;
                    case 9:
                        for(int k=0;k<6;k++)dc.DrawEllipse(brush,null,new Point(170+k*48,177),49,29+k%3*8);
                        break;
                }
                dc.Pop();
            }
            var value=new DrawingBrush(drawing){Stretch=Stretch.Fill,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,390,162)};
            value.Freeze();
            return value;
        }

        internal static void ReleasePictures() {
            Paintings.Clear();Cached.Clear();Textures.Clear();
        }

        sealed partial class Plate {
            readonly Skin skin;
            readonly Dictionary<char,Brush> paint=new Dictionary<char,Brush>();
            readonly int mode,idx;
            DrawingContext dc;
            static readonly Color White=Colors.White;
            static readonly Color Black=Color.FromRgb(17,19,39);
            readonly Color first,second;
            Brush Pigment(Color c) {
                if(mode==0 || mode==4 || mode==9 || mode==14 || mode==18 || mode==23 || mode==28 || mode==30) {
                    var shine=new LinearGradientBrush(Mix(c,White,.16),Mix(c,Black,.11),60+idx%6*12);
                    shine.GradientStops.Add(new GradientStop(c,.44));return shine;
                }
                return new SolidColorBrush(c);
            }
            void Set(char slot,Color c){paint[slot]=Pigment(c);}
            internal Plate(Skin s,Color a,Color b) {
                skin=s;mode=s.Style-4;idx=s.Design;
                first=a;second=b;
                var ink=Mix(Black,a,.22);
                Set('a',a);Set('b',b);Set('i',ink);Set('w',White);Set('k',Black);
                Set('l',Mix(a,White,.65));Set('s',Mix(a,Black,.48));
                Set('t',Mix(b,White,.59));Set('d',Mix(b,Black,.48));
                Set('h',Mix(a,White,.86));Set('q',Mix(a,b,.48));
                const string keys="cyropguvnemfxz";
                string[] cols={"FFF1CF","FFC946","F05255","FF8A36","FF93B0","259464","55B8EC",
                    "9166DB","284F8C","965736","89E3B1","F8F5E8","8098AB","462842"};
                for(int k=0;k<keys.Length;k++)Set(keys[k],Read("#"+cols[k]));
            }

            static double D(string s){return double.Parse(s,CultureInfo.InvariantCulture);}
            void Draw(string commands) {
                foreach(string part in commands.Split(';')) {
                    var cmd=part.Trim();
                    if(cmd.Length==0)continue;
                    int space=cmd.IndexOf(' ');
                    string color=cmd.Substring(0,space),shape=cmd.Substring(space+1);
                    Brush fill=paint[color[0]];Pen pen=null;
                    bool outline=color.Length>1 && Char.IsLetter(color[1]);
                    if(color.Length>1) {
                        string width=color.Substring(outline?2:1);
                        var ink=outline?paint[color[1]]:fill;
                        pen=new Pen(ink,width==""?1.65:D(width)){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
                        if(!outline)fill=null;
                    }
                    if(shape[0]=='M'||shape[0]=='m')dc.DrawGeometry(fill,pen,Geometry.Parse(shape));
                    else {
                        bool special=Char.IsLetter(shape[0]) || shape[0]=='*' || shape[0]=='+' || shape[0]=='!';
                        double[] a=Array.ConvertAll((special?shape.Substring(1):shape).Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries),D);
                        if(shape[0]=='R') {
                            double radius=a.Length>4?a[4]:0;
                            dc.DrawRoundedRectangle(fill,pen,new Rect(a[0],a[1],a[2],a[3]),radius,radius);
                        } else if(special) {
                            dc.DrawGeometry(fill,pen,Star(a[0],a[1],a[2],shape[0]=='*'?5:shape[0]=='+'?4:12,shape[0]=='*'?.48:shape[0]=='+'?.25:.79));
                        } else dc.DrawEllipse(fill,pen,new Point(a[0],a[1]),a[2],a.Length>3?a[3]:a[2]);
                    }
                }
            }
            static Geometry Star(double x,double y,double r,int points,double factor) {
                var geometry=new StreamGeometry();
                using(var c=geometry.Open()) {
                    c.BeginFigure(new Point(x,y-r),true,true);
                    for(int n=1;n<points*2;n++) {
                        double a=Math.PI*n/points,t=n%2==0?r:r*factor;
                        c.LineTo(new Point(x+Math.Sin(a)*t,y-Math.Cos(a)*t),true,false);
                    }
                }
                return geometry;
            }
            internal DrawingImage Build(string drawing) {
                var group=new DrawingGroup();
                using(dc=group.Open()) {
                    var extent=new Rect(0,0,150,100);
                    dc.DrawRectangle(Brushes.Transparent,null,extent);
                    dc.PushClip(new RectangleGeometry(extent));
                    Backdrop();
                    Draw(drawing);
                    dc.Pop();
                }
                var image=new DrawingImage(group);image.Freeze();return image;
            }
        }
    }
}
