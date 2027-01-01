using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;

namespace Tuckshine {
    internal static partial class PluginChecks {
        // Optimized .NET Framework build. No production profile or network involved.
        static int sink;
        static void Sample(string label,int batches,int repeat,Func<int> work) {
            for(int i=0;i<Math.Min(16,repeat+3);i++)sink^=work();
            GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
            var us=new double[batches];var allocated=new double[batches];var app=AppDomain.CurrentDomain;
            int start=GC.CollectionCount(0);
            for(int i=0;i<batches;i++) {
                long bytes=app.MonitoringTotalAllocatedMemorySize;
                long ticks=Stopwatch.GetTimestamp();
                for(int k=0;k<repeat;k++)sink^=work();
                us[i]=(Stopwatch.GetTimestamp()-ticks)*1000000.0/Stopwatch.Frequency/repeat;
                allocated[i]=(app.MonitoringTotalAllocatedMemorySize-bytes)/(double)repeat;
            }
            int gc=GC.CollectionCount(0)-start;
            Array.Sort(us);Array.Sort(allocated);
            Console.WriteLine(String.Format(CultureInfo.InvariantCulture,
                "METRIC,{0},{1},{2},{3},{4:F3},{5:F3},{6:F0},{7}",Brand.Version,label,batches,repeat,
                us[batches/2],us[(int)Math.Ceiling(batches*.95)-1],allocated[batches/2],gc));
        }
        static Journal Dataset(int plans,int days) {
            var j=Journal.Defaults();j.ReadingStats=true;
            for(int i=0;i<plans;i++) {
                var plan=new Plan {Id=i.ToString("D32"),Name="习惯 "+i+" · 读书 \"记录\" 🌤",Kind=i%80,Minutes=30,Symbol=i%101};
                j.Plans.Add(plan);
                for(int d=0;d<days;d++)
                    j.Log.Add(new CheckIn{Id=plan.Id,Date=Journal.Day(day.AddDays(-d)),Name=plan.Name,Minutes=30,Kind=plan.Kind,Symbol=plan.Symbol});
            }
            j.Validate();return j;
        }
        static void Benchmarks() {
            AppDomain.MonitoringIsEnabled=true;
            var small=Dataset(4,30);var large=Dataset(24,365);var huge=Dataset(80,365);
            var skin=Skin.Preset(3);
            var annual=Fixture("api='1' kind='integration' permissions='history,theme,reading' historyDays='366'");
            Func<Extension,Journal,int> encode=(plugin,data)=>{
                var s=new PluginSnapshot(plugin,data,0,day,day,skin);
                return Encoding.UTF8.GetBytes(s.Build(none)).Length;
            };
            Console.WriteLine("MACHINE "+Environment.Version+" x"+(IntPtr.Size*8)+" CPU="+Environment.ProcessorCount);
            Console.WriteLine("PAYLOAD "+encode(progress,large)+" "+encode(week,large)+" "+encode(annual,large));
            Sample("small-card",41,40,()=>encode(progress,small));
            Sample("board-capture",41,50,()=>new PluginSnapshot(progress,large,0,day,day,skin).ScopeKey.Length);
            Sample("weekly-capture",41,30,()=>new PluginSnapshot(week,large,0,day,day,skin).ScopeKey.Length);
            Sample("board-api1",31,4,()=>encode(progress,large));
            Sample("weekly-7",31,4,()=>encode(week,large));
            Sample("annual-366",25,1,()=>encode(annual,large));
            Sample("large-29200",25,1,()=>encode(progress,huge));
            Sample("scan-5",25,3,()=>Extension.Scan(Extension.Home,new List<string>()).Count);
            string stamp=progress.Fingerprint();
            Sample("card-process",17,1,()=> {
                var task=new PluginSnapshot(progress,large,0,day,day,skin,"checked",large.Plans[0].Id);
                return PluginReply.Parse(task,Run(task,null,stamp)).Card.Progress;
            });
            Console.WriteLine("SINK "+sink);
        }
    }
}
