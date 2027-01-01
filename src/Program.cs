using System;
using System.Threading;
using System.Windows;
using System.Reflection;
[assembly:AssemblyTitle("兜晴 Tuckshine · 桌面便签")]
[assembly:AssemblyProduct("兜晴 Tuckshine")]
[assembly:AssemblyCompany("cxzgwing")]
[assembly:AssemblyMetadata("Author","cxzgwing")]
[assembly:AssemblyVersion(Tuckshine.Brand.Version+".0")]
[assembly:AssemblyFileVersion(Tuckshine.Brand.Version+".0")]
[assembly:AssemblyInformationalVersion(Tuckshine.Brand.Version)]
namespace Tuckshine {
    internal static class Program {
        [STAThread] public static void Main() {
            bool first;
            // Only one instance may write to the local profile.
            using(var one=new Mutex(true,@"Local\Tuckshine_Desktop",out first)) {
                const string signal=@"Local\Tuckshine_Show";
                if(!first) {
                    try { using(var existing=EventWaitHandle.OpenExisting(signal))existing.Set(); }
                    catch(WaitHandleCannotBeOpenedException) {MessageBox.Show("已有一个实例正在运行。请从系统托盘退出后再打开兜晴。","兜晴");}
                    return;
                }
                try {
                    // This small, mostly static surface uses less private memory without a GPU context.
                    System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
                    var app=new Application();
                    var folders=new CacheFolders(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tuckshine"));
                    Store store;
                    try {store=folders.Open();}
                    catch(Exception problem) {
                        if(!System.IO.File.Exists(folders.Route) || MessageBox.Show(
                            problem.Message+"\n\n是否改用默认缓存目录？原文件保留在原位置。选“否”将退出，可在连接原磁盘后重试。",
                            "兜晴 · 缓存目录不可用",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                        folders.UseDefault();store=folders.Open();
                    }
                    var data=store.Load();
                    if(store.Recovered) MessageBox.Show("已从可用的账本或备份恢复数据。请核对最近的打勾记录。\n原文件若存在，已留存在 "+store.Folder+" 目录。","兜晴");
                    var window=new Note(store,data,folders);
                    window.EnableTray();
                    using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset,signal)) {
                        var registration=ThreadPool.RegisterWaitForSingleObject(wake,delegate(object unused,bool expired) {
                            if(!app.Dispatcher.HasShutdownStarted)app.Dispatcher.BeginInvoke(new Action(window.RestoreNote));
                        },null,Timeout.Infinite,false);
                        try {app.Run(window);}
                        finally {registration.Unregister(null);}
                    }
                } catch(Exception ex) {
                    MessageBox.Show("兜晴无法继续运行。请检查本地数据或目录权限。\n"+ex.GetBaseException().Message,"兜晴",MessageBoxButton.OK,MessageBoxImage.Warning);
                } finally { one.ReleaseMutex(); }
            }
        }
    }
}
