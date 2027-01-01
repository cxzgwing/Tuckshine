using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Tuckshine {
    internal partial class Note {
        internal static string LunarText(DateTime d) {return Almanac.Lunar(d).Full;}

        void CalendarMoveButton(Grid g,string name,int x,int delta,DateTime month,Func<DateTime> selected) {
            var face=Frame(30,30);
            int n=Math.Abs(delta)==12?2:1;
            for(int i=0;i<n;i++) {
                var chevron=At(face,Icon("next",skin.Muted,16,2.2),n==1?7:4+i*6,7);
                if(delta<0) {
                    chevron.RenderTransformOrigin=new Point(.5,.5);
                    chevron.RenderTransform=new RotateTransform(180);
                }
            }
            var button=At(g,Btn(face,name,delegate{OpenCalendar(selected().AddMonths(delta));},null,6),x,62,30,30);
            if(!Almanac.InRange(month.AddMonths(delta))) {button.IsEnabled=false;button.Opacity=.28;}
        }
        void DateInput(Grid g,DateTime date,string draft=null) {
            var oldRedraw=redraw;
            var oldBack=goBack;
            var sheet=At(g,Frame(350,66),20,55);
            sheet.Children.Add(Box(skin.Card,Math.Min(skin.Radius,12)));
            var input=Field(sheet,draft??Journal.Day(date),10,8,3,146);
            var submit=At(sheet,LabelBtn("查询",delegate {
                DateTime d;
                if(!DateTime.TryParseExact(input.Text.Trim(),new[]{"yyyy-M-d","yyyy/M/d","yyyyMMdd"},
                        CultureInfo.InvariantCulture,DateTimeStyles.None,out d) || !Almanac.InRange(d)) {
                    Toast("请填写 1901 至 2100 年内的有效日期。");return;
                }
                OpenCalendar(d);
            },true),163,4,87,40);
            submit.IsDefault=true;
            goBack=delegate{g.Children.Remove(sheet);goBack=oldBack;redraw=oldRedraw;};
            redraw=delegate{OpenCalendar(date);DateInput(body,date,input.Text);};
            At(sheet,LabelBtn("取消",goBack),258,4,83,40);
            L(sheet,"公历日期   YYYY-MM-DD    ·    1901 至 2100 年",12,47,331,11,skin.Muted);
            if(IsLoaded) {input.Focus();input.SelectAll();}
        }

        internal void OpenCalendar(DateTime selected) {
            selected=selected.Date;
            if(!Almanac.InRange(selected))
                selected=selected.Year<Almanac.FirstYear?new DateTime(Almanac.FirstYear,1,1):new DateTime(Almanac.LastYear,12,31);
            var month=new DateTime(selected.Year,selected.Month,1);
            var start=month.AddDays(-((int)month.DayOfWeek+6)%7);
            string first=Journal.Day(start),last=Journal.Day(start.AddDays(41));
            var records=j.Log.Where(l=>string.CompareOrdinal(l.Date,first)>=0 && string.CompareOrdinal(l.Date,last)<=0)
                             .ToLookup(l=>l.Date);
            var g=Page("日历");
            redraw=delegate{OpenCalendar(selected);};
            At(g,Icon("festival",skin.Accent,17,2),106,16);
            L(g,"节日",125,16,31,12,skin.Muted);
            At(g,Icon("sun",skin.Good,16,2.1),159,16);
            L(g,"节气",178,16,31,12,skin.Muted);
            At(g,Box(skin.Good,4),216,21,7,7);
            L(g,"打卡",229,16,32,12,skin.Muted);
            At(g,LabelBtn("回到今天",delegate{OpenCalendar(DateTime.Today);}),267,8,104,33);
            At(g,Box(skin.Card,skin.Radius,null,skin.Line),18,53,354,329);
            CalendarMoveButton(g,"上一年",29,-12,month,()=>selected);
            CalendarMoveButton(g,"上个月",62,-1,month,()=>selected);
            CalendarMoveButton(g,"下个月",298,1,month,()=>selected);
            CalendarMoveButton(g,"下一年",331,12,month,()=>selected);
            var title=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Center};
            title.Children.Add(T(month.Year+" 年 "+month.Month+" 月",17,skin.Ink,true));
            var expand=Icon("next",skin.Muted,13,2.2);
            expand.Margin=new Thickness(7,0,0,0);expand.RenderTransformOrigin=new Point(.5,.5);
            expand.RenderTransform=new RotateTransform(90);title.Children.Add(expand);
            At(g,Btn(title,"查询指定日期",delegate{DateInput(g,selected);},null,6),112,60,166,34);
            for(int c=0;c<7;c++)
                L(g,"一二三四五六日"[c].ToString(),27+c*48,99,48,12,c>=5?skin.Accent:skin.Muted,true)
                    .TextAlignment=TextAlignment.Center;
            At(g,Box(skin.Line,0),31,122,328,1);
            var detail=At(g,Frame(354,129),18,391);
            Action<bool> marking=null;
            for(int index=0;index<42;index++) {
                DateTime date=start.AddDays(index);
                if(!Almanac.InRange(date))continue;
                bool current=date==DateTime.Today,other=date.Month!=month.Month;
                string key=Journal.Day(date);
                var info=Almanac.On(date);
                string caption=info.Caption;
                bool special=info.HasHoliday || info.HasTerm;
                string color=info.HasHoliday?skin.Accent:info.HasTerm?skin.Good:
                    info.Moon.Day==1?skin.Accent:skin.Muted;
                bool marked=records.Contains(key);
                var face=Frame(46,40);
                var bg=Box(null,Math.Min(skin.Radius,11));
                face.Children.Add(bg);
                var dayLabel=L(face,date.Day.ToString(),0,1,46,15,skin.Ink,true);
                var moon=L(face,caption,0,21,46,caption.Length>3?10:11,color,special);
                dayLabel.TextAlignment=moon.TextAlignment=TextAlignment.Center;
                var dot=marked?At(face,Box(skin.Good,3),38,4,5,5):null;
                // Leave the upper right corner for the independent check-in dot.
                var lantern=info.HasHoliday?At(face,Icon("festival",color,12,2.5),1,6):null;
                var sun=info.HasTerm?At(face,Icon("sun",skin.Good,11,2.5),lantern==null?2:33,
                    lantern!=null && marked?10:6):null;
                Action<bool> highlight=delegate(bool active) {
                    bg.Background=B(active?skin.Accent:current?skin.Tint:null);
                    bg.BorderBrush=B(skin.Accent);
                    bg.BorderThickness=new Thickness(!active && current?1:0);
                    dayLabel.Foreground=B(active?skin.OnAccent:current?skin.Accent:skin.Ink);
                    moon.Foreground=B(active?skin.OnAccent:color);
                    if(lantern!=null)lantern.Source=Glyph("festival",active?skin.OnAccent:skin.Accent,2.5);
                    if(sun!=null)sun.Source=Glyph("sun",active?skin.OnAccent:skin.Good,2.5);
                    if(dot!=null)dot.Background=B(active?skin.OnAccent:skin.Good);
                };
                highlight(selected==date);
                if(selected==date)marking=highlight;
                string hint=key+"  农历 "+info.Moon.Full+(special?"\n"+info.Details:"")+(marked?"  ·  "+records[key].Count()+" 项打卡":"");
                var b=At(g,Btn(face,hint,delegate{
                    if(other) {OpenCalendar(date);return;}
                    if(selected==date)return;
                    marking(false);marking=highlight;selected=date;marking(true);
                    CalendarDetails(detail,date,records[key].ToArray());
                },null,Math.Min(skin.Radius,11)),28+(index%7)*48,126+(index/7)*41,46,40);
                if(other)b.Opacity=.42;
            }
            CalendarDetails(detail,selected,records[Journal.Day(selected)].ToArray());
            At(g,LabelBtn("月度计划",delegate{OpenPeriod(1,selected);},false,"next"),18,530,171,39);
            At(g,LabelBtn("年度计划",delegate{OpenPeriod(2,selected);},true,"next"),201,530,171,39);
        }

        void CalendarBadge(StackPanel row,string icon,string label,string text,string color) {
            if(row.Children.Count>0) {
                row.Children.Add(new Border{Background=B(skin.Line),Width=1,Height=14,Margin=new Thickness(14,0,14,0)});
            }
            row.Children.Add(Icon(icon,color,17,2));
            var category=T(label,11,skin.Muted);
            category.Margin=new Thickness(4,0,6,0);
            row.Children.Add(category);
            row.Children.Add(T(text,14,color,true));
        }

        void CalendarDetails(Grid panel,DateTime date,CheckIn[] items) {
            panel.Children.Clear();
            panel.Children.Add(Box(skin.Tint,skin.Radius));
            string dateText=date.Month+"月"+date.Day+"日  周"+"日一二三四五六"[(int)date.DayOfWeek];
            if(date==DateTime.Today)dateText+=" · 今天";
            Fit(panel,dateText,13,9,150,23,15,skin.Ink,true);
            var mark=Almanac.On(date);
            Fit(panel,"农历 "+mark.Moon.Full,163,9,177,23,13,skin.Accent,true,true);
            bool hasEvent=mark.HasHoliday || mark.HasTerm;
            if(hasEvent) {
                var names=new StackPanel{Orientation=Orientation.Horizontal};
                if(mark.HasHoliday)CalendarBadge(names,"festival","传统节日",mark.Holiday,skin.Accent);
                if(mark.HasTerm)CalendarBadge(names,"sun","节气",mark.Term,skin.Good);
                var holder=At(panel,Frame(328,23),13,32);
                holder.Children.Add(new Viewbox{Child=names,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
                    HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center});
                holder.ToolTip=mark.Details;
            }
            int line=hasEvent?60:40;
            At(panel,Box(skin.Line,0),13,line,328,1);
            if(items.Length==0) {
                At(panel,Brand.Pocket(22),16,hasEvent?83:73);
                L(panel,date>DateTime.Today?"可以提前安排这个月或这一年的计划。":"这一天还没有打卡记录。",48,hasEvent?85:75,292,13,skin.Muted);
                return;
            }
            var entries=new StackPanel();
            L(panel,"已完成",14,hasEvent?72:62,67,12,skin.Muted);
            Fit(panel,items.Length+" 项",14,hasEvent?89:79,72,27,17,skin.Good,true);
            foreach(var item in items) {
                var row=Frame(231,29);entries.Children.Add(row);
                At(row,Icon("check",skin.Good,16,2.4),0,7);
                L(row,item.Name,22,4,128,14,skin.Ink,true).ToolTip=item.Name;
                string label=item.Period==0?Stats.Duration(item.Minutes):item.Period==1?"月度计划":"年度计划";
                Fit(row,label,150,4,80,22,12,skin.Muted,false,true);
            }
            var view=At(panel,new ScrollViewer{Content=entries,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly},89,line+5,254,hasEvent?58:78);
            Smooth(view,29);
        }
    }
}
