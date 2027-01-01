using System;
using System.Text;
using System.IO;
using System.Globalization;
using System.Threading;
using System.Collections.Generic;

namespace Tuckshine {
    internal sealed class PluginSnapshot {
        internal readonly Extension Plugin;
        internal readonly int Period;
        internal readonly DateTime Scope,Today;
        internal readonly string Event,EventId;
        internal readonly Skin Palette;
        internal struct Row {
            internal Plan Current;
            internal CheckIn Hit;
        }
        internal readonly List<Row> Rows=new List<Row>();
        internal readonly CheckIn[] History;
        internal readonly string Day,ScopeKey;
        internal readonly bool ShowReading;
        internal readonly int Speed;
        internal readonly long ReadMinutes;

        // The journal is mutable on the dispatcher. Check-in objects are immutable.
        internal PluginSnapshot(Extension plugin,Journal journal,int period,DateTime scope,DateTime today,
            Skin skin,string signal="manual",string id=null) {
            Plugin=plugin;Period=period;Today=today.Date;Scope=period==0?Today:scope.Date;
            Palette=skin;Event=signal;EventId=id;
            if(period<0 || period>2 || signal!="manual" && !plugin.Listens(signal))
                throw new InvalidDataException("计划板块或事件无效。");
            Day=Journal.Day(Today);ScopeKey=period==0?Day:Journal.ScopeOf(period,Scope);
            // Resolve only this board against the existing index. The worker never
            // touches the live journal or builds an index over unrelated check-ins.
            foreach(var p in journal.Plans) {
                if(p.Period!=period || period!=0 && p.Scope!=ScopeKey)continue;
                var hit=journal.Find(p,Day);
                Rows.Add(new Row{Current=p.Copy(),Hit=hit});
            }
            if(plugin.Allows("history"))History=journal.Log.ToArray();
            ShowReading=plugin.Allows("reading") && journal.ReadingStats;
            if(ShowReading){Speed=journal.Speed;ReadMinutes=journal.ReadMinutes;}
        }
        internal string Build(CancellationToken token) {
            token.ThrowIfCancellationRequested();
            return Plugin.EncodeRequest(this,token);
        }
    }

    internal sealed partial class Extension {
        static void Bound(StringBuilder b) {
            if(b.Length>4194304)throw new InvalidDataException("快照过大，请缩短插件的历史天数。");
        }
        static void AppendFields(StringBuilder b,Plan p,bool notes) {
            b.Append("\"id\":").Quoted(p.Id).Append(",\"title\":").Quoted(p.Name)
             .Append(",\"category\":").Quoted(Catalog.Names[p.Kind]).Append(",\"categoryId\":").Number(p.Kind)
             .Append(",\"symbol\":").Quoted(Catalog.Names[p.IconKind]).Append(",\"symbolId\":").Number(p.Symbol)
             .Append(",\"minutes\":").Number(p.Minutes).Append(",\"importance\":").Number(p.Importance)
             .Append(",\"urgency\":").Number(p.Urgency);
            if(notes)b.Append(",\"memo\":").Quoted(p.Memo);
        }
        static void AppendTheme(StringBuilder b,Skin s) {
            b.Append(",\"theme\":{\"id\":").Quoted(s.Id).Append(",\"name\":").Quoted(s.Name)
             .Append(",\"font\":").Quoted(s.Font).Append(",\"radius\":").Append(s.Radius)
             .Append(",\"design\":").Append(s.Design).Append(",\"paper\":").Quoted(s.Paper)
             .Append(",\"hero\":").Quoted(s.Hero).Append(",\"card\":").Quoted(s.Card)
             .Append(",\"ink\":").Quoted(s.Ink).Append(",\"muted\":").Quoted(s.Muted)
             .Append(",\"accent\":").Quoted(s.Accent).Append(",\"onAccent\":").Quoted(s.OnAccent)
             .Append(",\"tint\":").Quoted(s.Tint).Append(",\"line\":").Quoted(s.Line)
             .Append(",\"good\":").Quoted(s.Good).Append('}');
        }
        internal string EncodeRequest(PluginSnapshot s,CancellationToken cancel) {
            var date=s.Day;
            bool notes=Allows("notes");
            var b=new StringBuilder(256+Math.Min(s.Rows.Count,200)*192);
            b.Append("{\"api\":").Number(ApiVersion).Append(",\"app\":\"Tuckshine\",\"version\":").Quoted(Brand.Version)
             .Append(",\"kind\":").Quoted(Kind).Append(",\"format\":").Quoted(Format)
             .Append(",\"event\":").Quoted(s.Event).Append(",\"day\":").Quoted(date)
             .Append(",\"period\":").Append(s.Period).Append(",\"scope\":").Quoted(s.ScopeKey);
            if(!String.IsNullOrEmpty(s.EventId))b.Append(",\"eventPlanId\":").Quoted(s.EventId);
            b.Append(",\"plans\":[");
            bool first=true;
            foreach(var row in s.Rows) {
                cancel.ThrowIfCancellationRequested();
                var hit=row.Hit;
                if(!first)b.Append(',');first=false;
                b.Append('{');AppendFields(b,row.Current,notes);
                if(hit!=null && s.Period==0 && hit.Minutes!=row.Current.Minutes)
                    b.Append(",\"checkedMinutes\":").Number(hit.Minutes);
                b.Append(",\"done\":").Append(hit==null?"false":"true").Append('}');
                Bound(b);
            }
            b.Append(']');
            if(Allows("theme"))AppendTheme(b,s.Palette);
            bool show=s.ShowReading;
            if(Allows("reading")) {
                if(!show)b.Append(",\"reading\":{\"enabled\":false}");
                else b.Append(",\"reading\":{\"enabled\":true,\"speed\":").Append(s.Speed)
                    .Append(",\"minutes\":").Append(s.ReadMinutes).Append(",\"words\":").Append(s.ReadMinutes*s.Speed).Append('}');
            }
            if(s.History!=null) {
                var from=HistoryDays==-1?"0001-01-01":Journal.Day(s.Today.AddDays(-Math.Min(HistoryDays-1,(s.Today-DateTime.MinValue).Days)));
                b.Append(",\"history\":{\"from\":").Quoted(from).Append(",\"to\":").Quoted(date).Append(",\"entries\":[");
                first=true;
                foreach(var hit in s.History) {
                    cancel.ThrowIfCancellationRequested();
                    if(String.CompareOrdinal(hit.Date,from)<0 || String.CompareOrdinal(hit.Date,date)>0)continue;
                    if(!first)b.Append(',');first=false;
                    b.Append("{\"date\":").Quoted(hit.Date).Append(",\"period\":").Number(hit.Period)
                     .Append(",\"scope\":").Quoted(hit.Period==0?hit.Date:hit.Scope).Append(',');
                    AppendFields(b,hit,notes);
                    if(show)b.Append(",\"countedReading\":").Append(hit.CountsAsReading?"true":"false");
                    b.Append('}');Bound(b);
                }
                b.Append("]}");
            }
            b.Append('}');Bound(b);
            return b.ToString();
        }
    }
}
