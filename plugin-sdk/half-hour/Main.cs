using System;
using System.Collections.Generic;
class HalfHour {
    static string Propose(Snapshot data) {
        if(data.period!=0)return Snapshot.Json(new{api=PluginInfo.Api,message="请先选择每日计划。"});
        var present=new HashSet<string>(StringComparer.Ordinal);
        foreach(var p in data.plans)present.Add(p.title);
        var names=new[]{"阅读","健身","练字","学习英语"};
        var changes=new List<object>();
        for(int i=0;i<names.Length;i++)if(!present.Contains(names[i]))
            changes.Add(new{op="add",title=names[i],minutes=30,categoryId=i});
        return Snapshot.Json(new{api=PluginInfo.Api,message=changes.Count==0?"已有同名计划，无需添加。":"请确认新增计划。",changes=changes});
    }
    static int Main(){return Snapshot.Run("integration","",Propose);}
}
