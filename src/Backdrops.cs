using System;
using System.Windows;
using System.Windows.Media;
namespace Tuckshine {
    internal static partial class StyleLibrary {
        sealed partial class Plate {
            // The pictorial layer is drawn from hand-authored paths after this
            // surface. Alternate frame rhythms, shadows and textures are clipped
            // to the illustration, away from the calendar and zoom controls.
            void Backdrop() {
                int shift=idx%7-3;
                dc.PushOpacity(skin.Dark?.48:.56);
                switch(mode) {
                    case 0:Draw("l M22 43 Q32 8 81 8 T129 64 Q123 93 68 90 T22 43;w 39 28 10;b +120 24 8;a +23 68 6");break;
                    case 1:
                        Draw("s R20 8 111 83 5;l1 M16 20 H133 M17 76 H137 M32 3 V96 M118 3 V96;w1 75 50 39;w1 M13 35 H28 M125 65 H138");
                        for(int j=0;j<10;j++)dc.DrawRectangle(paint['w'],null,new Rect(28+j*10,85,1,j%3==0?5:3));break;
                    case 2:Draw("t 72 49 51 40;a M20 16 L32 21 17 29Z;b M113 78 L131 71 130 85Z;w R29 65 11 11 2;l 126 17 9");break;
                    case 3:Draw("f 75 50 51 42;d1 75 50 47 38;a1 M8 69 Q35 50 70 82 T140 60 M15 71 Q44 57 66 84 T131 69;b 114 25 12");break;
                    case 4:
                        Draw("b 75 49 41");
                        for(int j=0;j<7;j++)dc.DrawRectangle(paint['s'],null,new Rect(36+j*1.5,46+6*j,78-j*3,1+.5*j));
                        Draw("a M5 83 L20 56 43 68 59 49 104 68 130 54 145 83Z");break;
                    case 5:Draw("u 73 52 50 40;w M9 35 Q9 27 19 27 Q26 6 43 23 Q61 25 58 35Z;w M92 62 Q103 44 112 51 Q127 32 136 56 Q146 57 144 62Z;y 113 17 8");break;
                    case 6:Draw("f M16 20 L124 5 135 85 26 96Z;b M38 7 L65 3 68 13 38 17Z;s1 M27 38 L115 24 M28 49 L118 35 M32 62 L119 48 M35 76 L120 62");break;
                    case 7:
                        Draw("t R19 10 112 79 4");
                        for(int j=0;j<10;j++)for(int k=0;k<7;k++)if((j+k)%2==0)dc.DrawRectangle(paint['b'],null,new Rect(20+11*j,11+k*11,11,11));break;
                    case 8:
                        for(int j=0;j<16;j++) {
                            dc.PushTransform(new RotateTransform(j*22.5+shift*4,75,50));Draw(j%2==0?"t M75 50 L62 7 76 5Z":"l M75 50 L65 1 78 1Z");dc.Pop();
                        }
                        Draw("s2 75 50 36");break;
                    case 9:Draw("t M45 90 C1 80 15 39 34 36 C24 11 59 1 77 21 C112 -6 136 21 123 40 C153 68 112 102 92 84 C72 103 60 73 45 90Z;w +18 31 8;b +131 64 11");break;
                    case 10:
                        Draw("f R23 8 104 84 2;sa1 R29 14 92 72 2;l R30 15 90 70");
                        for(int j=0;j<14;j++)foreach(int y in new[]{8,92})dc.DrawEllipse(paint['t'],null,new Point(28+j*7.2,y),2,2);
                        Draw("s1 120 69 15;s1 120 69 12;s1 M95 66 Q109 60 121 69 T145 69 M95 72 Q109 66 121 75 T145 75");break;
                    case 11:Draw("i M30 7 H108 L129 26 V83 L115 93 H26 L18 84 V20Z;a1 M6 34 H30 L52 57 H87 L106 38 H146 M15 72 H41 L76 33 98 59 H137;t 9 34 3;t 140 38 3;t 14 72 3;t 137 59 3");break;
                    case 12:Draw("b 100 29 19;l M13 84 Q42 10 70 46 L94 25 137 80Z;s M12 86 L44 40 89 73 122 49 139 86Z;w2 M17 62 H52 M100 42 H134");break;
                    case 13:Draw("h R29 9 92 82 41;d1 75 50 52 42;g2 M49 91 Q6 70 34 33 M107 88 Q148 66 117 30;g M27 62 Q9 59 13 48 Q26 47 27 62 M125 69 Q127 54 143 55 Q136 69 125 69;p 33 30 7;p 118 27 7");break;
                    case 14:Draw("s 75 50 47 43;l1 M9 74 Q6 43 119 26 Q160 28 123 56 Q59 91 9 74Z;b 121 30 6;b +31 23 6;w +132 65 6;w +56 9 4");break;
                    case 15:Draw("a M18 52 C30 -6 86 6 127 38 C174 81 65 93 44 89 Q6 78 18 52Z;b M32 52 C33 7 108 -12 129 44 C146 89 32 108 32 52Z;f 26 76 12");break;
                    case 16:Draw("i 71 51 46;s 71 51 40;i1 71 51 36;l1 71 51 41;w1 71 51 24;t 71 51 16;b R119 17 7 49 3;b R130 37 7 23 3;a R12 50 7 29 3");break;
                    case 17:Draw("s M30 9 H125 V21 H137 V81 H123 V92 H25 V81 H13 V24 H30Z;l M34 14 H119 V26 H130 V75 H118 V86 H32 V75 H20 V28 H34Z;w M38 20 H50 V25 H38Z M26 30 H33 V38 H26Z");break;
                    case 18:Draw("s M17 55 L46 12 95 7 131 38 110 80 54 94Z;l M46 12 L68 51 17 55Z;b M95 7 L68 51 131 38Z;t M68 51 L110 80 54 94Z;w +122 17 10;w +26 82 7");break;
                    case 19:Draw("f M21 81 V32 Q36 29 43 13 H107 Q115 29 129 32 V81Z;d1 M28 77 V35 Q45 28 48 18 H102 Q110 33 122 35 V77Z;b1 75 50 40;d1 M10 44 Q28 30 33 58 T4 77 M139 44 Q121 30 116 58 T145 77");break;
                    case 20:Draw("l 75 50 53 40;u M11 58 Q26 50 43 58 T76 58 T110 58 T140 58 Q124 97 74 92 T11 58;w2 M8 68 Q23 61 36 68 T64 68 M92 80 Q104 74 118 80 T140 80;w1.5 27 24 7;w1 17 38 3");break;
                    case 21:Draw("s R17 10 116 79 8;i R23 16 104 67 4;t 25 18 3;t 125 18 3;t 125 81 3;t 25 81 3;b2 M17 68 H10 V28 H17 M133 31 H140 V70 H133");break;
                    case 22:Draw("l R14 24 58 62 27;t R75 10 59 68 29;d 111 75 13;w 36 31 7;b1.5 M8 85 H139");break;
                    case 23:Draw("t 75 54 55 37;h 89 49 43;w 127 26 7;b 27 72 9;w +21 21 8;a +133 72 8");break;
                    case 24:Draw("a M6 48 L136 20 126 36 42 54Z;b M24 74 L143 50 124 74 18 85Z;d2 M18 36 L74 24 M91 89 L131 82 M14 61 L45 54");break;
                    case 25:Draw("f R37 6 76 88 3;b 79 49 39;a1 M6 34 H44 M14 40 H26 M103 78 H142 M112 84 H135;r R121 16 12 17 1;w1 M124 20 H130 V25 H124 V30 H130");break;
                    case 26:Draw("t M22 89 V41 A37 37 0 0 1 96 41 V89Z;l M70 89 V51 A32 32 0 0 1 134 51 V89Z;s1 M30 88 V42 A29 29 0 0 1 88 42 V88 M38 88 V42 A21 21 0 0 1 80 42 V88");break;
                    case 27:Draw("a M11 50 L42 12 75 50 42 88Z;t M43 50 L76 12 109 50 76 88Z;b M77 50 L109 12 141 50 109 88Z;i1 M10 50 H141 M42 12 V88 M76 12 V88 M109 12 V88");break;
                    case 28:Draw("i R14 9 122 82 4;s R28 14 94 72 2");
                        for(int j=0;j<8;j++)foreach(int x in new[]{18,126})dc.DrawRectangle(paint['w'],null,new Rect(x,15+j*9.5,6,5));break;
                    case 29:Draw("l M7 70 Q37 1 80 19 T142 52 Q92 114 7 70Z;d1 M7 90 Q21 4 69 8 M148 60 Q129 96 75 92;g M18 54 Q7 49 9 30 Q24 40 18 54 M131 76 Q120 69 129 58 Q139 67 131 76");break;
                    case 30:Draw("s M21 57 Q20 3 92 11 Q142 15 134 52 Q125 91 50 92Z;m M24 59 C60 42 60 5 126 26 Q78 26 66 66Z;v M31 75 Q79 14 134 36 Q76 41 62 77Z;w +34 22 6;w +111 72 7");break;
                    case 31:Draw("i M26 15 L49 26 72 5 80 20 127 7 115 31 145 45 113 60 134 80 97 76 80 95 66 79 32 94 39 72 5 61 23 41Z;y M9 13 L26 24 15 25 26 39 4 21 15 21Z;b +124 27 8");break;
                }
                dc.Pop();
                dc.PushOpacity(skin.Dark?.25:.115);
                dc.DrawEllipse(paint['i'],null,new Point(75+shift,89),44+shift*2,5);
                dc.Pop();
            }
        }
    }
}
