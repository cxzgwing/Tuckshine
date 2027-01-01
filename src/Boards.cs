using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Tuckshine {
    internal partial class Note {
        internal int period;
        internal DateTime targetDate=DateTime.Today;
        bool followCurrent=true;
        static readonly string[] BoardNames={"每日计划","月度计划","年度计划"};
        string BoardName {get{return BoardNames[period];}}
        string ScopeTitle {get{return period==0?day:targetDate.ToString(period==1?"yyyy年M月":"yyyy年",CultureInfo.InvariantCulture);}}
        List<Plan> BoardPlans {get{return j.ForPeriod(period,targetDate);}}
        string PlanTitle {get{return period==0?"今日计划":BoardName;}}
        internal void OpenPeriod(int p,DateTime date) {
            if(p!=0 && (date.Year<1901 || date.Year>2100)){Toast("可查看 1901 至 2100 年的计划。");return;}
            period=p;targetDate=p==0?DateTime.Today:date.Date;
            followCurrent=Journal.ScopeOf(p,targetDate)==Journal.ScopeOf(p,DateTime.Today);
            offset=0;Today();
        }
        void MovePeriod(int direction) {
            OpenPeriod(period,period==1?targetDate.AddMonths(direction):targetDate.AddYears(direction));
        }
        void BoardHeader() {
            var date=period==0?DateTime.Today:targetDate;
            if(period==0) {
                var calendar=Frame(189,60);
                var dt=Head(calendar,date.ToString("M月d日",CultureInfo.InvariantCulture),3,0,135,25);
                dt.Measure(new Size(150,46));
                var dow=T("星期"+"日一二三四五六"[(int)date.DayOfWeek],12,skin.Muted,true);
                dow.HorizontalAlignment=HorizontalAlignment.Center;
                At(calendar,Box(skin.Card,12,dow),Math.Min(132,11+dt.DesiredSize.Width),6,53,23);
                At(calendar,Icon("calendar",skin.Accent,15),4,38);
                L(calendar,LunarText(date),25,36,161,12,skin.Muted);
                At(body,Btn(calendar,"查看日历",delegate {OpenCalendar(date);}),16,1,189,60);
            } else {
                var cal=Frame(139,38);
                var scopeLabel=T(ScopeTitle,period==1?21:25,skin.Ink,true);
                cal.Children.Add(new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=scopeLabel,HorizontalAlignment=HorizontalAlignment.Center});
                At(body,Btn(cal,"查看日历",delegate{OpenCalendar(date);}),48,1,139,38);
                Small(body,"prev",period==1?"上个月":"上一年",delegate{MovePeriod(-1);},12,4);
                Small(body,"next",period==1?"下个月":"下一年",delegate{MovePeriod(1);},174,4);
                At(body,Icon("calendar",skin.Accent,15),20,40);
                var line=T(followCurrent?"查看日历":period==1?"回到本月":"回到今年",12,skin.Accent,true);
                line.HorizontalAlignment=HorizontalAlignment.Center;
                At(body,Btn(line,line.Text,delegate {if(followCurrent) OpenCalendar(date);else OpenPeriod(period,DateTime.Today);}),35,35,75,24);
            }
            for(int i=0;i<3;i++) {
                int p=i;
                var label=T(BoardNames[p],14,p==period?skin.Accent:skin.Muted,true);
                label.HorizontalAlignment=HorizontalAlignment.Center;
                At(body,Btn(label,BoardNames[p],delegate {
                    if(p!=period)OpenPeriod(p,p==0||period==0?DateTime.Today:targetDate);
                },null,7),11+80*i,125,78,36);
                if(p==period)ActiveTab(i);
            }
        }
        string ProgressName(int n,int total) {
            if(period==0)return total>0 && n==total?"今日计划已完成":"今日进度";
            if(total>0 && n==total)return "全部目标已完成";
            return period==1?"月度进度":"年度进度";
        }
        string RowDetail(Plan p,CheckIn check) {
            if(p.Period==0)return Stats.Duration(p.Minutes);
            if(check!=null)return check.Date+" 已完成";
            return string.IsNullOrWhiteSpace(p.Memo)?Stats.Kinds[p.Kind]+" · 待完成":p.Memo;
        }
        void PeriodRecap() {
            string prefix=Journal.ScopeOf(period,targetDate)+"-";
            var list=j.Log.Where(m=>m.Period==0 && m.Date.StartsWith(prefix,StringComparison.Ordinal)).ToList();
            var stats=Frame(354,96);
            At(stats,Icon("chart",skin.Accent,18),14,11);
            L(stats,ScopeTitle+" · 每日打卡",39,10,230,14,skin.Accent,true);
            L(stats,"日历",291,12,30,12,skin.Muted);
            At(stats,Icon("next",skin.Muted,13),323,14);
            Fit(stats,list.Select(e=>e.Date).Distinct().Count()+" 天   ·   "+list.Count+" 次   ·   "+Stats.Duration(list.Sum(e=>(long)e.Minutes)),15,j.ReadingStats?34:44,324,26,18,skin.Ink,true);
            if(j.ReadingStats)Fit(stats,"其中阅读 "+Stats.Duration(list.Where(e=>e.CountsAsReading).Sum(e=>(long)e.Minutes)),15,64,322,21,13,skin.Muted,false);
            FinishStats(At(body,Btn(stats,"打开该时段的日历",delegate{OpenCalendar(targetDate);},skin.Tint),18,426,354,96));
        }
    }
}
