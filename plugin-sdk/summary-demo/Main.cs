// This non-networked example returns a local result and sends nothing elsewhere.
class SummaryDemo {
    static string Summary(Snapshot data) {
        int done=0;
        long minutes=0;
        foreach(var plan in data.plans) {
            if(plan.done){done++;minutes+=plan.checkedMinutes??plan.minutes;}
        }
        string text=data.scope+" · 完成 "+done+" / "+data.plans.Length+" 项"+(data.period==0?"，累计 "+minutes+" 分钟":"")+"。";
        return Snapshot.Json(new{api=PluginInfo.Api,message=text});
    }
    static int Main(){return Snapshot.Run("integration","",Summary);}
}
