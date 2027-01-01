using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;

namespace Tuckshine {
    internal partial class Note {
        sealed class Ticket {
            internal PluginSnapshot Snapshot;
            internal string Stamp,Output;
            internal int Revision;
        }
        sealed class Subscription {
            internal Extension Plugin;
            internal string Stamp;
            internal int Minutes;
        }
        CancellationTokenSource pluginJob;
        readonly List<Ticket> waiting=new List<Ticket>();
        readonly List<Subscription> subscriptions=new List<Subscription>();
        readonly List<PluginCard> cards=new List<PluginCard>();
        DispatcherTimer pluginTimer;
        string pluginStatus="",eventDay;
        bool onPlugins,pluginFailure,pluginPrompt,pluginStopped,eventsReady,pumpPosted;
        int pluginRevision;
        PluginGrants grants;

        void ResetPlugins() {
            if(pluginTimer!=null){pluginTimer.Stop();pluginTimer=null;}
            subscriptions.Clear();waiting.Clear();cards.Clear();
            grants=null;pluginRevision++;eventsReady=false;
            pluginStatus="";pluginFailure=false;
        }
        internal void StartPluginEvents() {
            if(eventsReady || pluginStopped)return;
            eventsReady=true;eventDay=Journal.Day(DateTime.Today);
            if(!File.Exists(Path.Combine(folders.Home,PluginGrants.Filename)))return;
            LoadSubscriptions();
            Signal("startup",null);
        }
        void LoadSubscriptions() {
            if(pluginTimer!=null){pluginTimer.Stop();pluginTimer=null;}
            subscriptions.Clear();grants=null;
            try {
                grants=new PluginGrants(folders.Home,store.Folder,Extension.Home);
                bool tick=false;
                foreach(string id in grants.Ids) {
                    try {
                        var e=Extension.Read(Path.Combine(Extension.Home,id));
                        if(e.Events=="")continue;
                        subscriptions.Add(new Subscription{Plugin=e,Stamp=grants.Get(id),Minutes=e.Interval});
                        tick|=e.Interval!=0;
                    } catch(Exception){pluginFailure=true;pluginStatus="自动插件 "+id+" 不可用，请检查授权。";}
                }
                if(tick) {
                    pluginTimer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(1)};
                    pluginTimer.Tick+=delegate{Signal("timer",null);};pluginTimer.Start();
                }
            } catch(Exception ex) {pluginFailure=true;pluginStatus="读取自动授权失败。"+ex.GetBaseException().Message;}
        }
        bool Authorized(Extension e) {return grants!=null && grants.Get(e.Id)!=null;}
        string Disclosure(Extension e) {
            return e.Name+"   v"+e.Version+"   ·   API "+Extension.ApiVersion+"\n"+e.FileName+
                "\n\n当前板块的名称、分类、图标、时长、优先程度和完成状态，含计划标识。"+
                (e.Permissions==""?"":"\n另含或申请 "+e.AccessText+"。")+
                "\n\n插件是以当前用户权限运行的本地程序，能自行联网或读写文件。只运行可信程序。";
        }
        async void ManageAutomatic(Extension plugin) {
            if(pluginPrompt || pluginJob!=null)return;
            pluginPrompt=true;
            try {
                var active=Authorized(plugin);
                var folder=store.Folder;
                string stamp=null;
                if(!active) {
                    var fingerprint=await Task.Run(()=>plugin.Fingerprint());
                    if(pluginStopped || folder!=store.Folder || !IsVisible)return;
                    if(MessageBox.Show(this,Disclosure(plugin)+"\n\n允许在此缓存目录下自动运行？\n"+
                        plugin.TriggerText+"。\n打勾类事件发送所在板块，其他事件发送每日计划。之后无需逐次确认，可随时关闭。",
                        "兜晴 · 自动运行授权",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                    stamp=fingerprint;
                }
                if(pluginStopped || folder!=store.Folder)return;
                PluginGrants.Set(folders.Home,folder,Extension.Home,plugin.Id,stamp);
                waiting.RemoveAll(t=>t.Snapshot.Plugin.Id==plugin.Id);
                if(active)cards.RemoveAll(c=>c.Plugin==plugin.Id);
                LoadSubscriptions();
                pluginFailure=false;pluginStatus=active?"自动运行已关闭。":"已授权。更改插件文件后须重新授权。";
                PluginCenter();
            } catch(Exception ex) {if(!pluginStopped)ReportError("更新自动运行失败",ex);}
            finally {pluginPrompt=false;Pump();}
        }
        void DaySignal(DateTime now) {
            if(!eventsReady || now.Date!=DateTime.Today)return;
            var key=Journal.Day(now);
            if(eventDay==key)return;
            eventDay=key;cards.Clear();pluginRevision++;
            waiting.Clear();
            Signal("dayChanged",null);
        }
        internal void Signal(string name,string id) {
            if(pluginStopped || subscriptions.Count==0)return;
            var now=DateTime.Today;
            foreach(var item in subscriptions) {
                var plugin=item.Plugin;
                if(!plugin.Listens(name))continue;
                if(name=="timer") {
                    if(--item.Minutes>0)continue;
                    item.Minutes=plugin.Interval;
                    if(waiting.Exists(t=>t.Snapshot.Plugin.Id==plugin.Id && t.Snapshot.Event=="timer"))continue;
                }
                if(waiting.Count>=16){pluginFailure=true;pluginStatus="自动任务已满，跳过后续事件。";break;}
                waiting.Add(new Ticket{Stamp=item.Stamp,Revision=pluginRevision,Snapshot=new PluginSnapshot(
                    plugin,j,id==null?0:period,id==null?now:targetDate,now,skin,name,id)});
            }
            Pump();
        }
        void Pump() {
            if(pumpPosted || pluginStopped || pluginPrompt || pluginJob!=null || waiting.Count==0)return;
            pumpPosted=true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(async delegate {
                pumpPosted=false;
                if(pluginStopped || pluginPrompt || pluginJob!=null || waiting.Count==0)return;
                var ticket=waiting[0];waiting.RemoveAt(0);
                if(ticket.Snapshot.Today!=DateTime.Today || grants==null || grants.Get(ticket.Snapshot.Plugin.Id)!=ticket.Stamp) {
                    FinishCardRefresh();Pump();return;
                }
                await ExecutePlugin(ticket);
            }));
        }
        async void StartExtension(Extension plugin) {
            if(pluginJob!=null || pluginPrompt || pluginStopped)return;
            pluginPrompt=true;
            try {
                var now=DateTime.Today;
                if(Journal.Day(now)!=day){CheckDay();PluginCenter();return;}
                string label=BoardName+" · "+ScopeTitle+" · "+BoardPlans.Count+" 项";
                if(MessageBox.Show(this,Disclosure(plugin)+"\n\n"+label+"\n确认运行一次？",
                    "兜晴 · 确认运行插件",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                string output=null;
                if(plugin.Export) {
                    string ext="."+plugin.Format;
                    var dialog=new Microsoft.Win32.SaveFileDialog{Title="选择插件导出的新文件",FileName="兜晴-"+Journal.Day(now)+"-"+BoardName+ext,
                        AddExtension=true,DefaultExt=ext,Filter=plugin.Format.ToUpperInvariant()+" 文件|*"+ext,OverwritePrompt=false};
                    if(dialog.ShowDialog(this)!=true)return;
                    output=dialog.FileName;
                }
                if(now!=DateTime.Today || pluginStopped){Toast("日期已变化，请重新确认范围。");return;}
                var ticket=new Ticket{Snapshot=new PluginSnapshot(plugin,j,period,targetDate,now,skin),
                    Revision=pluginRevision,Output=output};
                pluginPrompt=false;
                await ExecutePlugin(ticket);
            } catch(Exception ex){if(!pluginStopped)ReportError("插件未能运行",ex);}
            finally {pluginPrompt=false;Pump();}
        }
        static PluginReply ProcessTicket(Ticket task,string cache,CancellationToken token) {
            var input=task.Snapshot;
            string raw=input.Plugin.Run(input.Build(token),task.Output,cache,token,600000,task.Stamp);
            token.ThrowIfCancellationRequested();
            if(input.Plugin.Export)return new PluginReply {Message=raw};
            return PluginReply.Parse(input,raw);
        }
        bool IsCurrent(Ticket task) {
            var input=task.Snapshot;
            return task.Revision==pluginRevision && input.Today==DateTime.Today && period==input.Period &&
                (period==0 || Journal.ScopeOf(period,targetDate)==input.ScopeKey);
        }
        async Task ExecutePlugin(Ticket task) {
            if(pluginJob!=null || pluginStopped)return;
            var job=new CancellationTokenSource();
            pluginJob=job;pluginStatus="";pluginFailure=false;
            var input=task.Snapshot;
            var plugin=input.Plugin;
            var cache=store.Folder;
            if(onPlugins && refreshPluginPanel!=null)refreshPluginPanel();
            try {
                var result=await Task.Run(()=>ProcessTicket(task,cache,job.Token));
                job.Token.ThrowIfCancellationRequested();
                if(task.Stamp!=null && task.Revision!=pluginRevision)return;
                pluginStatus=result.Message;
                if(result.Changes.Count!=0) {
                    if(!IsCurrent(task) || !onPlugins || !IsVisible)
                        throw new InvalidOperationException("板块、数据或页面已变化，未应用修改。请重新运行。");
                    List<string> lines;
                    var next=result.Preview(input,j,out lines);
                    if(!ReviewChanges(plugin.Name,input.ScopeKey,lines)) {pluginStatus="已取消，计划未改变。";return;}
                    job.Token.ThrowIfCancellationRequested();
                    if(!IsCurrent(task))throw new InvalidOperationException("数据已变化，请重新运行。");
                    j=next;
                    if(!Save())throw new IOException("保存失败，已恢复原记录。");
                    writer.Flush();
                    if(HandleFailure())throw new IOException("写入未完成。");
                    cards.Clear();
                    pluginStatus="已应用 "+lines.Count+" 项修改。";
                } else if(result.Card!=null && task.Revision==pluginRevision && input.Today==DateTime.Today) {
                    ShowPluginCard(result.Card);
                }
            } catch(OperationCanceledException) {pluginStatus="已取消运行。";}
            catch(Exception ex) {pluginFailure=true;pluginStatus=plugin.Name+" · "+ex.GetBaseException().Message;}
            finally {
                pluginJob=null;job.Dispose();
                if(!pluginStopped) {
                    if(onPlugins && refreshPluginPanel!=null)refreshPluginPanel();
                    else if(task.Stamp==null && IsVisible)Toast("插件已结束，请查看插件中心。");
                    FinishCardRefresh();
                    Pump();
                }
            }
        }
    }
}
