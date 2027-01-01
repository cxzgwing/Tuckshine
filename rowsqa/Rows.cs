using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Tuckshine {
    static class RowTests {
        static int count;
        static int jumps,slots,stride;
        static void Assert(bool condition,string msg) {if(!condition)throw new Exception(msg);}
        static void Pass(string msg) {count++;Console.WriteLine("PASS "+msg);}
        static IEnumerable<T> Find<T>(DependencyObject tree) where T:DependencyObject {
            if(tree is T)yield return (T)tree;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(tree);i++)
                foreach(T item in Find<T>(VisualTreeHelper.GetChild(tree,i)))yield return item;
        }
        static void Layout(Note w) {
            w.root.Measure(new Size(392,626));w.root.Arrange(new Rect(0,0,392,626));w.root.UpdateLayout();
        }
        static Button ButtonFor(Note w,string action) {
            return Find<Button>(w.root).Single(b=>(b.ToolTip as string)==action);
        }
        static void Press(Note w,string action) {
            var button=ButtonFor(w,action);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Layout(w);
        }
        static StackPanel Strip(Note w) {
            return Find<StackPanel>(w.planViewport).First();
        }
        static void CheckOffset(Note w,double pos) {
            Assert(Math.Abs(((TranslateTransform)Strip(w).RenderTransform).Y+pos)<.001,"offset "+pos);
        }
        static void Visit(Note w,IList<Plan> plans,double requested,HashSet<Grid> pool) {
            w.planMotion.Jump(requested);Layout(w);
            double pos=Math.Max(0,Math.Min(requested,(plans.Count-slots)*(double)stride));
            CheckOffset(w,pos);
            var rows=Strip(w).Children.OfType<Grid>().ToArray();
            Assert(rows.Length==Math.Min(slots+3,plans.Count) && pool.SetEquals(rows),"unexpected growth, replacement or lost controls");
            int visible=0;
            int first=Math.Max(0,Math.Min(plans.Count-rows.Length,(int)(pos/stride)-1));
            for(int k=0;k<rows.Length;k++){
                var b=Find<Button>(rows[k]).ToArray();
                Assert(b.Length==3 && (string)b[1].ToolTip=="编辑 "+plans[first+k].Name,"edit label mismatch at "+pos);
                Assert((string)b[2].ToolTip=="完成 "+plans[first+k].Name,"wrong target at "+pos);
                Assert(b.All(x=>AutomationProperties.GetName(x)==(string)x.ToolTip),"stale accessibility name");
                double y=rows[k].TranslatePoint(new Point(),w.planViewport).Y;
                Assert(Math.Abs(y-((k+first)*stride-pos))<.001,"incorrect physical row location "+y+" for "+pos);
                if(y<slots*stride && y>-stride)visible++;
            }
            int expected=Math.Min(plans.Count,pos%stride==0?slots:slots+1);
            Assert(visible==expected,"expected "+expected+" visible; actual "+visible+" at "+pos);
            jumps++;
        }
        static void Run(int total){
            var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N"));
            var store=new Store(dir);
            var j=Journal.Defaults();j.Plans.Clear();j.ReadingStats=slots==4;
            for(int i=0;i<total;i++)
                j.Plans.Add(new Plan{Name="P"+i,Kind=i%5,Minutes=10+i%40});
            var w=new Note(store,j);
            try {
                Layout(w);
                var pool=new HashSet<Grid>(Strip(w).Children.OfType<Grid>());
                double bottom=(total-slots)*stride;
                foreach(double y in new[]{0,-1,12.5,stride,101.25,185.5,bottom,bottom-15.25,bottom/2,bottom+123,0})Visit(w,j.Plans,y,pool);
                var random=new Random(32+total);
                if(total>=8) {
                    for(int i=0;i<20;i++)Visit(w,j.Plans,random.Next(0,(total-slots)*stride)+.75,pool);
                    for(int i=0;i<Math.Min(total-slots,10);i++)Visit(w,j.Plans,i*stride,pool);
                    for(int i=0;i<Math.Min(total-slots,10);i++)Visit(w,j.Plans,(total-slots-i)*stride,pool);
                }
                Pass("rows="+slots+" count="+total+", fractional offset, clamping, random jumps, geometry, labels, fixed control count");
                if(total!=1000)return;
                w.planMotion.Jump(0);Layout(w);
                var rows=Strip(w);
                for(int i=slots;i<18;i++){
                    var next=ButtonFor(w,"编辑 P"+i);
                    rows.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice,Environment.TickCount,null,next)
                        {RoutedEvent=Keyboard.GotKeyboardFocusEvent});
                    Layout(w);CheckOffset(w,(i-slots+1)*stride);
                }
                for(int i=17-slots;i>=0;i--){
                    var next=ButtonFor(w,"编辑 P"+i);
                    rows.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice,Environment.TickCount,null,next)
                        {RoutedEvent=Keyboard.GotKeyboardFocusEvent});
                    Layout(w);CheckOffset(w,i*stride);
                }
                Pass("keyboard focus crosses virtual row boundaries in both directions");
                w.planMotion.Jump(bottom);Layout(w);Press(w,"完成 P999");
                Assert(j.Log.Single().Id==j.Plans[999].Id,"toggle hit wrong plan");
                w.planMotion.Jump(0);Layout(w);Press(w,"完成 P0");
                w.planMotion.Jump(bottom);Layout(w);
                Assert(ButtonFor(w,"取消完成 P999")!=null && j.Log.Count==2,"checked state after recycling");
                Press(w,"编辑 P999");
                var fields=Find<TextBox>(w.root).ToArray();
                Assert(fields[0].Text=="P999","edit hit wrong plan");
                fields[0].Text="updated";fields[1].Text="39";Press(w,"保存计划");
                CheckOffset(w,bottom);
                Assert(j.Plans[999].Name=="updated" && j.Log.First().Name=="P999" && Find<TextBlock>(Strip(w)).Any(t=>t.Text=="P999"),"checked snapshot lost");
                Press(w,"取消完成 updated");Assert(j.Log.Count==1 && j.Log.First().Name=="P0","undo hit wrong plan");
                Assert(ButtonFor(w,"完成 updated")!=null && Find<TextBlock>(Strip(w)).Any(t=>t.Text=="updated"),"updated plan label");
                Pass("edit/undo at bottom retains offset, checked snapshot and current plan binding");
                Press(w,"添加计划");
                Find<TextBox>(w.root).First().Text="last";Press(w,"保存计划");
                CheckOffset(w,bottom+stride);Press(w,"完成 last");
                Assert(j.Log.Last().Name=="last" && j.Plans.Count==1001,"appended row unavailable");
                Pass("newly appended plan scrolled into view");
                string day=Journal.Day(DateTime.Today);
                foreach(int k in new[]{1,2}){
                    string scope=Journal.ScopeOf(k,DateTime.Today);
                    for(int i=0;i<25;i++)j.Plans.Add(new Plan{Period=k,Scope=scope,Name="Goal"+k+"-"+i,Memo="Memo "+i,Kind=i%5});
                    w.OpenPeriod(k,DateTime.Today);Layout(w);CheckOffset(w,0);
                    w.planMotion.Jump(21*61);Layout(w);
                    var plan=j.Plans.Last();Press(w,"完成 "+plan.Name);
                    w.planMotion.Jump(0);Layout(w);
                    w.planMotion.Jump(21*61);Layout(w);
                    Assert(ButtonFor(w,"取消完成 "+plan.Name)!=null && j.Find(plan,day)!=null && Find<TextBlock>(Strip(w)).Any(t=>t.Text==day+" 已完成"),"period check");
                    Press(w,"取消完成 "+plan.Name);
                    Assert(Find<TextBlock>(Strip(w)).Any(t=>t.Text=="Memo 24"),"released memo");
                    Pass("recycling goals, period "+k);
                }
            } finally {w.Close();}
        }
        [STAThread] static int Main() {
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            try {
                foreach(int capacity in new[]{4,6}) {
                    slots=capacity;stride=slots==6?59:61;
                    foreach(int n in new[]{0,1,4,5,6,7,8,9,10,24,100,1000})Run(n);
                }
                Console.WriteLine("PASS "+count+" groups, "+jumps+" positions");
                return 0;
            } catch(Exception error) {Console.Error.WriteLine(error);return 1;}
            finally {app.Shutdown();}
        }
    }
}
