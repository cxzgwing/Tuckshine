using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Tuckshine {
    internal static class Brand {
        public const string Chinese="兜晴", English="Tuckshine", Full=Chinese+" "+English;
        public const string Version="1.0.0";
        public static readonly BitmapSource Logo=LoadLogo();
        static BitmapSource LoadLogo() {
            using(var input=typeof(Brand).Assembly.GetManifestResourceStream("Tuckshine.ico")) {
                var ico=new IconBitmapDecoder(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                foreach(var frame in ico.Frames) if(frame.PixelWidth==128) {
                    var logo=new WriteableBitmap(frame);logo.Freeze();return logo;
                }
                throw new InvalidOperationException("缺少兜晴图标。");
            }
        }
        internal static Image Pocket(double size) {
            var image=new Image{Source=Logo,Width=size,Height=size,Stretch=Stretch.Uniform};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            AutomationProperties.SetName(image,Full);
            return image;
        }
    }
}
