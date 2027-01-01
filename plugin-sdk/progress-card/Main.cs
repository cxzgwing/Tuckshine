using System;
using System.IO;
using System.Text;
using System.Xml;
using System.Globalization;
using System.Runtime.Serialization.Json;

// The progress card needs counts only. Use the framework's forward-only JSON
// reader so each cold invocation can skip titles and other unnecessary fields.
internal sealed class ProgressCard {
    int period=-1,done,total;
    long minutes;
    void ReadItems(XmlReader r) {
        if(r.GetAttribute("type")!="array")throw new InvalidDataException();
        bool empty=r.IsEmptyElement;
        r.ReadStartElement();
        if(empty)return;
        while(r.MoveToContent()==XmlNodeType.Element) {
            bool complete=false;int duration=0,atCheck=-1;
            if(r.GetAttribute("type")!="object" || r.IsEmptyElement)throw new InvalidDataException();
            r.ReadStartElement();
            while(r.MoveToContent()==XmlNodeType.Element) {
                switch(r.LocalName) {
                    case "done":complete=r.ReadElementContentAsBoolean();break;
                    case "minutes":duration=r.ReadElementContentAsInt();break;
                    case "checkedMinutes":atCheck=r.ReadElementContentAsInt();break;
                    default:r.Skip();break;
                }
            }
            r.ReadEndElement();
            total++;
            if(complete){done++;minutes+=atCheck>=0?atCheck:duration;}
        }
        r.ReadEndElement();
    }
    void Read() {
        var quotas=new XmlDictionaryReaderQuotas{MaxDepth=16,MaxStringContentLength=4194304,MaxArrayLength=4194304};
        int api=0;bool plans=false;string app=null,kind=null,format=null;
        using(var input=Console.OpenStandardInput())
        using(var r=JsonReaderWriterFactory.CreateJsonReader(input,quotas)) {
            r.MoveToContent();r.ReadStartElement("root");
            while(r.MoveToContent()==XmlNodeType.Element) {
                switch(r.LocalName) {
                    case "api":api=r.ReadElementContentAsInt();break;
                    case "app":app=r.ReadElementContentAsString();break;
                    case "kind":kind=r.ReadElementContentAsString();break;
                    case "format":format=r.ReadElementContentAsString();break;
                    case "period":period=r.ReadElementContentAsInt();break;
                    case "plans":ReadItems(r);plans=true;break;
                    default:r.Skip();break;
                }
            }
            r.ReadEndElement();
            if(r.MoveToContent()!=XmlNodeType.None || api!=PluginInfo.Api || app!="Tuckshine" ||
               kind!="integration" || format!="" || period<0 || period>2 || !plans)throw new InvalidDataException();
        }
    }
    static void Number(XmlWriter w,string name,int n) {
        w.WriteStartElement(name);w.WriteAttributeString("type","number");
        w.WriteString(n.ToString(CultureInfo.InvariantCulture));w.WriteEndElement();
    }
    void Write() {
        int rate=total==0?0:(int)Math.Round(done*100.0/total);
        string title=new[]{"今日晴报","月度晴报","年度晴报"}[period];
        string body=total==0?"从一件小事开始，给今天留一点期待。":
            "完成 "+done+" / "+total+" 项"+(period==0?"，累计 "+minutes+" 分钟":"")+"。"+
            (done==total?"全部完成，记得奖励自己。":done==0?"选一件最容易开始的事吧。":"每一个勾，都算数。");
        using(var stream=Console.OpenStandardOutput())
        using(var w=JsonReaderWriterFactory.CreateJsonWriter(stream,new UTF8Encoding(false),false)) {
            w.WriteStartElement("root");w.WriteAttributeString("type","object");
            Number(w,"api",PluginInfo.Api);w.WriteElementString("message",body);
            w.WriteStartElement("card");w.WriteAttributeString("type","object");
            w.WriteElementString("title",title);w.WriteElementString("body",body);Number(w,"progress",rate);
            w.WriteEndElement();w.WriteEndElement();
        }
    }
    static int Main() {
        try {var card=new ProgressCard();card.Read();card.Write();return 0;}
        catch(Exception) {
            using(var error=new StreamWriter(Console.OpenStandardError(),new UTF8Encoding(false)))error.WriteLine("需要完整的 API 1 联动快照。");
            return 1;
        }
    }
}
