using System;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Tuckshine {
    // Independent civil-date fixtures from the Hong Kong Observatory's annual
    // Gregorian-Lunar Calendar Conversion Tables. The tests are entirely offline.
    // https://www.hko.gov.hk/tc/gts/time/conversion.htm
    // https://www.hko.gov.hk/tc/gts/time/calendar/pdf/files/2026.pdf
    // Replace 2026 with the year of a fixture to see its source calendar.
    internal static class CalendarTests {
        static readonly string[] Terms=(
            "小寒 大寒 立春 雨水 惊蛰 春分 清明 谷雨 立夏 小满 芒种 夏至 "+
            "小暑 大暑 立秋 处暑 白露 秋分 寒露 霜降 立冬 小雪 大雪 冬至").Split(' ');
        // 1901-01-01 falls before the twelfth lunar month. Qingming is checked
        // independently, so it can share a day with a lunar festival.
        static readonly string[] Cycle=(
            "腊八节 北方小年 南方小年 除夕 春节 元宵节 龙抬头 上巳节 "+
            "端午节 七夕节 中元节 中秋节 重阳节 寒衣节 下元节").Split(' ');
        static int testGroups,fixtures;
        static void Pass(string description) {
            ++testGroups;
            Console.WriteLine("PASS "+description);
        }
        static void Require(bool ok,DateTime date,string message) {
            if(!ok)throw new Exception(date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" "+message);
        }
        static DateTime Date(int ymd) {
            return new DateTime(ymd/10000,(ymd/100)%100,ymd%100);
        }
        static string[] Split(string value) {
            if(value==null)throw new Exception("Null festival result.");
            return value.Split(new[]{'·',' '},StringSplitOptions.RemoveEmptyEntries);
        }
        static void Festival(int ymd,params string[] expected) {
            var date=Date(ymd);
            var actual=Split(Almanac.Festival(date));
            Require(actual.Length==expected.Length && expected.All(actual.Contains),date,
                "expected ["+String.Join(", ",expected)+"], got ["+String.Join(", ",actual)+"]");
            ++fixtures;
        }
        static void Term(int ymd,string expected) {
            var date=Date(ymd);
            var actual=Almanac.SolarTerm(date);
            Require(actual==expected,date,"expected "+expected+", got "+actual);
            ++fixtures;
        }
        static void Year(int year,params int[] dayNumbers) {
            if(dayNumbers.Length!=24)throw new Exception("Incomplete test data.");
            for(int i=0;i<24;i++)Term(year*10000+(i/2+1)*100+dayNumbers[i],Terms[i]);
            Pass(year+" all 24 solar-term dates");
        }
        static void Samples() {
            Year(1901,6,21, 4,19, 6,21, 5,21, 6,22, 6,22, 8,23, 8,24, 8,24, 9,24, 8,23, 8,22);
            Year(2026,5,20, 4,18, 5,20, 5,20, 5,21, 5,21, 7,23, 7,23, 7,23, 8,23, 7,22, 7,22);
            Year(2027,5,20, 4,19, 6,21, 5,20, 6,21, 6,21, 7,23, 8,23, 8,23, 8,23, 7,22, 7,22);
            Year(2033,5,20, 3,18, 5,20, 4,20, 5,21, 5,21, 7,22, 7,23, 7,23, 8,23, 7,22, 7,21);
            Year(2100,5,20, 4,18, 5,20, 5,20, 5,21, 5,21, 7,23, 7,23, 7,23, 8,23, 7,22, 7,22);

            // Includes days preceding the framework's 1901-02-19 lunar epoch.
            Festival(19010101);Term(19010101,"");Festival(19010127,"腊八节");
            Festival(19010211,"北方小年");Festival(19010212,"南方小年");
            Festival(19010218,"除夕");Festival(19010219,"春节");
            Festival(21000208,"除夕");Festival(21000209,"春节");
            Festival(21001231);Term(21001231,"");
            Pass("both calendar boundaries and early 1901");

            Festival(20260126,"腊八节");Festival(20260210,"北方小年");
            Festival(20260211,"南方小年");Festival(20260216,"除夕");
            Festival(20260217,"春节");Festival(20260303,"元宵节");
            Festival(20260320,"龙抬头");Festival(20260405,"清明节");
            Festival(20260419,"上巳节");Festival(20260619,"端午节");
            Festival(20260819,"七夕节");Festival(20260827,"中元节");
            Festival(20260925,"中秋节");Festival(20261018,"重阳节");
            Festival(20261109,"寒衣节");Festival(20261123,"下元节");
            Pass("2026 all 16 festivals");

            Festival(20270115,"腊八节");Festival(20270130,"北方小年");
            Festival(20270131,"南方小年");Festival(20270205,"除夕");
            Festival(20270206,"春节");Festival(20270220,"元宵节");
            Festival(20270309,"龙抬头");Festival(20270405,"清明节");
            Festival(20270409,"上巳节");Festival(20270609,"端午节");
            Festival(20270808,"七夕节");Festival(20270816,"中元节");
            Festival(20270915,"中秋节");Festival(20271008,"重阳节");
            Festival(20271029,"寒衣节");Festival(20271112,"下元节");
            Pass("2027 all 16 festivals");

            Festival(20090528,"端午节");Festival(20090627); // leap fifth month
            Festival(20230221,"龙抬头");Festival(20230323); // leap second month
            Festival(20230422,"上巳节");
            Festival(20330130,"除夕");Festival(20330131,"春节");
            Festival(20330908,"中秋节");Festival(20331023,"寒衣节");
            Festival(20331229); // 8th day of the leap eleventh month
            Festival(20340127,"腊八节");Festival(20340218,"除夕");Festival(20340219,"春节");
            Pass("leap months and both 29- and 30-day year ends");

            Term(20260320,"春分");Term(20270808,"立秋");Term(20271008,"寒露");
            Festival(20110405,"清明节","上巳节");Term(20110405,"清明");
            Festival(20300405,"清明节","上巳节");Term(20300405,"清明");
            Pass("simultaneous solar term and festival, including three labels");

            // Near-midnight cases identified by the Observatory. These values
            // follow the published day and are not sub-minute predictions.
            Term(20211221,"冬至");Term(20510320,"春分");Term(20830203,"立春");Term(20840319,"春分");
            Festival(20571006,"重阳节");Festival(20890918,"中秋节");Festival(20970813,"七夕节");
            Pass("near-midnight solar terms and lunar-month starts");
        }
        static void Sweep() {
            int days=0,termCount=0,lunarCount=0,qingming=0;
            var previousTerm=DateTime.MinValue;
            var previousFestival=DateTime.MinValue;
            var previousNewYear=DateTime.MinValue;
            for(int year=1901;year<=2100;year++) {
                for(int month=1;month<=12;month++) {
                    int hits=0;
                    int length=DateTime.DaysInMonth(year,month);
                    for(int day=1;day<=length;day++) {
                        var date=new DateTime(year,month,day);
                        ++days;
                        var name=Almanac.SolarTerm(date);
                        var festivals=Almanac.Festival(date);
                        Require(name!=null && festivals!=null,date,"missing string result");
                        var evening=date.AddDays(1).AddTicks(-1);
                        Require(name==Almanac.SolarTerm(evening) && festivals==Almanac.Festival(evening),
                            date,"time of day changed calendar labels");
                        if(name.Length!=0) {
                            Require(hits<2 && name==Terms[(month-1)*2+hits],date,"unexpected term "+name);
                            Require(hits==0 ? day>=2 && day<=9 : day>=17 && day<=25,date,"term in wrong half-month");
                            if(termCount>0) {
                                var interval=(date-previousTerm).Days;
                                Require(interval>=14 && interval<=16,date,"invalid term spacing");
                            }
                            ++termCount;++hits;previousTerm=date;
                        }
                        var names=Split(festivals);
                        Require((name=="清明")==names.Contains("清明节"),date,"Qingming mismatch");
                        Require(names.Length==names.Distinct().Count(),date,"duplicate festival");
                        foreach(string festival in names) {
                            if(festival=="清明节"){++qingming;continue;}
                            string expected=Cycle[lunarCount%Cycle.Length];
                            Require(festival==expected,date,"lunar festival expected "+expected+", got "+festival);
                            int elapsed=(date-previousFestival).Days;
                            switch(festival) {
                                case "北方小年":Require(elapsed==15,date,"twelfth month, day 23");break;
                                case "南方小年":Require(elapsed==1,date,"twelfth month, day 24");break;
                                case "除夕":Require(elapsed==5 || elapsed==6,date,"twelfth month, day 29 or 30");break;
                                case "春节":
                                    Require(elapsed==1,date,"new year must follow year end");
                                    if(previousNewYear!=DateTime.MinValue) {
                                        int span=(date-previousNewYear).Days;
                                        Require((span>=353 && span<=355) || (span>=383 && span<=385),date,"invalid lunar year length");
                                    }
                                    previousNewYear=date;break;
                                case "元宵节":case "下元节":Require(elapsed==14,date,"day 15");break;
                                case "中元节":Require(elapsed==8,date,"seventh month, day 15");break;
                            }
                            previousFestival=date;++lunarCount;
                        }
                    }
                    Require(hits==2,new DateTime(year,month,1),"expected exactly two solar terms");
                }
            }
            Require(days==73049 && termCount==4800 && lunarCount==3000 && qingming==200,
                    Date(21001231),"wrong full-range totals");
            Pass("1901-2100: 73049 days, 4800 solar terms, 3200 festival labels");
        }
        // Optional audit against all original year files T1901c.txt ... T2100c.txt.
        // Parse the printed daily labels, not the application's compact date tables.
        static void CompareTables(string folder) {
            var months="正月 二月 三月 四月 五月 六月 七月 八月 九月 十月 十一月 十二月".Split(' ');
            var days=("初一 初二 初三 初四 初五 初六 初七 初八 初九 初十 "+
                      "十一 十二 十三 十四 十五 十六 十七 十八 十九 二十 "+
                      "廿一 廿二 廿三 廿四 廿五 廿六 廿七 廿八 廿九 三十").Split(' ');
            int year=1900,month=11;
            bool leap=false;
            var next=Date(19010101);
            for(int y=1901;y<=2100;y++) {
                string file=Path.Combine(folder,"T"+y+"c.txt");
                foreach(string line in File.ReadLines(file)) {
                    if(!line.StartsWith(y+"年",StringComparison.Ordinal))continue;
                    var fields=line.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
                    Require(fields.Length==3 || fields.Length==4,next,"bad daily row in "+file);
                    DateTime date=DateTime.ParseExact(fields[0],"yyyy年M月d日",CultureInfo.InvariantCulture);
                    Require(date==next,date,"missing or repeated day");
                    string label=fields[1];
                    int day=Array.IndexOf(days,label)+1;
                    if(label.EndsWith("月",StringComparison.Ordinal)) {
                        leap=label[0]=='閏';
                        month=Array.IndexOf(months,leap?label.Substring(1):label)+1;
                        if(label=="正月")++year;
                        day=1;
                    }
                    Require(month>0 && day>0,date,"unknown lunar date token "+label);
                    var lunar=Almanac.Lunar(date);
                    Require(lunar.Year==year && lunar.Month==month && lunar.Leap==leap && lunar.Day==day,
                        date,"lunar label differs from "+file+" "+label);
                    string term=fields.Length==3?"":fields[3].Replace("驚蟄","惊蛰").Replace("穀雨","谷雨")
                        .Replace("小滿","小满").Replace("芒種","芒种").Replace("處暑","处暑");
                    Require(Almanac.SolarTerm(date)==term,date,"solar term differs from "+file);
                    if(date>Date(19010101))Require(Almanac.Lunar(date.AddDays(-1)).YearEnd==(label=="正月"),
                        date,"previous day year-end mismatch");
                    next=next.AddDays(1);
                }
                Require(next==new DateTime(y+1,1,1),next,"incomplete year file "+file);
            }
            Pass("all 73049 lunar dates and solar-term labels match 200 Observatory files");
        }
        public static int Main(string[] args) {
            try {
                Samples();Sweep();
                if(args.Length==1)CompareTables(args[0]);
                Console.WriteLine("TOTAL {0} groups, {1} fixture assertions plus the full calendar sweep",testGroups,fixtures);
                return 0;
            } catch(Exception e) {
                Console.Error.WriteLine("FAIL "+e);return 1;
            }
        }
    }
}
