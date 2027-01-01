using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Diagnostics;
using Microsoft.Win32;

namespace Tuckshine {
    internal partial class Note {
        void AttachStore(Store next,Journal data) {
            preview=null;daily=null;
            store=next;j=data;
            Writer mine=null;
            mine=new Writer(next,data,delegate{Dispatcher.BeginInvoke(new Action(delegate {
                if(writer==mine)HandleFailure();
            }));});
            writer=mine;
        }
        static void OpenDirectory(string folder) {
            if(!Directory.Exists(folder))Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo("explorer.exe","\""+folder+"\"") {UseShellExecute=false});
        }
        void ReportError(string action,Exception e) {
            MessageBox.Show(this,action+"。\n"+e.GetBaseException().Message,"兜晴",MessageBoxButton.OK,MessageBoxImage.Warning);
        }
        void FlushForTransfer() {
            CommitZoom();writer.Finish();
            if(HandleFailure())throw new IOException("请确认数据已成功保存后重试。");
            if(!Directory.Exists(store.Folder))throw new IOException("当前缓存目录不可用。");
        }
        internal void Settings() {
            PrepareStyle();
            var g=Page("设置");
            L(g,"v"+Brand.Version,246,13,120,13,skin.Muted).TextAlignment=TextAlignment.Right;
            Preferences(g);
            var panel=Frame(354,225);
            panel.Children.Add(Box(skin.Card,skin.Radius,null,skin.Line));
            At(g,panel,18,189);
            At(panel,Icon("folder",skin.Accent,21),15,15);
            L(panel,"缓存文件夹",44,14,201,16,skin.Ink,true);
            L(panel,j.Plans.Count+" 项计划 · "+j.Log.Count+" 次打卡",154,16,183,12,skin.Muted).TextAlignment=TextAlignment.Right;
            var field=At(panel,new TextBox{Text=store.Folder,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,FontSize=13,
                FontFamily=TypefaceFor(skin.Font),Foreground=B(skin.Muted),BorderThickness=new Thickness(0),Padding=new Thickness(0),
                Background=Brushes.Transparent,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                ToolTip=store.Folder},15,44,325,46);
            field.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
            At(panel,LabelBtn("打开缓存文件夹",delegate {
                try {OpenDirectory(store.Folder);} catch(Exception ex) {ReportError("无法打开缓存文件夹",ex);}
            }),15,98,157,38);
            At(panel,LabelBtn("设置缓存文件夹",delegate{SetCache(store.Folder);},true),182,98,157,38);
            var backup=At(panel,LabelBtn("导出缓存备份",delegate{
                try {
                    FlushForTransfer();
                    if(!CacheFolders.HasFiles(store.Folder)){Toast("还没有需要备份的数据。");return;}
                    string output=PickZip();
                    if(output==null)return;
                    CacheFolders.Backup(store.Folder,output);
                    Toast("备份已保存并通过校验。",true);
                }catch(Exception ex){ReportError("备份未完成",ex);}
            },false,"backup"),15,146,324,38);
            System.Windows.Automation.AutomationProperties.SetHelpText(backup,"备份包含本机账本、已有账本备份和自定义皮肤。");
            Fit(panel,"恢复时请将备份解压至空目录，再选择该目录。",16,191,322,23,12,skin.Muted,false);
            var plug=Frame(350,64);
            At(plug,Icon("plugin",skin.Accent,22),14,21);
            L(plug,"插件中心",44,9,200,16,skin.Ink,true);
            L(plug,"导出、应用联动、卡片与自动授权",44,34,272,12,skin.Muted);
            At(plug,Icon("next",skin.Muted,18),316,23);
            At(g,Btn(plug,"插件中心",PluginCenter,skin.Card,skin.Radius,skin.Line),18,426,354,66);
            At(g,LabelBtn("更换皮肤",Skins,false,"skin"),18,506,168,42);
            At(g,DailyStyleButton(),199,506,173,42);
            redraw=Settings;
        }
        string PickZip() {
            var dlg=new SaveFileDialog{FileName="兜晴备份-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip",
                Filter="兜晴缓存备份 (*.zip)|*.zip",DefaultExt=".zip",AddExtension=true,
                Title="导出兜晴缓存备份 · 请使用新文件名",OverwritePrompt=false};
            return dlg.ShowDialog(this)==true?dlg.FileName:null;
        }
        // Load the system folder picker only when the user requests it.
        sealed class DialogOwner:System.Windows.Forms.IWin32Window {
            public IntPtr Handle {get;private set;}
            internal DialogOwner(Window window) {Handle=new WindowInteropHelper(window).Handle;}
        }
        void Browse(TextBox input) {
            try {
                using(var dialog=new System.Windows.Forms.FolderBrowserDialog()) {
                    dialog.Description="选择空文件夹，或选择已解压的兜晴缓存目录";
                    dialog.ShowNewFolderButton=true;
                    if(Directory.Exists(input.Text))dialog.SelectedPath=input.Text;
                    if(dialog.ShowDialog(new DialogOwner(this))==System.Windows.Forms.DialogResult.OK)input.Text=dialog.SelectedPath;
                }
            }catch(Exception ex){ReportError("无法打开目录选择窗口，请直接输入路径",ex);}
        }
        void SetCache(string path) {
            var g=Page("设置缓存文件夹",Settings,"返回设置");
            L(g,"当前位置",19,64,346,14,skin.Ink,true);
            PathBlock(g,store.Folder,18,93,354,65);
            L(g,"新位置",19,180,346,14,skin.Ink,true);
            var input=Field(g,path,182,18,209,266);
            At(g,LabelBtn("浏览",delegate{Browse(input);}),293,209,79,42);
            At(g,LabelBtn("使用默认路径",delegate{input.Text=folders.Home;input.SelectAll();}),18,268,162,38);
            L(g,"可以直接粘贴完整路径",187,276,185,13,skin.Muted).TextAlignment=TextAlignment.Right;
            L(g,"请选择空文件夹或已有兜晴数据的文件夹。",19,344,353,13,skin.Muted);
            L(g,"选择空目录后可以迁移旧数据，也可以从空白开始。",19,371,354,13,skin.Muted);
            L(g,"下一步可先备份，原目录中的文件会保留。",19,398,354,13,skin.Muted);
            At(g,LabelBtn("取消",Settings),18,507,129,43);
            var next=At(g,LabelBtn("下一步",delegate {
                try {
                    string dest=CacheFolders.Canonical(input.Text.Trim().Trim('"'));
                    bool existing=folders.Inspect(store.Folder,dest);
                    FlushForTransfer();
                    TransferPage(dest,existing,CacheFolders.HasFiles(store.Folder));
                }catch(Exception ex){ReportError("暂时无法使用该目录",ex);}
            },true,"next"),159,507,213,43);
            next.IsDefault=true;
            if(IsLoaded){input.Focus();input.SelectAll();}
            redraw=delegate{SetCache(input.Text);};
        }
        void PathBlock(Grid g,string text,double x,double y,double width,double height) {
            var path=new TextBox{Text=text,IsReadOnly=true,FontSize=13,Foreground=B(skin.Ink),Background=Brushes.Transparent,
                TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalContentAlignment=VerticalAlignment.Center,
                Padding=new Thickness(9,3,9,3),BorderThickness=new Thickness(0),FontFamily=TypefaceFor(skin.Font),ToolTip=text};
            At(g,Box(skin.Tint,Math.Min(skin.Radius,10),path),x,y,width,height);
        }
        void TransferPage(string dest,bool existing,bool hasData) {
            var g=Page("确认切换",delegate{SetCache(dest);},"返回选择目录");
            L(g,"新缓存文件夹",20,60,352,15,skin.Ink,true);
            PathBlock(g,dest,18,91,354,69);
            L(g,existing?"目标已有兜晴数据，不会覆盖或合并。":"目标为空，可以从这里开始新的记录。",20,178,353,14,skin.Accent,true);
            L(g,hasData?"当前缓存会留在原目录，切换后不再同步。":"当前目录没有账本或自定义皮肤。",20,209,353,13,skin.Muted);
            if(hasData&&!existing) {
                At(g,LabelBtn("迁移旧数据并切换",delegate{Transfer(dest,false,true,false);},true,"folder"),18,254,354,46);
                L(g,"复制账本与皮肤，逐个校验后切换。",20,310,353,13,skin.Muted);
            }
            if(hasData) {
                At(g,LabelBtn("导出备份并切换",delegate{Transfer(dest,existing,false,true);},existing,"backup"),18,349,354,46);
                L(g,existing?"备份当前缓存为 ZIP，再打开目标数据。":"备份当前缓存为 ZIP，再从空白开始。",20,407,353,13,skin.Muted);
            }
            At(g,LabelBtn("取消",Settings),18,502,122,45);
            At(g,LabelBtn(existing?"切换到已有数据":"启用空白目录",delegate{Transfer(dest,existing,false,false);},!hasData),151,502,221,45);
            redraw=delegate{TransferPage(dest,existing,hasData);};
        }
        void Transfer(string dest,bool existing,bool migrate,bool backup) {
            string zip=backup?PickZip():null;
            if(backup && zip==null)return;
            try {
                Mouse.OverrideCursor=Cursors.Wait;
                ApplyFolder(dest,existing,migrate,zip);
                Toast(migrate?"迁移完成，旧目录已保留。":backup?"备份完成，已切换缓存目录。":"已切换缓存目录。",true);
            } catch(Exception ex){ReportError("切换缓存目录未完成",ex);}
            finally {Mouse.OverrideCursor=null;}
        }
        internal void ApplyFolder(string dest,bool existing,bool migrate,string zip) {
            if(pluginJob!=null || pluginPrompt)throw new IOException("插件正在运行，请在插件结束后切换。");
            FlushForTransfer();
            if(zip!=null)CacheFolders.Backup(store.Folder,zip,dest);
            Journal data;
            var next=folders.Change(store.Folder,dest,existing,migrate,out data);
            ResetPlugins();
            AttachStore(next,data);
            skins=Skin.Builtins();skins.AddRange(SkinFile.Load(store.Folder));
            bool changed=j.EnsureLayout();changed|=j.EnsureTheme();
            skin=ResolveStyle(DateTime.Today);
            Topmost=j.Pinned;
            ApplySavedLayout(WorkArea(j.X,j.Y,BaseW*j.Zoom*.01,BaseH*j.Zoom*.01));
            period=0;targetDate=DateTime.Today;followCurrent=true;offset=0;
            if(changed)Save();
            eventsReady=true;eventDay=Journal.Day(DateTime.Today);LoadSubscriptions();
            Settings();
            if(next.Recovered)MessageBox.Show(this,"目标目录含损坏的账本，已使用可读的备份。请核对最近的打卡记录。","兜晴");
        }
    }
}
