using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
namespace Tuckshine {
    internal class Skin {
        public string Id,Name,Font,Paper,Hero,Card,Ink,Muted,Accent,OnAccent,Tint,Line,Good;
        public int Style,Radius;
        internal int Design;
        internal bool Dark;
        internal string Accent2;
        internal int CheckCorner {get{return Design>0?(Radius<6?4:Radius<13?9:15):Style==1?5:14;}}
        internal string CheckInk {get{return Design>0?OnAccent:Style==1?Paper:"#FFFFFF";}}
        public static Skin Preset(int style) {
            if(style==3) return new Skin {Id="pocket",Name="晴空口袋",Style=3,Font="Microsoft YaHei UI",Radius=16,Paper="#F5FAFF",Hero="#D8F1FF",Card="#FFFFFF",Ink="#122F58",Muted="#496586",Accent="#1459D9",OnAccent="#FFFFFF",Tint="#E1EFFF",Line="#D5E5F6",Good="#1B64E9"};
            if(style==1) return new Skin {Id="orbit",Name="星际漫游",Style=1,Font="Microsoft YaHei UI",Radius=6,Paper="#101A31",Hero="#182440",Card="#1C2C4A",Ink="#F1F5FF",Muted="#B2C3E1",Accent="#72E8FF",OnAccent="#0D2741",Tint="#233657",Line="#334765",Good="#63E6BF"};
            if(style==2) return new Skin {Id="ink",Name="远山听雨",Style=2,Font="Microsoft YaHei UI",Radius=2,Paper="#F5F5EC",Hero="#E6EBDD",Card="#FBFCF6",Ink="#243F39",Muted="#5D7268",Accent="#A7422E",OnAccent="#FFFFFF",Tint="#EBEFE3",Line="#D5DECE",Good="#35735A"};
            return new Skin {Id="apricot",Name="橘猫午后",Style=0,Font="Microsoft YaHei UI",Radius=16,Paper="#FFFAF2",Hero="#FFEFDA",Card="#FFFFFF",Ink="#472F27",Muted="#80695D",Accent="#BB4F1E",OnAccent="#FFFFFF",Tint="#FFEFDF",Line="#F0E3D7",Good="#368265"};
        }
        public static List<Skin> Builtins() {return new List<Skin>{Preset(3),Preset(0),Preset(1),Preset(2)};}
        static readonly string[][] InkTiles={
            new[]{"#C76227","#25856A","#8560B6","#3F75BC","#AD7031"},
            new[]{"#7EEAFF","#FF9FDD","#B8A4FF","#97EBBB","#FFC684"},
            new[]{"#386C5E","#AD5B3F","#465962","#6E7141","#9D513E"},
            new[]{"#175DDF","#087F8B","#9353C8","#B86608","#225F9A"}
        };
        static readonly string[][] PaperTiles={
            new[]{"#FFEDD8","#DDF5EA","#F0E8FB","#E4EFFF","#F9EECF"},
            new[]{"#1D415C","#492D53","#372F60","#1B414A","#513948"},
            new[]{"#E2EBE2","#F2E5D9","#E4EAE8","#ECECDA","#F4E7D9"},
            new[]{"#E1ECFF","#D4F5F7","#F0E7FF","#FFF0C7","#DDF4FF"}
        };
        public string TileInk(int k) {
            if(Design>0)return k%3==1?Good:Accent;
            return InkTiles[Style>=0 && Style<=3?Style:0][k%5];
        }
        public string Tile(int k) {
            if(Design>0)return k%3==1?Hero:Tint;
            return PaperTiles[Style>=0 && Style<=3?Style:0][k%5];
        }
    }
}
