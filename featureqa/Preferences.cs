using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO.Compression;

namespace Tuckshine {
    internal partial class FeatureChecks {
        static CheckBox Reading(Note w) {
            Layout(w);
            return All<CheckBox>(w.root).Single(c=>AutomationProperties.GetName(c)=="阅读统计");
        }
        static void SetReading(Note w, bool enabled) {
            var box=Reading(w);
            if(!box.IsEnabled || box.IsChecked==enabled)throw new Exception("Unexpected reading switch state");
            box.IsChecked=enabled;Layout(w);w.writer.Flush();
            if(Reading(w).IsChecked!=enabled)throw new Exception("Reading switch changed unexpectedly");
        }
        static bool Shows(Note w,string content) {
            Layout(w);
            return All<TextBlock>(w.root).Any(t=>t.Text.Contains(content));
        }
        // Check the behavior of optional reading flags in the XML.
        static void ReadingStorage() {
            var disk=new Store(PathOf("preference-stores/old"));
            Directory.CreateDirectory(disk.Folder);
            File.WriteAllText(disk.FileName,"<Journal><Plans><Plan><Name>书</Name><Id>a</Id><Minutes>30</Minutes></Plan></Plans>"+
                "<Log><CheckIn><Name>书</Name><Id>a</Id><Minutes>25</Minutes><Date>2025-10-01</Date></CheckIn></Log>"+
                "<Speed>415</Speed><LayoutVersion>1</LayoutVersion></Journal>");
            var j=disk.Load();var p=j.Plans[0];
            Check(!j.ReadingStats && j.ReadMinutes==25 && j.Words==10375,"a journal without a saved preference starts off and keeps totals");
            disk.Save(j);var basis=j.Source;
            j.ReadingStats=false;j.Toggle(p,"2025-10-02");
            j.Toggle(p,"2025-10-03");
            Check(j.Log.Count==3 && j.ReadMinutes==25 && j.Log.Last().SkipReading,"paused check-ins stay in the ordinary journal");
            disk.SaveChanges(j,ref basis);
            j=disk.Load();p=j.Plans[0];
            Check(!j.ReadingStats && j.ReadMinutes==25 && j.Log.Skip(1).All(e=>e.SkipReading) && File.Exists(disk.Changes),"recover statistics preference and exclusions from pending changes");
            j.ReadingStats=true;
            Check(j.Toggle(p,"2025-10-04") && j.ReadMinutes==55 && j.Words==22825,"resume without backfilling paused days");
            Check(!j.Toggle(p,"2025-10-02") && j.ReadMinutes==55,"undo a paused check-in after resuming");
            j.ReadingStats=false;
            Check(!j.Toggle(p,"2025-10-01") && j.ReadMinutes==30,"undo a previously counted check-in while paused");
            p.Kind=12;p.Minutes=90;
            Check(j.ReadMinutes==30 && j.Log.Count==2 && j.Log.First().Kind==0,"later plan changes preserve both snapshots");
            disk.Save(j);
            var reopened=disk.Load();
            Check(!reopened.ReadingStats && reopened.Speed==415 && reopened.ReadMinutes==30 &&
                reopened.Log[0].SkipReading && !reopened.Log[1].SkipReading && reopened.Log[0].Date=="2025-10-03","full save preserves counted and paused check-ins");
            var profile=new CacheFolders(PathOf("preference-stores/Tuckshine"));
            var next=PathOf("preference-stores/moved");
            Journal migrated;
            profile.Change(disk.Folder,next,false,true,out migrated);
            Check(!migrated.ReadingStats && migrated.ReadMinutes==30 && profile.Open().Load().Log.Count==2,"migration preserves paused status without dropping check-ins");
            string backup=PathOf("reading-backup.zip");
            CacheFolders.Backup(next,backup);
            var restored=new Store(PathOf("preference-stores/unpacked"));
            Directory.CreateDirectory(restored.Folder);
            using(var file=File.OpenRead(backup))
            using(var zip=new ZipArchive(file,ZipArchiveMode.Read)) {
                using(var input=zip.GetEntry(Store.JournalName).Open())
                using(var dest=File.Create(restored.FileName))input.CopyTo(dest);
            }
            reopened=restored.Load();
            Check(!reopened.ReadingStats && reopened.ReadMinutes==30 && reopened.Log.First().SkipReading,"ZIP restoration retains statistics exclusions");
        }
        static void FirstRunReading(){
            var paths=new CacheFolders(PathOf("first-reading/Tuckshine"));
            var disk=paths.Open();var j=disk.Load();var w=new Note(disk,j,paths);
            string today=Journal.Day(DateTime.Today);
            Press(w,"添加第一项");Field(w).Text="读书";Press(w,"选择类别");Press(w,"类别 阅读");Press(w,"保存计划");
            Press(w,"完成 读书");w.writer.Flush();
            Check(!j.ReadingStats && j.Count(today)==1 && j.ReadMinutes==0 && j.Log.Single().SkipReading &&
                !w.ShareText().Contains("累计阅读") && !Shows(w,"累计阅读"),"first-run reading is a normal check-in without reporting");
            w.Close();
            Check(File.ReadAllText(disk.FileName).Contains("<ReadingStats>false</ReadingStats>"),"disabled choice is written explicitly");
            j=disk.Load();w=new Note(disk,j,paths);w.History();
            Check(Reading(w).IsChecked==false && Shows(w,"读书") && !Shows(w,"默读速度"),"growth opens with stats disabled after the first restart");
            SetReading(w,true);
            Check(File.Exists(disk.Changes) && disk.Load().ReadingStats && j.ReadMinutes==0,"opt-in survives pending changes without counting earlier work");
            w.Close();
            Check(File.ReadAllText(disk.FileName).Contains("<ReadingStats>true</ReadingStats>"),"opt-in is written explicitly to the full journal");
            j=disk.Load();w=new Note(disk,j,paths);w.Settings();
            Check(Reading(w).IsChecked==true && j.ReadMinutes==0,"opt-in persists on restart without retroactive credit");
            w.Today();Press(w,"取消完成 读书");Press(w,"完成 读书");w.writer.Flush();
            Check(j.ReadMinutes==30 && j.Words==11700 && disk.Load().ReadingStats && w.ShareText().Contains("11,700"),"new work after enabling is counted exactly once");
            w.Settings();SetReading(w,false);
            Check(!disk.Load().ReadingStats && disk.Load().ReadMinutes==30,"an explicit opt-out overrides an enabled base snapshot");
            w.Close();
            j=disk.Load();w=new Note(disk,j,paths);
            Check(!j.ReadingStats && j.ReadMinutes==30 && j.Count(today)==1 && !Shows(w,"累计阅读"),"opt-out persists while preserving the previous total");
            w.Close();
        }
        static void Preferences(){
            FirstRunReading();
            ReadingStorage();
            var paths=new CacheFolders(PathOf("preferences/Tuckshine"));
            var disk=paths.Open();
            var j=disk.Load();
            var w=new Note(disk,j,paths);
            Check(!j.ReadingStats && Find(w,"阅读汇总与速度设置")==null && w.planViewport.Height==354,"reading starts disabled with room for six rows");
            Press(w,"设置");
            var toggle=Reading(w);
            Check(toggle.IsChecked==false && toggle.Focusable && All<TextBlock>(toggle).Any(t=>t.Text=="阅读统计"),"visible keyboard-accessible switch in settings");
            Check(!w.ShareText().Contains("累计阅读") && w.Card().Height==219,"default share output contains no reading summary");
            w.Today();
            Check(Find(w,"阅读汇总与速度设置")==null && w.planViewport.Height==354,"empty daily panel expands when reading is paused");
            Shot(w,"empty-paused");
            var today=Journal.Day(DateTime.Today);
            var names=new[]{"晨间阅读","跟读英语","整理项目文档","午间散步","练字","睡前读书"};
            var kinds=new[]{0,3,13,31,2,0};
            var minutes=new[]{30,20,45,15,30,20};
            for(int n=0;n<6;n++)j.Plans.Add(new Plan{Name=names[n],Minutes=minutes[n],Kind=kinds[n],Importance=n==2?3:0});
            w.Settings();SetReading(w,true);
            Check(disk.Load().ReadingStats,"user can opt in from settings");
            j.Toggle(j.Plans[0],today);
            j.Toggle(j.Plans[1],today);
            w.Today();
            Shot(w,"reading-on");
            Check(Shows(w,"11,700") && w.ShareText().Contains("11,700") && w.Card().Height==219+6*57+110,"normal home and sharing include counted reading");
            w.History();Layout(w);
            Check(Reading(w).IsChecked==true && Shows(w,"默读速度") && Shows(w,"小王子"),"growth page exposes the same preference");
            Shot(w,"growth-on");
            Field(w).Text="445";
            SetReading(w,false);
            Check(!Shows(w,"累计阅读") && !Shows(w,"默读速度") && !Shows(w,"小王子") && Shows(w,"最近打勾"),"only the reading report is hidden in growth");
            SetReading(w,true);
            Check(Field(w).Text=="445" && j.Speed==390,"speed draft survives a round trip without being committed");
            SetReading(w,false);w.Today();
            Check(j.ReadMinutes==30 && !j.ReadingStats && !disk.Load().ReadingStats,"prior total is intact after pausing");
            Check(!Shows(w,"累计阅读") && !Shows(w,"小王子") && Find(w,"完成 睡前读书")!=null &&
                w.planViewport.Height==354 && w.planMotion.Destination==0,"six complete rows replace the reading summary");
            Press(w,"完成 睡前读书");
            Check(j.Log.Count==3 && j.ReadMinutes==30 && j.Log.Last().SkipReading && j.Count(today)==3,"normal daily progress while paused");
            w.Today();Shot(w,"reading-off");
            Press(w,"设置");
            Check(Reading(w).IsChecked==false && !disk.Load().ReadingStats,"settings reflect the growth-page switch");
            LocationShot(w,"settings-off",@"C:\Users\Demo\AppData\Local\Tuckshine");
            w.SetZoom(87);var area=SystemParameters.WorkArea;
            w.FinishDrag(area,area.Left+42,area.Top+44,true);
            int old=w.Percent;
            Press(w,"恢复默认位置");w.writer.Flush();
            var saved=disk.Load();var refBox=Note.FitWindow(area,old,double.NaN,double.NaN);
            Check(saved.DefaultCorner && saved.Dock==DockEdge.None && saved.Zoom==old && w.Percent==old &&
                Math.Abs(w.Left-refBox.Left)<1 && Math.Abs(w.Top-refBox.Top)<1 && saved.SnapToEdges && !saved.ReadingStats,
                "settings restores position without changing zoom, snap or statistics");
            w.writer.Finish();w.Close();
            j=disk.Load();w=new Note(disk,j,paths);
            Check(Math.Abs(w.Left-refBox.Left)<1 && Math.Abs(w.Top-refBox.Top)<1 && w.Percent==old &&
                !j.ReadingStats && j.ReadMinutes==30 && j.Log.Count==3 && j.Speed==390,"relaunch retains both preferences");
            w.History();Shot(w,"growth-off");
            Check(All<TextBlock>(w.root).Any(t=>(t.ToolTip as string??"").Contains("未计入阅读统计")),"history identifies skipped check-ins");
            w.Today();w.Share();
            Check(!All<CheckBox>(w.root).Any() && w.ShareText().Contains("睡前读书") &&
                !w.ShareText().Contains("累计阅读") && w.Card().Height==219+6*57 && !Shows(w,"小王子"),
                "share text and PNG omit reading totals even with share inclusion set");
            Shot(w,"share-off");
            foreach(int period in new[]{1,2}){
                w.OpenPeriod(period,DateTime.Today);
                Check(!Shows(w,"其中阅读") && Shows(w,"每日打卡") && Shows(w,"3 次") && w.planViewport.Height==244 &&
                    !w.ShareText().Contains("累计阅读"),"summary still shows daily progress without reading in period "+period);
            }
            w.OpenPeriod(0,DateTime.Today);w.Settings();SetReading(w,true);
            foreach(int period in new[]{1,2}){
                w.OpenPeriod(period,DateTime.Today);
                Check(Shows(w,"其中阅读 30 分钟") && !Shows(w,"其中阅读 50 分钟"),"period reading excludes paused work "+period);
            }
            w.OpenPeriod(0,DateTime.Today);w.History();
            Check(Reading(w).IsChecked==true && Shows(w,"11,700") && j.ReadMinutes==30,"statistics resume from previous total");
            w.withReading=false;
            SetReading(w,false);SetReading(w,true);
            Check(!w.ShareText().Contains("累计阅读") && w.Card().Height==219+6*57,"per-share opt-out independent of global switch");
            w.Today();w.planMotion.Jump(9999);Press(w,"取消完成 睡前读书");
            Check(j.ReadMinutes==30,"undo does not subtract a skipped reading session");
            Press(w,"完成 睡前读书");
            Check(j.ReadMinutes==50 && !j.Log.Last().SkipReading,"fresh check-in after resuming counts once");
            foreach(int index in new[]{0,24,74,108,349,365}){
                w.skin=StyleLibrary.Get(index);w.Settings();Layout(w);
                if(index==0)LocationShot(w,"settings-dark",@"D:\Tuckshine\我的计划");
                Check(Reading(w).IsChecked==true && Find(w,"恢复默认位置")!=null,"themed settings controls "+(index+1));
                SetReading(w,false);w.Today();Layout(w);
                if(index==0)Shot(w,"reading-dark");
                w.History();SetReading(w,true);
            }
            for(int i=0;i<40;i++)j.Plans.Add(new Plan{Name="长清单 "+i,Minutes=15,Kind=3});
            w.Today();w.planMotion.Jump(61*12.5);
            w.Settings();SetReading(w,false);w.Today();
            Check(Math.Abs(w.planMotion.Destination-59*12.5)<.001,"toggle preserves the fractional list position");
            w.planMotion.Jump(99999);w.History();SetReading(w,true);w.Today();
            Check(w.planMotion.Destination==61*42 && Find(w,"完成 长清单 39")!=null,"last item stays visible when restoring four rows");
            w.Settings();SetReading(w,false);w.Today();
            Check(w.planMotion.Destination==59*40 && Find(w,"完成 长清单 39")!=null,"last item stays visible in six rows");
            w.Settings();SetReading(w,true);
            w.writer.Finish();w.Close();
        }
    }
}
