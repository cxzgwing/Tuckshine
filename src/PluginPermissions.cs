using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Text;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml;

namespace Tuckshine {
    internal sealed partial class Extension {
        internal string Permissions="",Events="";
        internal int HistoryDays,Interval;
        static readonly string[] rights={"history","notes","reading","theme","write","card","network","files"};
        static readonly string[] labels={"打卡记录","计划备注","阅读统计","皮肤配色","提议修改计划","显示卡片","声明联网","声明文件访问"};
        internal static readonly string[] Signals={"startup","dayChanged","checked","unchecked","allDone","timer"};
        static readonly string[] signalNames={"启动","跨日","打勾","撤销","全部完成","定时"};
        static bool Has(string list,string key) {
            if(list.Length==0)return false;
            return (","+list+",").Contains(","+key+",");
        }
        internal bool Allows(string key) {return Has(Permissions,key);}
        internal bool Listens(string key) {return Has(Events,key);}
        static string Words(string value,string[] names) {
            if(value==null)return "";
            var used=new HashSet<string>(StringComparer.Ordinal);
            foreach(var s in value.Split(',')) {
                if(Array.IndexOf(names,s)<0 || !used.Add(s))throw new InvalidDataException("未知或重复的权限或事件。");
            }
            return value;
        }
        static int Range(string value,int max) {
            int n;
            if(!Int32.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out n) || n<1 || n>max)
                throw new InvalidDataException("天数或间隔超出范围。");
            return n;
        }
        void ReadCapabilities(XmlReader reader) {
            Permissions=Words(reader["permissions"],rights);
            Events=Words(reader["events"],Signals);
            if(Allows("history")) {
                var days=reader["historyDays"]??"31";
                HistoryDays=days=="all"?-1:Range(days,3660);
            } else if(reader["historyDays"]!=null)throw new InvalidDataException("historyDays 需要 history 权限。");
            if(Listens("timer"))Interval=Range(reader["intervalMinutes"],1440);
            else if(reader["intervalMinutes"]!=null)throw new InvalidDataException("定时间隔需要 timer 事件。");
            if(Export && (Events!="" || Allows("write") || Allows("card")))
                throw new InvalidDataException("导出任务不支持事件、卡片或计划修改。");
            if(Events!="" && Allows("write"))throw new InvalidDataException("自动任务不能申请计划修改。");
        }
        internal string AccessText {
            get {
                var list=new List<string>();
                for(int i=0;i<rights.Length;i++)if(Allows(rights[i])) {
                    list.Add(i==0?(HistoryDays==-1?"全部打卡记录":"近 "+HistoryDays+" 天打卡"):labels[i]);
                }
                return list.Count==0?"仅读取当前板块":String.Join("、",list);
            }
        }
        internal string TriggerText {
            get {
                var list=new List<string>();
                for(int i=0;i<Signals.Length;i++)if(Listens(Signals[i]))
                    list.Add(Signals[i]=="timer"?"每 "+Interval+" 分钟":signalNames[i]);
                return list.Count==0?"仅手动运行":String.Join("、",list);
            }
        }
        internal bool SameManifest(Extension other) {
            return other!=null && Id==other.Id && Name==other.Name && Version==other.Version &&
                Kind==other.Kind && Format==other.Format && Permissions==other.Permissions && HistoryDays==other.HistoryDays &&
                Events==other.Events && Interval==other.Interval && String.Equals(Folder,other.Folder,StringComparison.OrdinalIgnoreCase);
        }
        static string ReadReply(Stream input) {
            using(var output=new MemoryStream()) {
                byte[] buffer=new byte[4096];int n;
                while((n=input.Read(buffer,0,buffer.Length))!=0) {
                    if(output.Length+n>65536)throw new InvalidDataException("插件回执超过 64 KiB。");
                    output.Write(buffer,0,n);
                }
                return new UTF8Encoding(false,true).GetString(output.GetBuffer(),0,(int)output.Length);
            }
        }

