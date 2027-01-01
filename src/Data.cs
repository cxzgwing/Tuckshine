using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;

namespace Tuckshine {
    [Flags]
    public enum DockEdge { None=0, Left=1, Right=2, Top=4, Bottom=8 }
    public class Plan {
        public string Id;
        public Plan():this(true) {}
        internal Plan(bool newId) { if(newId)Id=Guid.NewGuid().ToString("N"); }
        public string Name;
        public int Minutes;
        // 0 = repeating daily, 1 = one specific month, 2 = one specific year.
        public int Period;
        public string Scope="", Memo="";
        // Category ids are stable. Zero means "use category art" for Symbol
        // and "unspecified" for each independent priority.
        public int Kind,Symbol,Importance,Urgency;
        public int IconKind {get{return Symbol==0?Kind:Symbol-1;}}
        public string Levels {
            get {
                const string scale=" 低中高";
                return (Importance==0?"":"重要"+scale[Importance])+
                    (Importance>0 && Urgency>0?" · ":"")+(Urgency==0?"":"紧急"+scale[Urgency]);
            }
        }
        public Plan Copy() { return (Plan)MemberwiseClone(); }
    }
    public class CheckIn : Plan {
        public CheckIn():base(false){}
        public string Date;
        // Keep the reading decision on each immutable
        // check-in, independent of later changes to preferences or plan category.
        internal bool SkipReading;
        internal bool CountsAsReading {get{return Period==0 && Kind==0 && !SkipReading;}}
    }
    public class Journal {
        public List<Plan> Plans = new List<Plan>();
        public List<CheckIn> Log = new List<CheckIn>();
        public bool Pinned;
        public int Zoom=100;
        // A missing layout flag selects the default position and scale.
        public int LayoutVersion;
        public bool SnapToEdges=true, DefaultCorner;
        public DockEdge Dock;
        internal bool EnsureLayout() {
            if(LayoutVersion>=1)return false;
            LayoutVersion=1; Zoom=100; X=Y=double.NaN;
            Dock=DockEdge.None; DefaultCorner=true;
            return true;
        }
        public string Theme="pocket";
        public bool DailyStyle;
        public int StyleSeed;
        internal const int StyleCount=366;
        // Extra advances through the shuffled styles.
        public int StyleOffset;
        public int ThemeVersion;
        internal bool EnsureTheme() {
            if(ThemeVersion>=1)return false;
            ThemeVersion=1;
            if(String.IsNullOrEmpty(Theme) || Theme=="apricot")Theme="pocket";
            return true;
        }
        public int Speed = 390;
        // Reading statistics require explicit opt-in.
        public bool ReadingStats = false;
        // Historical entries are immutable once added. Share their strings with
        // the index rather than allocating a composite key per plan per lookup.
        Dictionary<string,Dictionary<string,CheckIn>> index;
        int indexedCount;
        long minutes;
        internal Baseline Source;
        static string Key(Plan p,string day) {return p.Period==0?day:p.Scope;}
        void Index(CheckIn e) {
            Dictionary<string,CheckIn> entries;
            if(!index.TryGetValue(e.Id,out entries)) {
                entries=new Dictionary<string,CheckIn>(StringComparer.Ordinal);
                index.Add(e.Id,entries);
            }
            var key=Key(e,e.Date);
            if(entries.ContainsKey(key))throw new InvalidDataException("发现重复的打卡记录。");
            entries.Add(key,e);
            if(e.CountsAsReading)minutes+=e.Minutes;
            indexedCount++;
        }
        void EnsureIndex() {
            if(index!=null && indexedCount==Log.Count)return;
            index=new Dictionary<string,Dictionary<string,CheckIn>>(StringComparer.Ordinal);
            indexedCount=0;minutes=0;
            foreach(var e in Log)Index(e);
        }
        public long ReadMinutes { get {EnsureIndex();return minutes;} }
        public long Words { get {return ReadMinutes*Speed;} }
        public int Count(string date) { return Plans.Count(p=>p.Period==0 && Find(p,date)!=null); }
        public static string ScopeOf(int period,DateTime when) {
            return period==0?"":when.ToString(period==1?"yyyy-MM":"yyyy",CultureInfo.InvariantCulture);
        }
        public List<Plan> ForPeriod(int period,DateTime when) {
            string scope=ScopeOf(period,when);
            return Plans.Where(p=>p.Period==period && (period==0 || p.Scope==scope)).ToList();
        }
        public double X = double.NaN, Y = double.NaN;
        public static string Day(DateTime d) { return d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture); }
        internal Journal Snapshot(bool history=true) {
            var copy=(Journal)MemberwiseClone();
            copy.Plans=Plans.Select(p=>p.Copy()).ToList();
            // Completed entries are immutable after insertion.
            copy.Log=history?new List<CheckIn>(Log):new List<CheckIn>();
            copy.index=null;copy.Source=null;
            return copy;
        }
        public static Journal Defaults() {
            return new Journal {LayoutVersion=1,DefaultCorner=true,ThemeVersion=1};
        }
        public CheckIn Find(Plan p, string day) {
            EnsureIndex();
            Dictionary<string,CheckIn> entries;CheckIn hit;
            return index.TryGetValue(p.Id,out entries) && entries.TryGetValue(Key(p,day),out hit) &&
                hit.Period==p.Period ? hit : null;
        }
        public bool Toggle(Plan p, string day) {
            if(!Plans.Contains(p)) throw new InvalidOperationException();
            var old=Find(p,day);
            if(old!=null) {
                int pos=Log.LastIndexOf(old);
                if(pos<0)throw new InvalidOperationException("无法定位打卡记录。");
                Log.RemoveAt(pos);index[p.Id].Remove(Key(p,day));indexedCount--;
                if(old.CountsAsReading)minutes-=old.Minutes;
                return false;
            }
            var entry=new CheckIn { Id=p.Id,Name=p.Name,Kind=p.Kind,Symbol=p.Symbol,Importance=p.Importance,Urgency=p.Urgency,
                Minutes=p.Minutes,Period=p.Period,Scope=p.Scope,Memo=p.Memo,Date=day,
                SkipReading=!ReadingStats && p.Period==0 && p.Kind==0 };
            Log.Add(entry);Index(entry);
            return true;
        }
        public void Validate() {
            if(Speed<1 || Speed>3000 || StyleSeed<0 || (DailyStyle && StyleSeed==0) ||
               StyleOffset<0 || StyleOffset>=StyleCount || (StyleOffset!=0 && StyleSeed==0) || Plans.Any(b=>!Valid(b)) ||
               Plans.Select(p=>p.Id).Distinct().Count()!=Plans.Count)
               throw new InvalidDataException("记录格式不正确。");
            string previous=null;
            foreach(var e in Log) {
                if(!Valid(e) || String.IsNullOrEmpty(e.Date) || (previous!=e.Date && !ValidDay(e.Date)))
                    throw new InvalidDataException("记录格式不正确。");
                previous=e.Date;
            }
            index=null;EnsureIndex();
        }
        static bool ValidDay(string s) {
            DateTime d;
            return DateTime.TryParseExact(s,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d);
        }
        static bool Valid(Plan p) {
            return p!=null && !string.IsNullOrWhiteSpace(p.Id) && !string.IsNullOrWhiteSpace(p.Name) &&
                   p.Kind>=0 && p.Kind<Catalog.KindCount && p.Symbol>=0 && p.Symbol<=Catalog.SymbolCount &&
                   p.Importance>=0 && p.Importance<=3 && p.Urgency>=0 && p.Urgency<=3 &&
                   (p.Period==0 ? p.Minutes>0 && p.Minutes<=1440 :
                    (p.Period==1 || p.Period==2) && p.Minutes==0 && ValidDay(p.Scope+(p.Period==1?"-01":"-01-01")));
        }
    }
    internal partial class Store {
        internal readonly string Folder;
        internal const string JournalName="journal.xml";
        internal string FileName {get;private set;}
        // A profile keeps its journal, backup and change log together. A fresh
        // profile gets a fixed, release-independent name. Never mix two sets.
        internal static string JournalLeaf(string folder) {
            if(!Directory.Exists(folder))return JournalName;
            string leaf=null;
            foreach(var file in Directory.EnumerateFiles(folder,"journal-v*.xml*")) {
                var match=System.Text.RegularExpressions.Regex.Match(Path.GetFileName(file),
                    @"\A(journal-v[0-9]+\.xml)(?:\.changes)?(?:\.bak)?\z",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
                if(!match.Success)continue;
                var candidate=match.Groups[1].Value;
                if(leaf!=null && !String.Equals(leaf,candidate,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("发现多套账本。请将要打开的账本及其备份、变更文件放入独立文件夹。");
                leaf=candidate;
            }
            return leaf??JournalName;
        }
        public Store(string path) {
            Folder=path;
            FileName=Path.Combine(path,JournalLeaf(path));
        }
        internal static Journal ReadFile(string path) {
            var doc=JournalXml.Read(path,false);
            doc.Data.Validate();
            if(doc.Token!=null)doc.Data.Source=new Baseline(doc.Token,doc.Data.Log,path);
            return doc.Data;
        }
        public bool Recovered {get;private set;}
        public Journal Load() {
            var baseData=ReadBase();
            return ReadChanges(baseData);
        }
        Journal ReadBase() {
            Recovered=false;
            string backup=FileName+".bak";
            bool hasPrimary=File.Exists(FileName);
            if(hasPrimary) {
                try { return ReadFile(FileName); }
                catch(InvalidOperationException) { if(!File.Exists(backup)) throw; }
                catch(InvalidDataException) { if(!File.Exists(backup)) throw; }
                catch(XmlException) { if(!File.Exists(backup)) throw; }
            } else if(!File.Exists(backup)) {
                if(File.Exists(Changes) || File.Exists(Changes+".bak"))
                    throw new InvalidDataException("找不到近期变更对应的完整账本。请恢复同一份备份中的 "+Path.GetFileName(FileName)+"。");
                return Journal.Defaults();
            }
            var restored=ReadFile(backup);
            string swap=FileName+".restore-"+Guid.NewGuid().ToString("N");
            File.Copy(backup,swap,false);
            try {
                if(hasPrimary) File.Replace(swap,FileName,FileName+".damaged-"+Guid.NewGuid().ToString("N"));
                else File.Move(swap,FileName);
            } finally {
                try {File.Delete(swap);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
            if(restored.Source!=null)restored.Source.Path=FileName;
            Recovered=true;
            return restored;
        }
        public void Save(Journal data) {
            Directory.CreateDirectory(Folder);
            var token=Guid.NewGuid().ToString("N");
            JournalXml.Write(FileName,data,token,null);
            data.Source=new Baseline(token,data.Log,FileName);
            RemoveChanges();
        }
    }
}
