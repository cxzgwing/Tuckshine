using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text;

namespace Tuckshine {
    // The route and local grants stay in the fixed profile folder.
    // Never redirect the entire LOCALAPPDATA tree or enumerate unrelated subfolders.
    internal sealed class CacheFolders {
        internal readonly string Home;
        internal string Route {get{return Path.Combine(Home,"cache-folder.txt");}}
        internal CacheFolders(string home) {Home=Canonical(home);}
        static bool Same(string a,string b) {return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
        internal static string Canonical(string path) {
            if(String.IsNullOrWhiteSpace(path))throw new InvalidDataException("请填写缓存文件夹。");
            path=path.Trim();
            if(path.Length<4 || !Char.IsLetter(path[0]) || path[1]!=':' || (path[2]!='\\' && path[2]!='/') ||
                path.Skip(2).Any(c=>c==':' || Char.IsControl(c)) || path.IndexOfAny(Path.GetInvalidPathChars())>=0)
                throw new InvalidDataException("请使用本机磁盘的完整文件夹路径。");
            string clean=Path.GetFullPath(path).TrimEnd('\\');
            if(clean.Length<4 || clean.Length>182)
                throw new InvalidDataException("请选择磁盘中的子文件夹，路径不超过 182 个字符。");
            return clean;
        }
        internal static bool Inside(string path,string parent) {
            return Same(path,parent) || path.StartsWith(parent.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
        }
        static void CheckLink(string path) {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("发现链接或重定向文件，请选择普通的本地文件夹。");
        }
        static void CheckPath(string dir) {
            for(var it=new DirectoryInfo(dir);it!=null;it=it.Parent)
                if(it.Exists && it.Parent!=null && (it.Attributes&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("缓存路径不能经过目录链接，请选择本地文件夹。");
        }
        internal string Resolve() {
            CheckPath(Home);
            if(!File.Exists(Route))return Home;
            CheckLink(Route);
            if(new FileInfo(Route).Length>2048)throw new InvalidDataException("缓存位置配置过长。");
            string raw=File.ReadAllText(Route,Encoding.UTF8).Trim();
            if(raw==".")return Home;
            var path=Canonical(raw);
            CheckPath(path);
            if(!Directory.Exists(path))throw new IOException("找不到已选择的缓存目录，请接入原磁盘或检查目录权限。\n"+path);
            return path;
        }
        internal Store Open() {
            var location=Resolve();
            if(Same(Home,location))Directory.CreateDirectory(Home);
            return new Store(location);
        }
        internal void UseDefault() {SaveRoute(Home);}
        void SaveRoute(string path) {
            CheckPath(Home);
            Directory.CreateDirectory(Home);
            if(File.Exists(Route))CheckLink(Route);
            string temp=Path.Combine(Home,"route-"+Guid.NewGuid().ToString("N")+".tmp");
            var text=Encoding.UTF8.GetBytes(Same(path,Home)?".":path);
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                f.Write(text,0,text.Length);f.Flush(true);
            }
            try {
                if(File.Exists(Route))File.Replace(temp,Route,null);
                else File.Move(temp,Route);
            } finally {TryDelete(temp);}
        }
        static readonly string[] JournalSuffixes={"",".bak",".changes",".changes.bak"};
        static void TryDelete(string path) {
            try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        static List<string> Entries(string path) {
            var result=new List<string>();
            CheckPath(path);
            if(!Directory.Exists(path))return result;
            var journal=Store.JournalLeaf(path);
            foreach(var suffix in JournalSuffixes) {
                var name=journal+suffix;
                string full=Path.Combine(path,name);
                if(!File.Exists(full))continue;
                CheckLink(full);
                result.Add(name);
            }
            var skins=Path.Combine(path,"skins");
            if(Directory.Exists(skins)) {
                CheckLink(skins);
                foreach(string file in Directory.GetFiles(skins,"*.xml")) {
                    if(!Same(Path.GetExtension(file),".xml"))continue;
                    CheckLink(file);
                    result.Add(Path.Combine("skins",Path.GetFileName(file)));
                }
            }
            return result;
        }
        internal static bool HasFiles(string path) {return Entries(path).Count!=0;}
        static void EnsureWritable(string parent) {
            string temp=Path.Combine(parent,"probe-"+Guid.NewGuid().ToString("N")+".tmp");
            using(var probe=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,512,FileOptions.DeleteOnClose))
                probe.WriteByte(0);
        }
        // Return true for an existing Tuckshine profile. Never overwrite a profile
        // or merge it with a second journal when choosing an existing destination.
        internal bool Inspect(string source,string target) {
            string from=Canonical(source),to=Canonical(target);
            if(Same(from,to))throw new IOException("这已是当前缓存文件夹。");
            if(Inside(to,from) || Inside(from,to) || (!Same(to,Home) && (Inside(to,Home)||Inside(Home,to))))
                throw new IOException("新旧缓存目录及配置目录不能互相嵌套。");
            if(File.Exists(to))throw new IOException("这里是一个文件，请选择文件夹。");
            CheckPath(to);
            if(!Directory.Exists(to))return false;
            bool populated=HasFiles(to);
            if(!populated) {
                foreach(var file in Directory.EnumerateFileSystemEntries(to)) {
                    var name=Path.GetFileName(file);
                    if(Same(to,Home) && (Same(name,"migration.done") || Same(file,Route) || Same(name,PluginGrants.Filename) ||
                        (name.StartsWith("plugin-grants-",StringComparison.OrdinalIgnoreCase) && name.EndsWith(".txt",StringComparison.OrdinalIgnoreCase) && File.Exists(file)) ||
                        (Same(name,"plugins") && Directory.Exists(file))))continue;
                    if(Same(name,"skins") && Directory.Exists(file) && !Directory.EnumerateFileSystemEntries(file).Any())continue;
                    throw new IOException("该文件夹有其他内容。请选择空文件夹或已有兜晴数据的文件夹。");
                }
            }
            return populated;
        }
        static bool SameBytes(Stream a,Stream b) {
            byte[] x=new byte[16384],y=new byte[16384];
            for(;;) {
                int n=a.Read(x,0,x.Length);
                if(n==0)return b.ReadByte()==-1;
                int pos=0;
                while(pos<n) {
                    int got=b.Read(y,pos,n-pos);
                    if(got==0)return false;
                    pos+=got;
                }
                for(int i=0;i<n;i++)if(x[i]!=y[i])return false;
            }
        }
        internal static void Backup(string source,string zip,string target=null) {
            string path=Path.GetFullPath(zip);
            if(!Same(Path.GetExtension(path),".zip") || Inside(path,source) || (target!=null && Inside(path,target)))
                throw new IOException("请在新旧缓存目录之外保存 .zip 备份。");
            var files=Entries(source);
            if(files.Count==0)throw new IOException("当前没有需要备份的缓存。");
            if(File.Exists(path))throw new IOException("同名文件已经存在，请为这份备份换个名字。");
            string temp=Path.Combine(Path.GetDirectoryName(path),"tuckshine-"+Guid.NewGuid().ToString("N")+".tmp");
            try {
                using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)) {
                    using(var archive=new ZipArchive(f,ZipArchiveMode.Create,true)) {
                        foreach(var name in files) {
                            var entry=archive.CreateEntry(name.Replace('\\','/'),CompressionLevel.Fastest);
                            using(var input=File.OpenRead(Path.Combine(source,name)))
                            using(var output=entry.Open())input.CopyTo(output);
                        }
                    }
                    f.Flush(true);f.Position=0;
                    using(var archive=new ZipArchive(f,ZipArchiveMode.Read,true)) {
                        foreach(var name in files) {
                            var entry=archive.GetEntry(name.Replace('\\','/'));
                            if(entry==null)throw new InvalidDataException("备份缺少文件。");
                            using(var a=File.OpenRead(Path.Combine(source,name)))
                            using(var b=entry.Open())if(!SameBytes(a,b))throw new IOException("备份校验失败，旧数据已保留。");
                        }
                    }
                }
                File.Move(temp,path);
            } finally {TryDelete(temp);}
        }
        internal Store Change(string source,string destination,bool expectExisting,bool migrate,out Journal journal) {
            string folder=Canonical(destination);
            bool existing=Inspect(source,folder);
            if(existing!=expectExisting)throw new IOException("目标内容发生变化，请确认后再切换。");
            if(existing && migrate)throw new IOException("目标已有数据，无法覆盖。");
            Directory.CreateDirectory(folder);
            CheckPath(folder);EnsureWritable(folder);
            var created=new List<string>();
            try {
                if(migrate) {
                    var files=Entries(source);
                    foreach(string name in files) {
                        var from=Path.Combine(source,name);var to=Path.Combine(folder,name);
                        Directory.CreateDirectory(Path.GetDirectoryName(to));
                        CheckPath(Path.GetDirectoryName(to));
                        using(var input=File.OpenRead(from))
                        using(var output=new FileStream(to,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)) {
                            created.Add(to);
                            input.CopyTo(output);output.Flush(true);
                            input.Position=output.Position=0;
                            if(!SameBytes(input,output))throw new IOException("迁移校验失败，旧数据已保留。");
                        }
                    }
                }
                var next=new Store(folder);
                journal=next.Load();
                if(!existing && !migrate && (journal.Log.Count!=0 || journal.Plans.Count!=0))
                    throw new IOException("目标内容发生变化，请重新选择。");
                SaveRoute(folder);
                return next;
            } catch {
                foreach(string file in created)TryDelete(file);
                throw;
            }
        }
    }
}
