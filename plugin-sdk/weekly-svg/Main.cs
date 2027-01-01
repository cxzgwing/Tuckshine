using System;
using System.Text;
using System.IO;
using System.Globalization;
using System.Text.RegularExpressions;
class SevenDays {
    static string Color(string hex) {
        if(!Regex.IsMatch(hex??"",@"\A#(?:[A-Fa-f0-9]{6}|[A-Fa-f0-9]{8})\z"))
            throw new InvalidDataException("皮肤色值无效。");
        return "#"+hex.Substring(hex.Length-6);
    }
    static string Render(Snapshot d) {
        if(d.history==null || d.history.entries==null || d.theme==null)
            throw new InvalidDataException("需要七日记录和皮肤配色。");
        var last=DateTime.ParseExact(d.day,"yyyy-MM-dd",CultureInfo.InvariantCulture);
        var start=last.AddDays(-6);
        var times=new long[7];
        long total=0,reading=0,top=0;
        int count=0,days=0;
        foreach(var x in d.history.entries) {
            if(x.period!=0)continue;
            int i=(DateTime.ParseExact(x.date,"yyyy-MM-dd",CultureInfo.InvariantCulture)-start).Days;
            if(i<0 || i>6)continue;
            if(times[i]==0)days++;
            times[i]+=x.minutes;total+=x.minutes;count++;
            if(x.countedReading==true)reading+=x.minutes;
            top=Math.Max(top,times[i]);
        }
        var t=d.theme;
        string paper=Color(t.paper),ink=Color(t.ink),dim=Color(t.muted),accent=Color(t.accent);
        var b=new StringBuilder();
        b.Append("<svg xmlns='http://www.w3.org/2000/svg' width='760' height='500' viewBox='0 0 760 500'>")
         .Append("<title>七日时光 · 每日计划完成时长</title>")
         .Append("<rect width='760' height='500' rx='24' fill='"+paper+"'/>")
         .Append("<g font-family='Microsoft YaHei UI, sans-serif' fill='"+ink+"'>")
         .Append("<text x='42' y='62' font-size='30' font-weight='bold'>七日时光</text>")
         .Append("<text x='718' y='59' text-anchor='end' fill='"+dim+"' font-size='16'>"+
            start.ToString("yyyy.MM.dd",CultureInfo.InvariantCulture)+" — "+last.ToString("yyyy.MM.dd",CultureInfo.InvariantCulture)+"</text>")
         .Append("<text x='42' y='108' font-size='21'>"+days+" 天打卡　·　完成 "+count+" 次　·　共 "+total+" 分钟</text>")
         .Append("<rect x='38' y='136' width='684' height='282' rx='18' fill='"+Color(t.card)+"'/>")
         .Append("<path d='M64 354 H696' stroke='"+Color(t.line)+"' stroke-width='2'/>")
         .Append("<g text-anchor='middle' font-size='16'>");
        for(int i=0;i<7;i++) {
            int h=top==0?0:(int)Math.Round(times[i]*160.0/top);
            int x=98+i*94;
            b.Append("<rect x='"+(x-23)+"' y='"+(354-h)+"' width='46' height='"+h+"' rx='8' fill='"+(i==6?Color(t.good):accent)+"'/>")
             .Append("<text x='"+x+"' y='"+(338-h)+"'>"+times[i]+"</text>")
             .Append("<text x='"+x+"' y='389' fill='"+dim+"'>"+start.AddDays(i).ToString("MM/dd",CultureInfo.InvariantCulture)+"</text>");
        }
        string caption=d.reading!=null && d.reading.enabled?"计入阅读 "+reading+" 分钟　·　约 "+(reading*d.reading.speed)+" 字":"每日计划　·　按打勾时的时长统计";
        return b.Append("</g><text x='42' y='463' fill='"+dim+"' font-size='16'>"+caption+"</text>")
          .Append("<text x='718' y='463' fill='"+accent+"' text-anchor='end' font-size='16'>兜晴 · Tuckshine</text></g></svg>").ToString();
    }
    static int Main(){return Snapshot.Run("export","svg",Render);}
}