        // Pin the files in an approved local package until Process.Start returns.
        // This protects the dispatch decision, not the OS from an untrusted program.
        sealed class Package:IDisposable {
            readonly List<FileStream> streams=new List<FileStream>();
            readonly StringBuilder listing=new StringBuilder();
            long bytes;
            int nodes;
            void Add(string root,string dir,int depth,SHA256 hash) {
                if(depth>12)throw new InvalidDataException("插件目录层次过深。");
                Plain(dir);
                var files=new List<string>();
                foreach(var f in Directory.EnumerateFileSystemEntries(dir)) {
                    if(++nodes>512)throw new InvalidDataException("自动运行的插件目录最多包含 512 个条目。");
                    files.Add(f);
                }
                files.Sort(StringComparer.Ordinal);
                foreach(string path in files) {
                    Plain(path);
                    if(Directory.Exists(path)){Add(root,path,depth+1,hash);continue;}
                    var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
                    streams.Add(stream);
                    bytes+=stream.Length;
                    if(bytes>128L*1024*1024)throw new InvalidDataException("自动运行的插件目录超过 128 MiB。");
                    listing.Append(path.Substring(root.Length)).Append('\0')
                        .Append(Convert.ToBase64String(hash.ComputeHash(stream))).Append('\n');
                }
            }
            internal string Stamp(Extension e) {
                using(var sha=SHA256.Create())Add(e.Folder,e.Folder,0,sha);
                if(!e.SameManifest(Read(e.Folder)))throw new InvalidDataException("插件清单已改变。");
                return PluginGrants.Digest(listing.ToString());
            }
            public void Dispose(){foreach(var f in streams)f.Dispose();}
        }
        internal string Fingerprint() {using(var files=new Package())return files.Stamp(this);}
        IDisposable LockVerified(string expected) {
            var files=new Package();
            try {
                if(Events=="" || files.Stamp(this)!=expected)
                    throw new InvalidDataException("插件文件已更改，请重新授权自动运行。");
                return files;
            }catch{files.Dispose();throw;}
        }
    }

    // Grants stay on this computer, outside portable backups and imported data.
    internal sealed class PluginGrants {
        internal const string Filename="plugin-grants-v1.txt";
        readonly string path,profile;
        readonly Dictionary<string,string> records=new Dictionary<string,string>(StringComparer.Ordinal);
        internal static string Digest(string value) {
            using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
        }
        internal PluginGrants(string home,string folder,string plugins) {
            path=Path.Combine(home,Filename);
            if(!File.Exists(path))return;
            profile=Key(folder,plugins);
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0 || new FileInfo(path).Length>131072)
                throw new InvalidDataException("自动运行授权文件无效。");
            foreach(var line in File.ReadAllLines(path,Encoding.UTF8)) {
                string[] a=line.Split(' ');
                if(a.Length!=3 || !Regex.IsMatch(a[0],@"\A[A-Za-z0-9+/]{43}=\z") ||
                    !Regex.IsMatch(a[1],@"\A[a-z][a-z0-9-]{0,47}\z") || !Regex.IsMatch(a[2],@"\A[A-Za-z0-9+/]{43}=\z"))
                    throw new InvalidDataException("无法读取自动运行授权。");
                records.Add(a[0]+" "+a[1],a[2]);
            }
        }
        static string Key(string folder,string plugins) {
            return Digest(Path.GetFullPath(folder).ToUpperInvariant()+"\n"+Path.GetFullPath(plugins).ToUpperInvariant());
        }
        internal string Get(string id) {
            string value;
            return profile!=null && records.TryGetValue(profile+" "+id,out value)?value:null;
        }
        internal IEnumerable<string> Ids {
            get {if(profile!=null)foreach(string key in records.Keys)if(key.StartsWith(profile+" ",StringComparison.Ordinal))yield return key.Substring(profile.Length+1);}
        }
        internal static void Set(string home,string folder,string plugins,string id,string stamp) {
            if(!Regex.IsMatch(id,@"\A[a-z][a-z0-9-]{0,47}\z"))throw new InvalidDataException("插件标识无效。");
            var current=new PluginGrants(home,folder,plugins);
            var key=Key(folder,plugins)+" "+id;
            if(stamp==null)current.records.Remove(key);
            else current.records[key]=stamp;
            var b=new StringBuilder();
            foreach(var item in current.records)b.Append(item.Key).Append(' ').Append(item.Value).Append('\n');
            if(b.Length>131072)throw new InvalidDataException("授权记录过多，请撤销不再使用的授权。");
            Directory.CreateDirectory(home);
            string file=current.path,temp=file+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    var data=Encoding.UTF8.GetBytes(b.ToString());fs.Write(data,0,data.Length);fs.Flush(true);
                }
                if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
            } finally {if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
