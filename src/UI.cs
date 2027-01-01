using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace Tuckshine {
    internal partial class Note {
        // The UI dispatcher owns these small caches. Imported themes can change
        // colours and fonts indefinitely, so retain only a bounded working set.
        static readonly Dictionary<string,SolidColorBrush> brushes=new Dictionary<string,SolidColorBrush>();
        static readonly Dictionary<string,FontFamily> fonts=new Dictionary<string,FontFamily>();
        static FontFamily TypefaceFor(string name) {
            FontFamily font;
            if(!fonts.TryGetValue(name,out font)) {
                if(fonts.Count>=32)fonts.Clear();
                fonts[name]=font=new FontFamily(name);
            }
            return font;
        }
        static SolidColorBrush B(string hex) {
            if(hex==null) return Brushes.Transparent;
            SolidColorBrush b;
            if(!brushes.TryGetValue(hex,out b)) {
                if(brushes.Count>=256)brushes.Clear();
                var rgb=uint.Parse(hex.Substring(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
                var color=Color.FromArgb(hex.Length==9?(byte)(rgb>>24):(byte)255,(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
                b=new SolidColorBrush(color); b.Freeze(); brushes[hex]=b;
            }
            return b;
        }
        static T At<T>(Panel g,T obj,double x,double y,double w=double.NaN,double h=double.NaN) where T:FrameworkElement {
            obj.HorizontalAlignment=HorizontalAlignment.Left;obj.VerticalAlignment=VerticalAlignment.Top;
            obj.Margin=new Thickness(x,y,0,0);if(!double.IsNaN(w))obj.Width=w;if(!double.IsNaN(h))obj.Height=h;
            g.Children.Add(obj);return obj;
        }
        static Border Box(string color,int radius,UIElement child=null,string line=null) {
            return new Border{Background=B(color),CornerRadius=new CornerRadius(radius),Child=child,BorderBrush=B(line),BorderThickness=new Thickness(line==null?0:1)};
        }
        static Grid Frame(double w,double h) { return new Grid{Width=w,Height=h}; }
        TextBlock T(string s,double size,string color=null,bool bold=false) {
            return new TextBlock{Text=s,FontSize=size,Foreground=B(color??skin.Ink),FontWeight=bold?FontWeights.Bold:FontWeights.Normal,
                FontFamily=TypefaceFor(skin.Font),TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
        }
        TextBlock L(Panel g,string s,double x,double y,double w,double size=14,string color=null,bool bold=false) {
            return At(g,T(s,size,color,bold),x,y,w);
        }
        TextBlock Fit(Panel g,string s,double x,double y,double w,double h,double size,string color,bool bold,bool right=false) {
            var t=T(s,size,color,bold); t.TextTrimming=TextTrimming.None;
            var holder=At(g,Frame(w,h),x,y);
            holder.Children.Add(new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=t,HorizontalAlignment=right?HorizontalAlignment.Right:HorizontalAlignment.Left});
            return t;
        }
        TextBlock Head(Panel g,string s,double x,double y,double w,double size) {
            var t=L(g,s,x,y,w,size,skin.Ink,true);
            if(skin.Style==2) t.FontFamily=TypefaceFor("KaiTi, STKaiti, Microsoft YaHei");
            return t;
        }
        struct GlyphKey : IEquatable<GlyphKey> {
            public string Name,Color;
            public double Weight;
            public bool Equals(GlyphKey other) {
                return Name==other.Name && Color==other.Color && Weight==other.Weight;
            }
            public override bool Equals(object other) {return other is GlyphKey && Equals((GlyphKey)other);}
            public override int GetHashCode() {
                return Name.GetHashCode() ^ (Color==null?0:Color.GetHashCode()) ^ Weight.GetHashCode();
            }
        }
        static readonly Dictionary<GlyphKey,DrawingImage> glyphs=new Dictionary<GlyphKey,DrawingImage>();
        static readonly Dictionary<string,Geometry> outlines=new Dictionary<string,Geometry>();
        static Geometry Outline(string name) {
            Geometry geometry;
            if(outlines.TryGetValue(name,out geometry))return geometry;
            string d;
            switch(name) {
                case "settings":d="M10 2 H14 L15 5 18 6 21 6 22 10 20 12 22 14 20 18 17 18 15 19 14 22 10 22 9 19 6 18 4 18 2 14 4 12 2 10 4 6 7 6 9 5Z M12 8 A4 4 0 1 0 12.1 8";break;
                case "folder":d="M3 18 V5 H10 L12 8 H21 V11 M3 19 L6 11 H22 L19 19Z";break;
                case "plugin":d="M9 2 V7 M15 2 V7 M5 7 H19 V10 Q19 17 12 17 Q5 17 5 10Z M12 17 V22 M9 11 H15";break;
                case "backup":d="M3 14 V20 H21 V14 M12 3 V15 M7 10 L12 15 17 10";break;
                case "shuffle":d="M3 6 H6 C11 6 13 18 17 18 H21 M17 14 L21 18 17 22 M3 18 H6 Q8 18 10 14 M14 10 Q16 6 18 6 H21 M17 2 L21 6 17 10";break;
                case "festival": d="M8 3 H16 M8 17 H16 M12 17 V22 M9 20 V21 M15 20 V21 M12 5 C1 5 1 16 12 16 C23 16 23 5 12 5 Z M12 5 C7.5 5 7.5 16 12 16 C16.5 16 16.5 5 12 5";break;
                case "sun": d="M17 12 A5 5 0 1 1 7 12 A5 5 0 1 1 17 12 M12 2 V4 M12 20 V22 M2 12 H4 M20 12 H22 M5 5 L6.5 6.5 M17.5 17.5 L19 19 M5 19 L6.5 17.5 M17.5 6.5 L19 5";break;
                case "0": d="M12 6 Q8 3 2 5 L2 19 Q7 17 12 20 Q17 17 22 19 L22 5 Q16 3 12 6 L12 20 M17 4.4 L17 11 19 9 20 10 20 4.5";break;
                case "1": d="M2 10 V14 M5 7 V17 H8 V7 Z M8 12 H16 M16 7 V17 H19 V7 Z M22 10 V14";break;
                case "2": d="M3 21 L6 10 15 7 18 10 14 18 Z M3 21 L9.2 14.8 M12 7 L16 3 22 9 18 13 M10.5 12 A1.4 1.4 0 1 0 10.6 12";break;
                case "3": d="M5 4 H19 Q22 4 22 7 V15 Q22 18 19 18 H11 L6 22 V18 H5 Q2 18 2 15 V7 Q2 4 5 4 Z M8 14 L11.8 7.5 15.5 14 M9.4 12 H14.4";break;
                case "4": d="M12 2 L15 8.5 22 9 17 14 18.3 21 12 17.5 5.7 21 7 14 2 9 9 8.5Z";break;
                case "edge":d="M4 3 V21 M20 3 V21 M8 8 L5 12 8 16 M16 8 L19 12 16 16 M6 12 H18";break;
                case "corner":d="M4 12 V19 Q4 21 6 21 H13 M4 4 H19 Q20 4 20 5 V16 M7 17 L16 8 M10 8 H16 V14";break;
                case "restore":d="M4 12 A8 8 0 1 0 7 6 L4 9 M4 4 V9 H9 M12 8 V12 L15 14";break;
                case "window":d="M5 4 H19 Q21 4 21 6 V18 Q21 20 19 20 H5 Q3 20 3 18 V6 Q3 4 5 4 Z M3 9 H21 M6 6.5 H7";break;
                case "fold":d="M20 3 V21 M4 12 H16 M11 7 L16 12 11 17";break;
                case "pin":d="M8 3 H16 M9 3 V10 L5 14 V15 H19 V14 L15 10 V3 M12 15 V22";break;
                case "skin":d="M12 2 C6 2 2 6 2 12 C2 18 7 22 12 22 C16 22 16 20 15 18 Q13 14 18 14 C24 14 23 3 12 2 Z M7 12 h.9 M9 7.6 h.9 M14 6.6 h.9 M17.8 10 h.9";break;
                case "close": d="M5 5 L19 19 M19 5 L5 19";break;
                case "min": d="M4 12 H20";break;
                case "plus": d="M4 12 H20 M12 4 V20";break;
                case "edit": d="M4 16 L16 4 Q17 3 18 4 L20 6 Q21 7 20 8 L8 20 3 21 Z M14 6 L18 10";break;
                case "check":d="M5 12 L10 17 19 7";break;
                case "prev":d="M15 5 L8 12 15 19";break;
                case "calendar":d="M5 5 H19 Q21 5 21 7 V19 Q21 21 19 21 H5 Q3 21 3 19 V7 Q3 5 5 5 Z M7 3 V7 M17 3 V7 M3 10 H21 M7 14 H9 M12 14 H14 M7 17 H9";break;
                case "next":d="M9 5 L16 12 9 19";break;
                case "back":d="M11 5 L4 12 11 19 M4 12 H21";break;
                case "chart":d="M4 4 V20 H21 M9 15 V11 M14 15 V5 M19 15 V8";break;
                case "share":d="M4 11 V19 Q4 21 6 21 H18 Q20 21 20 19 V11 M12 15 V2 M7 7 L12 2 17 7";break;
                case "clock":d="M12 2 A10 10 0 0 0 12 22 A10 10 0 0 0 12 2 M12 6 V12 L16 14";break;
                default:
                    int number;
                    d=int.TryParse(name,out number) && number>=5 && number<Catalog.SymbolCount
                        ? Catalog.Paths[number]:"M6 12 H18";
                    break;
            }
            geometry=Geometry.Parse(d);
            geometry.Freeze();
            outlines.Add(name,geometry);
            return geometry;
        }
        // Each occurrence gets one lightweight Image. Its frozen vector source
        // is shared across plans, zoom levels, menus and the export renderer.
        new static Image Icon(string name,string color,double size=18,double weight=1.8) {
            return new Image{Width=size,Height=size,Source=Glyph(name,color,weight),Stretch=Stretch.Uniform};
        }
        static DrawingImage Glyph(string name,string color,double weight) {
            var key=new GlyphKey{Name=name,Color=color,Weight=weight};
            DrawingImage source;
            if(!glyphs.TryGetValue(key,out source)) {
                var drawing=new DrawingGroup();
                var pen=new Pen(B(color),weight){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
                using(var dc=drawing.Open()) {
                    dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,24,24));
                    if(name=="1")dc.PushTransform(new RotateTransform(-40,12,12));
                    dc.DrawGeometry(null,pen,Outline(name));
                    if(name=="1")dc.Pop();
                }
                source=new DrawingImage(drawing);source.Freeze();
                if(glyphs.Count>=256)glyphs.Clear();
                glyphs.Add(key,source);
            }
            return source;
        }
        static void Animate(UIElement ui, DependencyProperty prop,double a,double b,int ms) {
            if(!SystemParameters.ClientAreaAnimation) return;
            var anim=new DoubleAnimation(a,b,TimeSpan.FromMilliseconds(ms)){FillBehavior=FillBehavior.Stop,EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
            ui.BeginAnimation(prop,anim);
        }
        static ControlTemplate ButtonTemplate() {
            var fac=new FrameworkElementFactory(typeof(ContentPresenter));
            fac.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Stretch);
            fac.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Stretch);
            var t=new ControlTemplate(typeof(Button)){VisualTree=fac}; return t;
        }
        static readonly ControlTemplate plain=ButtonTemplate();
        static LinearGradientBrush Blend(string start,string end,double angle) {
            var brush=new LinearGradientBrush(B(start).Color,B(end).Color,angle);
            brush.Freeze();
            return brush;
        }
        static readonly Brush pocketSky=Blend("#E5F6FF","#B9E6FF",25);
        static readonly Brush pocketBlue=Blend("#1770ED","#1247CF",18);
        static readonly Brush pocketFill=Blend("#15BDEF","#2357F3",0);
        static readonly Brush pocketMist=Blend("#E3F2FF","#D6EAFF",22);
        static Border Hero(Skin s,int radius) {
            var box=Box(s.Hero,radius);
            if(s.Id=="pocket")box.Background=pocketSky;
            else if(s.Design>0)box.Background=StyleLibrary.Banner(s);
            return box;
        }
        Button Btn(UIElement face,string alt,Action a,string bg=null,int? radius=null,string line=null) {
            var shell=Box(bg,radius??skin.Radius,face,line);
            var b=new Button{Template=plain,Content=shell,Cursor=Cursors.Hand,ToolTip=alt,Focusable=true,UseLayoutRounding=true};
            System.Windows.Automation.AutomationProperties.SetName(b,alt);
            b.MouseEnter+=delegate { if(bg==null)shell.Background=B((skin.Style==1||skin.Dark)?"#16FFFFFF":skin.Style==3?"#101779EC":"#0F5B3B1B");else shell.Opacity=0.84; };
            b.MouseLeave+=delegate {if(bg==null)shell.Background=Brushes.Transparent;shell.Opacity=1;};
            b.Click+=delegate {a();};
            return b;
        }
        Button LabelBtn(string text,Action a,bool primary=false,string icon=null) {
            string col=primary?skin.OnAccent:skin.Accent;
            var row=new StackPanel {Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            if(icon!=null) {var ic=Icon(icon,col,18);ic.Margin=new Thickness(0,0,6,0);row.Children.Add(ic);}
            row.Children.Add(T(text,14,col,true));
            var button=Btn(row,text,a,primary?skin.Accent:skin.Tint,Math.Min(11,skin.Radius));
            if(primary && skin.Id=="pocket")((Border)button.Content).Background=pocketBlue;
            Finish(button,primary);
            return button;
        }
        Button Small(Panel g,string name,string alt,Action a,double x,double y,string color=null) {
            return At(g,Btn(Icon(name,color??skin.Muted,17),alt,a,null,7),x,y,32,32);
        }
        static void Art(Panel g,Skin s,double x,double y,double w) {
            At(g,new Image{Source=s.Design==0?Artwork.Make(s.Style):StyleLibrary.Art(s),Stretch=Stretch.Uniform},x,y,w,w*2/3);
        }
    }
}
