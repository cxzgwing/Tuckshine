using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Tuckshine {
    internal partial class Note {
        internal ContextMenu trayMenu;
        bool trayClosed;

        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindow(string className,string title);
        [DllImport("user32.dll")]
        static extern bool IsWindowEnabled(IntPtr handle);

        internal bool TrayReady {
            get { return !trayClosed && iconRegistered && FindWindow("Shell_TrayWnd",null)!=IntPtr.Zero; }
        }
        bool TrayInteractive() {
            if(trayClosed || Dispatcher.HasShutdownStarted)return false;
            var handle=new WindowInteropHelper(this).Handle;
            return handle==IntPtr.Zero || IsWindowEnabled(handle);
        }
        // Let the native menu finish dispatching before closing or focusing WPF.
        void PostTrayAction(Action action) {
            if(trayClosed || Dispatcher.HasShutdownStarted)return;
            Dispatcher.BeginInvoke(new Action(delegate {if(TrayInteractive())action();}));
        }
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr handle);
        internal ContextMenu BuildTrayMenu() {
            var menu=new ContextMenu{Placement=PlacementMode.MousePoint,StaysOpen=false};
            Func<string,Action,MenuItem> add=delegate(string label,Action command) {
                var item=new MenuItem{Header=label};
                item.Click+=delegate {PostTrayAction(command);};
                menu.Items.Add(item);return item;
            };
            add("显示兜晴",RestoreNote);
            add("收至托盘",ToTray).IsEnabled=EdgeTab!=null || (IsVisible && WindowState!=WindowState.Minimized);
            menu.Items.Add(new Separator());
            add("打开日历",delegate {RestoreNote();if(home)OpenCalendar(DateTime.Today);}).IsEnabled=home;
            add("设置",delegate {RestoreNote();if(home)Settings();}).IsEnabled=home;
            var pin=add("窗口置顶",TogglePinned);
            pin.IsCheckable=true;pin.IsChecked=Topmost;
            var snap=add("自动贴边",ToggleSnap);
            snap.IsCheckable=true;snap.IsChecked=j.SnapToEdges;
            add("恢复默认位置",delegate {RestoreNote();ResetPosition();}).ToolTip=PositionHint;
            add("恢复默认布局",delegate {RestoreNote();ResetLayout();}).ToolTip="同时恢复默认缩放和位置";
            menu.Items.Add(new Separator());
            add("退出兜晴",Close);
            ThemeMenu(menu,true);
            return menu;
        }
        internal void ShowTrayMenu() {
            if(!TrayInteractive())return;
            if(trayMenu!=null)trayMenu.IsOpen=false;
            var menu=BuildTrayMenu();
            trayMenu=menu;
            menu.Opened+=delegate {
                // Let the popup handle focus and outside clicks even while the note is hidden.
                var source=PresentationSource.FromVisual(menu) as HwndSource;
                if(source!=null && ShowActivated)SetForegroundWindow(source.Handle);
            };
            menu.Closed+=delegate {if(trayMenu==menu)trayMenu=null;};
            menu.IsOpen=true;
        }
        internal void EnableTray() {
            if(traySource!=null || trayClosed)return;
            Closed+=delegate {trayClosed=true; DisposeTray();};
            try {
                AttachNativeTray();
                StateChanged+=delegate {
                    if(WindowState==WindowState.Minimized && TrayReady)
                        PostTrayAction(delegate {if(WindowState==WindowState.Minimized)ToTray();});
                };
            } catch(Exception) {
                // Shell integration is optional. Keep the normal taskbar usable.
                DisposeTray();
            }
        }
        // A short visit to the tray should be instant. Only a plan board can
        // be reconstructed without losing an edit, selection or page state.
        DispatcherTimer trayIdle;
        bool parkedHome;
        void ScheduleTrayIdle() {
            if(trayIdle==null) {
                trayIdle=new DispatcherTimer(DispatcherPriority.ApplicationIdle) {Interval=TimeSpan.FromSeconds(2)};
                trayIdle.Tick+=delegate {ReleaseIdleViews();};
            }
            trayIdle.Stop();trayIdle.Start();
        }
        internal void ReleaseIdleViews() {
            if(trayIdle!=null)trayIdle.Stop();
            if(IsVisible || EdgeTab!=null || trayClosed || parkedHome || !TrayReady)return;
            if(skin.Design>0 || skinPageTicket!=0 || daily!=null || preview!=null)
                StyleLibrary.ReleasePictures();
            preview=null;
            glyphs.Clear();brushes.Clear();
            if(!home)return;
            parkedHome=true;
            Dismiss();
            if(planMotion!=null)planMotion.Stop();
            planMotion=null;planViewport=null;
            if(TitleBar!=null && TitleBar.ContextMenu!=null)TitleBar.ContextMenu.IsOpen=false;
            System.Windows.Input.FocusManager.SetFocusedElement(this,null);
            root.Children.Clear();
            body=TitleBar=null;boardHeader=null;pluginBand=null;
            pin=styleButton=settingsButton=minus=plus=null;percentLabel=null;
            titleStyle=null;tools=null;
        }
        internal void ToTray() {
            if(!TrayInteractive())return;
            if(EdgeTab!=null) {
                if(TrayReady){DismissTab();ScheduleTrayIdle();}
                else RestoreNote();
                return;
            }
            if(!IsVisible)return;
            if(!TrayReady){WindowState=WindowState.Minimized;return;}
            Hide();ScheduleTrayIdle();
        }
        internal void RestoreNote() {
            if(!TrayInteractive())return;
            if(trayIdle!=null)trayIdle.Stop();
            if(parkedHome){CheckDay();Today();}
            bool folded=EdgeTab!=null;
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            if(folded)Refit();
            if(!IsVisible)Show();
            if(folded) {
                DismissTab();
                Animate(root,OpacityProperty,.75,1,135);
            }
            if(ShowActivated)Activate();
        }
        void DisposeTray() {
            if(trayIdle!=null)trayIdle.Stop();
            DetachNativeTray();
            if(trayMenu!=null){trayMenu.IsOpen=false;trayMenu=null;}
        }
    }
}
