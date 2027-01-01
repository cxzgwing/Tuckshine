using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;

namespace Tuckshine {
    internal partial class Note {
        // Keep WPF's native keyboard navigation, menu role, focus and dismissal.
        // Construct templates in code so external skin files remain data only.
        static Binding ParentValue(string path) {
            return new Binding(path){RelativeSource=RelativeSource.TemplatedParent,Mode=BindingMode.OneWay};
        }
        static FrameworkElementFactory MenuPart(Type type,HorizontalAlignment align,Thickness margin) {
            var element=new FrameworkElementFactory(type);
            element.SetValue(FrameworkElement.HorizontalAlignmentProperty,align);
            element.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            element.SetValue(FrameworkElement.MarginProperty,margin);
            return element;
        }
        static ControlTemplate ItemTemplate(Skin s) {
            var bg=new FrameworkElementFactory(typeof(Border),"item");
            bg.SetValue(Border.BackgroundProperty,Brushes.Transparent);
            bg.SetValue(Border.CornerRadiusProperty,new CornerRadius(Math.Min(10,s.Radius)));
            bg.SetValue(FrameworkElement.HeightProperty,32d);
            var line=new FrameworkElementFactory(typeof(Grid));
            bg.AppendChild(line);
            var glyph=MenuPart(typeof(ContentPresenter),HorizontalAlignment.Left,new Thickness(11,0,0,0));
            glyph.SetBinding(ContentPresenter.ContentProperty,ParentValue("Icon"));
            line.AppendChild(glyph);
            var text=MenuPart(typeof(TextBlock),HorizontalAlignment.Left,new Thickness(37,0,30,0));
            text.SetBinding(TextBlock.TextProperty,ParentValue("Header"));
            text.SetValue(TextBlock.ForegroundProperty,B(s.Ink));
            text.SetValue(TextBlock.FontFamilyProperty,TypefaceFor(s.Font));
            text.SetValue(TextBlock.FontSizeProperty,13d);
            line.AppendChild(text);
            var tick=MenuPart(typeof(System.Windows.Shapes.Path),HorizontalAlignment.Right,new Thickness(0,0,12,0));
            tick.Name="tick";
            tick.SetValue(System.Windows.Shapes.Path.DataProperty,Geometry.Parse("M1 7 L5 11 L14 2"));
            tick.SetValue(System.Windows.Shapes.Shape.StrokeProperty,B(s.Accent));
            tick.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty,2.1);
            tick.SetValue(System.Windows.Shapes.Shape.StrokeLineJoinProperty,PenLineJoin.Round);
            tick.SetValue(System.Windows.Shapes.Shape.StrokeStartLineCapProperty,PenLineCap.Round);
            tick.SetValue(System.Windows.Shapes.Shape.StrokeEndLineCapProperty,PenLineCap.Round);
            tick.SetValue(UIElement.VisibilityProperty,Visibility.Hidden);
            line.AppendChild(tick);
            var template=new ControlTemplate(typeof(MenuItem)){VisualTree=bg};
            var hover=new Trigger{Property=MenuItem.IsHighlightedProperty,Value=true};
            hover.Setters.Add(new Setter(Border.BackgroundProperty,B(s.Tint),"item"));
            var check=new Trigger{Property=MenuItem.IsCheckedProperty,Value=true};
            check.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Visible,"tick"));
            var disabled=new Trigger{Property=UIElement.IsEnabledProperty,Value=false};
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty,.43,"item"));
            template.Triggers.Add(hover);template.Triggers.Add(check);template.Triggers.Add(disabled);
            return template;
        }
        static string MenuIcon(string label) {
            switch(label) {
                case "窗口置顶": return "pin";
                case "退出兜晴": return "close";
                case "收至托盘": return "min";
                case "打开日历": return "calendar";
                case "设置":return "settings";
                case "自动贴边": return "edge";
                case "恢复默认位置":return "corner";
                case "恢复默认布局":return "restore";
                case "收为贴边图标":return "fold";
                default:return "window";
            }
        }
        // Keep only this note's current appearance. A skin reload replaces the
        // Skin instance, even if the XML uses an existing ID.
        sealed class MenuParts {
            internal Skin Style;
            internal ContextMenu Title,Tab;
            internal ControlTemplate Panel,Banner,Entry,Separator;
        }
        MenuParts tools;
        MenuParts Menus {
            get {
                if(tools==null || tools.Style!=skin)tools=new MenuParts{Style=skin};
                return tools;
            }
        }
        static void MenuColors(ContextMenu menu,Skin s) {
            menu.Background=B(s.Card);
            menu.BorderBrush=B(s.Line);
            menu.Foreground=B(s.Ink);
            menu.FontFamily=TypefaceFor(s.Font);
            menu.FontSize=13;
            menu.HasDropShadow=false;
            menu.OverridesDefaultStyle=true;
            menu.Width=204;
            menu.SnapsToDevicePixels=true;
        }
        static ControlTemplate MenuPanel(Skin s,bool trayHeader) {
            var shell=new FrameworkElementFactory(typeof(Border),"panel");
            shell.SetValue(Border.BorderThicknessProperty,new Thickness(1));
            shell.SetValue(Border.BorderBrushProperty,B(s.Line));
            shell.SetValue(Border.BackgroundProperty,B(s.Card));
            shell.SetValue(Border.CornerRadiusProperty,new CornerRadius(s.Radius));
            shell.SetValue(Border.PaddingProperty,new Thickness(5));
            var stack=new FrameworkElementFactory(typeof(StackPanel));
            shell.AppendChild(stack);
            if(trayHeader) {
                var header=new FrameworkElementFactory(typeof(ContentPresenter));
                header.SetBinding(ContentPresenter.ContentProperty,ParentValue("Tag"));
                header.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,0,4));
                stack.AppendChild(header);
            }
            stack.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
            return new ControlTemplate(typeof(ContextMenu)){VisualTree=shell};
        }
        static ControlTemplate MenuSeparator(Skin s) {
            var line=new FrameworkElementFactory(typeof(Border));
            line.SetValue(Border.BackgroundProperty,B(s.Line));
            line.SetValue(FrameworkElement.HeightProperty,1d);
            line.SetValue(FrameworkElement.MarginProperty,new Thickness(10,4,10,4));
            return new ControlTemplate(typeof(Separator)){VisualTree=line};
        }
        // Retain accessible menu commands without building WPF templates or
        // decorative vector controls until the user actually opens the menu.
        void AttachMenu(FrameworkElement source,ContextMenu menu) {
            source.ContextMenu=menu;
            source.ContextMenuOpening+=PrepareMenu;
        }
        void PrepareMenu(object sender,ContextMenuEventArgs args) {
            var menu=((FrameworkElement)sender).ContextMenu;
            if(menu!=null && menu.ReadLocalValue(Control.TemplateProperty)==DependencyProperty.UnsetValue)
                ThemeMenu(menu);
        }
        internal void ThemeMenu(ContextMenu menu,bool trayHeader=false) {
            var s=skin;var parts=Menus;
            MenuColors(menu,s);
            if(trayHeader) {
                var banner=Frame(192,53);
                banner.Children.Add(Hero(s,Math.Min(11,s.Radius)));
                L(banner,Brand.Chinese,12,5,88,16,s.Ink,true);
                var sub=L(banner,Brand.English,12,28,94,11,s.Muted,true);
                sub.FontFamily=TypefaceFor("Segoe UI");
                Art(banner,s,103,1,77);
                menu.Tag=banner;
                menu.Template=parts.Banner??(parts.Banner=MenuPanel(s,true));
            } else menu.Template=parts.Panel??(parts.Panel=MenuPanel(s,false));
            var entries=parts.Entry??(parts.Entry=ItemTemplate(s));
            foreach(object obj in menu.Items) {
                var item=obj as MenuItem;
                if(item!=null) {
                    string title=(string)item.Header;
                    item.Icon=Icon(MenuIcon(title),s.Accent,17,1.9);
                    item.Template=entries;
                    item.Cursor=Cursors.Hand;
                    item.OverridesDefaultStyle=true;
                    AutomationProperties.SetName(item,title);
                } else {
                    var split=obj as Separator;
                    if(split==null)continue;
                    split.OverridesDefaultStyle=true;
                    split.Template=parts.Separator??(parts.Separator=MenuSeparator(s));
                }
            }
        }
    }
}
