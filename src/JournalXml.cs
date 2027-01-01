using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;

namespace Tuckshine {
    // The file uses stable XML names and ordering. Read directly
    // to avoid runtime serializer generation, per-entry GUIDs and duplicate strings.
    internal sealed class JournalXml {
        internal readonly Journal Data=new Journal();
        internal readonly List<int> Removed=new List<int>();
        internal string Token;
        readonly Dictionary<string,Plan> shared=new Dictionary<string,Plan>(StringComparer.Ordinal);
        string previousDate;
        internal static JournalXml Read(string path,bool changes) {
            var doc=new JournalXml();
            try {
                using(var r=XmlReader.Create(path,new XmlReaderSettings{
                    DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,IgnoreComments=true,IgnoreProcessingInstructions=true})) {
                    r.MoveToContent();
                    string name=changes?"Changes":"Journal";
                    if(!r.IsStartElement(name,"") || r.IsEmptyElement)
                        throw new InvalidDataException("账本缺少 "+name+" 根节点。");
                    doc.Token=r.GetAttribute("snapshot");
                    if(changes && String.IsNullOrEmpty(doc.Token))throw new InvalidDataException("缺少基础账本编号。");
                    if(doc.Token!=null) {
                        Guid id;
                        if(!Guid.TryParseExact(doc.Token,"N",out id))throw new InvalidDataException("账本编号无效。");
                    }
                    r.ReadStartElement();
                    var j=doc.Data;
                    bool plans=false,log=false;
                    while(r.MoveToContent()==XmlNodeType.Element) {
                        switch(r.Name) {
                            case "Plans": doc.ReadPlans(r,false);plans=true;break;
                            case "Log": doc.ReadPlans(r,true);log=true;break;
                            case "Pinned":j.Pinned=r.ReadElementContentAsBoolean();break;
                            case "Zoom":j.Zoom=r.ReadElementContentAsInt();break;
                            case "LayoutVersion":j.LayoutVersion=r.ReadElementContentAsInt();break;
                            case "SnapToEdges":j.SnapToEdges=r.ReadElementContentAsBoolean();break;
                            case "DefaultCorner":j.DefaultCorner=r.ReadElementContentAsBoolean();break;
                            case "Dock":
                                var flags=r.ReadElementContentAsString().Trim().Replace(' ',',');
                                DockEdge dock;
                                if(!Enum.TryParse<DockEdge>(flags,out dock) || ((int)dock&~15)!=0)
                                    throw new InvalidDataException("无效的贴边设置。");
                                j.Dock=dock;break;
                            case "Theme":j.Theme=r.ReadElementContentAsString();break;
                            case "ThemeVersion":j.ThemeVersion=r.ReadElementContentAsInt();break;
                            case "DailyStyle":j.DailyStyle=r.ReadElementContentAsBoolean();break;
                            case "StyleSeed":j.StyleSeed=r.ReadElementContentAsInt();break;
                            case "StyleOffset":j.StyleOffset=r.ReadElementContentAsInt();break;
                            case "Speed":j.Speed=r.ReadElementContentAsInt();break;
                            case "ReadingStats":j.ReadingStats=r.ReadElementContentAsBoolean();break;
                            case "X":j.X=r.ReadElementContentAsDouble();break;
                            case "Y":j.Y=r.ReadElementContentAsDouble();break;
                            case "Drop":
                                if(!changes)throw new InvalidDataException("移除记录只能出现在变更文件中。");
                                doc.Removed.Add(r.ReadElementContentAsInt());break;
                            default:r.Skip();break;
                        }
                    }
                    r.ReadEndElement();
                    if(!plans || !log || r.MoveToContent()!=XmlNodeType.None)
                        throw new InvalidDataException("账本缺少计划或打卡清单。");
                }
            } catch(FormatException err){throw new InvalidDataException("账本字段格式错误。",err);}
              catch(OverflowException err){throw new InvalidDataException("账本字段超出范围。",err);}
            return doc;
        }
        void ReadPlans(XmlReader r,bool history) {
            if(r.IsEmptyElement){r.Read();return;}
            r.ReadStartElement();
            while(r.MoveToContent()==XmlNodeType.Element) {
                if(r.Name!=(history?"CheckIn":"Plan"))throw new InvalidDataException("未知的计划记录。");
                if(r.IsEmptyElement)throw new InvalidDataException("空计划记录。");
                Plan p=history ? new CheckIn() : new Plan(false);
                r.ReadStartElement();
                while(r.MoveToContent()==XmlNodeType.Element) {
                    switch(r.Name) {
                        case "Id":p.Id=r.ReadElementContentAsString();break;
                        case "Name":p.Name=r.ReadElementContentAsString();break;
                        case "Minutes":p.Minutes=r.ReadElementContentAsInt();break;
                        case "Period":p.Period=r.ReadElementContentAsInt();break;
                        case "Scope":p.Scope=r.ReadElementContentAsString();break;
                        case "Memo":p.Memo=r.ReadElementContentAsString();break;
                        case "Kind":p.Kind=r.ReadElementContentAsInt();break;
                        case "Category":p.Kind=r.ReadElementContentAsInt();break;
                        case "Symbol":p.Symbol=r.ReadElementContentAsInt();break;
                        case "Importance":p.Importance=r.ReadElementContentAsInt();break;
                        case "Urgency":p.Urgency=r.ReadElementContentAsInt();break;
                        case "SkipReading":
                            if(history)((CheckIn)p).SkipReading=r.ReadElementContentAsBoolean();
                            else r.Skip();
                            break;
                        case "Date":
                            if(history) {
                                string date=r.ReadElementContentAsString();
                                if(date!=previousDate)previousDate=date;
                                ((CheckIn)p).Date=previousDate;
                            }else r.Skip();
                            break;
                        default:r.Skip();break;
                    }
                }
                r.ReadEndElement();
                // An omitted identifier gets a new unique value.
                if(p.Id==null && !history && Token==null)p.Id=Guid.NewGuid().ToString("N");
                if(String.IsNullOrEmpty(p.Id))throw new InvalidDataException("缺少记录编号。");
                Plan source;
                if(shared.TryGetValue(p.Id,out source)) {
                    p.Id=source.Id;
                    if(p.Name==source.Name)p.Name=source.Name;
                    if(p.Scope==source.Scope)p.Scope=source.Scope;
                    if(p.Memo==source.Memo)p.Memo=source.Memo;
                } else shared.Add(p.Id,p);
                if(history)Data.Log.Add((CheckIn)p);else Data.Plans.Add(p);
            }
            r.ReadEndElement();
        }
        static void Element(XmlWriter w,string tag,int n) { w.WriteElementString(tag,XmlConvert.ToString(n)); }
        static void WritePlan(XmlWriter w,Plan p,string day) {
            w.WriteStartElement(day==null?"Plan":"CheckIn");
            w.WriteElementString("Id",p.Id);
            w.WriteElementString("Name",p.Name);
            if(p.Minutes!=0)Element(w,"Minutes",p.Minutes);
            if(p.Period!=0)Element(w,"Period",p.Period);
            if(!String.IsNullOrEmpty(p.Scope))w.WriteElementString("Scope",p.Scope);
            if(!String.IsNullOrEmpty(p.Memo))w.WriteElementString("Memo",p.Memo);
            // Kind stores the base group. Category holds the exact extended id.
            if(p.Kind!=0)Element(w,"Kind",Math.Min(4,p.Kind));
            if(p.Kind>4)Element(w,"Category",p.Kind);
            if(p.Symbol!=0)Element(w,"Symbol",p.Symbol);
            if(p.Importance!=0)Element(w,"Importance",p.Importance);
            if(p.Urgency!=0)Element(w,"Urgency",p.Urgency);
            if(day!=null) {
                w.WriteElementString("Date",day);
                if(((CheckIn)p).SkipReading)w.WriteElementString("SkipReading","true");
            }
            w.WriteEndElement();
        }
        internal static void Write(string path,Journal data,string token,List<int> removed) {
            string tmp=path+".tmp";
            try {
                using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None,16384))
                using(var w=XmlWriter.Create(f,new XmlWriterSettings{Encoding=new UTF8Encoding(false),NewLineHandling=NewLineHandling.Entitize})) {
                    w.WriteStartElement(removed==null?"Journal":"Changes");
                    w.WriteAttributeString("snapshot",token);
                    w.WriteStartElement("Plans");foreach(var p in data.Plans)WritePlan(w,p,null);w.WriteEndElement();
                    w.WriteStartElement("Log");foreach(var e in data.Log)WritePlan(w,e,e.Date);w.WriteEndElement();
                    w.WriteElementString("Pinned",XmlConvert.ToString(data.Pinned));
                    Element(w,"Zoom",data.Zoom);
                    Element(w,"LayoutVersion",data.LayoutVersion);
                    w.WriteElementString("SnapToEdges",XmlConvert.ToString(data.SnapToEdges));
                    w.WriteElementString("DefaultCorner",XmlConvert.ToString(data.DefaultCorner));
                    w.WriteElementString("Dock",data.Dock.ToString().Replace(", "," "));
                    w.WriteElementString("Theme",data.Theme);
                    Element(w,"ThemeVersion",data.ThemeVersion);
                    if(data.StyleSeed!=0)Element(w,"StyleSeed",data.StyleSeed);
                    if(data.StyleOffset!=0)Element(w,"StyleOffset",data.StyleOffset);
                    if(data.DailyStyle)w.WriteElementString("DailyStyle","true");
                    Element(w,"Speed",data.Speed);
                    // Store either choice explicitly in both full journals and pending updates.
                    w.WriteElementString("ReadingStats",XmlConvert.ToString(data.ReadingStats));
                    w.WriteElementString("X",XmlConvert.ToString(data.X));
                    w.WriteElementString("Y",XmlConvert.ToString(data.Y));
                    if(removed!=null)foreach(int n in removed)Element(w,"Drop",n);
                    w.WriteEndElement();
                }
                if(File.Exists(path))File.Replace(tmp,path,path+".bak");
                else File.Move(tmp,path);
            } catch {
                try {File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}
                throw;
            }
        }
    }
}
