using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Tuckshine {
    // A wheel notch moves one plan. A burst extends the destination, never queues animations.
    internal sealed class Glide {
        readonly Func<double> current, maximum;
        readonly Action<double> move;
        readonly Stopwatch watch=new Stopwatch();
        double origin,goal,last,duration;
        bool active;
        internal bool Active {get{return active;}}
        internal double Destination {get{return goal;}}
        internal Glide(FrameworkElement owner,Func<double> read,Func<double> max,Action<double> apply) {
            current=read;maximum=max;move=apply;
            owner.Unloaded+=delegate{Stop();};
            owner.IsVisibleChanged+=delegate{if(!owner.IsVisible) Stop();};
        }
        double Clamp(double x){return Math.Min(Math.Max(0,maximum()),Math.Max(0,x));}
        internal void Stop(){
            if(active)CompositionTarget.Rendering-=Render;
            active=false;watch.Stop();
        }
        internal void Jump(double value){Stop();last=goal=Clamp(value);move(goal);}
        internal void Wheel(double distance,bool animate) {
            if(distance==0)return;
            double pos=active?last:current();
            // Reverse direction immediately, even if a previous fling is in flight.
            double next=Clamp((active && (goal-pos)*distance>=0 ? goal : pos)+distance);
            if(active && Math.Abs(next-goal)<0.001)return;
            if(!animate || Math.Abs(next-pos)<.2){Jump(next);return;}
            origin=last=pos;goal=next;
            duration=Math.Min(185,95+Math.Abs(goal-pos)*.82);
            watch.Restart();
            if(!active){active=true;CompositionTarget.Rendering+=Render;}
        }
        internal void Advance(double milliseconds){
            if(!active)return;
            double t=Math.Min(1,Math.Max(0,milliseconds/duration));
            double r=1-t;
            last=Clamp(goal+(origin-goal)*r*r*r);
            if(t>=1 || Math.Abs(last-goal)<.08) {Jump(goal);return;}
            move(last);
        }
        void Render(object sender,EventArgs e){Advance(watch.Elapsed.TotalMilliseconds);}
    }
    internal partial class Note {
        internal Glide planMotion;
        internal Grid planViewport;
        // Secondary pages keep the native ScrollViewer for keyboard, touch and accessibility.
        void Smooth(ScrollViewer view,double step) {
            var motion=new Glide(view,()=>view.VerticalOffset,()=>view.ScrollableHeight,v=>view.ScrollToVerticalOffset(v));
            view.PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e) {
                if(e.Handled || (Keyboard.Modifiers&ModifierKeys.Control)!=0 || view.ScrollableHeight<=0)return;
                e.Handled=true;motion.Wheel(-step*e.Delta/120.0,SystemParameters.ClientAreaAnimation);
            };
            view.PreviewMouseDown+=delegate{motion.Stop();};
            view.PreviewKeyDown+=delegate{motion.Stop();};
            view.PreviewTouchDown+=delegate{motion.Stop();};
        }
        // The daily list reclaims the recap area when reading is paused.
        // Keep two adjacent rows and a fractional one for keyboard focus.
        int VisibleRows {get{return period==0 && !j.ReadingStats && pluginBand==null && ActiveCard==null?6:4;}}
        int PlanStride {get{return VisibleRows==6?59:61;}}
        sealed class PlanRow : Grid {
            internal Action<int> Bind;
            internal static void Label(Button b,string label) {
                if((b.ToolTip as string)==label)return;
                b.ToolTip=label;
                System.Windows.Automation.AutomationProperties.SetName(b,label);
            }
        }
        Grid PlanScroller(int total,Func<PlanRow> create) {
            const double width=352;
            int visible=VisibleRows,stride=PlanStride;
            double height=visible*stride;
            double extent=total*(double)stride,max=Math.Max(0,extent-height);
            var viewport=Frame(width,height);planViewport=viewport;
            viewport.Background=Brushes.Transparent;
            viewport.Clip=new RectangleGeometry(new Rect(0,0,width,height),Math.Max(0,skin.Radius-1),Math.Max(0,skin.Radius-1));
            var canvas=new Canvas{ClipToBounds=true};
            viewport.Children.Add(canvas);
            var rows=new StackPanel{Width=width,Height=extent};
            var shift=new TranslateTransform();rows.RenderTransform=shift;
            canvas.Children.Add(rows);
            int count=Math.Min(visible+3,total),first=-1;
            Border spacer=null;
            if(total>count) {
                spacer=new Border{IsHitTestVisible=false};
                rows.Children.Add(spacer);
                viewport.Focusable=true;
                KeyboardNavigation.SetIsTabStop(viewport,false);
            }
            // Only rebind rows outside the new visible range. Large scrollbar
            // jumps cost at most one pass through the same bounded set.
            Action<double> realize=delegate(double v) {
                int start=Math.Max(0,Math.Min(total-count,(int)(v/stride)-1));
                if(first==start)return;
                if(spacer!=null)spacer.Height=start*(double)stride;
                if(first<0) {
                    first=start;
                    for(int i=0;i<count;i++) {
                        var row=create();
                        row.Bind(first+i);rows.Children.Add(row);
                    }
                    return;
                }
                bool down=start>first;
                int distance=Math.Min(count,Math.Abs(start-first));
                // Across a non-overlapping jump every visible row changes.
                // Reuse the existing tree in place, in keyboard / visual order.
                bool all=distance==count;
                for(int i=0;i<distance;i++) {
                    int index=all?i+1:down?1:count;
                    var row=(PlanRow)rows.Children[index];
                    // No pressed button may retain its capture across a rebind.
                    if(row.IsMouseCaptureWithin)Mouse.Capture(null);
                    if(row.IsKeyboardFocusWithin)viewport.Focus();
                    if(all) {row.Bind(start+i);continue;}
                    rows.Children.RemoveAt(index);
                    row.Bind(down?start+count-distance+i:start+distance-i-1);
                    rows.Children.Insert(down?count:1,row);
                }
                first=start;
            };
            double travel=height-24;
            double thumbSize=Math.Max(24,travel*height/Math.Max(height,extent));
            var slide=new TranslateTransform();
            var motion=new Glide(viewport,()=>-shift.Y,()=>max,delegate(double v) {
                offset=v;shift.Y=-v;slide.Y=max<=0?0:(travel-thumbSize)*v/max;
                realize(v);
            });
            planMotion=motion;motion.Jump(offset);
            if(max<=0)return viewport;
            var rail=At(viewport,new Grid{Background=Brushes.Transparent,Cursor=Cursors.Hand,ToolTip="拖动查看其他计划"},338,12,14,travel);
            At(rail,Box(skin.Line,3),4,0,5,travel).Opacity=.56;
            var thumb=At(rail,Box(skin.Muted,4),4,0,5,thumbSize);
            thumb.Opacity=.49;thumb.RenderTransform=slide;
            rail.MouseEnter+=delegate{thumb.Opacity=.88;};
            rail.MouseLeave+=delegate{if(!rail.IsMouseCaptured)thumb.Opacity=.49;};
            double grab=0;
            rail.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e) {
                e.Handled=true;motion.Stop();
                double y=e.GetPosition(rail).Y;
                grab=y>=slide.Y && y<=slide.Y+thumbSize?y-slide.Y:thumbSize*.5;
                rail.CaptureMouse();motion.Jump((y-grab)*max/(travel-thumbSize));
            };
            rail.MouseMove+=delegate(object sender,MouseEventArgs e) {
                if(!rail.IsMouseCaptured)return;
                if(e.LeftButton==MouseButtonState.Released){rail.ReleaseMouseCapture();return;}
                motion.Jump((e.GetPosition(rail).Y-grab)*max/(travel-thumbSize));
            };
            rail.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){if(rail.IsMouseCaptured){e.Handled=true;rail.ReleaseMouseCapture();}};
            rail.LostMouseCapture+=delegate{thumb.Opacity=rail.IsMouseOver?.88:.49;};
            viewport.PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e) {
                if(e.Handled || (Keyboard.Modifiers&ModifierKeys.Control)!=0)return;
                e.Handled=true;
                motion.Wheel(-(double)stride*e.Delta/120,SystemParameters.ClientAreaAnimation);
            };
            viewport.PreviewMouseDown+=delegate{motion.Stop();};
            viewport.PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(Keyboard.Modifiers!=ModifierKeys.None)return;
                if(e.Key==Key.PageDown || e.Key==Key.PageUp) motion.Wheel(e.Key==Key.PageDown?height:-height,SystemParameters.ClientAreaAnimation);
                else if(e.Key==Key.Home || e.Key==Key.End)motion.Jump(e.Key==Key.Home?0:max);
                else return;
                e.Handled=true;
            };
            rows.GotKeyboardFocus+=delegate(object sender,KeyboardFocusChangedEventArgs e) {
                if(Mouse.LeftButton==MouseButtonState.Pressed || !(e.NewFocus is FrameworkElement))return;
                var el=(FrameworkElement)e.NewFocus;
                double top=Math.Floor(el.TranslatePoint(new Point(0,0),rows).Y/stride)*stride;
                if(top<offset)motion.Jump(top);
                else if(top+stride>offset+height)motion.Jump(top+stride-height);
            };
            viewport.IsManipulationEnabled=true;
            viewport.ManipulationStarting+=delegate(object sender,ManipulationStartingEventArgs e){
                motion.Stop();e.ManipulationContainer=viewport;e.Mode=ManipulationModes.TranslateY;
            };
            viewport.ManipulationDelta+=delegate(object sender,ManipulationDeltaEventArgs e) {
                motion.Jump(offset-e.DeltaManipulation.Translation.Y);e.Handled=true;
            };
            return viewport;
        }
    }
}
