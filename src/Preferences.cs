using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Tuckshine {
    internal partial class Note {
        // A native checkbox keeps Space, Tab and the automation Toggle pattern.
        // Its entire labelled row is a hit target, including on compact layouts.
        static readonly ControlTemplate switchFace=new ControlTemplate(typeof(CheckBox)) {
            VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))
        };
        CheckBox ReadingSwitch(bool compact,Action<bool> changed) {
            int width=compact?132:350,height=compact?38:59;
            var face=Frame(width,height);
            face.Background=Brushes.Transparent;
            if(!compact)At(face,Icon("0",skin.Accent,21),14,19);
            var name=L(face,"阅读统计",compact?7:44,compact?9:7,compact?72:198,compact?14:16,skin.Ink,true);
            var detail=compact?null:L(face,"",44,32,228,12,skin.Muted);
            var control=new CheckBox {
                Template=switchFace,Content=face,Cursor=Cursors.Hand,
                HorizontalContentAlignment=HorizontalAlignment.Stretch,
                VerticalContentAlignment=VerticalAlignment.Stretch,
                IsChecked=j.ReadingStats,Focusable=true
            };
            AutomationProperties.SetName(control,name.Text);
            AutomationProperties.SetHelpText(control,"关闭后保留过去的统计。暂停期间照常打卡，重新开启时不补计。");
            var track=At(face,Box(skin.Line,12),width-(compact?49:61),(height-24)/2.0,46,24);
            var dot=Box(skin.OnAccent,9);
            dot.Width=dot.Height=18;
            dot.HorizontalAlignment=HorizontalAlignment.Left;
            dot.Margin=new Thickness(3,0,0,0);
            var motion=new TranslateTransform();dot.RenderTransform=motion;track.Child=dot;
            Action<bool> paint=delegate(bool animate) {
                bool on=control.IsChecked==true;
                var from=motion.X;
                motion.BeginAnimation(TranslateTransform.XProperty,null);
                motion.X=on?22:0;
                track.Background=B(on?skin.Accent:skin.Line);
                dot.Background=B(on?skin.OnAccent:skin.Muted);
                if(detail!=null)detail.Text=on?"每日阅读打卡计入时长和字数":"关闭时照常打卡，不累计阅读量";
                control.ToolTip=on?"关闭阅读统计，保留已有记录":"开启阅读统计，从下次阅读打卡起累计";
                AutomationProperties.SetItemStatus(control,on?"已开启":"已关闭");
                if(animate && SystemParameters.ClientAreaAnimation) {
                    var slide=new DoubleAnimation(from,motion.X,TimeSpan.FromMilliseconds(145)){
                        FillBehavior=FillBehavior.Stop,EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
                    motion.BeginAnimation(TranslateTransform.XProperty,slide);
                }
            };
            paint(false);
            control.MouseEnter+=delegate{track.Opacity=.82;};
            control.MouseLeave+=delegate{track.Opacity=1;};
            RoutedEventHandler update=delegate {
                int previousRows=VisibleRows,previousStride=PlanStride;
                j.ReadingStats=control.IsChecked==true;
                if(!Save())return;
                cards.Clear();
                if(!j.ReadingStats)waiting.RemoveAll(t=>t.Snapshot.Plugin.Allows("reading"));
                // A different row height should not shift the first visible plan.
                // When the user was at the very bottom, keep the last plan visible.
                if(previousRows!=VisibleRows && offset>0) {
                    int count=j.Plans.Count(p=>p.Period==0);
                    bool atBottom=offset>=(count-previousRows)*previousStride-.5;
                    double end=Math.Max(0,count-VisibleRows)*PlanStride;
                    offset=atBottom?end:Math.Min(end,offset/previousStride*PlanStride);
                }
                paint(true);
                if(changed!=null)changed(j.ReadingStats);
                Toast(j.ReadingStats?"阅读统计已开启，从下次打卡起累计":"已暂停累计，原有记录已保留");
            };
            control.Checked+=update;
            control.Unchecked+=update;
            return control;
        }
        void Preferences(Grid g) {
            var panel=At(g,Frame(354,122),18,55);
            panel.Children.Add(Box(skin.Card,skin.Radius,null,skin.Line));
            At(panel,ReadingSwitch(false,null),1,1,350,59);
            At(panel,Box(skin.Line,0),15,61,324,1);
            At(panel,Icon("corner",skin.Accent,21),15,81);
            L(panel,"窗口位置",45,68,147,16,skin.Ink,true);
            L(panel,"回到右上角，保留缩放",45,93,157,12,skin.Muted);
            var position=At(panel,LabelBtn("恢复默认位置",ResetPosition),207,73,132,37);
            AutomationProperties.SetHelpText(position,PositionHint);
        }
    }
}
