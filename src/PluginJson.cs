using System;
using System.Text;
using System.Globalization;

namespace Tuckshine {
    // Append a string directly to the request. Copy contiguous text in one go,
    // keeping the escaping and lowercase surrogate pairs used by API 1.
    internal static class PluginJson {
        const string Hex="0123456789abcdef";
        static readonly string[] numbers=Numbers();
        static string[] Numbers() {
            var small=new string[128];
            for(int i=0;i<small.Length;i++)small[i]=i.ToString(CultureInfo.InvariantCulture);
            return small;
        }
        internal static StringBuilder Number(this StringBuilder b,int value) {
            return b.Append((uint)value<numbers.Length?numbers[value]:value.ToString(CultureInfo.InvariantCulture));
        }
        internal static StringBuilder Quoted(this StringBuilder b,string value) {
            b.Append('"');
            if(!String.IsNullOrEmpty(value)) {
                int start=0;
                for(int i=0;i<value.Length;i++) {
                    char c=value[i];
                    if(c>=32 && c!='"' && c!='\\' && c!=0x2028 && c!=0x2029 && (c<0xd800 || c>0xdfff))continue;
                    if(i>start)b.Append(value,start,i-start);
                    if(c=='"' || c=='\\')b.Append('\\').Append(c);
                    else b.Append("\\u").Append(Hex[c>>12]).Append(Hex[(c>>8)&15]).Append(Hex[(c>>4)&15]).Append(Hex[c&15]);
                    start=i+1;
                }
                if(start==0)b.Append(value);
                else if(start<value.Length)b.Append(value,start,value.Length-start);
            }
            return b.Append('"');
        }
    }
}
