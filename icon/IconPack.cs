// Minimal offline SVG-path renderer for Windows icons. Requires .NET Framework 4.x.
using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;

internal static class IconPack
{
    static string Attr(XElement el, string key, string fallback)
    {
        var a=el.Attribute(key);
        if(a!=null) return a.Value.Trim();
        var style=(string)el.Attribute("style");
        if(style!=null) foreach(string pair in style.Split(';')) {
            int i=pair.IndexOf(':');
            if(i>=0 && pair.Substring(0,i).Trim()==key) return pair.Substring(i+1).Trim();
        }
        return fallback;
    }
    static double Number(string s,double scale)
    {
        if(s.EndsWith("%")) return Number(s.Substring(0,s.Length-1),1)*scale/100.0;
        double value=double.Parse(s,NumberStyles.Float,CultureInfo.InvariantCulture);
        if(double.IsNaN(value)||double.IsInfinity(value))throw new FormatException("Invalid number");
        return value;
    }
    static double Fraction(string s)
    {
        double v=Number(s,1);
        if(v<0||v>1)throw new FormatException("Missing 0-1 value: "+s);
        return v;
    }
    static Color Colour(string s)
    {
        if(!Regex.IsMatch(s,@"^#([a-fA-F0-9]{3,4}|[a-fA-F0-9]{6}|[a-fA-F0-9]{8})$")) {
            if(s=="white")s="#fff";
            else if(s=="black")s="#000";
            else if(s=="transparent")s="#0000";
            else throw new FormatException("Expected #RGB or #RRGGBB: "+s);
        }
        // CSS short notation and trailing alpha channel
        if(s.Length<=5) s=Regex.Replace(s,@"[\da-fA-F]","$0$0");
        byte a=s.Length==9 ? Convert.ToByte(s.Substring(7,2),16) : (byte)255;
        return Color.FromArgb(a,Convert.ToByte(s.Substring(1,2),16),Convert.ToByte(s.Substring(3,2),16),Convert.ToByte(s.Substring(5,2),16));
    }
    static LinearGradientBrush Gradient(XElement e)
    {
        string units=Attr(e,"gradientUnits","objectBoundingBox");
        if(units!="userSpaceOnUse" && units!="objectBoundingBox")throw new FormatException("Invalid gradientUnits");
        bool abs=units=="userSpaceOnUse"; double d=abs?256.0:1.0;
        var g=new LinearGradientBrush();
        g.MappingMode=abs?BrushMappingMode.Absolute:BrushMappingMode.RelativeToBoundingBox;
        g.StartPoint=new Point(Number(Attr(e,"x1","0"),d),Number(Attr(e,"y1","0"),d));
        g.EndPoint=new Point(Number(Attr(e,"x2","100%"),d),Number(Attr(e,"y2","0"),d));
        g.ColorInterpolationMode=ColorInterpolationMode.SRgbLinearInterpolation;
        foreach(var stop in e.Elements()) {
            if(stop.Name.LocalName!="stop")throw new FormatException("Expected gradient stop");
            var colour=Colour(Attr(stop,"stop-color","#000"));
            colour.A=(byte)Math.Round(colour.A*Fraction(Attr(stop,"stop-opacity","1")));
            g.GradientStops.Add(new GradientStop(colour,Fraction(Attr(stop,"offset","0"))));
        }
        if(g.GradientStops.Count==0)throw new FormatException("No gradient stops");
        return g;
    }
    static DrawingGroup Parse(string file)
    {
        XDocument doc;
        var settings=new XmlReaderSettings {DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=4000000};
        using(var input=File.OpenRead(file))
        using(var reader=XmlReader.Create(input,settings))doc=XDocument.Load(reader);
        var root=doc.Root;
        if(root.Name.LocalName!="svg" || !Regex.IsMatch(Attr(root,"viewBox","0 0 256 256"),@"^0[, \s]+0[, \s]+256[, \s]+256$"))
            throw new FormatException("SVG viewBox must be 0 0 256 256");
        var gradients=new Dictionary<string,LinearGradientBrush>();
        foreach(var el in root.Descendants()) {
            if(Attr(el,"transform",null)!=null||Attr(el,"gradientTransform",null)!=null) throw new FormatException("Unsupported transform");
            if(el.Name.LocalName=="linearGradient")gradients.Add(Attr(el,"id",null),Gradient(el));
        }
        DrawingGroup group=new DrawingGroup();
        using(var dc=group.Open())foreach(var el in root.Elements()) {
            string tag=el.Name.LocalName;
            if(tag=="defs"||tag=="title"||tag=="desc"||tag=="metadata"||tag=="linearGradient")continue;
            if(tag!="path"||Attr(el,"stroke","none")!="none")throw new FormatException("Only filled paths are supported. Unexpected "+tag+" or stroke");
            string source=Attr(el,"fill",Attr(root,"fill","#000"));
            if(source=="none")continue;
            Brush b;
            Match match=Regex.Match(source,@"^url\(#([^)]+)\)$");
            if(match.Success)b=gradients[match.Groups[1].Value].Clone();
            else b=new SolidColorBrush(Colour(source));
            b.Opacity=Fraction(Attr(el,"fill-opacity","1"))*Fraction(Attr(el,"opacity","1"));
            string mode=Attr(el,"fill-rule",Attr(root,"fill-rule","nonzero"));
            if(mode!="nonzero" && mode!="evenodd")throw new FormatException("Unsupported fill-rule");
            var path=Geometry.Parse((mode=="nonzero"?"F1 ":"F0 ")+Attr(el,"d",""));
            dc.DrawGeometry(b,null,path);
        }
        if(group.Children.Count==0)throw new FormatException("No paths in "+file);
        group.Freeze();
        return group;
    }
    // All sampling uses premultiplied alpha so antialiased edges stay clean on either theme.
    static BitmapSource Raster(DrawingGroup drawing,int n)
    {
        int factor=n<=48?12:n<=128?6:n<=256?4:2;
        int d=n*factor;
        var visual=new DrawingVisual();
        using(var g=visual.RenderOpen()){
            g.PushTransform(new ScaleTransform(d/256.0,d/256.0));
            g.DrawDrawing(drawing);
            g.Pop();
        }
        var bmp=new RenderTargetBitmap(d,d,96,96,PixelFormats.Pbgra32);
        bmp.Render(visual);
        byte[] raw=new byte[d*d*4], data=new byte[n*n*4];
        bmp.CopyPixels(raw,d*4,0);
        int area=factor*factor;
        for(int y=0;y<n;++y)
            for(int x=0;x<n;++x) {
                int b=0,g=0,r=0,a=0;
                for(int i=0;i<factor;i++){
                    int k=4*((factor*y+i)*d+x*factor);
                    for(int j=0;j<factor;++j){ b+=raw[k++];g+=raw[k++];r+=raw[k++];a+=raw[k++]; }
                }
                int p=4*(y*n+x);
                data[p++]=(byte)((b+area/2)/area);
                data[p++]=(byte)((g+area/2)/area);
                data[p++]=(byte)((r+area/2)/area);
                data[p++]=(byte)((a+area/2)/area);
            }
        return BitmapSource.Create(n,n,96,96,PixelFormats.Pbgra32,null,data,n*4);
    }
    static byte[] Png(BitmapSource src)
    {
        var p=new PngBitmapEncoder();
        p.Frames.Add(BitmapFrame.Create(src));
        using(var s=new MemoryStream()) {p.Save(s);return s.ToArray();}
    }
    static byte[] Dib(BitmapSource src)
    {
        int n=src.PixelWidth;
        byte[] data=new byte[n*n*4];
        new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0).CopyPixels(data,n*4,0);
        using(var s=new MemoryStream())
        using(var w=new BinaryWriter(s))
        {
            w.Write(40); w.Write(n); w.Write(n*2); w.Write((ushort)1); w.Write((ushort)32);
            w.Write(0); w.Write(n*n*4); w.Write(new byte[16]);
            for(int y=n-1;y>=0;--y) w.Write(data,y*n*4,n*4);
            for(int y=n-1;y>=0;--y)
            {
                byte[] mask=new byte[((n+31)/32)*4];
                for(int x=0;x<n;++x)
                    if(data[4*(y*n+x)+3]==0) mask[x/8]|=(byte)(128>>(x%8));
                w.Write(mask);
            }
            return s.ToArray();
        }
    }

    [STAThread] static int Main(string[] args)
    {
        try {
            if(args.Length!=2&&args.Length!=3)throw new ArgumentException("Usage: IconPack.exe input.svg outputBase [small.svg]");
            var art=Parse(args[0]);
            var mini=args.Length>2?Parse(args[2]):art;
            string stem=Path.GetFullPath(args[1]);
            Directory.CreateDirectory(Path.GetDirectoryName(stem));
            int[] sizes={16,20,24,32,40,48,64,128,256};
            byte[][] frames=new byte[sizes.Length][];
            using(var buf=new MemoryStream())
            using(var writer=new BinaryWriter(buf)) {
                writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);
                int offset=6+16*sizes.Length;
                for(int i=0;i<sizes.Length;++i) {
                    int n=sizes[i];
                    var bitmap=Raster(n<=24?mini:art,n);
                    frames[i]=n<=48?Dib(bitmap):Png(bitmap);
                    writer.Write((byte)(n%256));writer.Write((byte)(n%256));writer.Write((ushort)0);
                    writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(frames[i].Length);
                    writer.Write(offset);offset+=frames[i].Length;
                }
                foreach(var frame in frames)writer.Write(frame);
                writer.Flush();
                buf.Position=0;
                var decoded=new IconBitmapDecoder(buf,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                if(decoded.Frames.Count!=sizes.Length)throw new IOException("Missing frame");
                foreach(int n in sizes) {
                    bool found=false;
                    foreach(var f in decoded.Frames)if(f.PixelWidth==n&&f.PixelHeight==n&&f.Format.BitsPerPixel==32)found=true;
                    if(!found)throw new IOException("Missing 32bit frame at "+n);
                }
                File.WriteAllBytes(stem+".ico",buf.ToArray());
                File.WriteAllBytes(stem+"-256.png",frames[sizes.Length-1]);
                File.WriteAllBytes(stem+".png",Png(Raster(art,1024)));
            }
            Console.WriteLine("PASS 9 Win32 icon frames and 2 PNGs: "+stem);
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex.GetBaseException().Message);return 1;}
    }
}
