using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Web.Script.Serialization;
using System.Xml;
using System.Windows;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace Tuckshine {
    internal static partial class PluginChecks {
        internal static int passed;
        internal static string output,root;
        internal static Extension markdown,summary,progress,week,write;
        static readonly DateTime day=new DateTime(2028,2,29);
        static readonly CancellationToken none=CancellationToken.None;
        static readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=4194304};
        internal static void Check(bool ok,string label) {
            if(!ok)throw new Exception("FAIL "+label);
            passed++;Console.WriteLine("PASS "+label);
        }
        internal static void Reject(Action task,string label) {
            try{task();}catch(Exception ex) {
                if(ex is InvalidDataException || ex is IOException || ex is InvalidOperationException ||
                   ex is OperationCanceledException || ex is AggregateException && ex.GetBaseException() is DecoderFallbackException || ex is ArgumentException || ex is XmlException) {
                    Check(true,label);return;
                }
                throw;
            }
            throw new Exception("Expected rejection: "+label);
        }
        static Extension Fixture(string attrs) {
            var folder=Path.Combine(root,"local-plugin");
            Directory.CreateDirectory(folder);
            var file=Path.Combine(folder,"plugin.exe");
            if(!File.Exists(file))File.Copy(progress.FileName,file);
            File.WriteAllText(Path.Combine(folder,"manifest.xml"),"<plugin id=\"local-plugin\" name=\"本地检查\" version=\"1.0.0\" "+attrs+"/>");
            return Extension.Read(folder);
        }
        static Map Decode(string value) {return (Map)json.DeserializeObject(value);}
        static Map[] Items(Map data,string name){return ((object[])data[name]).Cast<Map>().ToArray();}
        static string Run(PluginSnapshot s,string path=null,string stamp=null) {
            return s.Plugin.Run(s.Build(none),path,root,none,5000,stamp);
        }
        static void Protocol() {
            const string v="api='1' kind='integration' ";
            foreach(string attrs in new[]{
                "kind='integration' permissions='history'", "api='01' kind='integration'",
                "api='"+(Extension.ApiVersion+1)+"' kind='integration'",
                v+"permissions='write' events='checked'",v+"permissions='notes,notes'",
                v+"permissions='secret'", v+"events='unknown'",v+"intervalMinutes='5'",v+"events='timer'",
                v+"events='timer' intervalMinutes='0'",v+"events='timer' intervalMinutes='1441'",
                v+"historyDays='30'",v+"permissions='history' historyDays='0'",v+"permissions='history' historyDays='3661'",
                "api='1' kind='export' format='csv' events='startup'",
                "api='1' kind='export' format='txt' permissions='write'",
                "api='1' kind='export' format='md' permissions='card'",v+"unknown='1'"})
                Reject(()=>Fixture(attrs),"invalid manifest "+attrs);
            Check(Fixture(v+"events='timer' intervalMinutes='15'").Interval==15,"timer interval");
            var all=Fixture(v+"permissions='history,notes,reading,theme,files,network' historyDays='all'");
            var j=Journal.Defaults();
            var j0=new Plan{Name="阅读 🔆\n\"x\\",Kind=0,Minutes=30,Symbol=99,Importance=3};
            var month=new Plan{Name="三月",Scope="2028-03",Period=1,Kind=6,Memo="项目机密"};
            var year=new Plan{Name="整年",Scope="2030",Period=2,Kind=6,Memo="私人计划"};
            j.Plans.AddRange(new[]{j0,month,year});
            j.Toggle(j0,"2028-02-22");j.Toggle(j0,"2028-02-23");
            j.ReadingStats=true;j.Toggle(j0,"2028-02-29");j.Toggle(month,"2028-02-28");
            j.Toggle(year,"2028-03-02");
            j0.Name="当前名称";j0.Minutes=47;
            var palette=Skin.Preset(3);
            var basic=new PluginSnapshot(progress,j,0,day,day,palette,"checked",j0.Id);
            var data=Decode(basic.Build(none));
            var plan=Items(data,"plans").Single();
            Check((int)data["api"]==1 && (string)data["event"]=="checked" && (string)data["eventPlanId"]==j0.Id,"event context");
            Check((string)plan["title"]=="当前名称" && (int)plan["symbolId"]==99 && (bool)plan["done"],"actual editable values with stable id");
            Check(!data.ContainsKey("history") && !data.ContainsKey("reading") && !data.ContainsKey("theme") && !plan.ContainsKey("memo"),"least privilege");
            var first=Decode(new PluginSnapshot(markdown,j,0,day,day,palette).Build(none));
            var current=Items(first,"plans").Single();
            Check((int)first["api"]==1 && (string)first["version"]==Brand.Version && (string)first["event"]=="manual" &&
                (string)current["id"]==j0.Id && (int)current["minutes"]==47 && (int)current["checkedMinutes"]==30 &&
                !current.ContainsKey("memo") && !first.ContainsKey("history"),"API 1 manual snapshot and permission limits");
            var receipt=new PluginSnapshot(summary,j,0,day,day,palette);
            var message=PluginReply.Parse(receipt,Run(receipt));
            Check(message.Message.Contains("30 分钟") && message.Card==null && message.Changes.Count==0,"structured summary uses check-in minutes");
            var full=new PluginSnapshot(all,j,1,day.AddMonths(1),day,palette);
            var d=Decode(full.Build(none));
            var row=Items(d,"plans").Single();
            Check((string)d["scope"]=="2028-03" && (string)row["memo"]==month.Memo && (bool)row["done"] && (int)row["minutes"]==0,"month, notes, scope");
            Check((string)((Map)d["theme"])["accent"]==palette.Accent && !full.Build(none).Contains(root),"theme values without paths");
            var entries=Items((Map)d["history"],"entries");
            Check(entries.Length==4 && (string)entries[2]["title"]=="阅读 🔆\n\"x\\" && (int)entries[2]["minutes"]==30,"immutable complete history until today");
            Check((int)((Map)d["reading"])["minutes"]==30 && (int)((Map)d["reading"])["words"]==11700 &&
                !(bool)entries[1]["countedReading"] && (bool)entries[2]["countedReading"],"reading preferences, checked snapshot and words");
            var snapshot=new PluginSnapshot(week,j,2,new DateTime(2030,1,1),day,palette);
            var text=snapshot.Build(none);
            d=Decode(text);
            Check((string)d["scope"]=="2030" && Items(d,"plans").Length==1 && !text.Contains("机密") && !text.Contains("私人计划"),"year scope with redacted memo");
            Check(Items((Map)d["history"],"entries").Length==3 && text.Contains("2028-02-23") && !text.Contains("2028-02-22"),"history seven local dates, leap day and no future");
            j.ReadingStats=false;j0.Name="after";
            var paused=new PluginSnapshot(week,j,0,day,day,palette).Build(none);
            Check(paused.Contains("\"enabled\":false") && !paused.Contains("countedReading") && !paused.Contains("\"words\""),"reading opt-out hides totals");
            Check(basic.Build(none).Contains("当前名称") && snapshot.Build(none)==text,"frozen background inputs");
            Reject(()=>snapshot.Build(new CancellationToken(true)),"cancel snapshot");
            var f=Path.Combine(output,"weekly-"+Guid.NewGuid().ToString("N").Substring(0,8)+".svg");
            Run(snapshot,f);
            var svg=new XmlDocument{XmlResolver=null};svg.Load(f);
            Check(svg.DocumentElement.LocalName=="svg" && svg.InnerText.Contains("完成 2 次") && svg.InnerText.Contains("11700") &&
                !svg.InnerText.Contains("机密") && svg.OuterXml.Contains(palette.Accent),"actual week export, filtered minutes, palette and valid SVG");
            var reply=PluginReply.Parse(basic,Run(basic));
            Check(reply.Card.Progress==100 && reply.Card.Title=="今日晴报" && reply.Card.Body.Contains("30 分钟"),"actual event card preserves check-in minutes after edit");
            var daily=Journal.Defaults();
            var valid=new Plan{Name="阅读",Minutes=30,Kind=0};daily.Plans.Add(valid);
            var limited=new PluginSnapshot(progress,daily,0,day,day,palette);
            var dummy=Path.Combine(root,"limit");
            Directory.CreateDirectory(dummy);
            File.Copy(typeof(PluginChecks).Assembly.Location,Path.Combine(dummy,"plugin.exe"));
            File.WriteAllText(Path.Combine(dummy,"manifest.xml"),"<plugin api='1' kind='integration' id='limit' name='回执测试' version='1.0.0'/>");
            var sample=Extension.Read(dummy);
            Reject(()=>sample.Run("large",null,root,none,4000),"response exceeds 64 KiB");
            Reject(()=>sample.Run("encoding",null,root,none,4000),"invalid UTF-8 rejected");
            Reject(()=>sample.Run(new String('读',1500000),null,root,none,4000),"input exceeds 4 MiB by UTF-8 size");
            var scoped=Fixture(v+"permissions='history'");
            Check(scoped.HistoryDays==31,"default 31-day history window");
            Reject(()=>new PluginSnapshot(scoped,daily,0,day,day,palette,"startup"),"cannot subscribe to an undeclared event");
            daily.Plans.Remove(valid);
            Check(Items(Decode(limited.Build(none)),"plans").Length==1,"board survives concurrent removal");
            TestReplies();
            Grants();
        }
        static void TestReplies() {
            var j=Journal.Defaults();
            var p=new Plan{Name="同名",Minutes=15,Kind=0};
            var q=new Plan{Name="同名",Minutes=40,Kind=1};
            var z=new Plan{Name="保留历史",Minutes=5,Kind=2};
            var m=new Plan{Name="目标",Period=1,Scope="2028-02",Memo="私密备注"};
            j.Plans.AddRange(new[]{p,q,z,m});j.Toggle(z,Journal.Day(day));
            var skin=Skin.Preset(1);
            var s=new PluginSnapshot(write,j,0,day,day,skin);
            List<string> lines;
            var demo=PluginReply.Parse(s,Run(s));
            var applied=demo.Preview(s,j,out lines);
            Check(applied.Plans.Count==8 && lines.Count==4 && j.Plans.Count==4,"four template proposals do not mutate journal");
            var again=new PluginSnapshot(write,applied,0,day,day,skin);
            Check(PluginReply.Parse(again,Run(again)).Changes.Count==0,"template avoids duplicates");
            var batch=json.Serialize(new{api=1,changes=new object[]{
                new{op="update",id=p.Id,title="中文 🌿",minutes=37,categoryId=72,symbolId=100,importance=3,urgency=1},
                new{op="setDone",id=q.Id,done=true},new{op="delete",id=z.Id},new{op="add",title="新计划",minutes=10}}});
            var next=PluginReply.Parse(s,batch).Preview(s,j,out lines);
            Check(lines.Count==4 && lines[0].Contains("第 1 项") && next.Plans[0].Name=="中文 🌿" && next.Plans[0].Symbol==100 &&
                next.Find(next.Plans[1],Journal.Day(day))!=null && next.Log.Count==2 && next.Plans.All(x=>x.Id!=z.Id),"update, check, remove, add in private transaction");
            Check(p.Name=="同名" && j.Log.Count==1 && j.Plans.Count==4,"cancel keeps originals");
            var disk=new Store(Path.Combine(root,"records"));
            disk.Save(next);var read=disk.Load();
            Check(read.Plans.Count==4 && read.Plans[0].Name=="中文 🌿" && read.Log.Any(x=>x.Id==z.Id),"XML round-trip and immutable removed history");
            string op="{\"op\":\"add\",\"title\":\"新\",\"minutes\":10}";
            foreach(string bad in new[]{op.Replace("10","0"),op.Replace("10","1441"),op.Replace("10","\"30\""),op.Replace("10","10.0"),
                op.Replace("新","\\n"),op.Replace("新",new string('a',25)),op.Replace("10","10,\"categoryId\":80"),
                op.Replace("10","10,\"symbolId\":101"),op.Replace("10","10,\"urgency\":4"),
                op.Replace("10","10,\"memo\":\"x\""),op.Replace("10","10,\"id\":\"x\""),op.Replace("10","10,\"unknown\":3"),
                "{\"op\":\"add\"}","{\"op\":\"delete\",\"id\":\""+m.Id+"\"}",
                "{\"op\":\"setDone\",\"id\":\""+q.Id+"\",\"done\":1}",
                "{\"op\":\"delete\",\"id\":\""+q.Id+"\"},{\"op\":\"delete\",\"id\":\""+q.Id+"\"}",
                "{\"op\":\"execute\"}",String.Join(",",Enumerable.Repeat(op,20))}) {
                Reject(()=>{List<string> details;PluginReply.Parse(s,"{\"api\":1,\"changes\":["+op+","+bad+"]}").Preview(s,j,out details);},"invalid batch "+bad.Substring(0,Math.Min(bad.Length,32)));
            }
            Check(j.Plans.Count==4 && p.Name=="同名","entire bad batch rejected");
            var card=new PluginSnapshot(progress,j,0,day,day,skin,"checked",p.Id);
            foreach(var body in new[]{"","null","[]","{}","{\"api\":\"1\"}",json.Serialize(new{api=Extension.ApiVersion+1,message="测试"}),"{\"api\":1,\"changes\":[]}",
                "{\"api\":1,\"foo\":1}","{\"api\":1,\"message\":\"x\\ny\"}","{\"api\":1,\"card\":{\"title\":\"a\",\"body\":\"b\",\"progress\":101}}"})
                Reject(()=>PluginReply.Parse(card,body),"malformed or undeclared reply");
            Reject(()=>PluginReply.Parse(s,"{\"api\":1,\"card\":{\"title\":\"a\",\"body\":\"b\"}}"),"card needs permission");
            var monthly=new PluginSnapshot(write,j,1,day,day,skin);
            Reject(()=>PluginReply.Parse(monthly,"{\"api\":1,\"changes\":["+op+"]}"),"monthly minutes rejected");
            var note=json.Serialize(new{api=1,changes=new[]{new{op="update",id=m.Id,memo="新备注"}}});
            Reject(()=>PluginReply.Parse(monthly,note),"notes required to set memo");
            var notes=new PluginSnapshot(Fixture("api='1' kind='integration' permissions='write,notes'"),j,1,day,day,skin);
            var annotated=PluginReply.Parse(notes,note).Preview(notes,j,out lines);
            Check(annotated.Plans[3].Memo=="新备注" && lines[0].Contains("新备注"),"preview before changing memo");
        }
        static void Grants() {
            var plugin=Fixture("api='1' kind='integration' permissions='card' events='checked'");
            string home=Path.Combine(root,"permissions"),cache=Path.Combine(root,"one"),path=Path.GetDirectoryName(plugin.Folder);
            string hash=plugin.Fingerprint();
            PluginGrants.Set(home,cache,path,plugin.Id,hash);
            Check(new PluginGrants(home,cache,path).Get(plugin.Id)==hash && new PluginGrants(home,home,path).Get(plugin.Id)==null &&
                new PluginGrants(home,cache,root+"X").Get(plugin.Id)==null,"automatic grants isolated by program and profile");
            var input=new PluginSnapshot(plugin,Journal.Defaults(),0,day,day,Skin.Preset(3),"checked");
            Check(PluginReply.Parse(input,Run(input,null,hash)).Card.Progress==0,"run verified empty card");
            File.WriteAllText(Path.Combine(plugin.Folder,"new.settings"),"changed");
            Reject(()=>Run(input,null,hash),"package change prevents auto-run");
            PluginGrants.Set(home,cache,path,plugin.Id,null);
            Check(new PluginGrants(home,cache,path).Get(plugin.Id)==null,"revoke persists");
            var changed=Fixture("api='1' kind='integration' permissions='card,notes' events='checked'");
            Reject(()=>Run(input),"changed permissions require another confirmation");
            Check(changed.Fingerprint()!=hash,"manifest bound to grant");
        }
        [STAThread] static int Main(string[] args) {
            try {
                if(args.Length==0 && Path.GetFileName(typeof(PluginChecks).Assembly.Location)=="plugin.exe") {
                    string mode=Console.In.ReadToEnd();
                    var bytes=mode=="encoding"?new byte[]{255,255,255}:new byte[65537];
                    using(var dest=Console.OpenStandardOutput())dest.Write(bytes,0,bytes.Length);
                    return 0;
                }
                output=args[0];root=Path.Combine(output,"p"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(root);
                var warnings=new List<string>();var list=Extension.Scan(Extension.Home,warnings);
                progress=list.Single(x=>x.Id=="progress-card");write=list.Single(x=>x.Id=="half-hour");
                week=list.Single(x=>x.Id=="weekly-svg");markdown=list.Single(x=>x.Id=="markdown-demo");
                summary=list.Single(x=>x.Id=="summary-demo");
                if(args[1]=="bench"){Benchmarks();return 0;}
                Check(warnings.Count==0 && list.Count==5,"discover five declared samples");
                foreach(var sample in list) {
                    var info=System.Diagnostics.FileVersionInfo.GetVersionInfo(sample.FileName);
                    Check(sample.Version==Brand.Version && info.ProductVersion==sample.Version && info.FileVersion==sample.Version+".0",
                        sample.Id+" release metadata matches the manifest");
                }
                Protocol();
                Note.TestPluginViews(args[1]=="live");
                Console.WriteLine("TOTAL "+passed);return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
}
