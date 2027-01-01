using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Text;
using System.Reflection;
namespace Tuckshine {
    internal partial class FeatureChecks {
        static string root,output;
        static int total;
        static string PathOf(string name){return Path.Combine(root,name);}
        static void Check(bool ok,string label) {
            if(!ok)throw new InvalidDataException(label);
            total++;
            Console.WriteLine("PASS "+label);
        }
        static void Fails(Action action,string label,string phrase=null) {
            try {action();}
            catch(Exception ex) {
                if(phrase!=null && !ex.GetBaseException().Message.Contains(phrase))throw;
                Check(true,label);return;
            }
            throw new InvalidDataException("Expected failure: "+label);
        }
        static string RequestFor(Extension plugin,Journal j,int period,DateTime scope,DateTime today) {
            return new PluginSnapshot(plugin,j,period,scope,today,Skin.Preset(3)).Build(CancellationToken.None);
        }
        static void Plugins() {
            var notes=new List<string>();
            var list=Extension.Scan(Extension.Home,notes);
            Check(notes.Count==0 && list.Count==5 && list.All(p=>p.Version==Brand.Version),"all five API 1 examples match this release");
            var md=list.Single(p=>p.Id=="markdown-demo");var summary=list.Single(p=>p.Id=="summary-demo");
            var j=Journal.Defaults();
            var today=new DateTime(2028,2,29);
            var plan=new Plan{Name="收件箱 🔆 \"引号\"\\\n&<a>*",Memo="hidden!",Minutes=37,Kind=78,Symbol=100,Importance=2,Urgency=3};
            j.Plans.Add(plan);
            j.Plans.Add(new Plan{Name="月度隔离",Period=1,Scope="2028-02",Kind=70});
            j.Plans.Add(new Plan{Name="年度隔离",Period=2,Scope="2028",Kind=79});
            j.Toggle(plan,Journal.Day(today));
            j.Toggle(plan,Journal.Day(today.AddDays(-1)));
            plan.Name+=" 现名";plan.Minutes=45;
            var json=RequestFor(md,j,0,today,today);
            var snapshot=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
            Check((int)snapshot["period"]==0 && (string)snapshot["scope"]=="2028-02-29" && json.Contains("无限") &&
                !json.Contains("隔离") && !json.Contains("hidden!") && !json.Contains("2028-02-28") &&
                json.Contains(plan.Id) && json.Contains("现名") && (int)snapshot["api"]==1 && (string)snapshot["version"]==Brand.Version,
                "scoped snapshot includes current id but no memos, other boards or previous days");
            Check(RequestFor(md,j,1,today,today).Contains("月度隔离") && !RequestFor(md,j,1,today.AddMonths(1),today).Contains("月度隔离") &&
                RequestFor(md,j,2,today,today).Contains("年度隔离"),"month and year scopes");
            var cache=PathOf("cache");Directory.CreateDirectory(cache);
            var token=CancellationToken.None;
            var file=PathOf("清单.md");
            md.Run(json,file,cache,token);
            var body=File.ReadAllText(file);
            Check(body.Contains("- [x] 收件箱 🔆") && body.Contains("&lt;a&gt;") && body.Contains("重要程度中，紧急程度高") && body.Contains("37 分钟"),"SDK exports a UTF-8 Markdown checklist");
            var request=new PluginSnapshot(summary,j,0,today,today,Skin.Preset(3));
            Check(PluginReply.Parse(request,summary.Run(request.Build(token),null,cache,token)).Message.Contains("完成 1 / 1 项，累计 37 分钟"),"SDK returns a local progress receipt");
            Fails(()=>md.Run(json,file,cache,token),"reject overwrite");
            Check(File.ReadAllText(file)==body,"preserve existing content");
            Fails(()=>md.Run(json,Path.Combine(cache,"file.md"),cache,token),"reject cache output");
            Fails(()=>md.Run(json,Path.Combine(Extension.Home,"file.md"),cache,token),"reject plugin output inside plugin tree");
            Fails(()=>md.Run(json,PathOf("test.txt"),cache,token),"reject wrong extension");
            string dest=PathOf("forbidden.md");
            Fails(()=>md.Run("{}",dest,cache,token),"return plugin error text on nonzero exit","不支持");
            Fails(()=>md.Run(new string('x',4194305),dest,cache,token),"request byte limit");
            Fails(()=>md.Run(json,dest,cache,new CancellationToken(true)),"cancel before starting");
            var test=PathOf("fixtures/test");
            Directory.CreateDirectory(test);
            var manifest=Path.Combine(test,"manifest.xml");
            string valid="<plugin api=\"1\" id=\"test\" version=\"1.0.0\" name=\"测试\" kind=\"export\" format=\"md\"/>";
            File.WriteAllText(manifest,valid);
            Fails(()=>Extension.Read(test),"missing plugin program");
            File.Copy(Assembly.GetExecutingAssembly().Location,Path.Combine(test,"plugin.exe"));
            var mock=Extension.Read(test);
            foreach(var broken in new[]{valid.Replace("api=\"1\"","api=\"invalid\""),valid.Replace("test","../"),valid.Replace("测试","not valid "),
                valid.Replace("/>","><child/></plugin>"),valid.Replace("export","integration"),valid.Replace("md","exe"),
                valid.Replace("/>"," args=\"untrusted\"/>"),new string('x',8193),"<!DOCTYPE plugin>"+valid}) {
                File.WriteAllText(manifest,broken);
                Fails(()=>Extension.Read(test),"invalid manifest rejected");
            }
            File.WriteAllText(manifest,valid.Replace("测试","变更后的名称"));
            Fails(()=>mock.Run(json,dest,cache,token),"detect changed manifest","已改变");
            File.WriteAllText(manifest,valid);
            Fails(()=>mock.Run("empty",dest,cache,token),"reject empty stdout","没有输出");
            Fails(()=>mock.Run("hang",dest,cache,token,140),"enforce deadline","超时");
            using(var stop=new CancellationTokenSource(200)) {
                try {mock.Run("hang",dest,cache,stop.Token);throw new Exception("cancel ignored");}
                catch(OperationCanceledException){Check(true,"cancel a running export");}
            }
            Check(!File.Exists(dest) && !Directory.EnumerateFiles(root,"*.tmp").Any(),"failure and cancellation leave no final or partial files");
        }
        [STAThread]
        static int Main(string[] args) {
            if(args.Length==0 && Path.GetFileName(Assembly.GetExecutingAssembly().Location)=="plugin.exe") {
                if(Console.In.ReadToEnd()=="hang"){Console.Write("partial");Console.Out.Flush();Thread.Sleep(8000);}
                return 0;
            }
            try {
                output=args[0];
                root=Path.Combine(output,"f"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(root);
                Plugins();
                FolderChecks();
                if(!bool.Parse(args[1])) {Preferences();RunAll();}
                Console.WriteLine("TOTAL "+total);return 0;
            }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
        static partial void RunAll();
    }
}
