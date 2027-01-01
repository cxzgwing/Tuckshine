using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Q=Tuckshine.PluginChecks;

namespace Tuckshine {
    internal partial class Note {
        static IEnumerable<T> ViewNodes<T>(DependencyObject p) where T:DependencyObject {
            if(p is T)yield return (T)p;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(p);i++)
                foreach(var e in ViewNodes<T>(VisualTreeHelper.GetChild(p,i)))yield return e;
        }
        static void Until(Func<bool> stop) {
            var clock=Stopwatch.StartNew();
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(10)};
            timer.Tick+=delegate {
                if(stop() || clock.Elapsed.TotalSeconds>15){timer.Stop();frame.Continue=false;}
            };
            timer.Start();Dispatcher.PushFrame(frame);
            if(!stop())throw new TimeoutException("The UI did not settle.");
        }
        static void CaptureGrid(FrameworkElement face,string name) {
            using(var f=File.Create(Path.Combine(Q.output,name+".png")))Render(face,f,1.5);
        }
        void Capture(string name) {CaptureGrid(root,name);}
        void TestPress(string name) {
            root.Measure(new Size(392,626));root.Arrange(new Rect(0,0,392,626));root.UpdateLayout();
            var b=ViewNodes<Button>(root).FirstOrDefault(x=>x.ToolTip as string==name);
            if(b==null || !b.IsEnabled)throw new InvalidDataException("Can't press "+name);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            root.Measure(new Size(392,626));root.Arrange(new Rect(0,0,392,626));root.UpdateLayout();
        }
        void Settle(){Until(()=>waiting.Count==0 && pluginJob==null);}
        internal static void TestPluginViews(bool live) {
            if(live)new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            var store=new Store(Path.Combine(Q.root,"desktop"));
            var j=Journal.Defaults();
            var names=new[]{"阅读","健身","练字","学习英语"};
            for(int i=0;i<4;i++)j.Plans.Add(new Plan{Kind=i,Name=names[i],Minutes=30});
            j.Toggle(j.Plans[0],Journal.Day(DateTime.Today));j.Toggle(j.Plans[2],Journal.Day(DateTime.Today));
            var w=new Note(store,j);
            w.StartPluginEvents();
            Q.Check(w.subscriptions.Count==0 && w.cards.Count==0 && w.pluginTimer==null,"cold launch never starts unapproved code");
            w.PluginCenter();w.Capture("center");
            w.TestPress("查看 今日晴报 权限");
            var path=ViewNodes<TextBlock>(w.root).First(t=>t.Text==Q.progress.FileName);
            path.Text=@"D:\Tuckshine\plugins\progress-card\plugin.exe";
            w.Capture("permissions");
            w.TestPress("返回插件中心");
            w.TestPress("授权");w.Capture("no-grants");
            PluginGrants.Set(store.Folder,store.Folder,Extension.Home,Q.progress.Id,Q.progress.Fingerprint());
            w.ResetPlugins();w.Today();w.StartPluginEvents();w.Settle();
            Q.Check(w.ActiveCard!=null && w.ActiveCard.Progress==50 && w.VisibleRows==4,"startup dispatch via approved local process");
            w.Capture("dashboard");
            w.TestPress("查看插件卡片");w.Capture("cards");w.TestPress("返回计划");
            var rowGrid=w.planViewport;
            w.TestPress("完成 健身");w.Settle();
            Q.Check(Object.ReferenceEquals(rowGrid,w.planViewport),"card refresh preserves the plan viewport and focus");
            Q.Check(w.ActiveCard!=null && w.ActiveCard.Progress==75,"check-in event updates card");
            var all=Extension.Read(Q.progress.Folder);
            all.Events="allDone";
            w.subscriptions.Add(new Subscription{Plugin=all,Stamp="test"});
            w.TestPress("完成 学习英语");
            Q.Check(w.waiting.Count==2 && w.waiting[0].Snapshot.Event=="checked" &&
                w.waiting[1].Snapshot.Event=="allDone","checked and allDone dispatched to distinct subscribers");
            w.subscriptions.RemoveAt(1);w.waiting.RemoveAt(1);
            Q.Check(w.waiting.Count==1,"progress sample launches once on final check");
            w.Settle();
            Q.Check(w.ActiveCard!=null && w.ActiveCard.Progress==100 && w.cards.Count==1,"replace previous card instead of accumulating");
            w.TestPress("取消完成 健身");w.Settle();
            Q.Check(w.ActiveCard!=null && w.ActiveCard.Progress==75,"undo event restores progress");
            w.eventDay=Journal.Day(DateTime.Today.AddDays(-1));
            w.DaySignal(DateTime.Today);w.DaySignal(DateTime.Today);
            Q.Check(w.waiting.Count==1 && w.waiting[0].Snapshot.Event=="dayChanged","cross-day event runs once");
            w.Settle();
            w.PluginCenter();
            var panel=ViewNodes<ScrollViewer>(w.root).First();
            var manual=w.ExecutePlugin(new Ticket{Revision=w.pluginRevision,Snapshot=new PluginSnapshot(Q.progress,w.j,0,DateTime.Today,DateTime.Today,w.skin)});
            Until(()=>manual.IsCompleted);
            Q.Check(!w.pluginFailure && ViewNodes<ScrollViewer>(w.root).First()==panel,"job status updates retain the plugin list");
            w.TestPress("授权");w.Capture("grants");
            w.TestPress("撤销");
            w.Signal("checked",j.Plans[0].Id);
            Q.Check(w.subscriptions.Count==0 && w.cards.Count==0 && w.waiting.Count==0,"revoke clears pending jobs and cards");
            w.Today();
            var timed=Extension.Read(Q.progress.Folder);
            timed.Events="timer";timed.Interval=2;
            w.subscriptions.Add(new Subscription{Plugin=timed,Minutes=timed.Interval,Stamp="test"});
            w.pluginPrompt=true;
            w.Signal("timer",null);
            Q.Check(w.waiting.Count==0,"timer respects interval");
            w.Signal("timer",null);w.Signal("timer",null);w.Signal("timer",null);
            Q.Check(w.waiting.Count==1 && w.waiting[0].Snapshot.Period==0,"duplicate timer runs coalesced");
            w.pluginPrompt=false;w.subscriptions.Clear();w.waiting.Clear();
            var ticket=new Ticket {Revision=w.pluginRevision,Snapshot=new PluginSnapshot(Q.write,w.j,0,DateTime.Today,DateTime.Today,w.skin)};
            Q.Check(w.IsCurrent(ticket),"ticket bound to active board");
            w.OpenPeriod(1,DateTime.Today);Q.Check(!w.IsCurrent(ticket),"cannot approve from a different board");
            w.OpenPeriod(0,DateTime.Today);
            w.TestPress("完成 健身");Q.Check(!w.IsCurrent(ticket),"cannot approve after plans change");
            w.writer.Flush();w.Close();
            if(live)TestModal();
        }
        static void TestModal() {
            var disk=new Store(Path.Combine(Q.root,"preview"));
            var w=new Note(disk,Journal.Defaults());
            w.ShowInTaskbar=false;w.ShowActivated=false;w.Show();w.PluginCenter();
            try {
                foreach(var approve in new[]{false,true}) {
                    bool saw=false;
                    var watch=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(65)};
                    watch.Tick+=delegate {
                        var popup=Application.Current.Windows.OfType<Window>().FirstOrDefault(x=>x.Owner==w && x.IsVisible);
                        if(popup==null)return;
                        watch.Stop();
                        var face=((Viewbox)popup.Content).Child as Grid;
                        CaptureGrid(face,"preview");
                        var btn=ViewNodes<Button>(face).First(b=>(b.ToolTip as string)==(approve?"应用修改":"取消"));
                        saw=true;
                        btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    };
                    watch.Start();
                    var task=w.ExecutePlugin(new Ticket{Revision=w.pluginRevision,Snapshot=new PluginSnapshot(Q.write,w.j,0,DateTime.Today,DateTime.Today,w.skin)});
                    Until(()=>task.IsCompleted);watch.Stop();
                    Q.Check(saw && !w.pluginFailure && w.j.Plans.Count==(approve?4:0),"real preview "+(approve?"accept":"cancel"));
                }
                w.writer.Flush();
                Q.Check(disk.Load().Plans.Count==4,"confirmed proposals durable after reload");
            } finally {w.Close();}
        }
    }
}
