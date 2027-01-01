using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

// Optional sections are present only when the plugin requested access.
public class Item {
    public string id,title,category,symbol,memo;
    public int categoryId,symbolId,minutes,importance,urgency;
    public bool done;
    public int? checkedMinutes;
}
public sealed class Entry:Item {
    public string date,scope;
    public int period;
    public bool? countedReading;
}
public sealed class Ledger {public string from,to;public Entry[] entries;}
public sealed class Reading {public bool enabled;public int speed;public long minutes,words;}
public sealed class Palette {
    public string id,name,font,paper,hero,card,ink,muted,accent,onAccent,tint,line,good;
    public int radius,design;
}
public sealed class Snapshot {
    public int api,period;
    public string app,version,kind,format,day,scope,eventPlanId;
    public string @event;
    public Item[] plans;
    public Ledger history;
    public Reading reading;
    public Palette theme;

    static readonly UTF8Encoding utf8=new UTF8Encoding(false,true);
    static JavaScriptSerializer Codec(){return new JavaScriptSerializer{MaxJsonLength=4194304,RecursionLimit=20};}
    public static string Json(object reply){return Codec().Serialize(reply);}
    public static int Run(string kind,string format,Func<Snapshot,string> render) {
        try {
            string text;
            using(var input=new StreamReader(Console.OpenStandardInput(),utf8))text=input.ReadToEnd();
            var data=Codec().Deserialize<Snapshot>(text);
            if(data==null || data.api!=PluginInfo.Api || data.app!="Tuckshine" || data.kind!=kind ||
                data.format!=format || data.plans==null || data.period<0 || data.period>2)
                throw new InvalidDataException("不支持的请求，请提供兜晴 API 1 计划快照。");
            byte[] bytes=utf8.GetBytes(render(data));
            using(var output=Console.OpenStandardOutput())output.Write(bytes,0,bytes.Length);
            return 0;
        } catch(InvalidDataException e) {return Fail(e.Message);}
        catch(Exception) {return Fail("无法读取本次快照，请核对插件版本及所需权限。");}
    }
    static int Fail(string text) {
        using(var error=new StreamWriter(Console.OpenStandardError(),utf8))error.WriteLine(text);
        return 1;
    }
}
