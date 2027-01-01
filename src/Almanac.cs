using System;

namespace Tuckshine {
    // Calendar cells represent civil dates. Do not convert them through local or UTC timestamps.
    internal static partial class Almanac {
        internal const int FirstYear=1901, LastYear=2100;
        static readonly DateTime Epoch=new DateTime(1900,12,22);
        static readonly string[] Terms={
            "小寒","大寒","立春","雨水","惊蛰","春分","清明","谷雨","立夏","小满","芒种","夏至",
            "小暑","大暑","立秋","处暑","白露","秋分","寒露","霜降","立冬","小雪","大雪","冬至"
        };
        static readonly string[] MoonNames={
            "正月","二月","三月","四月","五月","六月","七月","八月","九月","十月","冬月","腊月"
        };
        static readonly string[] MoonDays={
            "初一","初二","初三","初四","初五","初六","初七","初八","初九","初十",
            "十一","十二","十三","十四","十五","十六","十七","十八","十九","二十",
            "廿一","廿二","廿三","廿四","廿五","廿六","廿七","廿八","廿九","三十"
        };
        internal static bool InRange(DateTime d) {return d.Year>=FirstYear && d.Year<=LastYear;}
        internal static string SolarTerm(DateTime d) {
            if(!InRange(d))return "";
            int k=(d.Month-1)*2;
            int index=(d.Year-FirstYear)*24+k;
            if(TermDates[index]==d.Day)return Terms[k];
            return TermDates[index+1]==d.Day?Terms[k+1]:"";
        }
        internal struct LunarDate {
            internal int Year,Month,Day;
            internal bool Leap,YearEnd;
            string MonthName {get{return (Leap?"闰":"")+MoonNames[Month-1];}}
            internal string Short {
                get{return Day==0?"":Day==1?MonthName:MoonDays[Day-1];}
            }
            internal string Full {
                get {
                    if(Day==0)return "农历暂不可用";
                    int cycle=Year-4;
                    return ""+"甲乙丙丁戊己庚辛壬癸"[cycle%10]+"子丑寅卯辰巳午未申酉戌亥"[cycle%12]
                        +"鼠牛虎兔龙蛇马羊猴鸡狗猪"[cycle%12]+"年 "+MonthName+MoonDays[Day-1];
                }
            }
            internal string Traditional {
                get {
                    if(YearEnd)return "除夕";
                    if(Leap)return "";
                    switch(Month*100+Day) {
                        case 101:return "春节";
                        case 115:return "元宵节";
                        case 202:return "龙抬头";
                        case 303:return "上巳节";
                        case 505:return "端午节";
                        case 707:return "七夕节";
                        case 715:return "中元节";
                        case 815:return "中秋节";
                        case 909:return "重阳节";
                        case 1001:return "寒衣节";
                        case 1015:return "下元节";
                        case 1208:return "腊八节";
                        case 1223:return "北方小年";
                        case 1224:return "南方小年";
                        default:return "";
                    }
                }
            }
        }
        internal static LunarDate Lunar(DateTime d) {
            if(!InRange(d))return new LunarDate();
            int elapsed=(d.Date-Epoch).Days;
            int low=0,high=MonthStarts.Length;
            while(high-low>1) {
                int mid=(low+high)/2;
                if((MonthStarts[mid]>>5)<=elapsed)low=mid;else high=mid;
            }
            int packed=MonthStarts[low],month=packed&15;
            // A Gregorian January or February can be in the previous lunar year.
            return new LunarDate {
                Year=d.Year-(month>=11 && d.Month<=2?1:0),Month=month,
                Day=elapsed-(packed>>5)+1,Leap=(packed&16)!=0,
                YearEnd=high<MonthStarts.Length && (MonthStarts[high]&31)==1 && (MonthStarts[high]>>5)==elapsed+1
            };
        }
        internal struct Mark {
            internal LunarDate Moon;
            internal string Holiday,Term;
            internal bool HasHoliday {get{return Holiday.Length!=0;}}
            internal bool HasTerm {get{return Term.Length!=0;}}
            internal string Caption {
                get {
                    if(Term=="清明")return "清明节";
                    return HasHoliday?Holiday:HasTerm?Term:Moon.Short;
                }
            }
            internal string Details {
                get {
                    string first=HasHoliday?"传统节日  "+Holiday:"";
                    if(!HasTerm)return first;
                    return first+(HasHoliday?"    ":"")+"节气  "+Term;
                }
            }
        }
        internal static Mark On(DateTime d) {
            LunarDate moon=Lunar(d);
            string holiday=moon.Traditional,term=SolarTerm(d);
            if(term=="清明")holiday=holiday==""?"清明节":holiday+" · 清明节";
            return new Mark{Moon=moon,Holiday=holiday,Term=term};
        }
        internal static string Festival(DateTime d) {return On(d).Holiday;}
    }
}
