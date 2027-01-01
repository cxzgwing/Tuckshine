using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace Tuckshine {
    // Plugins run in separate, trusted local processes. No plug-in assembly is loaded here.
    internal sealed partial class Extension {
        internal const int ApiVersion=1;
        internal string Folder,Id,Name,Version,Kind,Format;
        internal string FileName {get{return Path.Combine(Folder,"plugin.exe");}}
        internal bool Export {get{return Kind=="export";}}
        internal static string Home {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"plugins");}}
        internal static readonly string[] Formats={"md","pdf","png","jpg","jpeg","webp","gif","mp4","webm","mov","csv","txt","svg"};
        static void Plain(string path) {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("不支持链接文件。");
        }
        internal static Extension Read(string directory) {
            var dir=Path.GetFullPath(directory).TrimEnd('\\');
            var root=Path.GetDirectoryName(dir);
            string manifest=Path.Combine(dir,"manifest.xml");
            Plain(root);Plain(dir);Plain(manifest);
            var e=new Extension{Folder=dir};
            using(var f=File.OpenRead(manifest)) {
                if(f.Length>8192)throw new InvalidDataException("清单超过 8 KiB。");
                using(var r=XmlReader.Create(f,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,
                    IgnoreComments=true,IgnoreWhitespace=true,MaxCharactersInDocument=8192})) {
                    if(r.Read() && r.NodeType==XmlNodeType.XmlDeclaration)r.Read();
                    if(!r.IsStartElement("plugin","") || r["api"]!=ApiVersion.ToString(CultureInfo.InvariantCulture))
                        throw new InvalidDataException("插件清单必须使用 API 1。");
                    e.Id=r["id"]??"";e.Name=r["name"]??"";e.Version=r["version"]??"";
                    e.Kind=r["kind"]??"";e.Format=r["format"]??"";
                    if(!Regex.IsMatch(e.Id,@"\A[a-z][a-z0-9-]{0,47}\z") || Path.GetFileName(dir)!=e.Id)
                        throw new InvalidDataException("id 无效或与文件夹名不一致。");
                    if(e.Name.Length<1 || e.Name.Length>30 || e.Name.Trim()!=e.Name || Regex.IsMatch(e.Name,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]"))
                        throw new InvalidDataException("名称无效。");
                    if(!Regex.IsMatch(e.Version,@"\A[0-9]{1,4}(\.[0-9]{1,4}){2}\z"))
                        throw new InvalidDataException("版本应为三段数字。");
                    if(e.Export?Array.IndexOf(Formats,e.Format)<0:e.Kind!="integration" || r["format"]!=null)
                        throw new InvalidDataException("不支持此插件类型或格式。");
                    e.ReadCapabilities(r);
                    while(r.MoveToNextAttribute()) {
                        switch(r.Name) {
                            case "id":case "name":case "version":case "api":case "kind":case "format":break;
                            case "permissions":case "events":case "historyDays":case "intervalMinutes":
                                break;
                            default:throw new InvalidDataException("清单存在未知属性。");
                        }
                    }
                    r.MoveToElement();
                    if(!r.IsEmptyElement && (!r.Read() || r.NodeType!=XmlNodeType.EndElement))
                        throw new InvalidDataException("清单不能包含子元素。");
                    if(r.Read())throw new InvalidDataException("清单包含其他内容。");
                }
            }
            Plain(e.FileName);
            if(!File.Exists(e.FileName))throw new InvalidDataException("缺少 plugin.exe。");
            return e;
        }
        internal static List<Extension> Scan(string path,List<string> notes) {
            var result=new List<Extension>();
            if(!Directory.Exists(path))return result;
            try {
                Plain(path);
                var dirs=Directory.GetDirectories(path);
                Array.Sort(dirs,StringComparer.OrdinalIgnoreCase);
                foreach(string dir in dirs) {
                    if(result.Count+notes.Count>=128){notes.Add("只显示前 128 个文件夹。");break;}
                    try {result.Add(Read(dir));}
                    catch(Exception ex){notes.Add(Path.GetFileName(dir)+" · "+ex.GetBaseException().Message);}
                }
            }catch(Exception ex){notes.Add("无法读取目录 · "+ex.GetBaseException().Message);}
            return result;
        }
        static string Drain(TextReader reader) {
            var sb=new StringBuilder();
            var buffer=new char[512];int count;
            while((count=reader.Read(buffer,0,buffer.Length))>0) {
                if(sb.Length<512)sb.Append(buffer,0,Math.Min(512-sb.Length,count));
            }
            return sb.ToString().Trim();
        }
        static long Receive(Stream input,string file) {
            const long Max=1024L*1024*1024;
            var data=new byte[65536];int n;long size=0;
            using(var dest=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                while((n=input.Read(data,0,data.Length))>0) {
                    size+=n;
                    if(size>Max)throw new InvalidDataException("导出文件超过 1 GiB。");
                    dest.Write(data,0,n);
                }
                dest.Flush(true);
            }
            return size;
        }
        internal string Run(string json,string output,string cache,CancellationToken cancel,int timeout=600000,string expectedFingerprint=null) {
            cancel.ThrowIfCancellationRequested();
            // Re-read immediately before launch. No paths or command strings are taken from XML.
            var fresh=Read(Folder);
            if(!SameManifest(fresh))
                throw new InvalidDataException("插件清单已改变，请刷新并重新确认。");
            string part=null;
            if(Export) {
                output=Path.GetFullPath(output);
                if(!String.Equals(Path.GetExtension(output),"."+Format,StringComparison.OrdinalIgnoreCase) ||
                    CacheFolders.Inside(output,cache) || CacheFolders.Inside(output,Path.GetDirectoryName(Folder)) ||
                    File.Exists(output))throw new IOException("请在缓存及插件目录之外选择新的 ."+Format+" 文件。");
                part=Path.Combine(Path.GetDirectoryName(output),"tuckshine-"+Guid.NewGuid().ToString("N")+".tmp");
            }
            var utf=new UTF8Encoding(false);
            var input=utf.GetBytes(json);
            if(input.Length>4194304)throw new InvalidDataException("请求数据超过 4 MiB。");
            var start=new ProcessStartInfo(FileName){
                WorkingDirectory=Folder,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=utf,StandardErrorEncoding=utf
            };
            var elapsed=Stopwatch.StartNew();
            Task<string> stdout=null,stderr=null;
            Task stdin=null;
            long size=0;
            try {
                using(var p=new Process{StartInfo=start}) {
                    using(var locked=expectedFingerprint==null?null:LockVerified(expectedFingerprint)) {
                        cancel.ThrowIfCancellationRequested();
                        if(!p.Start())throw new IOException("插件未能启动。");
                    }
                    try {
                        stderr=Task.Run(()=>Drain(p.StandardError));
                        stdout=Task.Run(delegate {
                            if(!Export)return ReadReply(p.StandardOutput.BaseStream);
                            size=Receive(p.StandardOutput.BaseStream,part);
                            return "";
                        });
                        stdin=Task.Run(delegate {
                            var stream=p.StandardInput.BaseStream;
                            try {stream.Write(input,0,input.Length);stream.Flush();}
                            finally {stream.Close();}
                        });
                        while(!p.WaitForExit(50)) {
                            cancel.ThrowIfCancellationRequested();
                            if(elapsed.ElapsedMilliseconds>timeout)throw new TimeoutException("插件运行超时。");
                            if(stdout.IsFaulted)throw stdout.Exception.GetBaseException();
                        }
                        cancel.ThrowIfCancellationRequested();
                        try {
                            if(!Task.WaitAll(new Task[]{stdout,stderr,stdin},3000))throw new IOException("插件未关闭输入输出流。");
                        } catch(AggregateException ex) {
                            if(p.ExitCode==0 || stderr.Status!=TaskStatus.RanToCompletion)throw ex.GetBaseException();
                        }
                        cancel.ThrowIfCancellationRequested();
                        if(p.ExitCode!=0)throw new IOException("插件退出码 "+p.ExitCode+"。"+stderr.Result);
                        if(Export && size==0)throw new InvalidDataException("插件没有输出文件。");
                        if(Export) {File.Move(part,output);return "导出已完成。";}
                        return stdout.Result;
                    } finally {
                        if(!p.HasExited) {
                            try {p.Kill();p.WaitForExit(1500);}catch(InvalidOperationException){}
                        }
                        if(stdout!=null && stderr!=null && stdin!=null) {
                            try {Task.WaitAll(new Task[]{stdout,stderr,stdin},1500);}catch(AggregateException){}
                        }
                    }
                }
            } finally {
                if(part!=null) {
                    if(stdout!=null && !stdout.IsCompleted)stdout.ContinueWith(t=>Clean(part),TaskScheduler.Default);
                    else Clean(part);
                }
            }
        }
        static void Clean(string file) {
            try {File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
