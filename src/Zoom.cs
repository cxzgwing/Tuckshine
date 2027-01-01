using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tuckshine {
    internal partial class Note {
        internal const int MinZoom=60, MaxZoom=200;
        // The design canvas and export resolution are unchanged. 100% now
        // maps to the previous 80% for all screen, pointer and resize maths.
        internal const double DefaultScale=.8;
        const double BaseW=392*DefaultScale, BaseH=626*DefaultScale;
        internal const double CornerInset=16;
        internal int Percent {get; private set;}
        int limit, wheelRest;
        TextBlock percentLabel;
        Button minus,plus;
        readonly DispatcherTimer saveZoom=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};
        HwndSource hwnd;
        bool refreshQueued;

        // Window coordinates are WPF system-DPI units. Win32 monitor bounds are device pixels.
        [StructLayout(LayoutKind.Sequential)] struct NativeRect {public int L,T,R,B;}
        [StructLayout(LayoutKind.Sequential)] struct MonitorInfo {
            public int Size;
            public NativeRect Monitor,Work;
            public int Flags;
        }
        [DllImport("user32.dll")] static extern IntPtr MonitorFromRect(ref NativeRect rect,int flags);
        [DllImport("user32.dll",CharSet=CharSet.Auto)] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int metric);

        static bool Finite(double n) {return !double.IsNaN(n) && !double.IsInfinity(n) && Math.Abs(n)<1000000;}
        double DeviceScale {
            get {
                if(hwnd!=null && !hwnd.IsDisposed && hwnd.CompositionTarget!=null)
                    return hwnd.CompositionTarget.TransformToDevice.M11;
                return GetSystemMetrics(0)/SystemParameters.PrimaryScreenWidth;
            }
        }
        Rect WorkArea(double x,double y,double w,double h) {
            if(!Finite(x)||!Finite(y))return SystemParameters.WorkArea;
            double dpi=DeviceScale;
            if(!(dpi>0)) return SystemParameters.WorkArea;
            var r=new NativeRect{L=(int)Math.Round(x*dpi),T=(int)Math.Round(y*dpi),R=(int)Math.Round((x+w)*dpi),B=(int)Math.Round((y+h)*dpi)};
            var info=new MonitorInfo{Size=Marshal.SizeOf(typeof(MonitorInfo))};
            if(!GetMonitorInfo(MonitorFromRect(ref r,2),ref info))return SystemParameters.WorkArea;
            var b=info.Work;
            return new Rect(b.L/dpi,b.T/dpi,(b.R-b.L)/dpi,(b.B-b.T)/dpi);
        }
        internal static int ZoomLimit(Rect area) {
            double fit=Math.Min((area.Width-8)/BaseW,(area.Height-8)/BaseH);
            return Math.Max(1,Math.Min(MaxZoom,(int)Math.Floor(fit*100+1e-7)));
        }
        internal static Rect FitWindow(Rect area,int percent,double x,double y,DockEdge dock=DockEdge.None) {
            var factor=Math.Min(ZoomLimit(area),Math.Max(MinZoom,percent))*.01;
            double w=factor*BaseW,h=factor*BaseH;
            if(!Finite(x))x=area.Right-w-Math.Min(CornerInset,(area.Width-w)/2);
            if(!Finite(y))y=area.Top+Math.Min(CornerInset,(area.Height-h)/2);
            if((dock & DockEdge.Left)!=0)x=area.Left;
            else if((dock & DockEdge.Right)!=0)x=area.Right-w;
            if((dock & DockEdge.Top)!=0)y=area.Top;
            else if((dock & DockEdge.Bottom)!=0)y=area.Bottom-h;
            return new Rect(Math.Max(area.Left,Math.Min(area.Right-w,x)),Math.Max(area.Top,Math.Min(area.Bottom-h,y)),w,h);
        }
        void SetupZoom() {
            bool initialized=j.EnsureLayout();
            initialized|=j.EnsureTheme();
            double zoom=Math.Max(MinZoom,Math.Min(MaxZoom,j.Zoom))*.01;
            ApplySavedLayout(WorkArea(j.X,j.Y,BaseW*zoom,BaseH*zoom));
            if(initialized)Save();
            saveZoom.Tick+=delegate {CommitZoom();};
            SourceInitialized+=delegate {
                hwnd=PresentationSource.FromVisual(this) as HwndSource;
                if(hwnd!=null)hwnd.AddHook(WatchScreen);
            };
            Closed+=delegate {saveZoom.Stop();if(hwnd!=null&&!hwnd.IsDisposed) hwnd.RemoveHook(WatchScreen);hwnd=null;};
            PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e) {
                if(Keyboard.Modifiers==ModifierKeys.Control){WheelZoom(e.Delta,e.GetPosition(root));e.Handled=true;}
            };
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(KeyZoom(e.Key,Keyboard.Modifiers))e.Handled=true;
            };
            StateChanged+=delegate {if(WindowState==WindowState.Normal)Refit();};
        }
        IntPtr WatchScreen(IntPtr handle,int msg,IntPtr wp,IntPtr lp,ref bool handled) {
            if(msg==0x1E || (msg==0x218 && (wp.ToInt32()==18 || wp.ToInt32()==7))) {
                Dispatcher.BeginInvoke(new Action(delegate{if(!Dispatcher.HasShutdownStarted){CheckDay();Schedule();}}));
            }
            if(msg==0x0216 && lp!=IntPtr.Zero && SnapMovingRect(lp)) {
                handled=true;return new IntPtr(1); // WM_MOVING
            }
            if((msg==0x7e || msg==0x1a || msg==0x2e0) && !refreshQueued) {
                refreshQueued=true;
                Dispatcher.BeginInvoke(new Action(delegate{
                    refreshQueued=false;
                    if(IsLoaded || EdgeTab!=null) {Refit();PositionTab();}
                }));
            }
            return IntPtr.Zero;
        }
        void Place(int requested,Rect area,double x,double y) {
            limit=ZoomLimit(area);
            Percent=Math.Min(limit,Math.Max(MinZoom,requested));
            var rect=FitWindow(area,Percent,x,y,j.SnapToEdges?j.Dock:DockEdge.None);
            Left=rect.Left;Top=rect.Top;Width=rect.Width;Height=rect.Height;
            UpdateButtons();
        }
        void ApplySavedLayout(Rect area) {
            Place(j.Zoom,area,j.DefaultCorner?double.NaN:j.X,j.DefaultCorner?double.NaN:j.Y);
        }
        void Refit() {
            if(WindowState==WindowState.Normal)ApplySavedLayout(WorkArea(Left,Top,Width,Height));
        }
        internal void SetZoom(int requested,bool reset=false,Point? anchor=null) {
            if(WindowState!=WindowState.Normal)return;
            Rect area=WorkArea(Left,Top,Width,Height);
            int before=Percent;
            // Keep the same point beneath the pointer on repeated wheel or toolbar steps.
            int target=Math.Min(ZoomLimit(area),Math.Max(MinZoom,requested));
            double delta=(before-target)*DefaultScale/100.0;
            Point pivot=anchor??new Point();
            Place(requested,area,Left+delta*pivot.X,Top+delta*pivot.Y);
            int pref=reset?100:Percent;
            if(before==Percent && (!reset||j.Zoom==pref))return;
            j.Zoom=pref;
            j.DefaultCorner=false;
            j.X=Left;j.Y=Top;
            saveZoom.Stop();saveZoom.Start();
        }
        internal void CommitZoom() {
            if(!saveZoom.IsEnabled)return;
            saveZoom.Stop();Save();
        }
        internal bool KeyZoom(Key key,ModifierKeys mods) {
            if(mods!=ModifierKeys.Control && mods!=(ModifierKeys.Control|ModifierKeys.Shift))return false;
            switch(key) {
                case Key.OemPlus: case Key.Add: SetZoom(Percent+10);break;
                case Key.OemMinus: case Key.Subtract:SetZoom(Percent-10);break;
                case Key.D0:case Key.NumPad0:SetZoom(100,true);break;
                default:return false;
            }
            return true;
        }
        internal void WheelZoom(int delta,Point? anchor=null) {
            if(Math.Sign(wheelRest)!=Math.Sign(delta))wheelRest=0;
            wheelRest+=delta;
            int steps=wheelRest/120;
            wheelRest%=120;
            if(steps!=0)SetZoom(Percent+steps*10,false,anchor);
        }
        void UpdateButtons() {
            if(percentLabel==null)return;
            percentLabel.Text=Percent+"%";
            minus.IsEnabled=Percent>MinZoom;
            plus.IsEnabled=Percent<limit;
            minus.Opacity=minus.IsEnabled?1:.38;
            plus.Opacity=plus.IsEnabled?1:.38;
            plus.ToolTip=plus.IsEnabled?"放大  Ctrl + 加号":(limit<MaxZoom?"已适配当前屏幕高度或宽度":"已达最大比例");
            minus.ToolTip=minus.IsEnabled?"缩小  Ctrl + 减号":"已达最小比例";
        }
        void ZoomControls(Grid drag) {
            var strip=At(drag,Frame(102,28),110,6);
            strip.Children.Add(Box(skin.Card,Math.Min(12,skin.Radius),null,skin.Line));
            percentLabel=T("",12,skin.Ink,true);
            percentLabel.FontFamily=TypefaceFor("Segoe UI");
            percentLabel.HorizontalAlignment=HorizontalAlignment.Center;
            minus=At(strip,Btn(Icon("min",skin.Muted,15,2.1),"缩小  Ctrl + 减号",delegate{SetZoom(Percent-10,false,new Point(128,26));},null,8),1,1,30,26);
            var reset=At(strip,Btn(percentLabel,"恢复默认大小  Ctrl + 0",delegate{SetZoom(100,true,new Point(161,26));},null,5),30,1,42,26);
            plus=At(strip,Btn(Icon("plus",skin.Muted,15,2.1),"放大  Ctrl + 加号",delegate{SetZoom(Percent+10,false,new Point(197,26));},null,8),71,1,30,26);
            minus.Focusable=plus.Focusable=reset.Focusable=false;
            ToolTipService.SetShowOnDisabled(plus,true);
            ToolTipService.SetShowOnDisabled(minus,true);
            strip.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){e.Handled=true;};
            UpdateButtons();
        }
        internal static int DragPercent(int start,double dx,double dy) {
            // Follow whichever edge the user is moving more, in relative coordinates.
            double x=dx/BaseW,y=dy/BaseH;
            return start+(int)Math.Round(100*(Math.Abs(x)>Math.Abs(y)?x:y),MidpointRounding.AwayFromZero);
        }
        void ResizeGrip() {
            var grip=At(root,new Grid{Background=Brushes.Transparent,Cursor=Cursors.SizeNWSE,ToolTip="拖动缩放  ·  Ctrl + 滚轮"},373,606,19,20);
            var mark=new System.Windows.Shapes.Path{Data=Geometry.Parse("M3 14 L13 4 M8 14 L13 9"),Stroke=B(skin.Muted),StrokeThickness=1.6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Opacity=.65};
            grip.Children.Add(mark);
            Point initial=new Point();
            int origin=100;
            double fromX=0,fromY=0;
            grip.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                e.Handled=true;
                initial=e.GetPosition(this);fromX=Left;fromY=Top;origin=Percent;
                grip.CaptureMouse();
            };
            grip.MouseMove+=delegate(object sender,MouseEventArgs e) {
                if(!grip.IsMouseCaptured)return;
                if(e.LeftButton!=MouseButtonState.Pressed){grip.ReleaseMouseCapture();return;}
                Point p=e.GetPosition(this);
                int amount=DragPercent(origin,p.X-initial.X+Left-fromX,p.Y-initial.Y+Top-fromY);
                if(amount!=Percent)SetZoom(amount);
                e.Handled=true;
            };
            grip.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e) {
                if(grip.IsMouseCaptured){e.Handled=true;grip.ReleaseMouseCapture();}
            };
            grip.LostMouseCapture+=delegate { CommitZoom(); };
        }
    }
}
