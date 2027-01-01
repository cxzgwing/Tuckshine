using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Xml;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace Tuckshine {
    internal sealed class PluginCard {
        internal string Plugin,Name,Title,Body,Scope;
        internal int Progress;
    }

    // Never deserialize an application object or accept an executable command.
    // The only host-rendered content is short plain text, a number and a list of changes.
    internal sealed class PluginReply {
        internal string Message;
        internal PluginCard Card;
        internal readonly List<Map> Changes=new List<Map>();
        static Map ObjectOf(object value,params string[] keys) {
            var map=value as Map;
            if(map==null)throw new InvalidDataException("插件回执需要 JSON 对象。");
            foreach(string key in map.Keys)if(Array.IndexOf(keys,key)<0)
                throw new InvalidDataException("插件回执包含不支持的字段。");
            return map;
        }
        static string Text(Map m,string key,int max,string fallback=null,bool empty=false) {
            object raw;
            if(!m.TryGetValue(key,out raw) && fallback!=null)return fallback;
            var s=raw as string;
            if(s==null || s.Length>max || (!empty && String.IsNullOrWhiteSpace(s)) || s.Trim()!=s)
                throw new InvalidDataException(key+" 文本为空、含首尾空白或超长。");
            XmlConvert.VerifyXmlChars(s);
            foreach(char c in s)if(char.IsControl(c) || c=='\u2028' || c=='\u2029' ||
                c>='\u202a' && c<='\u202e' || c>='\u2066' && c<='\u2069')
                throw new InvalidDataException(key+" 含不可显示的控制字符。");
            return s;
        }
        static int Number(Map m,string key,int min,int max,int fallback) {
            object raw;
            if(!m.TryGetValue(key,out raw))return fallback;
            if(!(raw is int) || (int)raw<min || (int)raw>max)
                throw new InvalidDataException(key+" 需要 "+min+" 到 "+max+" 的整数。");
            return (int)raw;
        }
        internal static PluginReply Parse(PluginSnapshot request,string json) {
            if(request.Plugin.Export)throw new InvalidOperationException();
            if(String.IsNullOrWhiteSpace(json) || json.Length>65536)throw new InvalidDataException("需要有效的 API 1 回执。");
            object root;
            try {root=new JavaScriptSerializer {MaxJsonLength=65536,RecursionLimit=10}.DeserializeObject(json);}
            catch(Exception){throw new InvalidDataException("插件未返回有效的 JSON。");}
            var result=ObjectOf(root,"api","message","card","changes");
            if(Number(result,"api",Extension.ApiVersion,Extension.ApiVersion,0)!=Extension.ApiVersion)
                throw new InvalidDataException("回执缺少 API 1 标记。");
            var response=new PluginReply {Message=Text(result,"message",240,"联动已完成。")};
            var plugin=request.Plugin;
            object raw;
            if(result.TryGetValue("card",out raw)) {
                if(!plugin.Allows("card"))throw new InvalidDataException("插件未声明卡片权限。");
                var card=ObjectOf(raw,"title","body","progress");
                response.Card=new PluginCard {Plugin=plugin.Id,Name=plugin.Name,Scope=request.ScopeKey,
                    Title=Text(card,"title",30),Body=Text(card,"body",120),Progress=Number(card,"progress",0,100,-1)};
            }
            if(result.TryGetValue("changes",out raw)) {
                if(!plugin.Allows("write") || request.Event!="manual" || plugin.Events!="")
                    throw new InvalidDataException("只有手动授权的插件能提议修改计划。");
                var array=raw as object[];
                if(array==null || array.Length>20)throw new InvalidDataException("每批最多提议 20 项修改。");
                foreach(object item in array) {
                    var op=item as Map;
                    if(op==null)throw new InvalidDataException("无效的计划修改。");
                    string verb=Text(op,"op",12);
                    if(verb=="delete")ObjectOf(op,"op","id");
                    else if(verb=="setDone")ObjectOf(op,"op","id","done");
                    else if(verb=="add" || verb=="update") {
                        ObjectOf(op,"op","id","title","minutes","categoryId","symbolId","importance","urgency","memo");
                        if(verb=="add" && op.ContainsKey("id"))throw new InvalidDataException("新增计划的标识由兜晴分配。");
                        if(op.ContainsKey("memo") && (!plugin.Allows("notes") || request.Period==0))
                            throw new InvalidDataException("修改备注需要月度或年度板块及备注权限。");
                        if(request.Period!=0 && op.ContainsKey("minutes"))throw new InvalidDataException("月度或年度目标不接受时长。");
                    } else throw new InvalidDataException("不支持的计划操作。");
                    response.Changes.Add(op);
                }
            }
            if(response.Card!=null && response.Changes.Count>0)throw new InvalidDataException("卡片和计划修改需要分开提交。");
            return response;
        }
        static string Describe(Plan p,bool notes) {
            var detail="「"+p.Name+"」 · "+Catalog.Names[p.Kind];
            if(p.Symbol!=0)detail+=" · 图标 "+Catalog.Names[p.IconKind];
            if(p.Period==0)detail+=" · "+p.Minutes+" 分钟";
            if(p.Levels!="")detail+=" · "+p.Levels;
            if(notes && p.Memo!="")detail+=" · 备注 "+p.Memo;
            return detail;
        }
        // Stage against a private copy. A single malformed item invalidates the entire batch.
        internal Journal Preview(PluginSnapshot s,Journal live,out List<string> lines) {
            if(Changes.Count==0 || s.Event!="manual" || !s.Plugin.Allows("write"))throw new InvalidOperationException();
            var next=live.Snapshot();
            var board=next.ForPeriod(s.Period,s.Scope);
            var seen=new HashSet<string>(StringComparer.Ordinal);
            string date=Journal.Day(s.Today);
            bool notes=s.Plugin.Allows("notes");
            lines=new List<string>();
            foreach(var op in Changes) {
                string verb=(string)op["op"];
                Plan p;
                int row=0;
                if(verb=="add") {
                    p=new Plan {Period=s.Period,Scope=Journal.ScopeOf(s.Period,s.Scope),Kind=4};
                    next.Plans.Add(p);
                } else {
                    var id=Text(op,"id",128);
                    int i=board.FindIndex(x=>x.Id==id);
                    if(i<0 || !seen.Add(id))throw new InvalidDataException("计划不属于当前板块或本批重复指定了同一项。");
                    p=board[i];row=i+1;
                }
                var prefix="第 "+row+" 项 ";
                if(verb=="delete") {
                    lines.Add("移除 "+prefix+Describe(p,notes)+"（保留历史打卡）");
                    next.Plans.Remove(p);continue;
                }
                if(verb=="setDone") {
                    object raw;
                    if(!op.TryGetValue("done",out raw) || !(raw is bool))throw new InvalidDataException("done 需要布尔值。");
                    bool done=(bool)raw;
                    if((next.Find(p,date)!=null)==done)throw new InvalidDataException("计划完成状态没有变化。");
                    lines.Add((done?"打勾 ":"撤销打勾 ")+prefix+Describe(next.Find(p,date)??p,notes));
                    next.Toggle(p,date);continue;
                }
                var was=verb=="update"?Describe(p,notes):"";
                p.Name=Text(op,"title",24,p.Name);
                p.Kind=Number(op,"categoryId",0,Catalog.KindCount-1,p.Kind);
                p.Symbol=Number(op,"symbolId",0,Catalog.SymbolCount,p.Symbol);
                p.Importance=Number(op,"importance",0,3,p.Importance);
                p.Urgency=Number(op,"urgency",0,3,p.Urgency);
                if(s.Period==0) {
                    p.Minutes=Number(op,"minutes",1,1440,p.Minutes);
                    if(p.Minutes==0)throw new InvalidDataException("新增每日计划需要 1 至 1440 分钟。");
                } else if(op.ContainsKey("memo"))p.Memo=Text(op,"memo",48,null,true);
                var after=Describe(p,notes);
                if(was==after)throw new InvalidDataException("计划内容没有变化。");
                lines.Add(verb=="add"?"新增 "+after:"修改 "+prefix+was+"\n改为 "+after);
            }
            next.Validate();
            return next;
        }
    }
}
