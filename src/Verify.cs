using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Input;
using System.Windows.Media.Imaging;
namespace Tuckshine {
    internal partial class Note {
        // Visible only to this verification executable.
        internal StyleLibrary.Preview PendingStyle {get{return preview;}}
    }
    internal static class Verify {
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr wp,IntPtr lp);
        static Grid RightClickTitle(Note w) {
            var title=w.TitleBar;
            title.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right) {
                RoutedEvent=UIElement.PreviewMouseRightButtonDownEvent
            });
            return Visuals<Grid>(w.root).Single(g=>g.ContextMenu!=null);
        }
        static void TrayClick(Note w,int message) {
            var hwnd=new System.Windows.Interop.WindowInteropHelper(w).Handle;
            if(hwnd==IntPtr.Zero)throw new Exception("No tray host");
            SendMessage(hwnd,0x8411,new IntPtr(1),new IntPtr(message));
            Pump();
        }
        static int passed;
        static Journal Sample() {
            var j=Journal.Defaults();j.ReadingStats=true;
            var labels=new[]{"阅读","健身","练字","学习英语"};
            for(int i=0;i<4;i++)j.Plans.Add(new Plan{Name=labels[i],Minutes=30,Kind=i});
            return j;
        }

        static void Check(bool result,string name) { if(!result) throw new Exception(name); Console.WriteLine("PASS "+name);passed++; }
        static IEnumerable<T> Visuals<T>(DependencyObject owner) where T:DependencyObject {
            if(owner is T) yield return (T)owner;
            for(int k=0;k<VisualTreeHelper.GetChildrenCount(owner);++k) {
                foreach(var child in Visuals<T>(VisualTreeHelper.GetChild(owner,k)))yield return child;
            }
        }
        static void Pump() {
            var loop=new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate {loop.Continue=false;}));
            Dispatcher.PushFrame(loop);
        }
        static void Layout(Note win) {
            win.root.Measure(new Size(392,626));win.root.Arrange(new Rect(0,0,392,626));win.root.UpdateLayout();
        }
        static void ToggleReading(Note win,bool wasEnabled) {
            Layout(win);
            var control=Visuals<CheckBox>(win.root).Single(c=>System.Windows.Automation.AutomationProperties.GetName(c)=="阅读统计");
            var peer=new System.Windows.Automation.Peers.CheckBoxAutomationPeer(control);
            var provider=(System.Windows.Automation.Provider.IToggleProvider)peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle);
            Check(control.IsChecked==wasEnabled && provider!=null && control.ActualHeight>=35,"native toggle pattern and hit area");
            provider.Toggle();Pump();win.writer.Flush();
            Check(control.IsChecked==!wasEnabled,"automation switch changed state");
        }
        static Button Locate(Note win,string key) {
            Layout(win);
            var button=Visuals<Button>(win.root).FirstOrDefault(b=>(b.ToolTip as string)==key);
            if(button==null)throw new Exception("Missing "+key+" in "+string.Join(",",Visuals<Button>(win.root).Select(b=>b.ToolTip as string)));
            return button;
        }
        static void Press(Note win,string key) {
            Locate(win,key).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Layout(win);
        }
        static void CheckScaling(Note window,Journal example,string folder,bool live) {
            int ceiling=Note.ZoomLimit(SystemParameters.WorkArea);
            int nominal=Math.Min(100,ceiling);
            Check(window.Percent==nominal,"default scale or screen fit");
            var screen=new Rect(-1920,-160,1920,1040);
            Rect fit=Note.FitWindow(screen,200,-20,860);
            Check(screen.Contains(fit) && Math.Abs(fit.Width/392-fit.Height/626)<1e-9 && fit.Height<screen.Height,"negative-origin monitor and aspect ratio");
            Check(Note.ZoomLimit(new Rect(0,0,3840,2160))==200 && Note.ZoomLimit(new Rect(0,0,1024,600))==118,"high and low resolution bounds");
            Check(Note.DragPercent(100,31.36,0)==110 && Note.DragPercent(100,0,-100.16)==80,"both resize directions");
            string text=window.ShareText();
            if(nominal>=80) {
                double fixedPoint=window.Left+128*.8*window.Percent/100d;
                Press(window,"缩小  Ctrl + 减号");
                Check(Math.Abs(window.Left+128*.8*window.Percent/100d-fixedPoint)<1.1,"toolbar anchor remains stable");
                Check(window.Percent==nominal-10,"toolbar zoom out");
                Press(window,"放大  Ctrl + 加号");
                Check(window.Percent==nominal,"toolbar zoom in");
                window.KeyZoom(Key.OemMinus,ModifierKeys.Control);
                Check(window.Percent==nominal-10 && !window.KeyZoom(Key.Add,ModifierKeys.None),"Ctrl minus and unmodified keys");
                window.KeyZoom(Key.Add,ModifierKeys.Control);
                Check(window.Percent==nominal,"numpad plus");
                window.WheelZoom(-60);
                Check(window.Percent==nominal,"accumulate fractional wheel");
                window.WheelZoom(-60);
                Check(window.Percent==nominal-10,"Ctrl wheel detent");
                Press(window,"恢复默认大小  Ctrl + 0");
                Check(window.Percent==nominal,"click percent to reset");
            }
            window.SetZoom(1);
            Check(window.Percent==Math.Min(60,ceiling),"lower limit");
            if(live) {
                Pump();
                var scale=window.root.TransformToAncestor(window).TransformBounds(new Rect(0,0,392,626));
                Check(Math.Abs(scale.Width-313.6*window.Percent/100d)<1.6 && Math.Abs(scale.Height-500.8*window.Percent/100d)<1.6,"live Viewbox matches resized window");
            }
            using(var f=File.Create(Path.Combine(folder,"small.png")))Note.Render(window.root,f,window.Percent*.012);
            window.SetZoom(1000);
            if(live) Pump();
            Console.WriteLine("Maximum: {0}%, expected {1}%, size {2:F3} x {3:F3}, viewport {4:F3} x {5:F3}, desktop {6}",window.Percent,ceiling,window.Width,window.Height,window.ActualWidth,window.ActualHeight,SystemParameters.WorkArea);
            Check(window.Percent==ceiling && Math.Abs(window.Width-313.6*window.Percent*.01)<=1 && Math.Abs(window.Height-500.8*window.Percent*.01)<=1,"upper limit and proportional sizing");
            if(live) {
                var scaled=window.root.TransformToAncestor(window).TransformBounds(new Rect(0,0,392,626));
                Check(Math.Abs(scaled.Width/392-scaled.Height/626)<.00001 && Math.Abs(scaled.Height-window.Height)<2 && Math.Abs(scaled.Width-window.Width)<2,"uniform live scaling with pixel rounding");
                var footer=Locate(window,"分享便签");
                var buttonArea=footer.TransformToAncestor(window).TransformBounds(new Rect(footer.RenderSize));
                Check(buttonArea.Bottom<=window.ActualHeight && buttonArea.Right<=window.ActualWidth &&
                    window.Top+buttonArea.Bottom<=SystemParameters.WorkArea.Bottom+1,"full footer within screen");
            }
            using(var f=File.Create(Path.Combine(folder,"large.png")))Note.Render(window.root,f,window.Percent*.012);
            Check(window.ShareText()==text,"zoom preserves share text");
            using(var f=new MemoryStream()) {
                Note.Render(window.Card(),f,2.5);f.Position=0;
                var png=new PngBitmapDecoder(f,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];
                Check(png.PixelWidth==1080 && png.PixelHeight==1393,"export independent of scale");
            }
            window.KeyZoom(Key.NumPad0,ModifierKeys.Control);
            Check(window.Percent==nominal,"numpad reset");
            window.Edit(example.Plans[0]);Layout(window);
            var edit=Visuals<TextBox>(window.root).First();
            edit.Text="缩放后仍在编辑";
            window.SetZoom(75);Layout(window);
            Check(Visuals<TextBox>(window.root).First()==edit && edit.Text=="缩放后仍在编辑","keep pending edits");
            foreach(var open in new Action[]{window.Skins,window.Share,window.History,window.Today}) {
                open();Layout(window);
                Check(Visuals<TextBlock>(window.root).Any(c=>c.Text==window.Percent+"%"),"zoom on "+open.Method.Name);
            }
            window.CommitZoom(); window.writer.Flush();
        }
        static void CheckBoards(string folder,bool live) {
            string path=Path.Combine(folder,"boards-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            var disk=new Store(path);
            var seed=Sample();
            seed.Zoom=80;seed.LayoutVersion=0;seed.X=120;seed.Y=240;
            seed.Plans.Add(new Plan{Name="学习 SQL",Minutes=40,Kind=4});
            seed.Plans.Add(new Plan{Name="学习编程",Minutes=40,Kind=4});
            seed.Toggle(seed.Plans[0],Journal.Day(DateTime.Today.AddDays(-1)));
            disk.Save(seed);
            var snapshot=File.ReadAllBytes(disk.FileName);
            var state=disk.Load();
            Check(state.Zoom==80 && state.Log.Count==1 && state.Plans.Count==6,"read the saved journal with plan history");
            var w=new Note(disk,state);
            if(live){
                w.ShowActivated=false; w.ShowInTaskbar=false;w.Opacity=0;w.IsHitTestVisible=false;
                w.EnableTray();w.Show();Pump();
            }
            Action<string> snap=delegate(string name) {
                using(var f=File.Create(Path.Combine(folder,name+".png")))Note.Render(w.root,f,1.2);
            };
            snap("six");
            Check(w.Percent==Math.Min(100,Note.ZoomLimit(SystemParameters.WorkArea)) && state.LayoutVersion==1 && state.DefaultCorner && w.planViewport!=null && w.planMotion!=null && w.planMotion.Destination==0,"six rows at rebased 100 percent");
            var glide=w.planMotion;
            var rows=Visuals<StackPanel>(w.planViewport).First();
            var y=(TranslateTransform)rows.RenderTransform;
            glide.Wheel(61,true);glide.Advance(35);
            Check(glide.Active && y.Y<0 && y.Y>-61,"continuous intermediate position");
            glide.Wheel(61,true);
            Check(glide.Destination==122,"two wheel ticks accumulate");
            glide.Advance(200);
            Check(y.Y==-122 && !glide.Active,"exact final row and render callback stops");
            snap("six-end");
            glide.Wheel(-61,true);glide.Advance(20);glide.Wheel(61,true);glide.Advance(210);
            Check(y.Y==-122,"reverse immediately");
            glide.Wheel(-200,false);
            Check(y.Y==0 && !glide.Active,"clamp at first plan");
            glide.Wheel(15.25,false);Check(y.Y==-15.25,"fractional wheel motion");
            glide.Jump(0);
            if(live) {
                w.planViewport.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice,Environment.TickCount,-120){RoutedEvent=Mouse.PreviewMouseWheelEvent});
                var loop=new DispatcherFrame();
                var waited=Stopwatch.StartNew();
                var stop=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(25)};
                stop.Tick+=delegate {
                    if(glide.Active && waited.ElapsedMilliseconds<2500)return;
                    stop.Stop();loop.Continue=false;
                };
                stop.Start(); Dispatcher.PushFrame(loop);
                Console.WriteLine("Wheel {0}ms offset {1} destination {2} active {3}",waited.ElapsedMilliseconds,y.Y,glide.Destination,glide.Active);
                Check(!glide.Active && Math.Abs(y.Y+61)<.01,"actual mouse-wheel event through WPF composition");
            }
            Press(w,"完成 阅读");
            Check(state.ReadMinutes==60,"daily check at custom scale");
            Press(w,"查看日历");
            Check(Visuals<TextBlock>(w.root).Any(t=>t.Text=="日历"),"click header date");
            snap("calendar");
            Check(Note.LunarText(new DateTime(2026,2,17))=="丙午马年 正月初一" && Note.LunarText(new DateTime(2025,7,25)).Contains("闰六月初一"),"Spring Festival and leap month");
            Check(Note.LunarText(new DateTime(1901,1,1))=="庚子鼠年 冬月十一" &&
                Note.LunarText(new DateTime(1900,12,31))=="农历暂不可用","extended lunar range and guard");
            Press(w,"查询指定日期");
            Visuals<TextBox>(w.root).Single().Text="2027-01-01";Press(w,"查询");
            Press(w,"月度计划");
            Check(w.period==1 && w.targetDate.Year==2027 && w.targetDate.Month==1,"calendar to selected month");
            Press(w,"上个月");
            Check(w.targetDate.Year==2026 && w.targetDate.Month==12,"previous December across year");
            w.OpenPeriod(1,DateTime.Today);
            Action<string,string,string> add=delegate(string label,string memo,string category) {
                Press(w,"添加计划");
                var boxes=Visuals<TextBox>(w.root).ToArray();
                boxes[0].Text=label;boxes[1].Text=memo;Press(w,"选择类别");Press(w,"类别 "+category);Press(w,"保存计划");
            };
            add("读完两本书","写两篇读书笔记","阅读");
            add("跑步 40 公里","每周跑两次","健身");
            add("临摹一幅作品","挑一首喜欢的诗","练字");
            Press(w,"完成 读完两本书");
            Check(w.ShareText().Contains("月度计划") && w.ShareText().Contains("1 / 3") && !w.ShareText().Contains("学习编程") && state.ReadMinutes==60,"isolated monthly share and no double counting");
            Check(!w.ShareText().Contains("写两篇读书笔记"),"monthly notes excluded from share text");
            w.Today();snap("month");
            using(var output=File.Create(Path.Combine(folder,"month-card.png"))) Note.Render(w.Card(),output,1.5);
            Press(w,"下个月");
            Check(!w.ShareText().Contains("读完两本书"),"goals only in assigned month");
            Press(w,"上个月");Press(w,"取消完成 读完两本书");
            Check(state.Log.Count==2,"undo month goal");
            Press(w,"完成 读完两本书");
            Press(w,"年度计划");
            add("读完 24 本书","记录喜欢的段落","阅读");
            add("坚持运动 150 天","包括徒步和游泳","健身");
            add("完成英语课程","每月两单元","英语");
            Press(w,"完成 坚持运动 150 天");
            Check(w.ShareText().Contains("年度计划") && !w.ShareText().Contains("临摹一幅作品") && state.Count(Journal.Day(DateTime.Today))==1,"annual and daily counters separate");
            w.Today();snap("year");
            Press(w,"下一年");
            Check(!w.ShareText().Contains("读完 24 本书"),"next year independent");
            Press(w,"上一年");Press(w,"编辑 读完 24 本书");
            var draft=Visuals<TextBox>(w.root).First();
            draft.Text="读完 30 本书";
            if(live) {
                Check(w.TrayReady,"native notification area");
                Press(w,"收至系统托盘");Pump();
                Check(!w.IsVisible,"hide without closing");
                w.RestoreNote();Pump();
                Check(w.IsVisible && Visuals<TextBox>(w.root).First().Text=="读完 30 本书","restore with unsaved draft");
            }
            Press(w,"保存计划");
            Check(w.ShareText().Contains("读完 30 本书"),"edit annual plan");
            Press(w,"每日计划");
            Check(w.ShareText().Contains("学习编程") && !w.ShareText().Contains("读完 30 本书"),"only daily plans in today's export");
            w.Close();
            if(live)Check(!w.TrayReady,"release notification icon on exit");
            var reloaded=disk.Load();
            Check(reloaded.ForPeriod(1,DateTime.Today).Count==3 && reloaded.ForPeriod(2,DateTime.Today).Count==3 && reloaded.Log.Count==4 && reloaded.ReadMinutes==60,"new goals persist");
            Check(!snapshot.SequenceEqual(File.ReadAllBytes(disk.FileName)) && File.Exists(disk.FileName+".bak"),"new goals saved with a backup");
        }
        static void CheckWindowLayout(string folder,bool live) {
            var area=new Rect(-1600,45,1600,955);
            var first=Note.FitWindow(area,100,double.NaN,double.NaN);
            Check(Math.Abs(first.Width-313.6)<.001 && Math.Abs(first.Height-500.8)<.001 &&
                Math.Abs(first.Width/392-.8)<.0001,"100 percent uses the designed dimensions");
            Check(Math.Abs(area.Right-first.Right-16)<.001 && first.Top==61,"default inset from right and work area top");
            var tiny=new Rect(0,50,450,302);
            Check(tiny.Contains(Note.FitWindow(tiny,100,double.NaN,double.NaN)),"short screens fit within work area");
            foreach(var side in new[]{DockEdge.Left,DockEdge.Right,DockEdge.Top,DockEdge.Bottom,
                DockEdge.Left|DockEdge.Top,DockEdge.Right|DockEdge.Top,
                DockEdge.Left|DockEdge.Bottom,DockEdge.Right|DockEdge.Bottom}) {
                var placed=Note.FitWindow(area,100,-870,180,side);
                var near=placed;
                near.Offset((side&DockEdge.Left)!=0?12:-12,(side&DockEdge.Top)!=0?10:-10);
                Check(Note.Nearby(area,near,Note.SnapDistance)==side && area.Contains(placed),
                    "edge detection and placement on negative-origin screen "+side);
            }
            Check(Note.Nearby(area,new Rect(-1583,62,313,501),16)==DockEdge.None &&
                Note.Nearby(area,new Rect(-1584,61,313,501),16)==(DockEdge.Left|DockEdge.Top),"16 DIP snap boundary");
            Check(Note.Nearby(new Rect(0,0,320,520),new Rect(5,3,314,501),16)==(DockEdge.Right|DockEdge.Top),
                "select closest edge on a tight work area");
            var path=Path.Combine(folder,"layout-"+Guid.NewGuid().ToString("N"));
            var disk=new CacheFolders(Path.Combine(path,"Tuckshine")).Open();
            File.WriteAllText(disk.FileName,"<Journal><Plans><Plan><Name>Reading</Name><Minutes>30</Minutes></Plan></Plans><Log/>"+
                "<Pinned>true</Pinned><Theme>orbit</Theme><Speed>420</Speed><Zoom>80</Zoom><X>100</X><Y>200</Y></Journal>");
            var state=disk.Load();
            var w=new Note(disk,state);
            if(live) {
                w.ShowActivated=false;w.ShowInTaskbar=false;w.Opacity=0;w.IsHitTestVisible=false;w.Show();Pump();
            }
            Layout(w);w.writer.Flush();
            var saved=disk.Load();var work=SystemParameters.WorkArea;
            var home=Note.FitWindow(work,100,double.NaN,double.NaN);
            Check(saved.LayoutVersion==1 && saved.Zoom==100 && saved.DefaultCorner && saved.SnapToEdges &&
                saved.Pinned && saved.Theme=="orbit" && saved.Speed==420 && saved.Plans.Count==1,"missing layout flag initializes only position and scale, once");
            Check(Math.Abs(w.Left-home.Left)<1.1 && Math.Abs(w.Top-home.Top)<1.1 && Math.Abs(w.Width-home.Width)<1.1 &&
                Math.Abs(w.Height-home.Height)<1.1,"initial upper right placement and dimensions");
            var logo=Visuals<Image>(w.root).Single(i=>i.Source==Brand.Logo);
            var logoBox=logo.TransformToAncestor(w.root).TransformBounds(new Rect(logo.RenderSize));
            Check(Math.Abs(logoBox.Top-11)<.01 && logoBox.Bottom<=43,"11 design units of space over pocket logo");
            Check(w.TitleBar.ContextMenu==null,"title menu deferred until used");
            var bar=RightClickTitle(w);
            var menu=bar.ContextMenu.Items.Cast<MenuItem>().ToArray();
            Check(menu.Length==4 && menu[0].IsChecked && (string)menu[0].Header=="自动贴边" &&
                (string)menu[1].Header=="恢复默认位置" && (string)menu[2].Header=="恢复默认布局","title menu shows snap and both resets");
            w.FinishDrag(work,work.Right-w.Width-4,work.Bottom-w.Height-3,false);
            Check(state.Dock==(DockEdge.Right|DockEdge.Bottom) && Math.Abs(w.Left+w.Width-work.Right)<1 &&
                Math.Abs(w.Top+w.Height-work.Bottom)<1,"dock to bottom right work area, not taskbar");
            if(live) {w.RestoreNote();Pump();}
            w.SetZoom(80);
            Check(Math.Abs(w.Left+w.Width-work.Right)<1 && Math.Abs(w.Top+w.Height-work.Bottom)<1,"docked zoom holds the corner");
            w.CommitZoom();w.writer.Flush();w.Close();
            state=disk.Load();
            w=new Note(disk,state);
            Check(w.Percent==Math.Min(80,Note.ZoomLimit(work)) && state.Dock==(DockEdge.Right|DockEdge.Bottom) &&
                Math.Abs(w.Left+w.Width-work.Right)<1 && Math.Abs(w.Top+w.Height-work.Bottom)<1,"relaunch retains user zoom and dock");
            w.FinishDrag(work,work.Left+8,work.Top+6,true);
            Check(state.Dock==DockEdge.None && Math.Abs(w.Left-work.Left-8)<1,"Shift bypasses snap");
            w.FinishDrag(work,work.Left+4,work.Top+4,false);
            w.FinishDrag(work,work.Left+50,work.Top+50,false);
            Check(state.Dock==DockEdge.None && Math.Abs(w.Left-work.Left-50)<1,"drag away to release");
            bar=RightClickTitle(w);
            menu=bar.ContextMenu.Items.Cast<MenuItem>().ToArray();
            menu[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            w.FinishDrag(work,work.Left+7,work.Top+7,false);
            Check(!state.SnapToEdges && state.Dock==DockEdge.None && Math.Abs(w.Left-work.Left-7)<1,"menu disables snap");
            w.Edit(state.Plans[0]);Layout(w);
            var draft=Visuals<TextBox>(w.root).First();draft.Text="draft";
            bar=RightClickTitle(w);
            bar.ContextMenu.Items.OfType<MenuItem>().Single(m=>(string)m.Header=="恢复默认位置").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            w.writer.Flush();saved=disk.Load();
            var corner=Note.FitWindow(work,80,double.NaN,double.NaN);
            Check(!saved.SnapToEdges && saved.DefaultCorner && saved.Zoom==80 && saved.Dock==DockEdge.None &&
                Math.Abs(w.Left-corner.Left)<1 && Math.Abs(w.Top-corner.Top)<1,"reset position keeps zoom and snap preference");
            Check(Visuals<TextBox>(w.root).First()==draft && draft.Text=="draft","position only preserves in-progress edits");
            bar.ContextMenu.Items.OfType<MenuItem>().Single(m=>(string)m.Header=="恢复默认布局").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            w.writer.Flush();
            saved=disk.Load();
            Check(!saved.SnapToEdges && saved.DefaultCorner && saved.Zoom==100 && saved.Dock==DockEdge.None &&
                Math.Abs(w.Left-home.Left)<1 && Math.Abs(w.Top-home.Top)<1,"reset layout keeps snap preference");
            Check(Visuals<TextBox>(w.root).First()==draft && draft.Text=="draft","reset layout preserves in-progress edits");
            w.Close();
            var restored=new Note(disk,saved);
            Check(!saved.SnapToEdges && Math.Abs(restored.Left-home.Left)<1 && Math.Abs(restored.Top-home.Top)<1,
                "reopen in reset position with saved toggle");
            restored.Close();
        }
        static void CheckPocket(string folder,bool live) {
            var skins=Skin.Builtins();
            Check(skins.Count==4 && skins[0].Id=="pocket" && skins[0].Style==3 && Journal.Defaults().Theme=="pocket","new pocket default and 4 templates");
            var location=Path.Combine(folder,"pocket-"+Guid.NewGuid().ToString("N"));
            var store=new CacheFolders(Path.Combine(location,"Tuckshine")).Open();
            var j=Sample();j.ThemeVersion=0;j.Theme="apricot";j.Zoom=91;
            j.DefaultCorner=false;j.X=90;j.Y=67;j.Toggle(j.Plans[1],"2026-12-30");
            store.Save(j);
            var w=new Note(store,j);
            w.writer.Flush();var saved=store.Load();
            Check(w.skin.Id=="pocket" && saved.ThemeVersion==1 && saved.Theme=="pocket" && saved.Zoom==91 &&
                saved.X==90 && saved.Y==67 && saved.Log.Count==1,"unspecified theme initializes exactly once");
            Press(w,"更换皮肤");Press(w,"经典与导入");Press(w,"应用 橘猫午后");w.Close();
            j=store.Load();w=new Note(store,j);
            Check(j.Theme=="apricot" && w.skin.Id=="apricot","selected classic skin persists after restart");
            foreach(string retained in new[]{"orbit","ink","local-theme"}) {
                var chosen=new Journal{Theme=retained};
                Check(chosen.EnsureTheme() && chosen.Theme==retained && !chosen.EnsureTheme(),"keep explicit theme "+retained);
            }
            var xml=Path.Combine(location,"ocean.xml");
            File.WriteAllText(xml,"<skin id='ocean' name='Ocean' base='3' accent='#116C82' card='#ECFCFF' hero='#ADE6FF' radius='8'/>");
            var custom=SkinFile.Read(xml);
            Check(custom.Style==3 && custom.Hero=="#ADE6FF" && custom.Radius==8,"custom XML pocket colours");
            var area=new Rect(-1600,50,1600,910);
            foreach(var side in new[]{DockEdge.Left,DockEdge.Right,DockEdge.Top,DockEdge.Bottom,
                DockEdge.Left|DockEdge.Top,DockEdge.Right|DockEdge.Bottom}) {
                var box=Note.TabBounds(area,Note.FitWindow(area,100,-1440,190,side),side);
                var edge=Note.TabSide(side);
                bool contact=edge==DockEdge.Left ? box.Left==area.Left : edge==DockEdge.Right ?
                    box.Right==area.Right : edge==DockEdge.Top ? box.Top==area.Top : box.Bottom==area.Bottom;
                Check(area.Contains(box) && contact && box.Width*box.Height==47*52,"compact icon within work area "+side);
            }
            foreach(var theme in skins.Concat(new[]{custom})) {
                w.skin=theme;w.Today();Layout(w);
                var menu=w.BuildTrayMenu();
                var title=RightClickTitle(w).ContextMenu;
                var small=w.TabButton(DockEdge.Right).ContextMenu;
                Color card=(Color)ColorConverter.ConvertFromString(theme.Card);
                Check(new[]{menu,title,small}.All(m=>((SolidColorBrush)m.Background).Color==card && m.FontFamily.Source==theme.Font),"tray, title and edge menu follow "+theme.Id);
                menu.Measure(new Size(menu.Width,510));menu.Height=menu.DesiredSize.Height;
                using(var f=File.Create(Path.Combine(folder,"tray-"+theme.Id+".png")))Note.Render(menu,f,1.5);
                var opts=menu.Items.OfType<MenuItem>().ToArray();
                Check(menu.ActualHeight>362 && menu.ActualHeight<412 && opts.Length==9 && opts.Any(x=>(string)x.Header=="恢复默认位置") && opts.Any(x=>(string)x.Header=="设置") &&
                    opts.Single(x=>(string)x.Header=="自动贴边").IsChecked &&
                    Visuals<TextBlock>(menu).Any(t=>t.Text=="打开日历") &&
                    Visuals<Image>(menu).Any(i=>i.Source==Artwork.Make(theme.Style)) &&
                    Visuals<Border>(menu).First().CornerRadius.TopLeft==theme.Radius,"visible actions, state, art, corners "+theme.Id);
            }
            w.skin=Skin.Preset(3);w.Today();
            if(live) {
                w.ShowActivated=false;w.ShowInTaskbar=false;w.Opacity=0;w.IsHitTestVisible=false;
                w.EnableTray();w.Show();Pump();
                w.Edit(j.Plans[0]);Layout(w);
                var draft=Visuals<TextBox>(w.root).First();
                draft.Text="尚未保存的书单";
                var screen=SystemParameters.WorkArea;
                for(int n=0;n<3;n++) {
                    w.FinishDrag(screen,screen.Right-w.Width-2,screen.Top+80,false);Pump();
                    var tab=w.EdgeTab;
                    Check(!w.IsVisible && tab!=null && tab.IsVisible && tab.Topmost && !tab.ShowInTaskbar &&
                        Math.Abs(tab.Left+tab.Width-screen.Right)<1,"dock folds to one real topmost icon "+n);
                    var button=(Button)tab.Content;
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump();
                    Check(w.EdgeTab==null && w.IsVisible && !w.Topmost && !tab.IsVisible &&
                        draft==Visuals<TextBox>(w.root).First() && draft.Text=="尚未保存的书单","icon click restores unsaved editing "+n);
                }
                var titleMenu=RightClickTitle(w).ContextMenu;
                titleMenu.Items.OfType<MenuItem>().Single(m=>(string)m.Header=="收为贴边图标").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Pump();
                Check(w.EdgeTab!=null && !w.IsVisible,"refold from title menu");
                w.ToTray();Pump();
                Check(!w.IsVisible && w.EdgeTab==null && w.TrayReady,"folded icon to tray");
                TrayClick(w,0x202);
                Check(w.IsVisible && draft.Text=="尚未保存的书单","native tray left callback restores hidden editor");
                TrayClick(w,0x202);
                Check(!w.IsVisible && w.TrayReady,"native tray left callback hides editor");
                w.ReleaseIdleViews();
                Check(Visuals<TextBox>(w.root).First()==draft && draft.Text=="尚未保存的书单","tray idle retains unsaved editor and original control");
                TrayClick(w,0x205);
                var menu=w.trayMenu;
                if(menu!=null)menu.Opacity=0;
                Pump();
                Check(menu!=null && menu.IsOpen && PresentationSource.FromVisual(menu)!=null &&
                    !menu.Items.OfType<MenuItem>().Single(i=>(string)i.Header=="打开日历").IsEnabled,"actual tray popup works with hidden editor");
                var show=menu.Items.OfType<MenuItem>().First();
                menu.IsOpen=false;
                show.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));Pump();
                Check(w.IsVisible && draft.Text=="尚未保存的书单","tray restore retains draft");
                if(w.trayMenu!=null) {
                    // Closed runs after the Windows popup's fade-out animation.
                    var loop=new DispatcherFrame();
                    var waited=Stopwatch.StartNew();
                    var stop=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
                    stop.Tick+=delegate {
                        if(w.trayMenu!=null && waited.ElapsedMilliseconds<1500)return;
                        stop.Stop();loop.Continue=false;
                    };
                    stop.Start();Dispatcher.PushFrame(loop);
                    Console.WriteLine("Closed event after {0}ms",waited.ElapsedMilliseconds);
                }
                Check(w.trayMenu==null,"menu released after close animation");
                w.SetZoom(83);w.CommitZoom();Pump();
                int keep=w.Percent;
                var pos=Note.FitWindow(screen,keep,double.NaN,double.NaN);
                w.FoldNote();Pump();
                var tabMenu=((Button)w.EdgeTab.Content).ContextMenu;
                tabMenu.Items.OfType<MenuItem>().Single(i=>(string)i.Header=="恢复默认位置").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));Pump();
                Check(w.IsVisible && w.EdgeTab==null && w.Percent==keep && j.DefaultCorner && j.Dock==DockEdge.None &&
                    Math.Abs(w.Left-pos.Left)<1 && Math.Abs(w.Top-pos.Top)<1 && j.SnapToEdges,"compact menu reset expands at default corner while retaining zoom");
                Check(Visuals<TextBox>(w.root).First()==draft && draft.Text=="尚未保存的书单","compact position change preserves draft");
                w.FinishDrag(screen,screen.Left+32,screen.Top+46,true);w.ToTray();Pump();
                TrayClick(w,0x205);var restoreMenu=w.trayMenu;
                if(restoreMenu!=null)restoreMenu.Opacity=0;
                Pump();
                var restorePosition=restoreMenu.Items.OfType<MenuItem>().Single(i=>(string)i.Header=="恢复默认位置");
                restoreMenu.IsOpen=false;restorePosition.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));Pump();
                Check(w.IsVisible && w.Percent==keep && j.DefaultCorner && j.Dock==DockEdge.None &&
                    Math.Abs(w.Left-pos.Left)<1 && Math.Abs(w.Top-pos.Top)<1 && j.SnapToEdges,"tray reset restores hidden note at current scale");
                Check(Visuals<TextBox>(w.root).First()==draft && draft.Text=="尚未保存的书单","tray position change preserves draft");
                w.FinishDrag(screen,screen.Left,screen.Top+30,false);Pump();
                w.FoldNote();Pump();
                w.ToggleSnap();Pump();
                Check(w.IsVisible && w.EdgeTab==null && !j.SnapToEdges && j.Dock==DockEdge.None,"disabling snap expands collapsed note");
                w.ToggleSnap();w.FinishDrag(screen,screen.Left+2,screen.Top+55,true);Pump();
                Check(w.EdgeTab==null && w.IsVisible,"Shift prevents folding");
                w.Today();Pump();
                var firstTitle=w.TitleBar;
                w.Settings();Pump();
                Check(firstTitle==w.TitleBar,"title shared across same-skin pages");
                w.Today();w.ToTray();w.RestoreNote();Pump();
                Check(firstTitle==w.TitleBar && w.planViewport!=null,"brief tray visit keeps live panel");
                w.ToTray();w.ReleaseIdleViews();Pump();
                Check(!w.IsVisible && w.TitleBar==null && w.planViewport==null && w.root.Children.Count==0,"tray idle releases home visuals");
                var pinned=j.Pinned;
                w.BuildTrayMenu().Items.OfType<MenuItem>().First(x=>(string)x.Header=="窗口置顶").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));Pump();
                Check(!w.IsVisible && j.Pinned!=pinned && w.TitleBar==null,"pin from tray while parked");
                w.CheckDayAt(DateTime.Today.AddDays(1));Pump();
                Check(w.root.Children.Count==0,"midnight does not rebuild a parked board");
                TrayClick(w,0x202);
                Check(w.IsVisible && w.TitleBar!=firstTitle && w.planViewport!=null &&
                    Visuals<Button>(w.root).Any(b=>(string)b.ToolTip==(j.Pinned?"取消置顶":"窗口置顶")),"tray restores board and pin state");
                Press(w,j.Pinned?"取消置顶":"窗口置顶");Pump();
                w.FinishDrag(screen,screen.Left,screen.Top+30,false);Pump();
                var last=w.EdgeTab;
                w.Close();Pump();
                Check(last!=null && !last.IsVisible && w.EdgeTab==null && !w.TrayReady,"exit cleans compact window and tray");
            } else w.Close();
        }
        static void CheckStorage(string folder) {
            string root=Path.Combine(folder,"storage-"+Guid.NewGuid().ToString("N"));
            var config=new CacheFolders(Path.Combine(root,"Tuckshine"));
            var fresh=config.Open();
            Check(fresh.Folder==Path.Combine(root,"Tuckshine") && Directory.Exists(fresh.Folder)
                && Directory.GetDirectories(root).Length==1 && fresh.Load().Plans.Count==0,"fresh install only creates Tuckshine");
            var picked=Sample();
            picked.Theme="iris";picked.Zoom=83;picked.Pinned=true;picked.Speed=375;
            picked.Toggle(picked.Plans[0],"2026-12-01");
            picked.Plans.Add(new Plan{Name="Book",Kind=0,Period=1,Scope="2026-12"});
            picked.Toggle(picked.Plans.Last(),"2026-12-02");
            picked.Plans.Add(new Plan{Name="Marathon",Kind=1,Period=2,Scope="2026"});
            picked.Toggle(picked.Plans.Last(),"2026-12-03");
            fresh.Save(picked);
            var loaded=config.Open().Load();
            Check(Path.GetFileName(fresh.FileName)==Store.JournalName && loaded.Plans.Count==6 &&
                loaded.Log.Count==3 && loaded.Zoom==83 && loaded.Speed==375 && loaded.Pinned,"reopen the default journal and all boards");
            Check(loaded.ReadMinutes==30 && loaded.Theme=="iris","reading and skin survive restart");
            var extra=Path.Combine(root,"external");
            var store=new Store(extra);
            store.Save(Sample());
            var primary=File.ReadAllBytes(fresh.FileName);
            Check(config.Open().Load().Log.Count==3 && store.Load().Log.Count==0,"independent cache directories");
            var destination=Path.Combine(root,"separate");
            Journal journal;
            var moved=config.Change(fresh.Folder,destination,false,true,out journal);
            Check(config.Resolve()==destination && moved.Folder==destination && journal.Log.Count==3,"change the active cache folder");
            Check(File.ReadAllBytes(moved.FileName).SequenceEqual(primary) && File.ReadAllBytes(fresh.FileName).SequenceEqual(primary),
                "copy and verify the journal without changing its source");
            journal.Zoom=94;moved.Save(journal);
            Check(config.Open().Load().Zoom==94 && fresh.Load().Zoom==83,"writes are isolated after a folder change");
            config.UseDefault();
            Check(config.Open().Load().Zoom==83 && store.Load().Log.Count==0,"restore the default cache path");
            var copy=Path.Combine(root,"restored");
            Directory.CreateDirectory(copy);
            var path=Path.Combine(copy,"journal-v"+DateTime.Today.Year+".xml");
            File.WriteAllBytes(path,primary);
            var restored=new Store(copy);
            Check(restored.FileName==path && restored.Load().Plans.Count==6,"preserve a numbered journal name on restore");
            var change=restored.Load();change.Zoom=97;restored.Save(change);
            Check(!File.Exists(Path.Combine(copy,Store.JournalName)) && new Store(copy).Load().Zoom==97,
                "save to the same journal without splitting the profile");
            File.WriteAllText(path,"<broken");
            Check(restored.Load().Zoom==83 && restored.Recovered,"recover a numbered journal from the matching backup");
            var into=Path.Combine(root,"copied");
            var selected=config.Change(copy,into,false,true,out journal);
            Check(journal.Log.Count==3 && selected.FileName==Path.Combine(into,Path.GetFileName(path)) &&
                config.Open().Load().Pinned,"folder migration preserves the journal name and preferences");
            File.WriteAllBytes(Path.Combine(copy,"journal-v"+(DateTime.Today.Year+1)+".xml"),primary);
            bool rejected=false;
            try { new Store(copy); } catch(InvalidDataException) { rejected=true; }
            Check(rejected && File.ReadAllBytes(path).SequenceEqual(primary),"never select an ambiguous journal or overwrite it");
            var invalid=new Store(Path.Combine(root,"invalid"));
            Directory.CreateDirectory(invalid.Folder);
            File.WriteAllText(invalid.FileName,"<bad");
            rejected=false;
            try { invalid.Load(); } catch(System.Xml.XmlException) { rejected=true; } catch(InvalidDataException) {rejected=true;}
            Check(rejected && File.ReadAllText(invalid.FileName)=="<bad","failed read cannot create an empty replacement");
            File.WriteAllBytes(invalid.FileName,primary);
            Check(invalid.Load().Log.Count==3,"successful retry after a repair");
        }
        [STAThread] static int Main(string[] args) {
            try { Run(args);return 0; }
            catch(Exception problem) { Console.Error.WriteLine(problem); return 1; }
        }
        static void Run(string[] args) {
            var folder=Path.GetFullPath(args[0]);
            CheckStorage(folder);
            var store=new Store(Path.Combine(folder,Guid.NewGuid().ToString("N")));
            var j=store.Load();
            Check(j.Plans.Count==0 && j.Log.Count==0 && j.ReadMinutes==0,"no built-in plans or history");
            Check(!j.ReadingStats && !new Journal().ReadingStats && !Journal.Defaults().ReadingStats,"all paths default to disabled reading statistics");
            var untracked=new Plan{Name="晨间阅读",Minutes=30,Kind=0};
            j.Plans.Add(untracked);j.Toggle(untracked,"2026-12-30");
            Check(j.Log.Count==1 && j.Log[0].SkipReading && j.ReadMinutes==0 && j.Words==0,"first reading check-in is logged without contributing to totals");
            j=Sample();
            string a="2026-12-31",b="2027-01-01";
            var p0=j.Plans[0];
            Check(j.Toggle(p0,a) && j.Find(p0,b)==null,"midnight rollover");
            store.Save(j);
            Check(store.Load().Log.Single().Minutes==30,"XML round trip");
            Check(!j.Toggle(p0,a)&& j.Log.Count==0,"undo");
            j.Toggle(p0,a);p0.Minutes=45;j.Toggle(p0,b);store.Save(j);
            Check(store.Load().Log.Sum(e=>e.Minutes)==75,"historical duration");
            Check(Store.ReadFile(store.FileName+".bak").Log.Count==1,"previous data");
            j.Plans.Remove(p0);store.Save(j);
            Check(store.Load().Log.Count==2,"retain archived records");
            Check(j.ReadMinutes==75 && j.Words==29250,"read totals");
            j.Toggle(j.Plans[0],a);
            Check(j.ReadMinutes==75,"ignore exercise");
            j.Speed=300;
            Check(j.Words==22500,"adjustable speed");
            Check(Stats.BooksRead(11700,0)=="0.33" && Stats.BooksRead(11700,1)=="0.17" && Stats.BooksRead(11700,2)=="0.09","book rounding");
            Check(Stats.BooksRead(1,1)=="<0.01" && Stats.BooksRead(0,1)=="0.00","tiny amounts");
            File.WriteAllText(store.FileName,"<corrupt>");
            Check(store.Load().Log.Count==2 && store.Recovered && Directory.GetFiles(store.Folder,"*.damaged-*").Length==1,"repair from previous valid data");
            Check(store.Load().Plans.Count==4 && !store.Recovered,"restored file reopens");
            var xml=Path.Combine(store.Folder,"example.xml");
            File.WriteAllText(xml,"<skin id='iris' name='Iris' base='1' accent='#AAFFCC'/>");
            SkinFile.Install(xml,store.Folder);
            Check(SkinFile.Load(store.Folder).Single().Accent=="#AAFFCC","external skin");
            File.WriteAllText(xml,"<skin id='iris' base='0' name='Error' ink='#abcd'/>");
            bool rejected=false;
            try { SkinFile.Install(xml,store.Folder); } catch(InvalidDataException){rejected=true;}
            Check(rejected && SkinFile.Load(store.Folder).Single().Name=="Iris","failed import retains prior skin");
            string partialFile=Path.Combine(store.Folder,"no-zoom.xml");
            File.WriteAllText(partialFile,"<Journal><Plans/><Log/><Pinned>true</Pinned><Theme>orbit</Theme><Speed>410</Speed></Journal>");
            var previous=Store.ReadFile(partialFile);
            Check(previous.Zoom==100 && previous.Speed==410 && previous.Pinned && previous.Theme=="orbit","default zoom when no value was saved");
            var example=Sample();
            System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
            var app=new System.Windows.Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var win=new Note(store,example);
            Layout(win);
            Check(win.Title.StartsWith("兜晴 Tuckshine") && Brand.Version=="1.0.0","bilingual name and release version");
            Check(((Window)win).Icon!=null && Brand.Logo.PixelWidth==128 && Brand.Logo.IsFrozen,"embedded pocket logo loaded and cached");
            Check(Visuals<Image>(win.root).Any(img=>img.Source==Brand.Logo),"title logo");
            var label=Visuals<TextBlock>(win.root).Single(t=>t.Text==Brand.English);
            Check(label.ActualWidth>0 && label.ActualHeight>0 && label.Margin.Left+label.ActualWidth<=110,"wordmark stays clear of zoom controls");
            Check(win.ShareText().StartsWith("兜晴 Tuckshine  ·  "),"brand on copied and exported text");
            var print=win.Card();
            Check(Visuals<Image>(print).Any(img=>img.Source==Brand.Logo) && Visuals<TextBlock>(print).Any(t=>t.Text==Brand.Full),"brand and artwork on share card");
            Func<Journal> reopen=delegate {win.writer.Flush();return store.Load();};
            bool live=args.Contains("--live");
            if(live) {
                win.ShowActivated=false;win.ShowInTaskbar=false;win.Opacity=0;win.IsHitTestVisible=false;
                win.Show();Pump();
                Check(win.IsLoaded && win.IsVisible && PresentationSource.FromVisual(win)!=null,"WPF window with HWND");
            }
            Action<string> capture=delegate(string name) {
                using(var f=File.Create(Path.Combine(folder,name+".png"))) Note.Render(win.root,f,1.5);
            };
            capture("welcome");
            example.Toggle(example.Plans[0],Journal.Day(DateTime.Today));
            example.Toggle(example.Plans[2],Journal.Day(DateTime.Today));
            win.Today();
            Check(win.ShareText().Contains("11,700")&&win.ShareText().Contains("2 / 4"),"text sharing");
            for(int k=0;k<4;k++) {
                win.skin=Skin.Preset(k); win.Today();capture("home"+k);
                using(var f=File.Create(Path.Combine(folder,"card"+k+".png"))) Note.Render(win.Card(),f,2.5);
                Check(new FileInfo(Path.Combine(folder,"card"+k+".png")).Length>4000,"render theme "+k);
            }
            win.skin=Skin.Preset(3);win.Today();
            CheckScaling(win,example,folder,live);
            Check(reopen().Zoom==Math.Min(75,Note.ZoomLimit(SystemParameters.WorkArea)),"persist committed zoom");
            win.SetZoom(100,true);
            win.Skins();capture("skins");
            if(live && StyleLibrary.Count==366) {
                var art=(System.Collections.IDictionary)typeof(StyleLibrary)
                    .GetField("Paintings",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)
                    .GetValue(null);
                for(int n=0;n<9;n++)Pump();
                Check(Enumerable.Range(7,6).All(x=>art.Contains(x)) && art.Count<=18,"idle prefetch for adjacent page");
                Press(win,"下一页");Press(win,"下一页");
                var query=Visuals<TextBox>(win.root).Single();
                query.Text="366";Layout(win);
                for(int n=0;n<10;n++)Pump();
                Check(art.Contains(366) && !art.Contains(24) && art.Count<=18,"search cancels earlier queued artwork");
                query.Text=StyleLibrary.Collection(348);Layout(win);
                win.Today();for(int n=0;n<10;n++)Pump();
                Check(!art.Contains(360),"leaving the browser cancels adjacent artwork");
                var clock=(DispatcherTimer)typeof(Note).GetField("midnight",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(win);
                Check(clock.IsEnabled && clock.Interval<=TimeSpan.FromMinutes(5),"day boundary check armed on native window");
                Press(win,"设置");ToggleReading(win,true);win.Today();Layout(win);
                Check(!reopen().ReadingStats && win.planViewport.Height==354 && !win.ShareText().Contains("11,700"),
                    "real settings switch hides daily and shared totals");
                Press(win,"成长记录");ToggleReading(win,false);win.Today();Layout(win);
                Check(reopen().ReadingStats && win.planViewport.Height==244 && win.ShareText().Contains("11,700"),
                    "real history switch restores reading summary");
                Press(win,"更换皮肤");Press(win,"每日随机风格");
                int firstStyle=win.skin.Design;
                Check(firstStyle>0 && reopen().DailyStyle,"native gallery immediately changes from classic to a random skin");
                Press(win,"设置");Press(win,"每日随机风格");
                var selected=win.skin;
                var afterRandom=reopen();
                Check(selected.Design!=firstStyle && afterRandom.DailyStyle && afterRandom.Theme==selected.Id &&
                    new StyleCycle(afterRandom.StyleSeed).Index(DateTime.Today,afterRandom.StyleOffset)+1==selected.Design,
                    "native settings draws a different skin and persists today's choice");
                Press(win,"更换皮肤");Press(win,"固定当前");
                Check(!reopen().DailyStyle && win.skin.Id==selected.Id,"native fix action keeps the visible skin");
                Press(win,"更换皮肤");Press(win,"每日随机风格");
                Check(win.skin.Id!=selected.Id && reopen().DailyStyle,"native reroll after fixing changes again");
                Press(win,"更换皮肤");Press(win,"经典与导入");Press(win,"应用 晴空口袋");
                Check(!reopen().DailyStyle && win.skin.Id=="pocket","native classic selection stops random mode");
            }
            win.Edit(example.Plans[0]);capture("edit");
            win.History();capture("summary");
            win.Share();capture("share");
            win.withReading=false;
            Check(!win.ShareText().Contains("11,700")&&win.Card().Height==447,"hide totals in image and text");
            win.withReading=true;win.Today();
            Press(win,"取消完成 阅读");
            Check(example.ReadMinutes==0 && reopen().ReadMinutes==0,"undo via actual button");
            Press(win,"完成 阅读");
            Check(reopen().ReadMinutes==30,"check via actual button");
            Press(win,"完成 健身");Press(win,"完成 学习英语");
            if(live) {
                var wait=new DispatcherFrame();var clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
                clock.Tick+=delegate{clock.Stop();wait.Continue=false;};clock.Start();Dispatcher.PushFrame(wait);
            }
            Check(Visuals<TextBlock>(win.root).Any(t=>t.Text==Stats.Cheer(3,true)),"congratulations on full day");
            capture("all");
            Press(win,"编辑 阅读");
            var fields=Visuals<TextBox>(win.root).ToArray();
            fields[0].Text="夜跑";fields[1].Text="45";Press(win,"选择类别");Press(win,"类别 健身");Press(win,"保存计划");
            Check(reopen().Plans[0].Minutes==45 && store.Load().Log.First().Minutes==30 && win.ShareText().Contains("阅读"),"edit keeps checked snapshot");
            Press(win,"成长记录");
            Check(Visuals<TextBlock>(win.root).Any(t=>t.Text=="阅读（原类别）"),"old category grouped separately");
            var speed=Visuals<TextBox>(win.root).Single();speed.Text="420";Press(win,"更新");
            Check(example.Words==12600,"update speed through UI");
            Press(win,"返回今天  Esc");Press(win,"添加计划");
            fields=Visuals<TextBox>(win.root).ToArray();fields[0].Text="睡前读书";fields[1].Text="0";Press(win,"保存计划");
            Check(example.Plans.Count==4,"zero minutes rejected");
            fields[1].Text="20";Press(win,"选择类别");Press(win,"类别 阅读");Press(win,"保存计划");Press(win,"完成 睡前读书");
            Check(reopen().Plans.Count==5 && store.Load().ReadMinutes==50,"scrolling list and second reading plan");
            Press(win,"更换皮肤");Press(win,"经典与导入");Press(win,"应用 Iris");
            Check(win.skin.Id=="iris" && reopen().Theme=="iris","choose imported skin");
            Press(win,"更换皮肤");Press(win,"经典与导入");Press(win,"应用 橘猫午后");
            Check(win.skin.Id=="apricot","manually restore previous skin");
            var last=example.Plans.Last();var now=DateTime.Today;
            for(int k=1;k<=1000;k++) foreach(var p in example.Plans.Take(4))example.Toggle(p,Journal.Day(now.AddDays(-k)));
            win.Today();Layout(win);
            var sample=Locate(win,"取消完成 睡前读书");
            var timings=new List<double>();
            for(int k=0;k<22;k++) {
                var timer=Stopwatch.StartNew();sample.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));win.root.UpdateLayout();
                timer.Stop();if(k>=2)timings.Add(timer.Elapsed.TotalMilliseconds);
                if(live) Pump();
            }
            timings.Sort();
            Console.WriteLine("WORKLOAD "+example.Log.Count+" records / 20 clicks / handler + layout only, ms: median="+timings[10].ToString("0.00")+" p95="+timings[18].ToString("0.00"));
            Check(reopen().Log.Count==4005,"4005 check-ins on disk");
            win.History();capture("long-summary");
            win.Today();capture("long-list");
            Press(win,"取消完成 睡前读书");
            win.SetZoom(81);
            int current=win.Percent;
            win.Close();
            var saved=store.Load();
            Check(saved.Zoom==current,"flush latest zoom on immediate exit");
            var next=new Note(store,saved);
            Check(next.Percent==current && saved.Plans.Count==5 && saved.Theme=="apricot","reopen with previous scale and data");
            next.Close();
            Check(store.Load().Log.Count==4004,"finish pending writes on close");
            string blocker=Path.Combine(store.Folder,"not-a-dir");
            File.WriteAllText(blocker,"test");
            var sampleJournal=Sample();
            var worker=new Writer(new Store(blocker),sampleJournal,delegate{});
            sampleJournal.Toggle(sampleJournal.Plans[0],a);
            worker.Queue(sampleJournal);worker.Flush();
            Check(worker.RollBackIfFailed(ref sampleJournal)!=null && sampleJournal.Log.Count==0,"save error rolls back to last good state");
            CheckBoards(folder,live);
            CheckWindowLayout(folder,live);
            CheckPocket(folder,live);
            CheckAlmanac(folder);
            CheckPreparedStyle(folder,live);
            app.Shutdown();
            Console.WriteLine("TOTAL "+passed);
        }
        static StyleLibrary.Preview AwaitPreview(Note w) {
            var p=w.PendingStyle;
            if(p==null || !System.Threading.SpinWait.SpinUntil(()=>p.Finished,8000))
                throw new Exception("no background style");
            return p;
        }
        static void CheckPreparedStyle(string folder,bool live) {
            var root=Path.Combine(folder,"prepare-"+Guid.NewGuid().ToString("N"));
            var paths=new CacheFolders(Path.Combine(root,"one"));
            var store=paths.Open();
            var j=Sample();store.Save(j);
            var w=new Note(store,j,paths);
            if(live){w.ShowActivated=false;w.ShowInTaskbar=false;w.Opacity=0;w.IsHitTestVisible=false;w.Show();Pump();}
            var home=w.TitleBar;
            var seed=j.StyleSeed;var offset=j.StyleOffset;var theme=j.Theme;
            var date=DateTime.Today;
            StyleLibrary.ReleasePictures();
            w.Settings();Layout(w);
            var path=Visuals<TextBox>(w.root).First(t=>t.IsReadOnly);
            path.SelectAll();
            Check(path.SelectedText==store.Folder && path.Focusable,"cache location remains selectable");
            w.writer.Flush();
            Check(!j.DailyStyle && !store.Load().DailyStyle && j.StyleSeed==seed && j.StyleOffset==offset && j.Theme==theme,
                "opening settings consumes no style and preserves journal");
            Check(home==w.TitleBar && Visuals<Button>(w.root).Count(b=>(b.ToolTip as string)=="更换皮肤" && b.Visibility==Visibility.Visible)==1,
                "shared chrome and a single visible gallery action");
            if(live) {
                var preview=AwaitPreview(w);
                Check(preview.Matches(date,j,0) && !preview.Matches(date.AddDays(1),j,0) &&
                      !preview.Matches(date,j,1),"preview checks day and current design");
                var f=typeof(StyleLibrary.Preview).GetField("picture",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                var image=(DrawingImage)f.GetValue(preview);
                Check(image!=null && image.IsFrozen && preview.Cycle!=null,"worker prepares a frozen illustration");
                w.Settings();Layout(w);
                Check(preview==w.PendingStyle,"reopening the same page reuses its candidate");
                Press(w,"每日随机风格");w.writer.Flush();
                Check(w.PendingStyle==null && w.skin.Design>0 && j.StyleSeed==preview.Cycle.Seed &&
                      StyleLibrary.Art(w.skin)==image && store.Load().Theme==w.skin.Id,"click adopts the worker result and saves once");
                w.Settings();var stale=AwaitPreview(w);
                j.StyleOffset=(j.StyleOffset+31)%366;
                int expected=stale.Cycle.NextOffset(date,j.StyleSeed,j.StyleOffset,w.skin.Design);
                Check(!stale.Matches(date,j,w.skin.Design),"a changed offset invalidates a prepared drawing");
                Press(w,"每日随机风格");w.writer.Flush();
                Check(j.StyleOffset==expected && w.skin.Design==stale.Cycle.Index(date,expected)+1,"mismatched draw recomputed on click");
                w.Settings();var previous=w.PendingStyle;
                var next=Path.Combine(root,"two");Directory.CreateDirectory(next);
                w.ApplyFolder(next,false,false,null);
                var now=AwaitPreview(w);var fresh=paths.Open().Load();
                Check(previous!=now && fresh.StyleSeed==0 && !fresh.DailyStyle && fresh.Plans.Count==0 && store.Load().Plans.Count==4,
                    "switching cache folder isolates previews and journals");
                Press(w,"每日随机风格");w.writer.Flush();fresh=paths.Open().Load();
                Check(fresh.StyleSeed==now.Cycle.Seed && fresh.Plans.Count==0 && fresh.DailyStyle && store.Load().StyleSeed==j.StyleSeed,
                    "only the selected profile receives a draw");
            } else {
                Check(w.PendingStyle==null,"unshown page queues no speculative work");
                Press(w,"每日随机风格");w.writer.Flush();
                Check(w.skin.Design!=0 && j.DailyStyle && store.Load().Theme==w.skin.Id,"immediate click works without a preview");
            }
            w.Close();Pump();
        }
        static void CheckAlmanac(string folder) {
            var journal=Sample();
            journal.Toggle(journal.Plans[0],"2026-03-20");
            journal.Toggle(journal.Plans[1],"2026-03-20");
            journal.Toggle(journal.Plans[2],"2026-03-20");
            var win=new Note(new Store(Path.Combine(folder,"calendar-"+Guid.NewGuid().ToString("N"))),journal);
            Func<string,Button> cell=delegate(string key) {
                Layout(win);
                return Visuals<Button>(win.root).Single(b=>(b.ToolTip as string??"").StartsWith(key+"  "));
            };
            Func<string,bool> label=delegate(string s) {
                Layout(win);
                return Visuals<TextBlock>(win.root).Any(t=>t.Text==s);
            };
            Action<string> capture=delegate(string name) {
                using(var f=File.Create(Path.Combine(folder,"almanac-"+name+".png")))Note.Render(win.root,f,1.5);
            };
            win.OpenCalendar(new DateTime(2026,3,2));
            var dual=cell("2026-03-20");
            var tip=(string)dual.ToolTip;
            Check(tip.Contains("二月初二") && tip.Contains("龙抬头") && tip.Contains("春分") && tip.Contains("3 项打卡")
                && System.Windows.Automation.AutomationProperties.GetName(dual)==tip,"both events, lunar date and check-ins are accessible");
            Press(win,tip);
            Check(label("龙抬头") && label("春分") && label("3 项") && label("阅读") && label("农历 丙午马年 二月初二"),"coincident festival, term and history");
            capture("march");
            Press(win,(string)cell("2026-03-21").ToolTip);
            Check(!label("春分") && !label("3 项") && label("农历 丙午马年 二月初三"),"selecting an ordinary day clears event details");
            Press(win,(string)cell("2026-03-05").ToolTip);
            Check(label("惊蛰") && label("农历 丙午马年 正月十七"),"solar term detail");
            Press(win,"上个月");
            Press(win,(string)cell("2026-02-17").ToolTip);
            Check(label("春节") && label("除夕") && label("立春") && label("农历 丙午马年 正月初一"),"Spring Festival and New Year's Eve on month grid");
            capture("spring");
            win.OpenCalendar(new DateTime(2030,4,5));
            Check(label("上巳节 · 清明节") && label("清明"),"two festivals and one term");
            capture("qingming");
            win.OpenCalendar(new DateTime(1901,1,1));
            Check(!Locate(win,"上个月").IsEnabled && label("农历 庚子鼠年 冬月十一") && label("腊八节"),"January 1901 fully populated");
            win.OpenCalendar(new DateTime(2100,12,31));
            Check(!Locate(win,"下个月").IsEnabled && label("冬至"),"last supported month");
            foreach(var theme in Skin.Builtins()) {
                win.skin=theme;
                win.OpenCalendar(new DateTime(2026,3,20));Layout(win);
                var festival=Visuals<TextBlock>(cell("2026-03-03")).Single(t=>t.Text=="元宵节");
                var term=Visuals<TextBlock>(cell("2026-03-05")).Single(t=>t.Text=="惊蛰");
                var chosen=Visuals<TextBlock>(cell("2026-03-20")).Single(t=>t.Text=="龙抬头");
                Check(((SolidColorBrush)festival.Foreground).Color==(Color)ColorConverter.ConvertFromString(theme.Accent) &&
                    ((SolidColorBrush)term.Foreground).Color==(Color)ColorConverter.ConvertFromString(theme.Good) &&
                    ((SolidColorBrush)chosen.Foreground).Color==(Color)ColorConverter.ConvertFromString(theme.OnAccent),
                    "festival, term, selection colors "+theme.Id);
                capture(theme.Id);
            }
            Check(journal.Log.Count==3 && journal.ReadMinutes==30,"browsing dates preserves check-ins");
            win.Close();
        }
    }
}
