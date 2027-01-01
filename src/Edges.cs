using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Tuckshine {
    internal partial class Note {
        internal const double SnapDistance=16;
        const string PositionHint="回到当前屏幕右上角，保留缩放比例";
        internal static DockEdge Nearby(Rect area,Rect box,double distance) {
            double left=Math.Abs(box.Left-area.Left),right=Math.Abs(box.Right-area.Right);
            double top=Math.Abs(box.Top-area.Top),bottom=Math.Abs(box.Bottom-area.Bottom);
            DockEdge result=DockEdge.None;
            if(Math.Min(left,right)<=distance)result|=left<=right?DockEdge.Left:DockEdge.Right;
            if(Math.Min(top,bottom)<=distance)result|=top<=bottom?DockEdge.Top:DockEdge.Bottom;
            return result;
        }
        static bool BypassSnap {get{return (Keyboard.Modifiers & ModifierKeys.Shift)!=0;}}

        // Adjust the OS's proposed rectangle during the native drag. No timer,
        // layout redraw or disk write is needed for each pointer event.
        bool SnapMovingRect(IntPtr pointer) {
            if(!j.SnapToEdges || BypassSnap)return false;
            var r=(NativeRect)Marshal.PtrToStructure(pointer,typeof(NativeRect));
            int w=r.R-r.L,h=r.B-r.T;
            if(w<=0 || h<=0)return false;
            var info=new MonitorInfo{Size=Marshal.SizeOf(typeof(MonitorInfo))};
            if(!GetMonitorInfo(MonitorFromRect(ref r,2),ref info))return false;
            var b=info.Work;
            var dock=Nearby(new Rect(b.L,b.T,b.R-b.L,b.B-b.T),
                new Rect(r.L,r.T,w,h),Math.Round(SnapDistance*DeviceScale));
            if(dock==DockEdge.None)return false;
            if((dock & DockEdge.Left)!=0)r.L=b.L;
            if((dock & DockEdge.Right)!=0)r.L=b.R-w;
            if((dock & DockEdge.Top)!=0)r.T=b.T;
            if((dock & DockEdge.Bottom)!=0)r.T=b.B-h;
            r.R=r.L+w;r.B=r.T+h;
            Marshal.StructureToPtr(r,pointer,false);
            return true;
        }

        internal void FinishDrag(Rect area,double x,double y,bool bypass) {
            // Recompute against the destination monitor, including a drop that
            // would have placed part of the window behind the taskbar.
            var visible=FitWindow(area,j.Zoom,x,y);
            j.Dock=j.SnapToEdges && !bypass ? Nearby(area,visible,SnapDistance) : DockEdge.None;
            j.DefaultCorner=false;
            Place(j.Zoom,area,visible.X,visible.Y);
            j.X=Left;j.Y=Top;
            if(Save() && CanFold)FoldNote();
        }
        internal void ToggleSnap() {
            j.SnapToEdges=!j.SnapToEdges;
            if(!j.SnapToEdges) {
                if(EdgeTab!=null)RestoreNote();
                j.Dock=DockEdge.None;
                if(!j.DefaultCorner) {j.X=Left;j.Y=Top;}
            }
            if(Save() && IsVisible)Toast(j.SnapToEdges?"已开启自动贴边":"已关闭自动贴边");
        }
        internal void ResetPosition() {ReturnToCorner(false);}
        internal void ResetLayout() {ReturnToCorner(true);}
        void ReturnToCorner(bool resetZoom) {
            if(EdgeTab!=null)RestoreNote();
            if(WindowState!=WindowState.Normal)return;
            var area=WorkArea(Left,Top,Width,Height);
            j.DefaultCorner=true;j.Dock=DockEdge.None;
            if(resetZoom)j.Zoom=100;
            ApplySavedLayout(area);
            // Retain the selected monitor while recomputing the inset if its
            // resolution, DPI or taskbar changes.
            j.X=Left;j.Y=Top;
            if(Save() && IsVisible)Toast(resetZoom?"已恢复默认大小和右上角位置":"已回到右上角，缩放保持不变");
        }
        ContextMenu TitleMenu() {
            var snap=new MenuItem{Header="自动贴边",IsCheckable=true,IsChecked=j.SnapToEdges,
                ToolTip="靠近屏幕四边或四角后收为小图标。按住 Shift 拖动可临时取消贴边。"};
            var position=new MenuItem{Header="恢复默认位置",ToolTip=PositionHint};
            position.Click+=delegate {ResetPosition();};
            var reset=new MenuItem{Header="恢复默认布局",ToolTip="恢复默认大小，回到当前屏幕右上角"};
            snap.Click+=delegate {ToggleSnap();};
            reset.Click+=delegate {ResetLayout();};
            var menu=new ContextMenu();
            menu.Items.Add(snap);menu.Items.Add(position);menu.Items.Add(reset);
            var fold=new MenuItem{Header="收为贴边图标",Visibility=CanFold?Visibility.Visible:Visibility.Collapsed};
            fold.Click+=delegate {PostTrayAction(FoldNote);};
            menu.Items.Add(fold);
            menu.Opened+=delegate {
                if(menu.ReadLocalValue(Control.TemplateProperty)==DependencyProperty.UnsetValue)ThemeMenu(menu);
                snap.IsChecked=j.SnapToEdges;
                fold.Visibility=CanFold?Visibility.Visible:Visibility.Collapsed;
            };
            MenuColors(menu,skin);
            return menu;
        }
        void EnsureTitleMenu(Grid title) {
            if(title.ContextMenu!=null)return;
            var parts=Menus;
            var menu=parts.Title??(parts.Title=TitleMenu());
            ((MenuItem)menu.Items[0]).IsChecked=j.SnapToEdges;
            ((MenuItem)menu.Items[3]).Visibility=CanFold?Visibility.Visible:Visibility.Collapsed;
            AttachMenu(title,menu);
        }
        void ConfigureTitleBar(Grid title) {
            // Most launches never open this menu. Attach it before WPF's usual
            // right-button-up / context-key handling, with a touch fallback.
            title.PreviewMouseRightButtonDown+=delegate{EnsureTitleMenu(title);};
            title.PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.Key==Key.Apps || (e.Key==Key.F10 && Keyboard.Modifiers==ModifierKeys.Shift))
                    EnsureTitleMenu(title);
            };
            title.ContextMenuOpening+=delegate(object sender,ContextMenuEventArgs e) {
                if(title.ContextMenu!=null || e.Handled)return;
                EnsureTitleMenu(title);
                e.Handled=true;
                var menu=title.ContextMenu;
                ThemeMenu(menu);
                menu.PlacementTarget=title;
                menu.Placement=e.CursorLeft<0?System.Windows.Controls.Primitives.PlacementMode.Bottom:
                    System.Windows.Controls.Primitives.PlacementMode.MousePoint;
                menu.IsOpen=true;
            };
            title.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                if(e.ButtonState!=MouseButtonState.Pressed)return;
                var x=Left;var y=Top;
                DragMove();
                if(WindowState!=WindowState.Normal || (Math.Abs(x-Left)<.75 && Math.Abs(y-Top)<.75))return;
                FinishDrag(WorkArea(Left,Top,Width,Height),Left,Top,BypassSnap);
            };
        }
    }
}
