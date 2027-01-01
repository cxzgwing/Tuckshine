using System;
using System.Text;
using System.Globalization;
class MarkdownDemo {
    static string Plain(string value) {
        var result=new StringBuilder();
        foreach(char c in value??"") {
            if(c=='&')result.Append("&amp;");
            else if(c=='<')result.Append("&lt;");
            else if(c=='>')result.Append("&gt;");
            else if(Char.IsControl(c) || c=='\u2028' || c=='\u2029')result.Append(' ');
            else {
                if("\\[]*_~|#\u0060!".IndexOf(c)>=0)result.Append('\\');
                result.Append(c);
            }
        }
        return result.ToString();
    }
    static string Render(Snapshot data) {
        var levels=new[]{"默认","低","中","高"};
        var boards=new[]{"每日计划","月度计划","年度计划"};
        var md=new StringBuilder("# "+Plain(data.scope)+" · "+boards[data.period]+"\n\n");
        int count=0;
        foreach(var p in data.plans) {
            md.Append(p.done?"- [x] ":"- [ ] ").Append(Plain(p.title))
              .Append("（").Append(Plain(p.category))
              .Append(data.period==0?"，"+(p.checkedMinutes??p.minutes).ToString(CultureInfo.InvariantCulture)+" 分钟":"")
              .Append("，重要程度").Append(levels[p.importance])
              .Append("，紧急程度").Append(levels[p.urgency]).Append("）\n");
            if(p.done)count++;
        }
        return md.Append("\n完成 ").Append(count).Append(" / ").Append(data.plans.Length).Append("\n").ToString();
    }
    static int Main(){return Snapshot.Run("export","md",Render);}
}
