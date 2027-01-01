using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Tuckshine {
    internal partial class FeatureChecks {
        static void FolderChecks() {
            string home=PathOf("Tuckshine"), path=PathOf("另一个目录"), third=PathOf("profile3"), backup=PathOf("my-archive.zip");
            var config=new CacheFolders(home);
            var separate=new Store(PathOf("OtherProfile"));
            var sample=Journal.Defaults();
            sample.Plans.Add(new Plan{Name="独立便签",Kind=1,Minutes=15});
            separate.Save(sample);
            var start=config.Open();var j=start.Load();
            Check(start.Folder==home && j.Plans.Count==0 && j.Log.Count==0 && j.ReadMinutes==0 && !CacheFolders.HasFiles(home),"first run uses the chosen folder only");
            Check(separate.Load().Plans.Count==1,"no changes to a different profile");
            Check(!config.Inspect(home,path),"nonexistent destination can become new profile");
            foreach(string bad in new[]{"", "file", @"X:\", @"\\test\example", "C:relative", "C:\\a:alternate", @"C:\home\"+new string('a',184)})
                Fails(()=>CacheFolders.Canonical(bad),"reject invalid cache location");
            Fails(()=>config.Inspect(home,home),"same folder rejected");
            Fails(()=>config.Inspect(home,Path.Combine(home,"nested")),"child rejected");
            Fails(()=>config.Inspect(home,root),"parent rejected");
            var unrelated=PathOf("unrelated");
            Directory.CreateDirectory(unrelated);
            var keep=Path.Combine(unrelated,"keep.txt");File.WriteAllText(keep,"test");
            Fails(()=>config.Inspect(home,unrelated),"nonempty unrelated folder rejected");
            Fails(()=>config.Inspect(home,keep),"file path rejected");
            Check(File.ReadAllText(keep)=="test","unrelated contents retained");
            Fails(()=>CacheFolders.Backup(home,backup),"no empty backup");
            var today=Journal.Day(new DateTime(2027,1,7));
            var p=new Plan{Name="读书🧭",Kind=0,Minutes=38,Importance=3,Urgency=0,Symbol=91};
            j.ReadingStats=true;j.Plans.Add(p);j.Toggle(p,today);start.Save(j);
            j.Plans.Add(new Plan{Name="出差",Kind=76,Period=1,Scope="2027-01",Importance=1,Urgency=2,Memo="not a public field"});
            j.Validate();
            j.DailyStyle=true;j.StyleSeed=150044;j.StyleOffset=317;j.Theme="day.366";
            start.Save(j);
            var custom=Path.Combine(home,"skins");
            Directory.CreateDirectory(custom);
            File.WriteAllText(Path.Combine(custom,"纸上花.xml"),"<sample/>");
            File.WriteAllText(Path.Combine(custom,"irrelevant.pdf"),"unrelated");
            File.WriteAllText(Path.Combine(home,"unrelated.txt"),"other");
            var bytes=File.ReadAllBytes(start.FileName);
            var orig=start.Load();
            Check(orig.DailyStyle && orig.StyleSeed==150044 && orig.StyleOffset==317 && orig.Theme=="day.366","style settings round trip");
            foreach(int invalid in new[]{-1,366,int.MaxValue}) {
                var broken=orig.Snapshot();broken.StyleOffset=invalid;
                Fails(()=>broken.Validate(),"invalid style offset rejected "+invalid);
            }
            Check(orig.Log[0].Importance==3 && orig.Log[0].Urgency==0 && orig.Log[0].IconKind==90 && orig.Plans[1].Kind==76 && orig.Plans[1].Urgency==2,"priorities and extended category/icon in journal and check-in");
            Fails(()=>CacheFolders.Backup(home,Path.Combine(home,"unsafe.zip")),"backup outside source");
            Fails(()=>CacheFolders.Backup(home,Path.Combine(path,"inside.zip"),path),"backup outside target");
            CacheFolders.Backup(home,backup);
            Fails(()=>CacheFolders.Backup(home,backup),"backup does not overwrite");
            using(var z=new ZipArchive(File.OpenRead(backup),ZipArchiveMode.Read)) {
                Check(z.Entries.Count==3 && z.GetEntry(Store.JournalName)!=null && z.GetEntry(Store.JournalName+".bak")!=null &&
                    z.GetEntry("skins/纸上花.xml")!=null,"ZIP contains only owned data, journal backup and custom skin");
                foreach(var entry in z.Entries){
                    string file=Path.Combine(third,entry.FullName);
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    using(var src=entry.Open())using(var dst=File.Create(file))src.CopyTo(dst);
                }
            }
            Journal data;
            var restored=new Store(third).Load();
            Check(restored.StyleOffset==317 && restored.DailyStyle && restored.ReadingStats && restored.ReadMinutes==38 && restored.Plans.Count==2,"unzipped backup restores random selection and journal");
            Fails(()=>config.Change(home,third,true,true,out data),"no merging into destination");
            Fails(()=>config.Change(home,third,false,false,out data),"recheck changed destination");
            Check(config.Resolve()==home,"no routing change on failure");
            string badPath=PathOf("malformed");
            Directory.CreateDirectory(badPath);
            File.WriteAllText(Path.Combine(badPath,Store.JournalName),"<bad");
            Fails(()=>config.Change(home,badPath,true,false,out data),"corrupt destination rejected");
            Check(config.Resolve()==home,"invalid target did not redirect profile");
            var dest=config.Change(home,path,false,true,out data);
            Check(data.StyleOffset==317 && data.ReadingStats && data.Plans.Count==2 && data.ReadMinutes==38 && File.Exists(Path.Combine(path,"skins","纸上花.xml")) &&
                !File.Exists(Path.Combine(path,"unrelated.txt")) && !File.Exists(Path.Combine(path,"skins","irrelevant.pdf")),"verified owned migration");
            Check(config.Resolve()==path && new CacheFolders(home).Open().Load().Log.Count==1,"route survives restart");
            Check(bytes.SequenceEqual(File.ReadAllBytes(dest.FileName)) && bytes.SequenceEqual(File.ReadAllBytes(start.FileName)),"migration byte-identical, original preserved");
            data.Plans.RemoveAt(1);dest.Save(data);
            Check(start.Load().Plans.Count==2 && dest.Load().Plans.Count==1,"profiles independent after switch");
            var empty=PathOf("从空白开始");
            config.Change(path,empty,false,false,out data);
            Check(!data.ReadingStats && data.Plans.Count==0 && data.Log.Count==0 && config.Open().Folder==empty,"empty switch");
            config.Change(empty,home,true,false,out data);
            Check(data.ReadingStats && data.Plans.Count==2 && config.Open().Folder==home,"switch back to original profile");
            var failed=PathOf("blocked");
            using(var locked=File.Open(start.FileName,FileMode.Open,FileAccess.Read,FileShare.None)) {
                Fails(()=>config.Change(home,failed,false,true,out data),"read-locked file does not migrate");
                Fails(()=>CacheFolders.Backup(home,PathOf("locked.zip")),"read-locked file fails backup");
            }
            Check(config.Resolve()==home && !CacheFolders.HasFiles(failed) && !File.Exists(PathOf("locked.zip")) &&
                !Directory.GetFiles(root,"*.tmp").Any(),"failed transfer leaves no partial backup or journal");
            using(var locked=File.Open(config.Route,FileMode.Open,FileAccess.Read,FileShare.None)) {
                Fails(()=>config.Change(home,failed,false,true,out data),"blocked routing commit rolls back");
            }
            Check(config.Resolve()==home && !CacheFolders.HasFiles(failed) && !Directory.GetFiles(home,"route-*.tmp").Any(),"rollback complete after routing failure");
            File.WriteAllText(config.Route,PathOf("gone"));
            Fails(()=>config.Open(),"missing folder reported, no new data silently created");
            config.UseDefault();Check(config.Open().Load().Plans.Count==2,"explicit use default restores source");
            var longRun=new Random(987);
            for(int i=0;i<750;i++){
                var cycle=new StyleCycle(longRun.Next(1,int.MaxValue));
                if(cycle.Deck.Length!=366 || cycle.Deck.Distinct().Count()!=366 || cycle.Deck.Min()!=0 || cycle.Deck.Max()!=365 ||
                    cycle.Deck.Where((n,k)=>cycle.Deck[(k+1)%366]/12==n/12).Any())throw new Exception("invalid deck");
            }
            Check(true,"750 seeds yield 366 unique consecutive styles and different adjacent collections including wraparound");
            var sequence=new StyleCycle(1);
            var startDay=new DateTime(2027,9,11);
            Check(Enumerable.Range(0,366).Select(i=>sequence.Index(startDay.AddDays(i))).Distinct().Count()==366 &&
                sequence.Index(startDay)==sequence.Index(startDay.AddHours(23.9)) && sequence.Index(startDay)==new StyleCycle(1).Index(startDay.AddDays(366)),
                "stable day and 366-day rolling cycle across New Year and leap day");
        }
    }
}
