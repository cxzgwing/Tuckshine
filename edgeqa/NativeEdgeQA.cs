using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Screen=System.Windows.Forms.Screen;

namespace Tuckshine {
    // Send test rectangles only to the transparent test Note created below.
    // No desktop mouse/keyboard input is generated, and no user journal is opened.
    internal static class NativeEdgeQA {
        [StructLayout(LayoutKind.Sequential)]
        struct Box {
            public int Left,Top,Right,Bottom;
            public Box(int x,int y,int w,int h){Left=x;Top=y;Right=x+w;Bottom=y+h;}
            public int Width{get{return Right-Left;}}
            public int Height{get{return Bottom-Top;}}
            public override string ToString(){return String.Format("({0},{1}) {2}x{3}",Left,Top,Width,Height);}
        }
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool GetWindowRect(IntPtr hwnd,out Box rect);
        [DllImport("user32.dll",EntryPoint="SendMessageW")]
        static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wParam,ref Box rect);
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint processId);
        const int WM_MOVING=0x0216;
        static int passed,failed;
        static IntPtr window;
        static void Test(bool ok,string label) {
            if(ok)passed++;else failed++;
            Console.WriteLine((ok?"PASS ":"FAIL ")+label);
        }
        static void Move(string label,Box input,int targetX,int targetY) {
            Box actual=input;
            var result=SendMessage(window,WM_MOVING,IntPtr.Zero,ref actual);
            bool displaced=input.Left!=targetX || input.Top!=targetY;
            Test(actual.Left==targetX && actual.Top==targetY && actual.Width==input.Width &&
                 actual.Height==input.Height && (!displaced || result!=IntPtr.Zero),
                label+" "+input+" => "+actual+" expected ("+targetX+","+targetY+")");
        }
        static void CheckWorkArea(Screen screen,Box original,double dpi,Journal settings) {
            var a=screen.WorkingArea;
            Console.WriteLine("DEVICE "+screen.DeviceName+" work area "+a);
            int width=Math.Min(original.Width,a.Width/2);
            int height=Math.Min(original.Height,(int)(a.Height-80*dpi));
            int l=a.Left,t=a.Top,r=a.Right-width,b=a.Bottom-height;
            int mx=l+(r-l)/2,my=t+(b-t)/2;
            int inside=(int)Math.Round(8*dpi);
            int limit=(int)Math.Round(16*dpi);
            int outside=limit+1;
            Func<int,int,Box> rect=(x,y)=>new Box(x,y,width,height);
            Move("left",rect(l+inside,my),l,my);
            Move("right",rect(r-inside,my),r,my);
            Move("top",rect(mx,t+inside),mx,t);
            Move("bottom",rect(mx,b-inside),mx,b);
            Move("top left",rect(l+inside,t+inside),l,t);
            Move("top right",rect(r-inside,t+inside),r,t);
            Move("bottom left",rect(l+inside,b-inside),l,b);
            Move("bottom right",rect(r-inside,b-inside),r,b);
            Move("threshold included",rect(r-limit,b-limit),r,b);
            Move("outside threshold",rect(l+outside,t+outside),l+outside,t+outside);
            Move("one axis only",rect(l+inside,t+outside),l,t+outside);
            Move("overshoot",rect(r+inside,b+inside),r,b);
            Move("free interior",rect(mx,my),mx,my);
            settings.SnapToEdges=false;
            Move("disabled",rect(r-inside,b-inside),r-inside,b-inside);
            settings.SnapToEdges=true;
        }
        static void Run(Note w,Journal settings) {
            w.ShowActivated=false;
            w.ShowInTaskbar=false;
            w.Opacity=0;
            w.IsHitTestVisible=false;
            w.Show();
            var loop=new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,
                new Action(delegate{loop.Continue=false;}));
            Dispatcher.PushFrame(loop);
            window=new WindowInteropHelper(w).Handle;
            uint pid;
            if(window==IntPtr.Zero || GetWindowThreadProcessId(window,out pid)==0 ||
                pid!=(uint)System.Diagnostics.Process.GetCurrentProcess().Id)
                throw new InvalidOperationException("Expected a test HWND owned by this process.");
            Box actual;
            if(!GetWindowRect(window,out actual))throw new InvalidOperationException("GetWindowRect failed.");
            var dpi=HwndSource.FromHwnd(window).CompositionTarget.TransformToDevice.M11;
            var work=Screen.PrimaryScreen.WorkingArea;
            Console.WriteLine("DPI scale {0}, actual {1}, right gap {2}, top gap {3}",dpi,actual,
                work.Right-actual.Right,actual.Top-work.Top);
            var expectedWidth=313.6*dpi;var expectedHeight=500.8*dpi;
            if(work.Width>expectedWidth+32*dpi && work.Height>expectedHeight+32*dpi) {
                Test(w.Percent==100 && Math.Abs(actual.Width-expectedWidth)<=1.1 &&
                    Math.Abs(actual.Height-expectedHeight)<=1.1,"default 100 percent size");
                Test(Math.Abs(work.Right-actual.Right-16*dpi)<=1.2 &&
                    Math.Abs(actual.Top-work.Top-16*dpi)<=1.2,"default top right margins");
            }
            Test(settings.SnapToEdges,"edge snapping initially enabled");
            foreach(var screen in Screen.AllScreens)CheckWorkArea(screen,actual,dpi,settings);
            Box final;
            Test(GetWindowRect(window,out final) && final.Equals(actual),"only proposed rectangles changed");
        }
        [STAThread] static int Main() {
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var store=new Store(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture-"+Guid.NewGuid().ToString("N")));
            var settings=Journal.Defaults();
            Note note=null;
            try {
                note=new Note(store,settings);
                Run(note,settings);
                Console.WriteLine("NATIVE EDGE TESTS passed {0}, failed {1}",passed,failed);
                return failed==0?0:1;
            } catch(Exception ex){Console.Error.WriteLine(ex);return 2;}
            finally{if(note!=null)note.Close();app.Shutdown();}
        }
    }
}
