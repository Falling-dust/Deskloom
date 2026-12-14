using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using U=Deskloom.UI;

namespace Deskloom
{
    sealed partial class Editor
    {
        SavePoint chosenSave;
        Restoration restorePreview;
        string[] PlacementChoices(){return new[]{T("Center","中间"),T("Right side","右侧"),T("Left side","左侧")};}
        void SaveNamed(bool draft)
        {
            if(loading)return;
            if(draft && (plan.Overlap || plan.Overflow.Count!=0))
            {Notify(T("Resolve overlaps and overflow before saving this preview.","请先处理区域重叠和空间不足问题。"),true);return;}
            string name=AskName(draft?T("Save preview","保存预览"):T("Save desktop","保存桌面"),
                (draft?prefs.Title(prefs.Mode):T("Desktop","桌面"))+"  "+DateTime.Now.ToString("MMM d HH:mm"),
                draft?T("Save the layout you are editing without moving any icons.","保存正在编辑的布局，桌面图标位置不变。"):
                    T("Keep a copy of the current Windows icon positions and applied areas.","保存当前 Windows 图标位置和已应用的区域。"),null,null,64);
            if(name==null)return;
            try
            {
                SavePoint point;
                if(draft)point=SavePoint.Draft(layout,Screen,plan,name);
                else
                {
                    Catalog now=catalog;
                    if(!testing)using(var shell=new Shell())now=Catalog.Read(shell,false);
                    if(display>=now.Screens.Count || now.Screens[display].Signature()!=Screen.Signature())
                        throw new InvalidOperationException(T("Display changed. Refresh first.","显示器已更改，请先刷新。"));
                    point=SavePoint.Capture(now,desktop.State,display,"manual",name);
                }
                desktop.Library.Add(point);
                chosenSave=point;
                if(page==3)
                {
                    if(!testing && !draft)RefreshDesktop(T("Desktop saved","桌面已保存"));
                    else Rebuild();
                }
                Notify(T("Saved in Saves  ·  ","已存档  ·  ")+name);
            }
            catch(Exception ex){Error(ex.Message);}
        }
        void ApplyRestore()
        {
            if(testing || loading || page!=3 || chosenSave==null || restorePreview==null || !restorePreview.Ready)return;
            try
            {
                desktop.Apply(chosenSave.Layout,Screen,restorePreview.Preview,true);
                TrayMenu();RefreshDesktop(T("Layout restored. Your previous desktop is in Saves.","已恢复布局。之前的桌面已存入存档。"));
            }
            catch(Exception ex){Error(ex.Message);RefreshDesktop();}
        }
        void RenameSave()
        {
            string name=AskName(T("Rename save","重命名存档"),chosenSave.Title(),T("Save name","存档名称"),null,null,64);
            if(name==null)return;
            try {desktop.Library.Rename(chosenSave,name);Rebuild();}catch(Exception ex){Error(ex.Message);}
        }
        void DeleteSave()
        {
            if(!Confirm(T("Delete this saved layout? Your desktop and files will stay unchanged.","删除此存档？桌面和文件将保持不变。")))return;
            try{desktop.Library.Delete(chosenSave);chosenSave=null;Rebuild();}catch(Exception ex){Error(ex.Message);}
        }
        void CopySaveToSet()
        {
            string name=AskName(T("Copy groups to a new set","复制到新分组方案"),"",
                T("Edit a separate copy of these areas, rules and pins.","编辑这些区域、规则和固定项目的独立副本。"),s=>prefs.CheckName(s,null));
            if(name==null)return;
            try
            {
                Before();prefs.AddPreset(name,chosenSave.Layout,display);
                prefs.Get(display).AutoFit=false;
                rules=false;Navigate(0);Schedule();
            }
            catch(Exception ex){Error(ex.Message);}
        }
        static string Stamp(SavePoint s)
        {return new DateTime(s.Utc,DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd   HH:mm:ss");}
        void SavesPage()
        {
            restorePreview=null;
            var main=U.Grid(new double[]{0,-1}).At(body);main.Margin=U.M(compact?18:30,22,compact?18:30,22);
            var heading=U.Grid(null,new double[]{-1,0}).At(main);
            var title=new StackPanel().At(heading);
            U.Text(T("Layout saves","布局存档"),26,U.Ink,true).Put(title);
            U.Text(T("Review a save before restoring. Your current desktop will be saved first.","确认预览后再恢复。恢复前会先保存当前桌面。"),13,U.Muted).Put(title,4);
            var actions=U.Row().At(heading,0,1);
            if(catalog.Screens.Count>1)
                U.Combo(Enumerable.Range(1,catalog.Screens.Count).Select(i=>T("Display ","显示器 ")+i).ToArray(),display,
                    i=>{display=i;chosenSave=null;Rebuild();}).Put(actions,0,9);
            U.Btn(null,()=>RefreshDesktop(),"\uE72C","muted",T("Refresh  ·  F5","刷新  ·  F5")).Put(actions,0,9);
            U.Btn(T("Save desktop","保存桌面"),()=>SaveNamed(false),"\uE7F4","outline").Put(actions,0,8);
            U.Btn(T("Save preview","保存预览"),()=>SaveNamed(true),"\uE74E","active",T("Save the draft on the Layout tab","保存布局页的编辑草稿")).Put(actions);
            var split=U.Grid(null,new double[]{compact?252:293,19,-1}).At(main,1);
            split.Margin=U.M(0,20);
            var sidebar=U.Grid(new double[]{0,-1,0});
            U.Box(sidebar,U.White,12,U.Edge,10).At(split);
            var list=new StackPanel();
            U.Scroll(list).At(sidebar,1);
            var details=U.Grid(new double[]{0,-1,0,0});
            U.Box(details,U.White,12,U.Edge,compact?15:21).At(split,0,2);
            SavePoint[] saves;
            try
            {
                saves=desktop.Library.All.Where(s=>s.Display==display).OrderByDescending(s=>s.Kind=="original" && s.Screen==Screen.Signature())
                    .ThenByDescending(s=>s.Utc).ToArray();
            }
            catch(Exception ex){U.Copy(ex.Message).At(details);return;}
            U.Text(T("Display ","显示器 ")+(display+1)+"   ·   "+saves.Length+T(saves.Length==1?" save":" saves"," 个存档"),13,U.Muted,true).At(sidebar).Margin=U.M(10,6,10,11);
            if(desktop.Library.Unreadable>0)
                U.Copy(desktop.Library.Unreadable+T(" unreadable saves skipped."," 个无法读取的存档已跳过。")).At(sidebar,2);
            if(!saves.Contains(chosenSave))chosenSave=saves.FirstOrDefault();
            foreach(var s in saves)
            {
                bool current=s==chosenSave;
                var select=U.Btn(s.Title(),delegate{chosenSave=s;Rebuild();},null,current?"active":"",s.Title(),74).Put(list,2);
                select.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                var card=U.Grid(null,new double[]{31,-1});
                string glyph=s.Kind=="original"?"\uE8A1":s.Kind=="manual" || s.Kind=="draft"?"\uE74E":"\uE81C";
                U.Icon(glyph,16,current?U.Accent:U.Muted).At(card);
                var meta=new StackPanel{VerticalAlignment=VerticalAlignment.Center}.At(card,0,1);
                U.Text(s.Title(),14,current?U.Accent:U.Ink,true).Put(meta);
                U.Text(Stamp(s),12,U.Muted).Put(meta,5);
                select.Content=card;
                if(current)select.Loaded+=delegate{select.BringIntoView();};
            }
            if(chosenSave==null)
            {
                U.Copy(T("Save your current desktop to start a history.","保存当前桌面以创建存档。")).At(details);
                return;
            }
            var saved=chosenSave;
            restorePreview=new Restoration(saved,Screen,Items,prefs.NewFiles);
            var top=U.Grid(null,new double[]{-1,0}).At(details);
            var left=new StackPanel().At(top);
            U.Text(saved.Title(),20,U.Ink,true).Put(left);
            U.Text(String.Format(T("{0} saved items   ·   {1} areas   ·   {2}","{0} 个已存项目   ·   {1} 个区域   ·   {2}"),
                saved.Positions.Count,saved.Layout.Areas.Count,Stamp(saved)),12.5,U.Muted).Put(left,4);
            var controls=U.Row().At(top,0,1);
            if(saved.Layout.Areas.Count>0)
                U.Btn(compact?null:T("Copy groups","复制分组"),CopySaveToSet,"\uE8C8","muted",T("Copy to a new group set","复制到新分组方案")).Put(controls);
            U.Btn(null,RenameSave,"\uE70F","muted",T("Rename save","重命名存档")).Put(controls);
            if(saved.Kind!="original")U.Btn(null,DeleteSave,"\uE74D","muted",T("Delete save","删除存档")).Put(controls);
            var holder=U.Grid().At(details,1);holder.Margin=U.M(0,12,0,10);
            if(!restorePreview.Ready)
            {
                var error=U.Copy(restorePreview.Error);error.Foreground=U.C(U.Red);
                error.At(holder);
            }
            else
            {
                var thumbnail=new Board{Screen=Screen,Plan=restorePreview.Preview,Layout=saved.Layout,
                    UseWallpaper=prefs.Wallpaper,NewKeys=restorePreview.Added,ReadOnly=true,IsHitTestVisible=false,
                    VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
                thumbnail.At(holder);
                holder.SizeChanged+=delegate{
                    double scale=Math.Min(holder.ActualWidth/Screen.Width,holder.ActualHeight/Screen.Height);
                    thumbnail.Width=scale*Screen.Width;thumbnail.Height=scale*Screen.Height;};
            }
            var bottom=U.Grid(null,new double[]{-1,0,141}).At(details,2);bottom.Margin=U.M(0,2);
            U.Text(String.Format(T(restorePreview.Preview.Moves==1?"{0} move   ·   {1} new   ·   {2} missing":"{0} moves   ·   {1} new   ·   {2} missing","移动 {0} 个   ·   新增 {1} 个   ·   缺少 {2} 个"),
                restorePreview.Preview.Moves,restorePreview.Added.Count,restorePreview.Missing),13,U.Ink,true).At(bottom);
            U.Text(T("New items","新增项目"),13,U.Muted).At(bottom,0,1).Margin=U.M(0,0,10);
            U.Combo(PlacementChoices(),prefs.NewFiles,i=>{Before();prefs.NewFiles=i;Schedule();Rebuild();}).At(bottom,0,2);
            U.Copy(T("New items are outlined in gold. Missing files are skipped. Restore changes icon positions and borders only.",
                "金色轮廓标出新增项目。缺少的文件会跳过。恢复只更改图标位置和区域边框。")).At(details,3).Margin=U.M(0,8);
        }
    }
}
