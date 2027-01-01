using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Tuckshine {
    // Use the existing top-level HWND. No hidden Forms window, secondary
    // message pump or System.Drawing dependency for the notification icon.
    internal partial class Note {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct TrayData {
            internal int Size;
            internal IntPtr Window;
            internal uint Id,Flags,Callback;
            internal IntPtr Icon;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]internal string Tip;
            internal uint State,StateMask;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]internal string Info;
            internal uint Version;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]internal string Title;
            internal uint InfoFlags;
            internal Guid Guid;
            internal IntPtr Balloon;
        }
        const int TrayMessage=0x8411;
        const int TrayId=1;
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,EntryPoint="Shell_NotifyIconW",ExactSpelling=true)]
        static extern bool NotifyShell(uint command,ref TrayData data);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")]
        static extern IntPtr CreateIconFromResourceEx(byte[] data,int length,bool isIcon,uint version,int w,int h,uint flags);
        [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
        HwndSource traySource;
        TrayData notice;
        int recreate;
        bool iconRegistered;
        DispatcherTimer trayRetry;
        int attempts;
        static IntPtr TrayImage() {
            int wanted=Math.Max(16,Math.Min(64,GetSystemMetrics(49))); // SM_CXSMICON
            using(var stream=typeof(Brand).Assembly.GetManifestResourceStream("Tuckshine.ico"))
            using(var r=new BinaryReader(stream)) {
                r.ReadInt32();
                int count=r.ReadUInt16(),best=Int32.MaxValue,length=0,offset=0;
                for(int i=0;i<count;i++) {
                    int px=r.ReadByte();if(px==0)px=256;
                    stream.Position+=7;
                    int bytes=r.ReadInt32(),start=r.ReadInt32();
                    if(Math.Abs(px-wanted)>=best)continue;
                    best=Math.Abs(px-wanted);length=bytes;offset=start;
                }
                stream.Position=offset;var bytesForIcon=r.ReadBytes(length);
                return CreateIconFromResourceEx(bytesForIcon,bytesForIcon.Length,true,0x30000,wanted,wanted,0);
            }
        }
        void AttachNativeTray() {
            var window=new WindowInteropHelper(this).EnsureHandle();
            traySource=HwndSource.FromHwnd(window);
            recreate=RegisterWindowMessage("TaskbarCreated");
            notice=new TrayData {Size=Marshal.SizeOf(typeof(TrayData)),Window=window,
                Id=TrayId,Flags=7,Callback=TrayMessage,Icon=TrayImage(),
                Tip=Brand.Full+" · 单击显示或隐藏，右键打开菜单"};
            if(notice.Icon==IntPtr.Zero)throw new InvalidDataException("无法载入托盘图标。");
            traySource.AddHook(HandleTrayMessage);
            RegisterIcon();
        }
        void RegisterIcon() {
            if(trayClosed || traySource==null)return;
            iconRegistered=NotifyShell(0,ref notice) || NotifyShell(1,ref notice);
            if(iconRegistered || ++attempts>=10) {
                if(trayRetry!=null)trayRetry.Stop();
                if(!iconRegistered && !IsVisible && EdgeTab==null)PostTrayAction(RestoreNote);
                return;
            }
            if(trayRetry==null) {
                trayRetry=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
                trayRetry.Tick+=delegate {RegisterIcon();};
            }
            trayRetry.Start();
        }
        IntPtr HandleTrayMessage(IntPtr handle,int msg,IntPtr wp,IntPtr lp,ref bool handled) {
            if(msg==recreate && recreate!=0) {attempts=0;RegisterIcon();}
            if(msg==TrayMessage && wp==new IntPtr(TrayId) && iconRegistered) {
                handled=true;
                switch(unchecked((int)lp.ToInt64())) {
                    case 0x205:case 0x7B: PostTrayAction(ShowTrayMenu);break; // right up, keyboard menu
                    case 0x202:case 0x401:
                        PostTrayAction(delegate {
                            if(!IsVisible || WindowState==WindowState.Minimized)RestoreNote();
                            else ToTray();
                        });break;
                }
            }
            if(msg==2)DetachNativeTray(); // WM_DESTROY
            return IntPtr.Zero;
        }
        void DetachNativeTray() {
            if(trayRetry!=null){trayRetry.Stop();trayRetry=null;}
            if(iconRegistered){NotifyShell(2,ref notice);iconRegistered=false;}
            if(traySource!=null && !traySource.IsDisposed)traySource.RemoveHook(HandleTrayMessage);
            traySource=null;
            if(notice.Icon!=IntPtr.Zero){DestroyIcon(notice.Icon);notice.Icon=IntPtr.Zero;}
        }
    }
}
