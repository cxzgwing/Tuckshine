using System;
using System.Globalization;
using System.Linq;
using System.Text;
namespace Tuckshine {
    internal static class Stats {
        public static readonly string[] Kinds=Catalog.Names.Take(Catalog.KindCount).ToArray();
        public static readonly string[] Books={"《小王子》","《呐喊》","《骆驼祥子》"};
        public static readonly int[] Sizes={36000,70000,136000};
        public static string BooksRead(long words,int i) {
            decimal ratio=(decimal)words/Sizes[i];
            return ratio>0m && ratio<0.005m?"<0.01":Math.Round(ratio,2,MidpointRounding.AwayFromZero).ToString("0.00",CultureInfo.InvariantCulture);
        }
        public static string Duration(long mins) {
            if(mins<60) return mins+" 分钟";
            return mins/60+" 小时"+(mins%60==0?"":" "+mins%60+" 分钟");
        }
        public static string Number(long n) {return n.ToString("N0",CultureInfo.InvariantCulture);}
        public static string Cheer(int k,bool all,int minutes=30) {
            if(all) return "今天的计划全部完成！安心休息吧。";
            if(k>=5) return Catalog.Encourage(k,minutes);
            string[] cheers={"又翻过几页，书里的世界更大了。","身体会记得你今天的努力！","一笔一画，今天的手感又进了一步。","今天学的表达，下次就能用上啦！","给认真兑现约定的自己一个赞！"};
            int mood=DateTime.Today.DayOfYear%3;
            if(mood==1) return new[]{"合上书，给刚才读到的好句留点余味。","又攒下了一点力量，记得喝口水。","慢慢写，每一笔都算数。","又和英语多熟悉了一点，真不错！","今天也为喜欢的事腾出了时间。"}[k];
            if(mood==2) return new[]{"读了 "+minutes+" 分钟，给专注的自己点个赞！",minutes+" 分钟的汗水，换来一身轻快。","好好写字的 "+minutes+" 分钟，值得珍藏。","坚持了 "+minutes+" 分钟，语感在慢慢长大。","这 "+minutes+" 分钟，给自己的承诺兑现啦！"}[k];
            return cheers[k];
        }
    }
}
