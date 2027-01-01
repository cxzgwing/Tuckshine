using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Tuckshine
{
    // Original vector vignettes. Each frozen drawing is built only on first use.
    internal static class Artwork
    {
        static readonly DrawingImage[] cache = new DrawingImage[4];
        // Overlap the first built-in illustration with construction of the
        // header and buttons. The worker never touches an element or a journal.
        public static void Prepare(int style)
        {
            if(style<0 || style>=cache.Length || cache[style]!=null || Environment.ProcessorCount<2)return;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate {
                try {Make(style);}
                catch (Exception) { /* The normal request will retry and surface any error. */ }
            });
        }
        public static DrawingImage Make(int style)
        {
            if (style < 0 || style >= cache.Length) style = 0;
            lock (cache)
            {
                if (cache[style] != null) return cache[style];
                var group = new DrawingGroup();
                using (var dc = group.Open())
                {
                    dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 180, 120));
                    var art = new Painter(dc);
                    if (style == 1) art.Orbit();
                    else if (style == 2) art.Mountains();
                    else if (style == 3) art.Pocket();
                    else art.Cat();
                }
                var image = new DrawingImage(group);
                image.Freeze();
                return cache[style] = image;
            }
        }

        sealed class Painter
        {
            readonly DrawingContext dc;
            public Painter(DrawingContext context) { dc = context; }
            // These lookup tables only live while this scene is being drawn.
            // The frozen scene itself shares the brushes and common outlines.
            readonly Dictionary<string,Brush> brushes=new Dictionary<string,Brush>();
            readonly Dictionary<string,Pen> pens=new Dictionary<string,Pen>();
            static Color C(string rgb) {
                var v=uint.Parse(rgb,NumberStyles.HexNumber,CultureInfo.InvariantCulture);
                return Color.FromArgb(rgb.Length==8?(byte)(v>>24):(byte)255,(byte)(v>>16),(byte)(v>>8),(byte)v);
            }
            Brush B(string rgb) {
                if(rgb==null)return null;
                Brush brush;
                if(!brushes.TryGetValue(rgb,out brush))brushes[rgb]=brush=new SolidColorBrush(C(rgb));
                return brush;
            }
            Pen Line(string ink, double width)
            {
                if (ink == null) return null;
                Pen p;
                if(pens.TryGetValue(ink,out p) && p.Thickness==width)return p;
                return pens[ink]=new Pen(B(ink), width) {
                    StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round,
                    LineJoin = PenLineJoin.Round
                };
            }
            void Shape(string path, string fill, string ink = null, double width = 1.9)
            {
                dc.DrawGeometry(B(fill), Line(ink, width), Geometry.Parse(path));
            }
            void Stroke(string path, string ink, double width = 1.6)
            {
                Shape(path, null, ink, width);
            }
            void Oval(double x, double y, double rx, double ry, string fill, string ink = null, double width = 1.9)
            {
                dc.DrawEllipse(B(fill), Line(ink, width), new Point(x, y), rx, ry);
            }
            void Starburst(double x, double y, double size, string color)
            {
                dc.PushTransform(new MatrixTransform(size, 0, 0, size, x, y));
                Shape("M0,-1 Q0.15,-0.14 0.86,0 Q0.15,0.14 0,1 Q-0.15,0.14 -0.86,0 Q-0.15,-0.14 0,-1 Z", color);
                dc.Pop();
            }

            static LinearGradientBrush Gloss(string light, string mid, string dark, double angle)
            {
                var fill = new LinearGradientBrush(C(light), C(dark), angle);
                fill.GradientStops.Add(new GradientStop(C(mid), .48));
                return fill;
            }
            void Paint(string path, Brush fill)
            {
                dc.DrawGeometry(fill,null,Geometry.Parse(path));
            }
            public void Pocket()
            {
                // A flight path and a little folded paper plane above the clouds.
                var trail=Line("B93388ED",1.6).Clone();
                trail.DashStyle=new DashStyle(new double[]{1.3,2.6},0);
                dc.DrawGeometry(null,trail,Geometry.Parse("M3,56 C17,33 35,56 24,59 C12,63 9,38 31,27"));
                Shape("M15,20 L44,10 L32,34 L27,26 L21,30 L22,24 Z","5194E9");
                Wash("M14,19 L45,9 L32,32 L26,24 L21,29 L22,23 Z","FFFFFF","D2F1FF");
                Shape("M14,19 L45,9 L22,23 Z","FFFFFF");
                Shape("M22,23 L45,9 L26,24 L21,29 Z","71BAFF");
                Shape("M21,29 L26,24 L27.8,26.6 Z","327AD1");
                Stroke("M28,24 L43,11","FFFFFF",.95);
                // Far clouds and a soft cast shadow.
                Wash("M8,89 Q6,79 17,79 C17,69 28,64 36,69 C39,50 62,48 73,68 L71,94 H15 Q10,94 8,89 Z","FFFFFF","B7FFFFFF");
                Wash("M106,83 C109,56 125,62 134,63 C139,39 161,48 160,65 C178,64 181,87 164,88 H107 Z","FFFFFF","BFFFFFFF");
                Shape("M143,58 Q149,46 156,59 Q149,54 143,58","FFFFFF");
                dc.DrawEllipse(new RadialGradientBrush(C("52448CDB"),C("005795E1")),null,new Point(93,108),67,10);
                dc.DrawEllipse(new RadialGradientBrush(C("554276D5"),C("005178C0")),null,new Point(93,108),34,5);
                Starburst(153,28,8,"FFA71D");
                Starburst(164,17,4,"FFFFFF");
                Starburst(39,44,5.2,"FFAA1A");
                Starburst(28,101,5,"FFAF14");
                Starburst(161,97,5,"FFFFFF");
                Oval(58,11,2.4,2.4,"FFB316"); Oval(166,37,1.8,1.8,"50ABF8");
                Oval(14,66,1.9,1.9,"FFFFFF"); Oval(148,103,2,2,"5CA9F4");
                // The back of the pocket and a spare golden note.
                Paint("M46,52 Q46,48 51,47 L132,43 Q138,43 138,49 L135,79 L89,104 L49,85 Z",
                    Gloss("2578E0","104AB5","0A2C90",70));
                Paint("M54,58 L49,32 Q48,27 54,26 L86,18 L101,53 Z",Gloss("FFFEDF","FFE070","FFA320",82));
                Stroke("M51,35 L50.7,32 Q50.4,28.5 54,27.8 L65,25","FFFFFF",1.2);
                // A bright sky postcard and the little sun peeking out.
                const string card="M59,55 L60,25 Q60,20 66,19 L119,12 Q126,11 126,19 L128,57 Z";
                Paint(card,Gloss("BFFBFF","49DCFF","08A8F5",83));
                Stroke("M60,49 L61,25 Q61,21 66,20 L117,13.2","D5FFFF",1.6);
                Shape("M63,40 V27 Q63,23 68,22 L86,20 L70,24 Q67,25 66,28 Z","B0FFFFFF");
                Starburst(71.3,27.6,3.2,"FFFFFF");Starburst(79,24.4,2.1,"FFFFFF");
                Stroke("M99,13 L96,8 M111,11 L112,5 M123,13 L127,8 M129,21 L135,18 M131,31 L137,32","FFAF19",2.7);
                dc.DrawEllipse(Gloss("FFF780","FFB712","FF7A08",71),null,new Point(109,33),17.6,17.6);
                Stroke("M98,30 Q100,22 109,21","BFFFFFFF",2.4);
                // The cloud breaks the boundary of the postcard.
                Paint("M51,56 Q49,45 62,44 C62,30 83,25 89,39 Q100,33 105,44 Q118,35 122,45 Q134,41 133,55 L109,63 L53,61 Z",
                    Gloss("FFFFFF","FFFFF5","BFEFFF",90));
                Shape("M63,46 C62,38 70,31 78,33 Q69,35 67,45 Z","FFFFFF");
                // Curved pocket front, a translucent reflection and stitched seam.
                const string pocket="M47,53 L137,47 L135,84 Q135,89 129,92 L98,109 Q92,112 85,110 L56,98 Q50,96 50,89 Z";
                Paint(pocket,Gloss("138AFF","225CEA","102DAD",72));
                Shape("M49,60 Q82,71 136,52 L135,67 Q99,96 51,91 Z","51248BFF");
                Shape("M49,58 Q77,70 136,54 L136,57 Q88,75 49,62 Z","541649BB");
                var stitches=Line("91CBF7FF",1.5).Clone();
                stitches.DashStyle=new DashStyle(new double[]{1.8,2},0);
                dc.DrawGeometry(null,stitches,Geometry.Parse("M56,70 L57,88 Q57,91 60,92 L88,103 Q92,104 96,102 L125,86 Q128,84 128,81 L129,64"));
                Stroke("M56,96 L86,108 Q92,110 97,107 L129,90","49458BFF",1.5);
                // A glossy rolled top edge with warm rivets and a fabric tab.
                Paint("M45,54 Q43,48 48,47 Q87,56 135,43 Q140,42 140,48 L139,54 Q138,56 133,57 Q84,70 48,60 Q45,59 45,54 Z",
                    Gloss("90F4FF","33C2FF","0470EF",75));
                Stroke("M48,48.5 Q89,57 136,44.5","B4F8FF",2);
                Oval(53,54,2.4,2.4,"FFC034");Oval(53,53,1.8,1.2,"FFEE94");
                Oval(132,50.8,2.4,2.4,"FFC034");Oval(132,50,1.8,1.2,"FFEE94");
                Paint("M133,63 L139,61 Q143,59 143,63 L143,70 Q143,73 140,74 L133,77 Z",Gloss("FFD24E","FF9818","FF5716",78));
                Stroke("M135,64 L140,62.5","FFE89A",1.1);
                // The white check uses the same rounded terminals as the app icon.
                Stroke("M75,79 L87,87 L110,69","69032CAB",9.7);
                Stroke("M75,77.2 L87,85 L110,67.1","FFFFFF",8);
            }
            public void Cat()
            {
                const string cocoa="70412C", cinnamon="D96E36", ginger="FFAF5B", cream="FFF9E9";
                // Late afternoon light and the shadow on the desk.
                dc.DrawEllipse(new LinearGradientBrush(C("FFDA8C"), C("FFEAC4"), 90), null, new Point(104,50), 41,41);
                Oval(88,108,80,5.5,"32BD7842");
                Starburst(44,23,8,"E79830");
                Starburst(158,32,9,"F9B633");
                Starburst(163,46,4,"ED9158");
                Starburst(142,14,4.5,"F0A64A");
                Oval(32,34,2,2,"FBC465"); Oval(154,15,1.8,1.8,"FBC465");
                Oval(59,14,2.2,2.2,"F9C758");
                // Potted houseplant.
                Stroke("M28,85 Q27,70 34,57 M29,76 Q25,64 19,61","536347",2.2);
                Shape("M31,66 C23,57 27,48 37,43 C41,53 40,61 31,66 Z","82C9A1","496B50",1.8);
                Shape("M27,73 C14,71 7,65 8,55 C20,55 27,61 27,73 Z","6FB68C","496B50",1.8);
                Shape("M29,81 C29,72 36,66 46,66 C44,77 38,81 29,81 Z","94CDA3","496B50",1.8);
                Stroke("M30,65 L34,54 M26,72 L17,63 M29,80 L38,72","496B50",1.5);
                Shape("M13,83 L43,83 40,103 Q39,107 35,107 L21,107 Q17,107 16,103 Z","EA8656",cocoa);
                Shape("M16,90 H40 L39,94 H17 Z","D97342");
                Shape("M13,82 H43 Q45,82 45,85 V88 Q45,90 42,90 H14 Q11,90 11,88 V85 Q11,82 13,82 Z","FFB882",cocoa);
                Stroke("M20,96 L21,101","FFD2A3",2.3);
                // Stacked cloth-bound novels, warm paper and a bookmark.
                Shape("M139,90 Q146,90 146,99 Q146,109 138,109 H50 Q42,109 42,100 Q42,90 50,90 Z","5EB3A7",cocoa,2.3);
                Shape("M44,103 Q47,106 52,106 H140 V108 H50 Q46,108 44,103 Z","3F8E83");
                Shape("M142,94 Q139,100 142,105 H69 Q64,105 64,99 Q64,94 69,94 Z",cream,cocoa,1.5);
                Stroke("M78,98 H122 M104,101 H138","EBCBA7",1.3);
                Stroke("M50,94 Q46,99 50,104 M55,94 Q51,99 55,104","B0E4C9",1.4);
                Shape("M94,98 H106 V114 L100,110 L94,114 Z","E96F58",cocoa,1.5);
                Shape("M58,75 H146 Q153,75 153,84 Q153,92 147,92 H57 Q50,92 50,84 Q50,75 58,75 Z","E97D57",cocoa,2.3);
                Shape("M150,79 Q147,84 150,88 H84 Q79,88 79,84 Q79,79 84,79 Z",cream,cocoa,1.5);
                Stroke("M110,84 H144","EBCBA7",1.4);
                Stroke("M58,80 Q55,83 58,88 M63,80 Q60,83 63,88","FFD88D",1.5);
                // The cat's back. Stripes follow its curve.
                const string body="M83,68 C82,50 94,37 112,36 C136,34 150,50 150,65 Q150,77 137,77 L93,77 Q83,77 83,68 Z";
                Shape(body,ginger);
                dc.PushClip(Geometry.Parse(body));
                Shape("M103,35 Q107,49 111,49 Q114,49 112,35 Z M116,34 Q119,47 123,47 Q126,46 124,34 Z M130,36 Q130,47 134,50 Q137,51 139,41 Z",cinnamon);
                Shape("M91,59 C108,54 122,61 125,77 L94,79 Z",cream);
                dc.Pop();
                Stroke(body,cocoa,2.4);
                // A tail tumbling over the edge of the books.
                const string tail="M124,74 C136,68 148,70 150,80 C152,90 156,91 161,84 C165,78 174,81 173,89 C171,104 150,109 142,97 C135,87 143,83 126,82 Q120,81 124,74 Z";
                Shape(tail,ginger);
                dc.PushClip(Geometry.Parse(tail));
                Shape("M130,66 Q125,75 130,85 L135,85 Q132,77 139,67 Z M140,86 Q142,78 152,78 L150,73 Q141,72 137,81 Z M138,91 Q145,87 154,88 L155,93 Q146,93 142,98 Z",cinnamon);
                Shape("M154,90 Q163,93 163,105 L177,99 V76 H161 Z",cream);
                dc.Pop();
                Stroke(tail,cocoa,2.2);
                // Paws.
                Shape("M63,69 Q50,67 50,76 C50,83 66,82 70,78 L72,74 Z",cream,cocoa,2.1);
                Stroke("M55,80 Q54,77 56,76",cocoa,1.4);
                Shape("M95,67 C109,66 115,72 111,78 C108,83 90,83 90,77 Q89,72 95,67 Z",cream,cocoa,2.1);
                Stroke("M101,81 Q100,78 102,77 M106,80 Q106,77 107,76",cocoa,1.4);
                // Oversized sleepy head with a cream blaze.
                const string head="M52,47 Q49,38 51,29 Q53,23 58,26 L71,34 Q78,32 86,34 L99,26 Q105,23 106,29 Q108,39 104,47 C117,65 102,77 78,77 C54,77 40,65 52,47 Z";
                Shape(head,ginger);
                dc.PushClip(Geometry.Parse(head));
                Shape("M46,55 C67,64 68,49 78,49 C88,49 91,64 111,55 L110,80 H46 Z",cream);
                Shape("M72,31 Q76,47 79,45 Q82,44 82,31 Z M62,34 Q68,46 70,44 Q73,43 69,33 Z M87,32 Q84,43 87,44 Q90,45 94,34 Z M45,48 L57,54 L46,55 Z M112,48 L100,54 L112,55 Z",cinnamon);
                dc.Pop();
                Stroke(head,cocoa,2.4);
                Shape("M55,43 Q53,37 55,31 L65,37 Q59,39 55,43 Z M91,37 L102,31 Q103,38 101,43 Q98,39 91,37 Z","F78072");
                Oval(59,63,5.2,2.7,"FBA38C"); Oval(97,63,5.2,2.7,"FBA38C");
                Stroke("M59,56 Q64,62 69,56 M87,56 Q92,62 97,56","563725",2.3);
                Shape("M75,60 Q78,59 81,60 Q82,61 78,64 Q74,61 75,60 Z",cocoa);
                Stroke("M78,63 Q76,68 72,65 M78,63 Q80,68 84,65 M53,61 L43,59 M54,65 L45,67 M103,61 L113,59 M102,65 L111,67",cocoa,1.6);
            }

            public void Orbit()
            {
                var halo = new RadialGradientBrush(C("805250F7"), C("005250F7"));
                dc.DrawEllipse(halo, null, new Point(100,57), 66,53);
                // A sparse constellation. Keep tiny lights sharp at note size.
                for (int i=0; i<39; ++i)
                {
                    double x=7+((i*59)%166), y=9+((i*41)%99);
                    double r=(i%4==0) ? 1.25 : .68;
                    Oval(x,y,r,r,(i%3==0) ? "A18CA5FF" : "A1A6E9FF");
                }
                Starburst(77,12,6,"66E6FF"); Starburst(149,73,5,"96FBFF");
                Starburst(163,81,3,"ED9AFF"); Starburst(52,100,6,"E5FAFF");
                Starburst(15,35,6,"FF92E8"); Starburst(25,21,3,"A4FBFF");
                Stroke("M9,96 L32,87 M17,99 L27,95 M138,14 L165,5 M151,15 L168,9","52A498FF",1.2);
                // Orbit and eclipsed planet, drawn at a tilted axis.
                dc.PushTransform(new RotateTransform(-22,100,58));
                Oval(100,58,78,19,null,"687ABFFF",1.05);
                var ring = new LinearGradientBrush(C("88F4FF"), C("FF70D7"), 7);
                ring.GradientStops.Add(new GradientStop(C("FFF2FA"),.57));
                const string back="M28,58 C28,35 172,35 172,58 H160 C160,45 40,45 40,58 Z";
                dc.DrawGeometry(ring,null,Geometry.Parse(back));
                var globe = new LinearGradientBrush(C("7DF7FF"), C("292478"), 70);
                globe.GradientStops.Add(new GradientStop(C("6594FF"),.32));
                globe.GradientStops.Add(new GradientStop(C("875CE7"),.6));
                dc.DrawEllipse(globe,null,new Point(100,58),37,37);
                dc.PushClip(new EllipseGeometry(new Point(100,58),37,37));
                Shape("M69,26 C90,33 113,36 141,24 V34 C113,43 87,40 68,34 Z","669BFFFF");
                Stroke("M63,30 Q103,49 144,29","AA9AE9FF",1.7);
                Shape("M60,37 C85,50 134,37 100,45 S78,41 55,46 Z M61,50 C81,58 120,47 141,50 L141,57 C130,55 115,55 108,57 C87,65 72,57 61,58 Z","5770E3FF");
                Stroke("M67,50 C92,55 133,41 138,48 M119,44 Q132,40 138,42","7797C5FF",1.2);
                Shape("M70,79 Q95,90 130,82 L130,92 Q93,96 70,79 Z","72775DE7");
                Shape("M120,19 C133,49 117,88 72,92 L152,113 L149,29 Z","7027277D");
                Shape("M57,55 C85,70 114,70 146,55 L148,74 Q100,89 57,72 Z","83292381");
                Shape("M61,65 Q62,23 106,20 Q74,8 55,43 Z","C1DEFAFF");
                dc.Pop();
                Oval(100,58,37,37,null,"B990BCFF",1.3);
                // Luminous foreground section of the ring.
                const string front="M28,57.6 C28,82 172,82 172,57.6 H160 C160,69 40,69 40,57.6 Z";
                dc.DrawGeometry(ring,null,Geometry.Parse(front));
                Stroke("M31,59 C36,79 161,78 169,60","80916BEC",1.45);
                Stroke("M39,60 C57,71 132,71 157,60","E0EEFFFF",1.25);
                Stroke("M24,58 C23,73 75,79 108,77 M134,75 Q173,71 176,58","9B84F0FE",1.1);
                dc.Pop();
                Starburst(126,59,8,"FFFFFF");
                Starburst(136,55,3.5,"ABFEFF");
                // Small magenta moon and its orbital track.
                var moon=new LinearGradientBrush(C("FFB5CA"),C("7340DF"),65);
                dc.DrawEllipse(moon,Line("FFBCFA",1.1),new Point(136,95),8,8);
                Stroke("M129,90 C117,92 143,106 148,99 Q150,97 145,95","FFB0D8",1);
                // Miniature rocket, heading for the top right.
                dc.PushTransform(new RotateTransform(43,44,35));
                Shape("M38,49 Q38,63 44,83 Q50,63 50,49 Z","8056B8FE");
                Shape("M40,48 Q38,59 44,73 Q50,58 48,48 Z","40E9FC");
                Shape("M42,49 L44,63 46,49 Z","EDFFFF");
                Shape("M40,38 Q30,39 29,52 L40,46 Z M49,38 Q58,39 59,52 L48,46 Z","D966DE","FFA8F0",1.2);
                Shape("M38,45 H50 L51,51 H37 Z","6163CB","ABBAFF",1.1);
                const string rocket="M44,11 C33,20 32,36 38,46 H50 C56,36 55,20 44,11 Z";
                Shape(rocket,"D3F5FF");
                dc.PushClip(Geometry.Parse(rocket));
                Shape("M43,7 C55,25 49,40 45,47 H61 V9 Z","9DA5FB");
                Shape("M30,20 Q44,25 58,20 L44,4 Z","FF66BF");
                dc.Pop();
                Stroke(rocket,"FFFFFF",1.5);
                Oval(44,31,5,5,"3D4FBA","8575DE",1.3);
                Oval(42.8,29.8,1.8,1.8,"70E9FF");
                Stroke("M33,54 L33,65 M56,55 L56,60","7688F7",1.2);
                dc.Pop();
            }

            void Wash(string limits, string top, string foot)
            {
                dc.DrawGeometry(new LinearGradientBrush(C(top), C(foot), 90), null, Geometry.Parse(limits));
            }
            void Pine(double x, double y, double scale, string ink)
            {
                dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, y));
                Shape("M-2,1 Q0,-4 -4,-10 L-5,-15 Q-5,-18 -3,-22 L-1,-32 L-1,-22 Q-4,-16 -2,-12 Q2,-6 1,0 Z",ink);
                Stroke("M-2,-11 L-8,-15 L-15,-16 M-4,-17 L5,-21 L7,-24 M-3,-22 L-10,-25 M-2,-24 L3,-28",ink,1.1);
                Shape("M-8,-29 L-6,-32 -4,-32 -2,-35 2,-34 3,-32 7,-30 L5,-29 -2,-30 -5,-29 Z M-18,-24 L-16,-26 -13,-26 -11,-28 -9,-27 -8,-28 -5,-26 -2,-25 -9,-24 Z M-2,-22 L1,-25 4,-25 6,-27 9,-26 12,-23 15,-22 12,-21 8,-22 5,-21 Z M-22,-15 L-18,-18 -16,-18 -14,-20 -12,-19 -10,-20 -8,-18 -5,-18 -4,-15 -9,-16 Z",ink);
                dc.Pop();
            }
            public void Mountains()
            {
                // Sun, sparse birds and mountains disappearing into mist.
                dc.DrawEllipse(new LinearGradientBrush(C("CF4C35"), C("E59B71"), 80),null,new Point(54,34),15,15);
                Shape("M30,39 Q49,39 60,40 L31,41 Z M52,45 L76,43 76,46 Z","B3E6EBDD");
                Shape("M79,17 Q82,16 84,18 Q86,15 90,15 Q86,16 84,20 Q82,18 79,17 M94,11 Q97,10 98,12 Q100,9 104,9 Q100,10 98,14 Q97,12 94,11 M94,21 Q96,20 97,21 L101,19 97,23 Z","405A50");
                Wash("M10,72 L19,64 28,60 45,47 52,48 64,41 68,42 85,29 94,38 99,36 110,43 122,33 133,40 142,35 155,51 169,56 173,74 Z","89A99A","00E6EBDD");
                Wash("M47,69 L62,54 69,51 74,45 77,47 84,40 89,42 95,35 99,34 112,20 118,22 123,28 128,26 137,41 142,45 157,62 166,68 Z","557F74","00E6EBDD");
                Shape("M112,20 L118,23 122,29 126,27 122,39 116,37 120,44 108,38 101,50 102,39 93,51 100,36 107,31 103,40 111,29 108,29 Z","51E6EBDD");
                Shape("M112,22 L116,26 111,34 111,30 104,37 108,31 106,31 Z M134,38 L130,35 128,30 128,38 124,40 133,44 Z","386B8575");
                Wash("M11,72 Q17,62 25,61 L30,56 36,55 40,51 47,54 52,51 58,57 69,61 77,70 86,73 Z","648F80","00E6EBDD");
                Wash("M6,83 L17,73 25,71 28,67 34,66 39,60 46,59 50,56 55,58 57,63 63,66 71,73 90,82 Z","49796B","00E6EBDD");
                Shape("M18,75 L34,67 39,61 42,64 41,68 34,69 37,67 29,71 Z M42,68 L49,57 50,60 54,59 50,64 62,69 51,66 Z","4CCEDCD3");
                Wash("M68,78 L81,67 86,66 102,55 106,54 112,47 117,49 129,40 134,43 143,48 150,47 155,54 161,56 173,74 176,77 Z","335E56","00CFDCCC");
                Shape("M104,57 L117,49 129,41 121,53 117,52 113,57 110,56 101,63 Z M123,54 L129,45 135,45 132,48 141,52 132,49 Z","56C5D7C7");
                Wash("M5,89 L15,81 24,78 29,78 34,81 54,84 64,89 Z","467065","00DCE7D7");
                // Shallow river and far banks.
                Shape("M32,76 Q63,74 92,75 L67,77 Z M74,70 L117,69 88,71 Z M64,61 L93,60 74,62 Z","ADE6EBDD");
                Shape("M56,85 L112,84 87,86 Z M21,93 L63,91 41,93 Z M68,106 L117,105 99,107 Z M28,107 L66,107 44,108 Z M53,111 L88,110 69,112 Z","5D608076");
                Pine(106,77,.35,"8A507065");
                Pine(112,76,.54,"AB4B6E61"); Pine(119,76,.4,"AB4B6E61");
                Wash("M77,81 L93,78 102,75 110,76 121,73 130,80 Z","416B60","00C0CEBE");
                // A single oarsman, a canopy and a faint reflection.
                Shape("M44,93 Q58,98 86,94 L80,98 54,99 Q48,98 44,93 Z","213F38");
                Shape("M49,101 L84,100 78,102 81,103 53,104 62,102 Z","45516E60");
                Shape("M63,96 Q64,87 69,87 H74 Q79,87 79,95 Z","496157");
                Shape("M63,96 Q64,87 68,87 Q72,88 72,96 Z","243D31");
                Shape("M65,96 Q66,88 68,88 Q70,88 71,96 Z","CFD2B2");
                Shape("M53,96 L53,91 55,87 58,87 57,91 59,96 Z","A6402A");
                Oval(56,86,1.6,2,"283F35");
                Shape("M52,85 L56,82 61,85 Z","34493F");
                Stroke("M53,90 L59,91 M50,86 L64,102","34493F",1.2);
                // Foreground pine clinging to a rocky outcrop.
                Pine(156,90,.89,"3D6357");
                Pine(143,95,1.34,"25493F");
                Wash("M100,101 L116,98 122,95 126,95 134,89 143,91 150,86 157,87 165,94 174,97 176,102 Z","1D4038","61829981");
                Shape("M112,99 L122,96 133,91 129,96 125,95 121,99 Z M134,93 L143,92 147,89 142,96 140,94 134,98 122,100 Z M146,94 L151,88 156,89 151,92 149,96 Z","82335548");
                Shape("M109,102 L164,101 149,104 Z M126,105 L171,104 155,106 Z M122,108 L143,107 132,109 Z","61617D69");
                Oval(134,88,1.6,1.3,"2C473E"); Oval(130,89,.9,.7,"284437");
                Oval(124,93,2,1,"21443E"); Oval(127,92,1.4,.9,"274337");
            }
        }
    }
}
