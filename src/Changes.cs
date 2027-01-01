using System;
using System.IO;
using System.Collections.Generic;
using System.Xml;

namespace Tuckshine {
    // Log entries are immutable. Only their references are needed to find a
    // removed entry or an appended suffix, even when pending saves coalesce.
    internal sealed class Baseline {
        internal readonly string Token;
        internal string Path;
        internal readonly List<CheckIn> Log;
        internal bool Pending;
        internal Baseline(string token,List<CheckIn> log,string path) {
            Token=token;Path=path;Log=new List<CheckIn>(log);
        }
    }
    internal partial class Store {
        internal string Changes {get{return FileName+".changes";}}
        const int Limit=128;
        internal void SaveChanges(Journal next,ref Baseline basis) {
            if(basis!=null && Math.Abs(next.Log.Count-basis.Log.Count)<=Limit) {
                var removed=new List<int>();
                int keep=0;
                for(int i=0;i<basis.Log.Count && removed.Count<=Limit;i++) {
                    if(keep<next.Log.Count && ReferenceEquals(next.Log[keep],basis.Log[i]))keep++;
                    else removed.Add(i);
                }
                if(removed.Count+next.Log.Count-keep<=Limit) {
                    var update=next.Snapshot(false);
                    for(int i=keep;i<next.Log.Count;i++)update.Log.Add(next.Log[i]);
                    // Each transaction describes ALL edits since the checkpoint.
                    // Replacing one small file never depends on replaying older edits.
                    JournalXml.Write(Changes,update,basis.Token,removed);
                    basis.Pending=true;return;
                }
            }
            Save(next);basis=next.Source;
        }
        Journal Apply(Baseline basis,string path) {
            var doc=JournalXml.Read(path,true);
            if(doc.Token!=basis.Token)return null;
            var updates=doc.Data;
            var all=new List<CheckIn>(basis.Log.Count+updates.Log.Count);
            int start=0;
            foreach(int n in doc.Removed) {
                if(n<start || n>=basis.Log.Count)throw new InvalidDataException("打卡变更位置无效。");
                for(int i=start;i<n;i++)all.Add(basis.Log[i]);
                start=n+1;
            }
            for(int i=start;i<basis.Log.Count;i++)all.Add(basis.Log[i]);
            all.AddRange(updates.Log);
            updates.Log=all;updates.Validate();
            updates.Source=basis;basis.Pending=true;
            return updates;
        }
        Journal ReadChanges(Journal main) {
            if(main.Source==null || main.Source.Path!=FileName)return main;
            bool damaged=false;
            foreach(var file in new[]{Changes,Changes+".bak"}) {
                if(!File.Exists(file))continue;
                Journal result;
                try {result=Apply(main.Source,file);}
                catch(InvalidDataException){damaged=true;continue;}
                catch(InvalidOperationException){damaged=true;continue;}
                catch(XmlException){damaged=true;continue;}
                if(result==null)continue; // A full commit already superseded this sidecar.
                if(file!=Changes) {
                    Recovered=true;
                    var restore=Changes+".restore";
                    File.Copy(file,restore,true);
                    if(File.Exists(Changes)) File.Replace(restore,Changes,Changes+".damaged-"+Guid.NewGuid().ToString("N"));
                    else File.Move(restore,Changes);
                }
                return result;
            }
            if(damaged) {
                Recovered=true;
                foreach(var f in new[]{Changes,Changes+".bak"})
                    if(File.Exists(f))File.Move(f,f+".damaged-"+Guid.NewGuid().ToString("N"));
            }
            return main;
        }
        internal void RemoveChanges() {
            // The newly published snapshot has a different id. A crash or
            // sharing violation during cleanup cannot apply these edits twice.
            foreach(var path in new[]{Changes,Changes+".bak"}) {
                try { File.Delete(path); }catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
    }
}
