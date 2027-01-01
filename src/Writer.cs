using System;
using System.Threading;
namespace Tuckshine {
    // One background writer per open journal. A newer complete snapshot supersedes any pending one.
    internal sealed class Writer {
        readonly object gate=new object();
        readonly Store store;
        readonly Action onFailure;
        Journal pending,saved;
        Baseline basis;
        Exception failure;
        bool active;
        internal Writer(Store target,Journal initial, Action failed) {
            store=target; saved=initial.Snapshot(); onFailure=failed;
            if(initial.Source!=null && initial.Source.Path==target.FileName)basis=initial.Source;
            initial.Source=null;
        }
        internal bool Queue(Journal j) {
            lock(gate) {
                if(failure!=null) return false;
                pending=j.Snapshot();
                if(!active) {
                    active=true;
                    ThreadPool.QueueUserWorkItem(Work);
                }
                return true;
            }
        }
        void Work(object unused) {
            while(true) {
                Journal next;
                lock(gate) {
                    next=pending;pending=null;
                    if(next==null){active=false;Monitor.PulseAll(gate);return;}
                }
                try {store.SaveChanges(next,ref basis);}
                catch(Exception ex) {
                    lock(gate) {failure=ex;active=false;pending=null;Monitor.PulseAll(gate);}
                    onFailure();return;
                }
                lock(gate) saved=next;
            }
        }
        internal void Flush() {lock(gate) while(active) Monitor.Wait(gate);}
        internal void Finish() {
            Flush();
            if(failure!=null || basis==null || !basis.Pending)return;
            // Overlay is already committed. A failed consolidation must never
            // discard it or mark a correctly saved user edit as lost.
            store.Save(saved);
            basis=saved.Source;
        }
        internal Exception RollBackIfFailed(ref Journal current) {
            lock(gate) {
                if(failure==null)return null;
                Exception ex=failure;failure=null;current=saved.Snapshot();return ex;
            }
        }
    }
}
