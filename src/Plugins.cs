using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Tuckshine {
    internal partial class Note {
        Action refreshPluginPanel;
        Grid pluginBand;

        ScrollViewer PluginScroll(StackPanel rows) {
            var view=new ScrollViewer {Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly};
            Smooth(view,74);return view;
        }
        TextBlock Paragraph(string text,double size,string color) {
            var block=T(text,size,color);block.TextWrapping=TextWrapping.Wrap;
            block.TextTrimming=TextTrimming.None;
            return block;
        }
        internal void PluginCenter() {
            var g=Page("插件中心",Settings,"返回设置");
            onPlugins=true;redraw=PluginCenter;
            var warnings=new List<string>();
            var plugins=Extension.Scan(Extension.Home,warnings);
            At(g,LabelBtn("授权",GrantList),225,6,62,33);
            var runs=new List<Button>();
            var cardLink=At(g,Frame(77,33),295,6);
            var banner=Frame(354,70);
            At(g,Box(skin.Tint,skin.Radius,banner),18,55,354,70);
            At(banner,Icon("plugin",skin.Accent,23),15,22);
            Fit(banner,BoardName+"  ·  "+ScopeTitle,51,9,286,23,15,skin.Ink,true);
            L(banner,"仅运行可信插件。点击插件名称查看权限。",51,37,294,12,skin.Muted);
            var list=new StackPanel{Width=331};
            At(g,PluginScroll(list),18,138,354,267);
            foreach(var plugin in plugins) {
                var item=plugin;
                var row=Frame(331,87);list.Children.Add(row);
                At(row,Box(skin.Card,skin.Radius,null,skin.Line),0,0,331,79);
                var info=Frame(226,72);
                Fit(info,item.Name,11,6,210,23,15,skin.Ink,true);
                string type=item.Export?"导出 "+item.Format.ToUpperInvariant():item.Allows("write")?"计划修改":item.Allows("card")?"进度卡片":"应用联动";
                L(info,type+"   ·   API "+Extension.ApiVersion+"   ·   v"+item.Version,11,32,216,12,skin.Muted);
                L(info,Authorized(item)?"已授权自动运行  ›":item.Events==""?"查看权限  ›":"可启用自动运行  ›",11,50,216,11,skin.Accent,true);
                At(row,Btn(info,"查看 "+item.Name+" 权限",delegate{PluginDetails(item);}),3,3,226,72);
                var run=At(row,LabelBtn("运行",delegate{StartExtension(item);},true),238,19,79,40);
                runs.Add(run);
            }
            if(plugins.Count==0) {
                var empty=Frame(331,172);list.Children.Add(empty);
                empty.Children.Add(Box(skin.Card,skin.Radius,null,skin.Line));
                At(empty,Icon("plugin",skin.Muted,34),149,26);
                L(empty,"还没有可用插件",10,78,311,16,skin.Ink,true).TextAlignment=TextAlignment.Center;
                L(empty,"放入插件子文件夹后，点击「刷新」。",10,110,311,13,skin.Muted).TextAlignment=TextAlignment.Center;
            }
            foreach(var warning in warnings) {
                var text=Paragraph(warning,12,skin.Muted);
                text.Margin=new Thickness(5,6,5,2);list.Children.Add(text);
            }
            // Job feedback is independent of the list. A plugin process must not
            // cause additional directory scans or move the user's scroll offset.
            var feedback=At(g,Frame(354,74),18,417);
            refreshPluginPanel=delegate {
                cardLink.Children.Clear();
                At(cardLink,LabelBtn("卡片 "+cards.Count,CardList),0,0,77,33);
                feedback.Children.Clear();
                foreach(var button in runs)EnabledFace(button,pluginJob==null);
                if(pluginJob!=null) {
                    At(feedback,LabelBtn("取消运行",delegate {waiting.Clear();if(pluginJob!=null)pluginJob.Cancel();}),1,14,124,36);
                    L(feedback,"正在运行，请稍候…",136,22,215,13,skin.Muted);
                } else {
                    var text=pluginStatus!=""?(pluginFailure?"未完成 · ":"")+pluginStatus:
                        "运行前会显示共享范围。修改计划需再次确认。\n右上角可查看自动授权和插件卡片。";
                    var status=At(feedback,Paragraph(text,13,pluginFailure?skin.Accent:skin.Muted),3,6,348,67);
                    status.TextTrimming=TextTrimming.CharacterEllipsis;status.ToolTip=text;
                }
            };
            refreshPluginPanel();
            At(g,LabelBtn("打开插件目录",delegate {
                try {OpenDirectory(Extension.Home);}catch(Exception ex){ReportError("打开失败",ex);}
            },false,"folder"),18,506,198,44);
            At(g,LabelBtn("刷新",PluginCenter,true,"restore"),227,506,145,44);
        }
        void Fact(StackPanel list,string label,string value) {
            var title=T(label,13,skin.Accent,true);title.Margin=new Thickness(0,5,0,4);
            list.Children.Add(title);
            var body=Paragraph(value,13,skin.Ink);body.Margin=new Thickness(0,0,0,13);
            list.Children.Add(body);
        }
        internal void PluginDetails(Extension plugin) {
            var g=Page("插件权限",PluginCenter,"返回插件中心");
            redraw=delegate{PluginDetails(plugin);};
            var list=new StackPanel{Width=314};
            var scope=BoardName+" · "+ScopeTitle;
            Fit(g,plugin.Name,20,55,344,31,19,skin.Ink,true);
            L(g,"API "+Extension.ApiVersion+"   ·   v"+plugin.Version+"   ·   "+(plugin.Export?"导出 "+plugin.Format.ToUpperInvariant():"应用联动"),20,88,346,13,skin.Muted);
            At(g,Box(skin.Card,skin.Radius,null,skin.Line),18,124,354,360);
            At(g,PluginScroll(list),26,136,338,335);
            Fact(list,"手动运行范围",scope+"\n计划名称、类别、图标、时长、优先程度、完成状态和标识。");
            Fact(list,"额外权限",plugin.Permissions==""?"无":plugin.AccessText);
            Fact(list,"自动运行"+(Authorized(plugin)?" · 已授权":" · 未开启"),plugin.TriggerText);
            Fact(list,"程序位置",plugin.FileName);
            Fact(list,"使用须知","权限控制兜晴提供的数据和可接受的结果。插件以当前系统用户权限运行，仍可自行联网或读写文件。");
            if(plugin.Events=="" && !Authorized(plugin)) {
                At(g,LabelBtn("返回插件中心",PluginCenter,true),18,506,354,44);
            } else {
                At(g,LabelBtn("返回",PluginCenter),18,506,120,44);
                var change=At(g,LabelBtn(Authorized(plugin)?"关闭自动运行":"启用自动运行",delegate{ManageAutomatic(plugin);},true),149,506,223,44);
                EnabledFace(change,pluginJob==null);
            }
        }
        void GrantList() {
            var g=Page("自动运行授权",PluginCenter,"返回插件中心");redraw=GrantList;
            L(g,"授权仅在当前缓存目录和程序位置有效。",19,64,353,13,skin.Muted);
            var list=new StackPanel {Width=330};
            At(g,PluginScroll(list),18,107,354,374);
            if(grants!=null)foreach(var key in grants.Ids) {
                var id=key;
                var row=Frame(330,78);list.Children.Add(row);
                At(row,Box(skin.Card,skin.Radius,null,skin.Line),0,0,330,70);
                var sub=subscriptions.Find(x=>x.Plugin.Id==id);
                Fit(row,sub==null?id:sub.Plugin.Name,12,9,206,23,15,skin.Ink,true);
                L(row,sub==null?"插件不可用":sub.Plugin.TriggerText,12,37,211,12,skin.Muted).ToolTip=id;
                var revoke=At(row,LabelBtn("撤销",delegate {
                    try {
                        PluginGrants.Set(folders.Home,store.Folder,Extension.Home,id,null);
                        waiting.RemoveAll(t=>t.Snapshot.Plugin.Id==id);
                        cards.RemoveAll(c=>c.Plugin==id);
                        LoadSubscriptions();GrantList();
                    }catch(Exception ex){ReportError("撤销失败",ex);}
                }),240,16,78,38);
                EnabledFace(revoke,pluginJob==null);
            }
            if(list.Children.Count==0)Fact(list,"暂无自动授权","在插件中心点击名称，查看权限和可订阅的事件。只有你明确开启后，插件才会自动运行。");
            At(g,LabelBtn("返回插件中心",PluginCenter,true),18,506,354,44);
        }

        PluginCard ActiveCard {
            get {
                if(period!=0 || j.ReadingStats || cards.Count==0)return null;
                for(int i=0;i<cards.Count;i++)if(cards[i].Scope==day)return cards[i];
                return null;
            }
        }
        void ShowPluginCard(PluginCard card) {
            cards.RemoveAll(c=>c.Plugin==card.Plugin);
            cards.Insert(0,card);
            if(cards.Count>32)cards.RemoveAt(cards.Count-1);
            if(home && !parkedHome && ActiveCard==card) {
                if(pluginBand!=null)DashboardCard(card);
                else RebuildForCard();
            }
        }
        void RebuildForCard() {
            var previous=toast;Today();
            if(previous!=null){toast=previous;root.Children.Add(toast);timer.Start();}
        }
        void FinishCardRefresh() {
            if(waiting.Count==0 && home && !parkedHome && pluginBand!=null && ActiveCard==null)RebuildForCard();
        }
        void DashboardCard(PluginCard card) {
            if(pluginBand==null)pluginBand=At(body,Frame(354,96),18,426);
            else pluginBand.Children.Clear();
            pluginBand.IsEnabled=true;pluginBand.Opacity=1;
            var panel=Frame(354,96);
            At(panel,Icon("plugin",skin.Accent,18),14,13);
            L(panel,card.Title,40,11,236,15,skin.Accent,true);
            L(panel,card.Progress<0?"查看":card.Progress+"%",277,12,48,13,skin.Accent,true).TextAlignment=TextAlignment.Right;
            At(panel,Icon("next",skin.Muted,13),328,15);
            var note=At(panel,Paragraph(card.Body,14,skin.Ink),15,37,324,40);
            note.TextTrimming=TextTrimming.CharacterEllipsis;
            if(card.Progress>=0) {
                At(panel,Box(skin.Card,3),15,81,324,5);
                At(panel,Box(skin.Accent,3),15,81,324*card.Progress/100.0,5);
            }
            At(pluginBand,Btn(panel,"查看插件卡片",CardList,skin.Tint),0,0,354,96);
        }
        internal void CardList() {
            var g=Page("插件卡片",PluginCenter,"返回插件中心");redraw=CardList;
            L(g,"仅保留本次运行的卡片。跨日或切换目录后清空。",19,63,353,12,skin.Muted);
            var list=new StackPanel{Width=328};
            At(g,PluginScroll(list),18,97,354,389);
            if(cards.Count==0)Fact(list,"还没有卡片","运行支持卡片的插件后，可在这里查看结果。在首页也可以按 Ctrl + J 打开。");
            foreach(var c in cards) {
                var stack=new StackPanel {Margin=new Thickness(14,10,14,12)};
                var card=Box(skin.Card,skin.Radius,stack,skin.Line);
                card.Margin=new Thickness(0,0,0,12);list.Children.Add(card);
                stack.Children.Add(T(c.Title==c.Name?c.Scope:c.Name+"  ·  "+c.Scope,12,skin.Muted));
                Fact(stack,c.Title+(c.Progress<0?"":"  ·  "+c.Progress+"%"),c.Body);
                if(c.Progress>=0) {
                    var line=Frame(296,6);
                    At(line,Box(skin.Tint,3),0,0,296,6);
                    At(line,Box(skin.Accent,3),0,0,296*c.Progress/100.0,6);
                    stack.Children.Add(line);
                }
            }
            At(g,LabelBtn("清空卡片",delegate{cards.Clear();CardList();}),18,506,144,44);
            At(g,LabelBtn("返回计划",Today,true),174,506,198,44);
        }
        bool ReviewChanges(string name,string scope,List<string> changes) {
            var content=Frame(376,486);
            content.Background=B(skin.Paper);
            var win=new Window {Title="兜晴 · 确认计划修改",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Width=Math.Min(396,SystemParameters.WorkArea.Width),
                Height=Math.Min(530,SystemParameters.WorkArea.Height),Background=B(skin.Paper),
                Content=new Viewbox {Child=content,Stretch=Stretch.Uniform}};
            L(content,"确认修改 "+changes.Count+" 项计划",18,13,340,20,skin.Ink,true);
            Fit(content,name+"  ·  "+scope,18,49,342,24,14,skin.Muted,false);
            var list=new StackPanel{Width=307};
            foreach(var change in changes) {
                var line=Paragraph(change,14,skin.Ink);line.Margin=new Thickness(12);
                var frame=Box(skin.Card,skin.Radius,line,skin.Line);frame.Margin=new Thickness(0,0,0,8);list.Children.Add(frame);
            }
            At(content,PluginScroll(list),16,88,344,306);
            L(content,"请逐项核对。点击「应用修改」会一次保存全部变更。",18,400,342,12,skin.Muted);
            var cancel=At(content,LabelBtn("取消",delegate{win.DialogResult=false;}),18,433,135,40);
            cancel.IsCancel=true;
            At(content,LabelBtn("应用修改",delegate{win.DialogResult=true;},true),165,433,193,40);
            win.Loaded+=delegate{cancel.Focus();};
            return win.ShowDialog()==true;
        }
    }
}
