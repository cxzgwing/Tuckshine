using System;
using System.IO;
using System.Threading;
using System.Linq;
using Tuckshine;
class StorageTest {
        static Journal Sample() {
            var j=Journal.Defaults();j.ReadingStats=true;
            var labels=new[]{"阅读","健身","练字","学习英语"};
            for(int i=0;i<4;i++)j.Plans.Add(new Plan{Name=labels[i],Minutes=30,Kind=i});
            return j;
        }

    static int count;
    static string folder;
    static void Check(bool ok,string label) {
        if(!ok)throw new Exception(label);
        count++;Console.WriteLine("PASS "+label);
    }
    static Store Get(string name) {
        var path=Path.Combine(folder,name);
        Directory.CreateDirectory(path);
        return new Store(path);
    }
    static Writer Begin(Store s,Journal j) {return new Writer(s,j,delegate {});}
    static void Save(Writer w,Journal j) {
        if(!w.Queue(j))throw new Exception("queue");
        w.Flush();var ex=w.RollBackIfFailed(ref j);if(ex!=null)throw ex;
    }
    static string Day(int k){return Journal.Day(new DateTime(2010,1,1).AddDays(k));}
    static void XmlRoundtrip() {
        var s=Get("xml");
        var sample=Sample();
        sample.Theme="ink";sample.Zoom=107;sample.Speed=422;sample.X=-45.375;
        sample.Dock=DockEdge.Top | DockEdge.Right;
        sample.Plans.Add(new Plan { Name="复习 <C#> & 中文",Kind=4,Period=1,Scope="2026-12",Memo="文档\n二" });
        sample.Plans.Add(new Plan { Name="年度目标",Kind=4,Period=2,Scope="2026" });
        sample.Toggle(sample.Plans[4],"2026-12-05");sample.Toggle(sample.Plans[5],"2026-04-13");
        sample.Toggle(sample.Plans[0],Day(1));
        var serializer=new System.Xml.Serialization.XmlSerializer(typeof(Journal));
        using(var stream=File.Create(s.FileName))serializer.Serialize(stream,sample);
        var doc=new System.Xml.XmlDocument {XmlResolver=null};
        doc.Load(s.FileName);
        var preference=doc.DocumentElement.SelectSingleNode("ReadingStats");
        doc.DocumentElement.RemoveChild(preference);
        doc.Save(s.FileName);
        var j=s.Load();
        Check(j.Source==null && j.Log.Count==3 && j.ReadMinutes==30 && j.Words==12660 &&
              j.X==-45.375 && Double.IsNaN(j.Y) && j.Dock==(DockEdge.Top|DockEdge.Right) &&
              j.Find(j.Plans[4],"2026-12-31").Date=="2026-12-05" && j.Find(j.Plans[5],"2026-12-31")!=null,
              "standard XML, periods, speed, doubles and flags");
        var w=Begin(s,j);
        j.Plans[4].Memo="第一行\r\n第二行 \t &";j.Pinned=true;
        Save(w,j);
        Check(!File.Exists(s.Changes) && s.Load().Plans[4].Memo==j.Plans[4].Memo && File.Exists(s.FileName+".bak"),"first write keeps the XML backup");
        Check(!j.ReadingStats && !s.Load().ReadingStats && s.Load().ReadMinutes==30,"XML without a saved preference keeps history and starts off");
        j.ReadingStats=true;
        j.Plans[0].Minutes=48;j.Toggle(j.Plans[0],Day(2));Save(w,j);
        Check(File.Exists(s.Changes) && s.Load().ReadMinutes==78,"next save uses incremental writes");
        w.Finish();
        Journal back;
        using(var input=File.OpenRead(s.FileName))back=(Journal)serializer.Deserialize(input);
        back.Validate();
        Check(back.ReadMinutes==78 && back.Log.Count==4 && back.Pinned && back.Theme=="ink" && back.Zoom==107 &&
            back.Dock==sample.Dock && back.Plans[4].Name==sample.Plans[4].Name && back.Plans[4].Memo==j.Plans[4].Memo &&
            back.Log[0].Memo=="文档\n二" && back.Log[1].Scope=="2026","framework XML serializer reads merged journal without missing data");
    }
    static void Large() {
        var s=Get("large");var j=Sample();
        for(int i=0;i<20000;i++)j.Toggle(j.Plans[i%4],Day(i/4));
        s.Save(j);
        var original=File.ReadAllBytes(s.FileName);var w=Begin(s,j);
        var p=j.Plans[0];p.Minutes=46;
        Check(!j.Toggle(p,Day(12)) && j.ReadMinutes==149970,"undo uses original duration");
        Save(w,j);
        Check(s.Load().ReadMinutes==149970,"recover non-tail deletion before close");
        j.Toggle(p,Day(12));j.Toggle(j.Plans[3],Day(1));j.Theme="orbit";j.Speed=481;
        Save(w,j);
        var reread=Get("large").Load();
        Check(reread.Log.Count==19999 && reread.Log.Last().Date==Day(12) && reread.ReadMinutes==150016 &&
              reread.Theme=="orbit" && reread.Words==150016L*481 && reread.Find(reread.Plans[3],Day(1))==null,
              "recreate with new duration, preserve order and settings");
        Check(File.ReadAllBytes(s.FileName).SequenceEqual(original) && new FileInfo(s.Changes).Length<4096,"small delta and untouched 20k base");
        var delta=File.ReadAllBytes(s.Changes);
        var restarted=Begin(s,reread);restarted.Finish();
        Check(!File.Exists(s.Changes) && !File.Exists(s.Changes+".bak") && s.Load().ReadMinutes==150016,"restart then close consolidates changes");
        File.WriteAllBytes(s.Changes,delta);
        Check(s.Load().Log.Count==19999 && s.Load().ReadMinutes==150016 && !s.Recovered,"stale delta cannot be replayed after commit");
    }
    static void Recovery() {
        var s=Get("damage");var j=Sample();s.Save(j);var w=Begin(s,j);
        j.Toggle(j.Plans[0],Day(1));Save(w,j);
        j.Toggle(j.Plans[0],Day(2));Save(w,j);
        File.WriteAllText(s.Changes+".tmp","partial");
        Check(s.Load().ReadMinutes==60 && !s.Recovered,"ignore incomplete temporary file");
        File.WriteAllText(s.Changes,"<Changes snapshot=\"");
        Check(s.Load().ReadMinutes==30 && s.Recovered && Directory.GetFiles(s.Folder,"*.damaged-*").Length==1,"restore backup of truncated changes and preserve evidence");
        Check(s.Load().ReadMinutes==30 && !s.Recovered,"repaired changes reopen");
        var invalid=File.ReadAllText(s.Changes).Replace("</Changes>","<Drop>345</Drop></Changes>");
        File.WriteAllText(s.Changes,invalid);
        File.WriteAllText(s.Changes+".bak","<Changes/>");
        Check(s.Load().Log.Count==0 && s.Recovered && Directory.GetFiles(s.Folder,"*.damaged-*").Length==3,"reject invalid deletion and corrupt backup, reopen base");
        var lost=Get("missing");File.WriteAllText(lost.Changes,invalid);
        bool failed=false;
        try {lost.Load();}catch(InvalidDataException){failed=true;}
        Check(failed && File.ReadAllText(lost.Changes)==invalid,"do not overwrite orphan changes");
        var dupe=Sample();dupe.Toggle(dupe.Plans[0],Day(4));dupe.Log.Add(dupe.Log[0]);
        failed=false;
        try {dupe.Validate();}catch(InvalidDataException){failed=true;}
        Check(failed,"reject duplicate day and id");
    }
    static void Failure() {
        var s=Get("locked");var j=Sample();s.Save(j);
        var signal=new ManualResetEvent(false);
        var w=new Writer(s,j,delegate {signal.Set();});
        j.Toggle(j.Plans[0],Day(1));Save(w,j);
        using(File.Create(s.Changes+".tmp")) {
            j.Toggle(j.Plans[0],Day(2));w.Queue(j);w.Flush();
            Check(signal.WaitOne(3000) && w.RollBackIfFailed(ref j) is IOException && j.ReadMinutes==30 && s.Load().ReadMinutes==30,"failed delta rolls back UI and retains committed state");
        }
        j.Toggle(j.Plans[0],Day(3));Save(w,j);
        using(File.Create(s.FileName+".tmp")) {
            bool failed=false;
            try {w.Finish();}catch(IOException){failed=true;}
            Check(failed && File.Exists(s.Changes) && s.Load().ReadMinutes==60,"failed close retains recoverable delta");
        }
        w.Finish();
        Check(!File.Exists(s.Changes) && s.Load().ReadMinutes==60,"retry can merge");
    }
    static void Threshold() {
        var s=Get("limit");var j=Sample();s.Save(j);var w=Begin(s,j);
        for(int i=0;i<128;i++)j.Toggle(j.Plans[0],Day(i));
        Save(w,j);
        Check(File.Exists(s.Changes) && s.Load().Log.Count==128,"128 changes are inclusive");
        j.Toggle(j.Plans[0],Day(128));Save(w,j);
        Check(!File.Exists(s.Changes) && s.Load().Log.Count==129,"checkpoint above 128 additions");
        for(int i=0;i<129;i++)j.Toggle(j.Plans[0],Day(i));
        Save(w,j);
        Check(!File.Exists(s.Changes) && s.Load().Log.Count==0,"checkpoint above 128 removals");
        for(int k=0;k<501;k++) {j.Toggle(j.Plans[0],Day(k%23));j.Speed=600+k;if(!w.Queue(j))throw new Exception("queue failed");}
        w.Finish();var done=s.Load();
        Check(done.Log.Select(e=>e.Date).SequenceEqual(j.Log.Select(e=>e.Date)) && done.Speed==1100 && done.Words==j.Words,"501 queued edits followed by immediate close");
    }
    public static void Main() {
        folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixtures-"+Guid.NewGuid().ToString("N"));
        XmlRoundtrip();Large();Recovery();Failure();Threshold();
        Console.WriteLine("TOTAL "+count);
    }
}
