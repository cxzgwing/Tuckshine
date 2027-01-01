using System;
using System.IO;
using System.Linq;
using System.Text;
using Tuckshine;
class SkinCheck {
    static string root = Path.GetFullPath("skin-test-"+Guid.NewGuid().ToString("N"));
    static string src = Path.Combine(root,"input.xml"), store=Path.Combine(root,"skins");
    static int count;
    static string basic="<skin id='test' base='2' name='初雪'/>";
    static void Write(string body){File.WriteAllText(src,body,new UTF8Encoding(false));}
    static void Check(bool cond,string name){
        if(!cond) throw new Exception(name);
        ++count;
    }
    static void Invalid(string body) {
        Write(body);
        try { SkinFile.Install(src,root); throw new Exception("Expected failure: "+body.Substring(0,Math.Min(120,body.Length))); }
        catch(InvalidDataException e){Check(e.Message.Any(x=>x>127),e.Message);}
    }
    static void Main() {
        Directory.CreateDirectory(root);
        Check(SkinFile.Load(root).Count==0,"uninitialized");
        var sample=SkinFile.Install(@"..\example\lilac.xml",root);
        Check(sample.Name=="丁香" && sample.Id=="lilac" && sample.Radius==14 && sample.Style==0 && sample.Font=="Microsoft YaHei UI","sample");
        Check(sample.Paper=="#F7F5FC" && sample.Hero=="#ECE6FF" && sample.Card=="#FFFFFF" && sample.Ink=="#302349" && sample.Muted=="#665779" && sample.Accent=="#7042A7" && sample.OnAccent=="#FFFFFF" && sample.Tint=="#ECE3FA" && sample.Line=="#D9CEEB" && sample.Good=="#18705D","sample colours");
        var sky=SkinFile.Read(@"..\example\breeze.xml");
        Check(sky.Style==3 && sky.Name=="清风" && sky.Id=="breeze" && sky.Hero=="#DAF6F6","new template example");
        Check(sky.Ink==Skin.Preset(3).Ink && sky.Accent==Skin.Preset(3).Accent && sky.Card==Skin.Preset(3).Card,"inherit pocket palette");
        Check(Skin.Builtins().Select(s=>s.Id).SequenceEqual(new[]{"pocket","apricot","orbit","ink"}),"all four built in templates");
        Check(StyleLibrary.Count==366,"daily collection");
        var ids=Enumerable.Range(0,StyleLibrary.Count).Select(i=>StyleLibrary.Get(i).Id).ToArray();
        Check(ids.Distinct().Count()==366 && ids.First()=="day.001" && ids.Last()=="day.366","daily identities");
        Check(!ids.Intersect(Skin.Builtins().Select(s=>s.Id)).Any(),"classic and daily identities are separate");
        Check(sample.Design==0 && sky.Design==0,"customized XML skins use the chosen classic illustration");
        foreach(string dailyId in ids)Invalid(basic.Replace("test",dailyId));
        Write(basic.Replace("test","day-001"));
        Check(SkinFile.Read(src).Id=="day-001","valid custom id cannot collide with daily identities");
        Write(basic);
        var test=SkinFile.Install(src,root);
        Check(test.Name=="初雪" && test.Id=="test" && test.Radius==2 && test.Ink==Skin.Preset(2).Ink,"defaults");
        string target=Path.Combine(store,"test.xml");
        File.Copy(target,Path.Combine(store,"aaaa.xml"));
        File.Copy(target,Path.Combine(store,"zzzz.xml"));
        Write("<skin id='test' base='1' name='终雪' radius='0' font='微软雅黑' accent='#7342bc'></skin>");
        var current=SkinFile.Install(src,root);
        Check(current.Style==1 && current.Name=="终雪" && current.Radius==0 && current.Font=="微软雅黑" && current.Accent=="#7342BC","update");
        Check(SkinFile.Install(target,root).Name=="终雪","self-update");
        Check(SkinFile.Load(root).Count==2 && SkinFile.Load(root).Single(s=>s.Id=="test").Name=="终雪","dedupe");
        Write(basic.Replace("/>"," radius='20'/>"));
        Check(SkinFile.Read(src).Radius==20,"radius=20");
        Write(basic.PadRight(16384-Encoding.UTF8.GetByteCount(basic)+basic.Length));
        Check(SkinFile.Read(src).Id=="test" && new FileInfo(src).Length==16384,"16 KiB valid");
        Invalid(File.ReadAllText(src)+" ");
        foreach(var id in new[]{"","pocket","apricot","orbit","ink","con","aux","nul","prn","lpt1","com9","a:b","A","a.B","a_3","-skin","2x","日","../x","a/b","a\\b","h\u202e",new string('a',65)}) Invalid(basic.Replace("test",id));
        foreach(var name in new[]{"","   ","&#10;",new string('X',25),"a&#x202b;b"}) Invalid(basic.Replace("初雪",name));
        foreach(var b in new[]{"4","-1","","01","12","A"}) Invalid(basic.Replace("'2'","'"+b+"'"));
        foreach(var attr in new[]{"accent='#FFF'","paper='#FF00DDCC'","card='#FFGFF0'","good='FFFFFF'","onaccent='#FFFFFF'","radius='21'","radius='-1'","radius='3.1'","radius='abc'","radius='9999999999999999999999'","font='http://domain'","font='a,b'","font='C:\\bad'","font='a#b'","font=''","font='/etc'","font=' X'","xmlns:x='abc'","xmlns='abc'","a='1'","base='0'"}) Invalid(basic.Replace("/>"," "+attr+"/>"));
        foreach(var body in new[]{"","<skin/>","<a/>",basic+basic,basic.Replace("/>","/>text"),basic.Replace("/>","><bad/></skin>"),basic.Replace("/>",">x</skin>"),"<!DOCTYPE skin SYSTEM 'file:///C:/unknown.xml'>"+basic,"<!DOCTYPE skin [<!ENTITY abc 'TEST'>]>"+basic,"<?foo bar?>"+basic,basic+"<?foo bar?>","<?xml version='1.0' encoding='nonsense'?>"+basic,basic.Replace(" id='test'",""), basic.Replace(" name='初雪'",""),basic.Replace(" base='2'","")}) Invalid(body);
        File.WriteAllText(Path.Combine(store,"bad.xml"),"<BAD>");
        File.WriteAllBytes(Path.Combine(store,"big.xml"),new byte[16385]);
        File.WriteAllBytes(Path.Combine(store,"bad-chars.xml"),new byte[]{0xff,0xff,0x3c,0x41,0x00});
        Check(SkinFile.Load(root).Count==2 && SkinFile.Read(target).Name=="终雪" && Directory.GetFiles(store,"*.tmp").Length==0,"ignore malformed and retain");
        Console.WriteLine("PASS "+count+" skin checks");
    }
}
