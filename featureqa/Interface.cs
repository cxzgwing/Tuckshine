using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Tuckshine {
    internal partial class FeatureChecks {
        static IEnumerable<T> All<T>(DependencyObject owner) where T:DependencyObject {
            if(owner is T) yield return (T)owner;
            for(int k=0;k<VisualTreeHelper.GetChildrenCount(owner);++k)
                foreach(var child in All<T>(VisualTreeHelper.GetChild(owner,k)))yield return child;
        }
        static void Layout(Note w){
            w.root.Measure(new Size(392,626));w.root.Arrange(new Rect(0,0,392,626));w.root.UpdateLayout();
        }
        static Button Find(Note w,string name){
            Layout(w);var list=All<Button>(w.root);
            return list.FirstOrDefault(b=>(b.ToolTip as string)==name);
        }
        static void Press(Note w,string name){
            var b=Find(w,name);
            if(b==null || !b.IsEnabled)throw new Exception("Missing "+name+" in "+string.Join(",",All<Button>(w.root).Select(n=>n.ToolTip as string)));
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Layout(w);
        }
        static TextBox Field(Note w,int index=0) {
            Layout(w);return All<TextBox>(w.root).Where(t=>!t.IsReadOnly).ElementAt(index);
        }
        static void Shot(Note w,string name,double scale=1.5) {
            using(var f=File.Create(Path.Combine(output,name+".png")))Note.Render(w.root,f,scale);
        }
        // Documentation screenshots use a short fictitious location. The
        // profile and the pending transaction continue to use the test store.
        static void LocationShot(Note w,string name,string caption) {
            Layout(w);
            var label=All<TextBox>(w.root).First(z=>z.IsReadOnly);
            var old=label.Text;
            try{label.Text=caption;Shot(w,name);}
            finally{label.Text=old;}
        }
        static partial void RunAll() {
            var profile=new CacheFolders(PathOf("ui/Tuckshine"));
            var disk=profile.Open();
            var j=disk.Load();
            var w=new Note(disk,j,profile);
            Shot(w,"empty");
            Press(w,"添加第一项");
            Field(w).Text="准备周报";
            Press(w,"重要程度 高");Press(w,"紧急程度 中");Press(w,"选择类别");
            Shot(w,"category");Field(w).Text="文档";Press(w,"类别 文档");
            Press(w,"选择图标");
            int seen=0;
            for(int group=0;group<5;group++) {
                seen+=All<Button>(w.root).Count(b=>((b.ToolTip as string)??"").StartsWith("图标 "));
                Shot(w,"icons"+group);
                if(group!=4)Press(w,"下一组");
            }
            Check(seen==100,"all 100 symbols render and are reachable");
            Press(w,"图标 旗帜");
            Shot(w,"priorities");
            Check(Field(w).Text=="准备周报","draft survives two pickers");
            Press(w,"保存计划");
            var p=j.Plans.Single();
            Check(p.Kind==13 && p.Symbol==81 && p.Urgency==2 && p.Importance==3,"independent category, icon and levels");
            Press(w,"添加计划");Field(w).Text="休息一下";Press(w,"保存计划");
            Check(j.Plans[1].Importance==0 && j.Plans[1].Urgency==0 && j.Plans[1].Symbol==0 && j.Plans[1].Kind==4,"all optional fields can stay at defaults");
            Press(w,"编辑 休息一下");Press(w,"选择类别");
            for(int k=0;k<3;k++)Press(w,"下一组");
            Press(w,"类别 复盘");Press(w,"紧急程度 低");Press(w,"保存计划");
            Check(j.Plans[1].IconKind==79 && j.Plans[1].Levels=="紧急低","category-linked icon and single level");
            Press(w,"月度计划");Press(w,"添加第一项");Field(w).Text="回顾本月";Field(w,1).Text="整理读书笔记";Press(w,"重要程度 中");Press(w,"保存计划");
            Check(j.Plans[2].Period==1 && j.Plans[2].Importance==2 && j.Plans[2].Memo=="整理读书笔记","month editor");
            Press(w,"年度计划");Press(w,"添加第一项");Field(w).Text="一次长旅行";Press(w,"紧急程度 高");Press(w,"保存计划");
            Check(j.Plans[3].Period==2 && j.Plans[3].Urgency==3,"year editor");
            Press(w,"每日计划");
            j.Plans.Add(new Plan{Name="读完一章",Minutes=30,Kind=0,Symbol=95});
            j.Plans.Add(new Plan{Name="和家人散步",Minutes=15,Kind=51,Importance=3});
            j.Toggle(j.Plans[4],Journal.Day(DateTime.Today));
            w.Today();Shot(w,"home");
            w.Skins();Shot(w,"chooser");
            Press(w,"系列目录");Shot(w,"directory");
            Press(w,"系列 东方雅集");
            Check(Find(w,"应用 山水折扇")!=null,"direct jump to collection");
            Press(w,"系列目录");Press(w,"全部");
            Field(w).Text="不存在的皮肤名";Check(!All<Button>(w.root).Any(b=>((b.ToolTip as string)??"").StartsWith("应用 ")),"empty search result");
            Field(w).Text="海盐来信";Press(w,"下一页");Press(w,"应用 远洋邮轮");
            Check(w.skin.Design==21 && j.Theme=="day.021" && !j.DailyStyle,"choose a themed illustration by collection");
            w.Today();Shot(w,"dark");w.Settings();Shot(w,"dark-settings");
            Press(w,"更换皮肤");Field(w).Text="33";Press(w,"应用 浣熊洗手");
            Check(w.skin.Design==33,"find a skin by number");
            w.Today();Shot(w,"light");
            w.Settings();Press(w,"更换皮肤");Press(w,"经典与导入");Press(w,"应用 晴空口袋");
            w.Today();Press(w,"设置");LocationShot(w,"settings",@"C:\Users\Demo\AppData\Local\Tuckshine");
            Check(Find(w,"打开缓存文件夹")!=null && Find(w,"导出缓存备份")!=null,"open and backup buttons");
            Press(w,"插件中心");Shot(w,"plugins");
            Check(All<Button>(w.root).Count(n=>(n.ToolTip as string)=="运行")==5 && Find(w,"查看 今日晴报 权限")!=null && Find(w,"查看 半小时计划 权限")!=null,"all five SDK demos listed without running them");
            Press(w,"返回设置");
            Press(w,"设置缓存文件夹");Shot(w,"path");
            var dest=PathOf("day-book");
            Field(w).Text=dest;Press(w,"下一步");LocationShot(w,"transfer",@"D:\Tuckshine\我的计划");
            Check(Find(w,"迁移旧数据并切换")!=null && Find(w,"导出备份并切换")!=null,"offer migrate, back up and fresh start");
            Press(w,"取消");Check(profile.Resolve()==disk.Folder && !Directory.Exists(dest),"cancel folder switch is a no-op");
            w.ApplyFolder(dest,false,true,null);
            Check(profile.Resolve()==dest && profile.Open().Load().Plans.Count==6,"live rebind to migrated folder");
            Press(w,"设置缓存文件夹");Field(w).Text=disk.Folder;Press(w,"下一步");LocationShot(w,"existing",@"D:\Tuckshine\历史账本");
            Check(Find(w,"迁移旧数据并切换")==null && Find(w,"切换到已有数据")!=null,"no overwrite offered for existing folder");
            Press(w,"取消");
            string zip=PathOf("live.zip");
            w.ApplyFolder(PathOf("fresh"),false,false,zip);
            Check(File.Exists(zip) && profile.Open().Load().Plans.Count==0,"backup and use empty folder");
            w.writer.Finish();w.Close();
            RenderDeck();
            if(StyleLibrary.Count==366)FullDeck();
        }
        static partial void FullDeck();
    }
}
