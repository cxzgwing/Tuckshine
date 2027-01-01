"""Compile the public calendar facts into C# constants. Python 3.8+, standard library only."""
from pathlib import Path
from datetime import date, timedelta
import calendar
import re
HERE=Path(__file__).resolve().parent
dest=HERE.parent/'src'/'CalendarTable.cs'
months='正月 二月 三月 四月 五月 六月 七月 八月 九月 十月 十一月 十二月'.split()
days='初一 初二 初三 初四 初五 初六 初七 初八 初九 初十 十一 十二 十三 十四 十五 十六 十七 十八 十九 二十 廿一 廿二 廿三 廿四 廿五 廿六 廿七 廿八 廿九 三十'.split()
terms='小寒 大寒 立春 雨水 驚蟄 春分 清明 穀雨 立夏 小滿 芒種 夏至 小暑 大暑 立秋 處暑 白露 秋分 寒露 霜降 立冬 小雪 大雪 冬至'.split()
term_names='小寒 大寒 立春 雨水 惊蛰 春分 清明 谷雨 立夏 小满 芒种 夏至 小暑 大暑 立秋 处暑 白露 秋分 寒露 霜降 立冬 小雪 大雪 冬至'.split()
term_table=[]
starts=[]
annual=[]
day_check=[]
epoch=date(1900,12,22)
previous=epoch
month=11
leap=False
starts.append(11)
annual.append('            11, // 1900-12-22 is lunar month 11, day 1')
for year in range(1901,2101):
    raw=(HERE/'cache'/('T%dc.txt'%year)).read_text('utf-8-sig')
    count=0
    sun=[]
    new_months=[]
    for line in raw.splitlines():
        found=re.match(r'^\s*(\d{4})年\s*(\d+)月\s*(\d+)日\s+(\S+)\s+星期(.)\s*(\S*)\s*$',line)
        if not found:continue
        y,m,d,moon,weekday,term=found.groups()
        dt=date(int(y),int(m),int(d))
        assert dt==date(year,1,1)+timedelta(days=count),(dt,count,line)
        assert '一二三四五六日'[dt.weekday()]==weekday,(dt,weekday)
        count+=1
        if moon.endswith('月'):
            assert (dt-previous).days in (29,30),(dt,previous,line)
            next_month=months.index(moon.lstrip('閏'))+1
            leap=moon.startswith('閏')
            assert next_month==(month if leap else (month%12+1)),(dt,month,line)
            month=next_month
            previous=dt
            num=(dt-epoch).days*32+month+(16 if leap else 0)
            starts.append(num)
            new_months.append(num)
        lunar_day=(dt-previous).days+1
        if lunar_day!=1:
            assert moon==days[lunar_day-1],(dt,moon,lunar_day)
        if term:
            assert term==terms[len(sun)] and (dt.month-1)==len(sun)//2,(dt,term,sun)
            sun.append(dt.day)
        day_check.append(f'{dt:%Y%m%d}|{month}|{int(leap)}|{lunar_day}|{term_names[terms.index(term)] if term else ""}')
    assert count==365+int(calendar.isleap(year)) and len(sun)==24 and len(new_months) in (12,13),(year,count,sun,new_months)
    term_table.append('            '+','.join(map(str,sun))+', // '+str(year))
    annual.append('            '+','.join(map(str,new_months))+', // '+str(year))
assert len(day_check)==73049
code='''// Generated from Hong Kong Observatory Gregorian-Lunar Conversion Tables.
// https://www.hko.gov.hk/tc/gts/time/conversion1_text.htm
// Run calendar-data/generate.py to rebuild. App needs neither data files nor network.
namespace Tuckshine {
    internal static partial class Almanac {
        // Two days per Gregorian month, in term order from Minor Cold to Winter Solstice.
        static readonly byte[] TermDates={
'''+ '\n'.join(term_table)+'''
        };
        // For each new lunar month: (days since 1900-12-22) * 32 + leap flag * 16 + month.
        static readonly int[] MonthStarts={
'''+ '\n'.join(annual)+'''
        };
    }
}
'''
dest.write_text(code,'utf-8')
(HERE/'expected.txt').write_text('\n'.join(day_check)+'\n','utf-8')
print('Verified',len(day_check),'days,',len(starts),'month anchors,',len(term_table)*24,'solar terms')
