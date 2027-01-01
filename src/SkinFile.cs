using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security;
using System.Text.RegularExpressions;
using System.Xml;

namespace Tuckshine {
    // A skin is data. No XAML, type activation, external resources or font paths.
    internal static class SkinFile {
        const int MaxBytes = 16 * 1024;
        static readonly Regex IdRule = new Regex(@"\A[a-z][a-z0-9-]{0,63}\z");
        static readonly Regex Reserved = new Regex(@"\A(pocket|apricot|orbit|ink|con|prn|aux|nul|com[0-9]|lpt[0-9])\z");
        static readonly Regex Colour = new Regex(@"\A#[0-9a-fA-F]{6}\z");
        static readonly Regex Family = new Regex(@"\A[\p{L}\p{Nd}][\p{L}\p{Nd}\p{M} ._-]{0,63}\z");

        static byte[] Bytes(string path) {
            using(var file = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var reader = new BinaryReader(file)) {
                byte[] data = reader.ReadBytes(MaxBytes+1);
                if(data.Length>MaxBytes) throw new InvalidDataException("皮肤文件不能超过 16 KiB。");
                return data;
            }
        }
        static Skin Parse(byte[] data) {
            var settings = new XmlReaderSettings {
                DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null,
                IgnoreWhitespace=true, IgnoreComments=true, MaxCharactersInDocument=MaxBytes
            };
            try {
                using(var input=new MemoryStream(data))
                using(var r=XmlReader.Create(input,settings)) {
                    if(r.Read() && r.NodeType==XmlNodeType.XmlDeclaration) r.Read();
                    if(r.NodeType!=XmlNodeType.Element || r.Name!="skin" || r.NamespaceURI.Length!=0)
                        throw new InvalidDataException("根元素应为无命名空间的 <skin>。");
                    string id=r["id"]??"", name=(r["name"]??"").Trim(), style=r["base"]??"";
                    if(!IdRule.IsMatch(id) || Reserved.IsMatch(id))
                        throw new InvalidDataException("id 应为 1–64 位小写字母、数字或短横线，以字母开头，不能使用内置或保留名称。");
                    if(name.Length<1 || name.Length>24 || Regex.IsMatch(name,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]"))
                        throw new InvalidDataException("name 应为 1–24 个字符，不能包含换行或控制符。");
                    if(style!="0" && style!="1" && style!="2" && style!="3")
                        throw new InvalidDataException("base 必须是 0、1、2 或 3。");
                    var skin=Skin.Preset(style[0]-'0');
                    skin.Id=id;
                    skin.Name=name;
                    while(r.MoveToNextAttribute()) {
                        string key=r.Name, value=r.Value;
                        switch(key) {
                            case "name": case "id": case "base": break;
                            case "font":
                                if(!Family.IsMatch(value) || value!=value.Trim())
                                    throw new InvalidDataException("font 应为 1–64 个字符的本机字体族名称，不支持路径或网址。");
                                skin.Font=value;
                                break;
                            case "radius":
                                int radius;
                                if(!Regex.IsMatch(value,@"\A[0-9]+\z") || !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out radius) || radius>20)
                                    throw new InvalidDataException("radius 应为 0–20 的整数。");
                                skin.Radius=radius;
                                break;
                            case "paper": skin.Paper=Color(key,value); break;
                            case "hero": skin.Hero=Color(key,value); break;
                            case "card": skin.Card=Color(key,value); break;
                            case "ink": skin.Ink=Color(key,value); break;
                            case "muted": skin.Muted=Color(key,value); break;
                            case "accent": skin.Accent=Color(key,value); break;
                            case "onAccent": skin.OnAccent=Color(key,value); break;
                            case "tint": skin.Tint=Color(key,value); break;
                            case "line": skin.Line=Color(key,value); break;
                            case "good": skin.Good=Color(key,value); break;
                            default: throw new InvalidDataException("未知的皮肤属性 “"+key.Substring(0,Math.Min(40,key.Length))+"”。");
                        }
                    }
                    r.MoveToElement();
                    if(!r.IsEmptyElement && (!r.Read() || r.NodeType!=XmlNodeType.EndElement))
                        throw new InvalidDataException("skin 只能包含属性，不能添加内容或子元素。");
                    if(r.Read()) throw new InvalidDataException("skin 元素后不能有其他内容。");
                    return skin;
                }
            } catch(XmlException e) {
                throw new InvalidDataException("皮肤 XML 格式错误或包含禁用的 DTD，请检查第 "+e.LineNumber+" 行。");
            }
        }
        static string Color(string key, string value) {
            if(!Colour.IsMatch(value)) throw new InvalidDataException(key+" 颜色须使用 #RRGGBB 格式。");
            return value.ToUpperInvariant();
        }
        public static Skin Read(string path) { return Parse(Bytes(path)); }
        public static Skin Install(string path,string folder) {
            // Save exactly the bytes already validated, even when the source is the destination.
            byte[] data=Bytes(path);
            Skin skin=Parse(data);
            string dir=Path.Combine(folder,"skins");
            Directory.CreateDirectory(dir);
            string target=Path.Combine(dir,skin.Id+".xml");
            string temp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
            try {
                using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    f.Write(data,0,data.Length);
                if(File.Exists(target)) File.Replace(temp,target,null);
                else File.Move(temp,target);
            } finally {
                if(File.Exists(temp)) File.Delete(temp);
            }
            return skin;
        }
        public static List<Skin> Load(string folder) {
            var skins=new List<Skin>();
            string dir=Path.Combine(folder,"skins");
            if(!Directory.Exists(dir)) return skins;
            string[] paths;
            try { paths=Directory.GetFiles(dir,"*.xml"); }
            catch(IOException) {return skins;}
            catch(UnauthorizedAccessException) {return skins;}
            catch(SecurityException) {return skins;}
            Array.Sort(paths,StringComparer.OrdinalIgnoreCase);
            foreach(string path in paths) {
                if(!String.Equals(Path.GetExtension(path),".xml",StringComparison.OrdinalIgnoreCase)) continue;
                try {
                    Skin skin=Read(path);
                    int index=skins.FindIndex(s=>s.Id==skin.Id);
                    if(index<0) skins.Add(skin);
                    else if(String.Equals(Path.GetFileNameWithoutExtension(path),skin.Id,StringComparison.OrdinalIgnoreCase))
                        skins[index]=skin;
                } catch(InvalidDataException) { }
                  catch(IOException) { }
                  catch(UnauthorizedAccessException) { }
                  catch(SecurityException) { }
            }
            return skins;
        }
    }
}
