using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Tuckshine {
    internal partial class Note {
        // Only this small, non-activating window stays on top while collapsed.
        // Keep the real note alive so focus, edits, scroll and page survive.
        internal Window EdgeTab {get;private set;}
        internal bool CanFold {
            get { return j.SnapToEdges && j.Dock!=DockEdge.None; }
        }
        internal static DockEdge TabSide(DockEdge dock) {
            // Corners use the vertical edge to stay out of caption buttons.
            if((dock&DockEdge.Right)!=0)return DockEdge.Right;
            if((dock&DockEdge.Left)!=0)return DockEdge.Left;
            return (dock&DockEdge.Top)!=0?DockEdge.Top:DockEdge.Bottom;
        }
        internal static Rect TabBounds(Rect area,Rect note,DockEdge dock) {
            DockEdge side=TabSide(dock);
            bool vertical=side==DockEdge.Left || side==DockEdge.Right;
            double w=Math.Min(area.Width,vertical?47:52);
            double h=Math.Min(area.Height,vertical?52:47);
            double x=note.X+(note.Width-w)/2, y=note.Y+(note.Height-h)/2;
            if(side==DockEdge.Right)x=area.Right-w;
            if(side==DockEdge.Left)x=area.Left;
            if(side==DockEdge.Top)y=area.Top;
            if(side==DockEdge.Bottom)y=area.Bottom-h;
            return new Rect(Math.Max(area.Left,Math.Min(x,area.Right-w)),
                Math.Max(area.Top,Math.Min(y,area.Bottom-h)),w,h);
        }
        static class TabPalette {
            internal static readonly Brush Normal=Blend("#FFFFFF","#E1F2FF",90);
        }
        internal Button TabButton(DockEdge dock) {
            var side=TabSide(dock);
            bool vertical=side==DockEdge.Left || side==DockEdge.Right;
            double w=vertical?47:52,h=vertical?52:47;
            var face=Frame(w,h);
            var shell=At(face,Box("#F5FBFF",14,null,"#93C2F5"),0,0,w,h);
            var normal=skin.Design==0?TabPalette.Normal:Blend(skin.Card,skin.Tint,90);
            if(skin.Design>0)shell.BorderBrush=B(skin.Line);
            shell.Background=normal;
            int dx=side==DockEdge.Left?1:side==DockEdge.Right?-1:0;
            int dy=side==DockEdge.Top?1:side==DockEdge.Bottom?-1:0;
            if(side==DockEdge.Right)shell.CornerRadius=new CornerRadius(14,0,0,14);
            if(side==DockEdge.Left)shell.CornerRadius=new CornerRadius(0,14,14,0);
            if(side==DockEdge.Bottom)shell.CornerRadius=new CornerRadius(14,14,0,0);
            if(side==DockEdge.Top)shell.CornerRadius=new CornerRadius(0,0,14,14);
            var logo=At(face,Brand.Pocket(31),(w-31)/2-3.5*dx,(h-31)/2-3.5*dy);
            logo.RenderTransformOrigin=new Point(.5,.5);
            var size=new ScaleTransform(1,1);logo.RenderTransform=size;
            var arrow=At(face,Icon("next",skin.Design==0?"#195ED1":skin.Accent,13,3),w/2-6.5+16*dx,h/2-6.5+16*dy);
            arrow.RenderTransformOrigin=new Point(.5,.5);
            arrow.RenderTransform=new RotateTransform(dx==1?0:dx==-1?180:dy==1?90:-90);
            var btn=new Button{Template=plain,Content=face,Width=w,Height=h,Cursor=Cursors.Hand,
                ToolTip="单击展开兜晴 · 右键查看更多操作"};
            AutomationProperties.SetName(btn,"展开兜晴");
            btn.MouseEnter+=delegate {
                shell.Background=skin.Design==0?Brushes.White:B(skin.Hero);
                if(!SystemParameters.ClientAreaAnimation)return;
                var pop=new DoubleAnimation(.89,1,TimeSpan.FromMilliseconds(150)){
                    EasingFunction=new CubicEase {EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
                size.BeginAnimation(ScaleTransform.ScaleXProperty,pop);
                size.BeginAnimation(ScaleTransform.ScaleYProperty,pop);
            };
            btn.MouseLeave+=delegate {shell.Background=normal;};
            btn.Click+=delegate {RestoreNote();};
            var parts=Menus;
            AttachMenu(btn,parts.Tab??(parts.Tab=CompactMenu()));
            return btn;
        }
        ContextMenu CompactMenu() {
            var menu=new ContextMenu();
            MenuItem expand=new MenuItem{Header="展开兜晴"};
            expand.Click+=delegate {PostTrayAction(RestoreNote);};
            MenuItem position=new MenuItem{Header="恢复默认位置",ToolTip=PositionHint};
            position.Click+=delegate {PostTrayAction(delegate {RestoreNote();ResetPosition();});};
            MenuItem reset=new MenuItem{Header="恢复默认布局",ToolTip="同时恢复默认缩放和位置"};
            reset.Click+=delegate {PostTrayAction(delegate {RestoreNote();ResetLayout();});};
            MenuItem hide=new MenuItem{Header="收至托盘"};
            hide.Click+=delegate {PostTrayAction(ToTray);};
            MenuItem exit=new MenuItem{Header="退出兜晴"};
            exit.Click+=delegate {PostTrayAction(Close);};
            menu.Items.Add(expand);menu.Items.Add(position);menu.Items.Add(reset);menu.Items.Add(hide);
            menu.Items.Add(new Separator());menu.Items.Add(exit);
            menu.Opened+=delegate {
                if(menu.ReadLocalValue(Control.TemplateProperty)==DependencyProperty.UnsetValue)ThemeMenu(menu);
                hide.IsEnabled=TrayReady;
            };
            MenuColors(menu,skin);
            return menu;
        }
        void PositionTab() {
            if(EdgeTab==null)return;
            var rect=TabBounds(WorkArea(Left,Top,Width,Height),new Rect(Left,Top,Width,Height),j.Dock);
            EdgeTab.Width=rect.Width;EdgeTab.Height=rect.Height;
            EdgeTab.Left=rect.Left;EdgeTab.Top=rect.Top;
        }
        internal void FoldNote() {
            if(!CanFold || EdgeTab!=null || !IsVisible || WindowState!=WindowState.Normal || !TrayInteractive())return;
            CommitZoom();
            try {
                var tab=new Window {
                    Title="展开兜晴", WindowStyle=WindowStyle.None, AllowsTransparency=true,
                    Background=Brushes.Transparent, WindowStartupLocation=WindowStartupLocation.Manual,
                    ShowActivated=false, ShowInTaskbar=false, Topmost=true, ResizeMode=ResizeMode.NoResize,
                    Opacity=this.Opacity, IsHitTestVisible=this.IsHitTestVisible, Content=TabButton(j.Dock)
                };
                tab.Closed+=delegate {
                    // Recover the main window if the tab itself was closed with Alt+F4.
                    if(EdgeTab!=tab)return;
                    EdgeTab=null;
                    if(!Dispatcher.HasShutdownStarted)PostTrayAction(RestoreNote);
                };
                EdgeTab=tab;
                PositionTab();
                tab.Show();
                if(!tab.IsVisible) {DismissTab();return;}
                Hide();
                Animate((Button)tab.Content,OpacityProperty,.45,1,130);
            } catch(Exception) {
                DismissTab();
                if(!IsVisible)Show();
                Toast("无法显示贴边图标，已保留便签窗口");
            }
        }
        void DismissTab() {
            var tab=EdgeTab;
            if(tab==null)return;
            EdgeTab=null;
            var btn=tab.Content as Button;
            if(btn!=null && btn.ContextMenu!=null) {
                btn.ContextMenu.IsOpen=false;
                btn.ClearValue(ContextMenuProperty);
            }
            tab.Close();
        }
    }
}
