using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
namespace Tuckshine {
    internal partial class Note:Window {
        Store store;
        readonly CacheFolders folders;
        Journal j;
        internal Writer writer;
        internal Grid root=Frame(392,626);
        internal Skin skin;
        List<Skin> skins=Skin.Builtins();
        readonly DispatcherTimer midnight=new DispatcherTimer();
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2.7)};
        string day;
        bool home,sharing;
        double offset;
        Border toast;
        Grid body;
        Action redraw,goBack,initialPicture;
        internal Note(Store s,Journal data):this(s,data,null) {}
        internal Note(Store s,Journal data,CacheFolders paths) {
            folders=paths??new CacheFolders(s.Folder);
            AttachStore(s,data);
            Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e) {
                if(pluginJob!=null) {
                    e.Cancel=true;
                    if(MessageBox.Show(this,"插件仍在运行。是否先取消插件？结束后可再次退出兜晴。","兜晴",
                        MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes && pluginJob!=null){waiting.Clear();pluginJob.Cancel();}
                    return;
                }
                CommitZoom();
                try {writer.Finish();}
                catch(Exception ex) {
                    e.Cancel=true;
                    MessageBox.Show(this,"近期变更已保留，合并账本失败。请检查目录权限或磁盘空间后重试。\n"+ex.GetBaseException().Message,"兜晴",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return;
                }
                if(HandleFailure()) e.Cancel=true;
            };
            skins.AddRange(SkinFile.Load(s.Folder));
            Title=Brand.Full+" · 每日计划";
            base.Icon=Brand.Logo;
            WindowStyle=WindowStyle.None; AllowsTransparency=true;Background=Brushes.Transparent;
            ResizeMode=ResizeMode.CanMinimize;
            SetupZoom();
            WindowStartupLocation=WindowStartupLocation.Manual;
            Content=new Viewbox{Child=root,Stretch=Stretch.Uniform};
            TextOptions.SetTextFormattingMode(root,TextFormattingMode.Display);
            skin=ResolveStyle(DateTime.Today);
            if(skin.Design==0)Artwork.Prepare(skin.Style);
            else initialPicture=StyleLibrary.PrepareInitial(skin);
            Topmost=j.Pinned;
            Today();
            timer.Tick+=delegate {Dismiss();};
            midnight.Tick+=delegate { CheckDay(); Schedule(); };
            Activated+=delegate {CheckDay();Schedule();};
            Loaded+=delegate {Schedule();StartPluginEvents();};
            Closed+=delegate {pluginStopped=true;ResetPlugins();midnight.Stop();timer.Stop();DismissTab();};
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.Key==Key.Escape && home && period!=0){OpenPeriod(0,DateTime.Today);e.Handled=true;}
                else if(e.Key==Key.Escape && !home) {if(goBack!=null)goBack();else Today();e.Handled=true;}
                else if(home && Keyboard.Modifiers==ModifierKeys.Control) {
                    if(e.Key==Key.OemComma) {Settings();e.Handled=true;}
                    if(e.Key==Key.N) Edit(null);
                    if(e.Key==Key.E) Share();
                    if(e.Key==Key.H) History();
                    if(e.Key==Key.J) {CardList();e.Handled=true;}
                    if(e.Key==Key.D) OpenCalendar(period==0?DateTime.Today:targetDate);
                }
            };
        }
        void Schedule() {
            midnight.Stop();
            var now=DateTime.Now;
            var delay=now.Date.AddDays(1).AddMilliseconds(100)-now;
            midnight.Interval=delay>TimeSpan.FromMinutes(5)?TimeSpan.FromMinutes(5):delay;
            midnight.Start();
        }
        void CheckDay() {CheckDayAt(DateTime.Today);}
        internal void CheckDayAt(DateTime today) {
            string key=Journal.Day(today);
            // A view can be rebuilt by a click between local midnight and the
            // timer tick. Its date label may already be current while its art is not.
            if(day==key && (!j.DailyStyle || skin.Design==ResolveStyle(today).Design)){DaySignal(today);return;}
            if(j.DailyStyle) {
                skin=ResolveStyle(today);
                if(trayMenu!=null)trayMenu.IsOpen=false;
                if(EdgeTab!=null) {
                    var former=EdgeTab.Content as Button;
                    if(former!=null && former.ContextMenu!=null)former.ContextMenu.IsOpen=false;
                    EdgeTab.Content=TabButton(j.Dock);
                }
            }
            DaySignal(today);
            if(home) {offset=0;if(!parkedHome)Today();}
            else if(sharing) {Share();Toast("新的一天，分享预览已刷新。");}
            else if(redraw!=null && j.DailyStyle)redraw();
            day=key;
        }
        bool Save() {
            pluginRevision++;
            saveZoom.Stop();
            if(writer.Queue(j))return true;
            HandleFailure();return false;
        }
        bool HandleFailure() {
            var ex=writer.RollBackIfFailed(ref j);
            if(ex!=null) {
                pluginRevision++;cards.Clear();waiting.Clear();
                if(EdgeTab!=null)RestoreNote();
                skin=ResolveStyle(DateTime.Today); Topmost=j.Pinned;Refit();
                Today();
                MessageBox.Show(this,"保存失败，已恢复到上次保存的状态。请检查磁盘空间或文件权限。\n"+ex.GetBaseException().Message,"兜晴",MessageBoxButton.OK,MessageBoxImage.Warning);
                return true;
            }
            return false;
        }
        void Dismiss() {timer.Stop();if(toast!=null)root.Children.Remove(toast);toast=null;}
        void Toast(string s,bool ok=false) {
            Dismiss();
            var row=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
            if(ok) {var star=Icon("4",skin.OnAccent,21,2.1);star.Margin=new Thickness(0,0,9,0);row.Children.Add(star);}
            row.Children.Add(T(s,14,skin.OnAccent,true));
            toast=At(root,Box(skin.Accent,Math.Min(skin.Radius,10),row),home?26:19,home?527:6,home?340:354,34);
            if(SystemParameters.ClientAreaAnimation) {
                var slide=new TranslateTransform(); toast.RenderTransform=slide;
                slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(10,0,TimeSpan.FromMilliseconds(238)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
            }
            toast.MouseLeftButtonDown+=delegate(object sender, MouseButtonEventArgs e) {e.Handled=true;Dismiss();};
            Animate(toast,OpacityProperty,0.1,1,215);
            timer.Start();
        }
        Button pin,styleButton,settingsButton;
        internal Grid TitleBar {get;private set;}
        Border boardHeader;
        Skin titleStyle;
        bool titlePinned;
        void TogglePinned() {
            j.Pinned=!j.Pinned;Topmost=j.Pinned;if(!Save())return;
            if(pin==null)return;
            titlePinned=j.Pinned;
            ((Border)pin.Content).Child=Icon("pin",j.Pinned?skin.Accent:skin.Muted,17,j.Pinned?2.8:1.8);
            pin.ToolTip=j.Pinned?"取消置顶":"窗口置顶";System.Windows.Automation.AutomationProperties.SetName(pin,pin.ToolTip.ToString());
            if(IsVisible)Toast(j.Pinned?"已置顶，可以边读边记。":"已取消置顶");
        }
        void Start(bool today=false) {
            parkedHome=false;
            redraw=null;goBack=null;editorName=editorValue=null;onPlugins=false;
            pluginBand=null;refreshPluginPanel=null;
            if(planMotion!=null){planMotion.Stop();planMotion=null;planViewport=null;}
            if(followCurrent && (today||sharing))targetDate=DateTime.Today;
            Dismiss();
            home=today;sharing=false;
            day=Journal.Day(DateTime.Today);
            // Keep the chrome in the visual tree. Only page children own
            // content or handlers. A theme or profile change rebuilds the shell.
            if(titleStyle!=skin || titlePinned!=j.Pinned || TitleBar==null) {
                root.Children.Clear();
                if(tools!=null && tools.Style!=skin)tools=null;
                root.Children.Add(Box(skin.Paper,skin.Radius,null,skin.Line));
                boardHeader=At(root,Hero(skin,skin.Radius),1,1,390,162);
                boardHeader.CornerRadius=new CornerRadius(skin.Radius,skin.Radius,0,0);
                BuildTitle();
                body=At(root,Frame(390,582),1,43);
                ResizeGrip();
            } else body.Children.Clear();
            var visibility=today?Visibility.Visible:Visibility.Collapsed;
            boardHeader.Visibility=styleButton.Visibility=settingsButton.Visibility=visibility;
        }
        void BuildTitle() {
            titleStyle=skin;titlePinned=j.Pinned;
            var title=TitleBar=At(root,new Grid{Background=Brushes.Transparent},1,1,390,42);
            ConfigureTitleBar(title);
            var drag=At(title,Frame(389,37),0,5);
            At(drag,Brand.Pocket(30),12,5);
            L(drag,Brand.Chinese,47,1,59,15,skin.Ink,true);
            var en=L(drag,Brand.English,47,20,62,10.8,skin.Muted,true);
            en.FontFamily=TypefaceFor("Segoe UI");en.FontWeight=FontWeights.SemiBold;
            TextOptions.SetTextFormattingMode(en,TextFormattingMode.Ideal);
            en.ToolTip=Brand.Full+"  v"+Brand.Version;
            pin=At(drag,Btn(Icon("pin",j.Pinned?skin.Accent:skin.Muted,17,j.Pinned?2.8:1.8),j.Pinned?"取消置顶":"窗口置顶",TogglePinned,null,7),218,4,32,32);
            styleButton=Small(drag,"skin","更换皮肤",Skins,251,4);
            settingsButton=Small(drag,"settings","设置",Settings,284,4);
            Small(drag,"min","收至系统托盘",ToTray,317,4);
            Small(drag,"close","退出兜晴",Close,350,4);
            ZoomControls(drag);
        }
        Grid Page(string title,Action back=null,string hint=null) {
            Start();
            goBack=back??Today;
            Small(body,"back",hint??(period==0?"返回今天  Esc":"返回"+BoardName+"  Esc"),goBack,12,8);
            Head(body,title,51,9,300,21);
            return body;
        }
        static string MemoTip(Plan p) {return p.Period==0||string.IsNullOrWhiteSpace(p.Memo)?"":"\n"+p.Memo;}
        internal void Today() {
            Start(true);
            var plans=BoardPlans;
            int n=plans.Count(p=>j.Find(p,day)!=null),total=plans.Count;
            BoardHeader();
            var status=L(body,ProgressName(n,total),21,62,114,13,skin.Muted,true);
            var count=Fit(body,n+" / "+total,118,57,68,25,17,skin.Accent,true,true);
            var track=At(body,Box(skin.Card,4),21,89,165,7);
            double target=165.0*n/Math.Max(total,1);
            var progress=At(body,Box(skin.Style==0 && skin.Id=="apricot"?"#ED8C43":skin.Accent,4),21,89,target,7);
            if(skin.Id=="pocket")progress.Background=pocketFill;
            FinishProgress(track,progress);
            TextBlock metrics=null,books=null;
            Action refresh=delegate {
                double initial=progress.Width;progress.Width=165.0*n/Math.Max(total,1);
                if(initial!=progress.Width)Animate(progress,WidthProperty,initial,progress.Width,330);
                count.Text=n+" / "+total;
                status.Text=ProgressName(n,total);
                if(metrics==null)return;
                long minutes=j.ReadMinutes; long words=minutes*j.Speed;
                metrics.Text=Stats.Duration(minutes)+"    ·    约 "+Stats.Number(words)+" 字";

                metrics.ToolTip=metrics.Text;
                books.Text="相当于 "+Stats.BooksRead(words,0)+" 本《小王子》";
            };
            if(initialPicture!=null){initialPicture();initialPicture=null;}
            Art(body,skin,205,0,172);

            At(body,LabelBtn("添加计划",delegate { Edit(null); },false,"plus"),272,128,99,31);
            var scroll=PlanScroller(total,delegate {
                Plan p=null;
                int iconKind=-1;
                bool? painted=null;
                var tileImage=new Image{Width=23,Height=23,Stretch=Stretch.Uniform};
                double right=total>VisibleRows?9:0;
                var row=new PlanRow{Height=PlanStride};
                var divider=At(row,Box(skin.Line,0),59,0,277-right,1);
                var left=Frame(247-right,57);
                var tile=At(left,Box(null,Math.Min(12,skin.Radius)),12,10,38,38);
                tile.Child=tileImage;
                var name=L(left,"",62,6,182-right,16,skin.Ink,true);
                At(left,Icon(period==0?"clock":"calendar",skin.Muted,13),62,33);
                var duration=L(left,"",80,30,163-right,12,skin.Muted);
                var levels=Fit(left,"",155-right,29,87,19,11,skin.Accent,true,true);
                var circle=Box(null,skin.CheckCorner);
                if(skin.Design>0){tile.CornerRadius=Shape(19);circle.CornerRadius=Shape(13);}
                circle.Width=circle.Height=25;circle.HorizontalAlignment=HorizontalAlignment.Center;circle.VerticalAlignment=VerticalAlignment.Center;
                Button titleButton=null,editButton=null,markButton=null;
                UIElement check=null;
                Action<CheckIn> paint=delegate(CheckIn entry) {
                    bool done=entry!=null;
                    var shown=entry??p;
                    if(name.Text!=shown.Name)name.Text=shown.Name;
                    if(iconKind!=shown.IconKind) {
                        iconKind=shown.IconKind;
                        tile.Background=B(skin.Tile(iconKind));
                        tileImage.Source=Glyph(iconKind.ToString(),skin.TileInk(iconKind),1.8);
                    }
                    var detail=RowDetail(shown,entry);
                    if(duration.Text!=detail) {
                        duration.Text=detail;duration.ToolTip=detail;
                    }
                    var rank=shown.Levels;
                    if(levels.Text!=rank) {
                        levels.Text=rank;duration.Width=rank==""?163-right:74-right;
                    }
                    if(circle.RenderTransform!=Transform.Identity)circle.RenderTransform=Transform.Identity;
                    if(painted!=done) {
                        painted=done;
                        name.Foreground=B(done?skin.Muted:skin.Ink);
                        name.TextDecorations=done?TextDecorations.Strikethrough:null;
                        if(done && check==null)check=Icon("check",skin.CheckInk,18,skin.Style==1?3:2.6);
                        circle.Child=done?check:null;
                        circle.Background=B(done?skin.Good:null);
                        circle.BorderBrush=B(skin.Muted);circle.BorderThickness=new Thickness(done?0:1.6);circle.Opacity=done?1:.62;
                    }
                    PlanRow.Label(titleButton,shown.Name+" · "+(done?"取消打勾":"标记完成")+"\n"+Stats.Kinds[shown.Kind]+(rank==""?"":" · "+rank)+MemoTip(shown));
                    PlanRow.Label(markButton,(done?"取消完成 ":"完成 ")+p.Name);
                    PlanRow.Label(editButton,"编辑 "+p.Name);
                };
                Action toggle=delegate {
                    if(Journal.Day(DateTime.Today)!=day){Today();Toast("新的一天到了，请重新打勾。");return;}
                    bool done=j.Toggle(p,day);if(!Save())return;
                    n+=done?1:-1;
                    paint(done?j.Find(p,day):null);
                    if(SystemParameters.ClientAreaAnimation) {
                        var scale=new ScaleTransform(1,1,.5*circle.Width,.5*circle.Height);
                        circle.RenderTransform=scale;
                        var pop=new DoubleAnimation(.55,1,TimeSpan.FromMilliseconds(325)){EasingFunction=new BackEase{Amplitude=.5,EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
                        scale.BeginAnimation(ScaleTransform.ScaleXProperty,pop);scale.BeginAnimation(ScaleTransform.ScaleYProperty,pop);
                    }
                    refresh();
                    if(cards.Count>0)cards.Clear();
                    Signal(done?"checked":"unchecked",p.Id);
                    if(done && n==total)Signal("allDone",p.Id);
                    if(pluginBand!=null) {
                        // Reserve the same slot while the card is recalculated.
                        // The row controls, scroll animation and focus stay live.
                        if(waiting.Count!=0 || pluginJob!=null) {
                            pluginBand.Opacity=.65;pluginBand.IsEnabled=false;
                        } else Today();
                    }
                    Toast(done?(period==0?Stats.Cheer(p.Kind,n==total,p.Minutes):n==total?"所有目标都完成了，值得好好庆祝！":"又完成一个目标，离心愿更近了！"):"已取消打勾，按自己的节奏来。",done);
                };
                titleButton=At(row,Btn(left,"",toggle),1,2,247-right,57);
                editButton=At(row,Btn(Icon("edit",skin.Muted,17),"",delegate{Edit(p);},null,7),259-right,14,32,32);
                markButton=At(row,Btn(circle,"",toggle),294-right,7,46,46);
                row.Bind=delegate(int index) {
                    p=plans[index];
                    divider.Visibility=index==0?Visibility.Hidden:Visibility.Visible;
                    paint(j.Find(p,day));
                };
                return row;
            });
            At(body,Box(skin.Card,skin.Radius,scroll,skin.Line),18,168,354,scroll.Height+2);
            if(total==0) {
                double center=(scroll.Height-244)/2;
                EmptyArt(center);
                L(body,period==0?"想每天留点时间做什么？":"想在 "+ScopeTitle+" 完成什么？",30,275+center,330,16,skin.Ink,true).TextAlignment=TextAlignment.Center;
                At(body,LabelBtn("添加第一项",delegate {Edit(null);},true,"plus"),123,320+center,144,40);
            }
            if(period!=0)PeriodRecap();
            else if(ActiveCard!=null)DashboardCard(ActiveCard);
            else if(j.ReadingStats) {
                var read=Frame(354,96);
                At(read,Icon("0",skin.Accent,18),14,11);
                L(read,"累计阅读",39,10,168,14,skin.Accent,true);
                L(read,"详情",291,12,30,12,skin.Muted);
                At(read,Icon("next",skin.Muted,13),323,14);
                metrics=Fit(read,"",15,33,326,26,18,skin.Ink,true);
                books=L(read,"",15,66,325,13,skin.Muted);
                var summary=At(body,Btn(read,"阅读汇总与速度设置",History,skin.Tint),18,426,354,96);
                if(skin.Id=="pocket")((Border)summary.Content).Background=pocketMist;
                FinishStats(summary);
            }
            refresh();
            At(body,LabelBtn("成长记录",History,false,"chart"),18,533,171,37);
            At(body,LabelBtn("分享便签",Share,true,"share"),201,533,171,37);
        }
    }
}
