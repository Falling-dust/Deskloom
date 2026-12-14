using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using U=Deskloom.UI;

namespace Deskloom
{
    sealed partial class Editor
    {
        internal TextBox searchBox;
        StackPanel itemRows;
        TextBlock itemCount;
        string query="";
        int filter;
        ScrollViewer rowsScroll;
        void ItemsPage()
        {
            var main=U.Grid(new double[]{0,0,0,-1}).At(body);
            main.Margin=U.M(34,24,34,26);
            var head=U.Grid(null,new double[]{-1,0}).At(main);
            U.Text(T("Desktop items","桌面项目"),26,U.Ink,true).At(head);
            U.Btn(T("Back to layout","返回布局"),()=>Navigate(0),"\uE72B","outline").At(head,0,1);
            itemCount=U.Text("",13,U.Muted).At(main,1);itemCount.Margin=U.M(0,4,0,16);
            var filters=U.Grid(null,new double[]{-1,12,190,12,175,12,39}).At(main,2);
            var search=U.Grid(null,new double[]{35,-1});
            U.Icon("\uE721",15,U.Muted).At(search).Margin=U.M(12);
            var field=U.Grid().At(search,0,1);
            searchBox=new TextBox{Text=query,Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,Padding=U.M(3,5,3,5)}.At(field);
            var hintBox=U.Text(T("Search items or extensions","搜索项目或扩展名"),13,U.Muted).At(field);
            hintBox.Margin=U.M(6);hintBox.IsHitTestVisible=false;
            hintBox.Visibility=query.Length==0?Visibility.Visible:Visibility.Collapsed;
            searchBox.TextChanged+=delegate{
                query=searchBox.Text;hintBox.Visibility=query.Length==0?Visibility.Visible:Visibility.Collapsed;Populate();
            };
            U.Box(search,U.White,8,U.Edge).At(filters);
            U.Combo(new[]{T("All items","全部项目"),T("Pinned","已固定"),T("Unassigned","未分配"),T("Won't fit","空间不足"),T("New items","新增项目")},filter,i=>{filter=i;Populate();}).At(filters,0,2);
            var keys=prefs.Keys();
            U.Combo(keys.Select(prefs.Title).ToArray(),Array.IndexOf(keys,prefs.Mode),i=>SwitchMode(keys[i])).At(filters,0,4);
            U.Btn(null,()=>RefreshDesktop(),"\uE72C","outline",T("Refresh","刷新")).At(filters,0,6);
            var table=U.Grid(new double[]{44,-1});
            var header=ItemGrid().At(table);
            string[] titles={T("Name","名称"),T("Purpose","用途"),T("Icon color","图标颜色"),T("Type","类型"),T("Assigned area","分配区域"),""};
            for(int i=0;i<titles.Length;i++)U.Text(titles[i],12.5,U.Muted,true).At(header,0,i);
            itemRows=new StackPanel();
            rowsScroll=U.Scroll(itemRows).At(table,1);
            U.Box(table,U.White,12,U.Edge).At(main,3).Margin=U.M(0,16);
            Populate();
        }
        Grid ItemGrid()
        {
            var row=U.Grid(null,new double[]{-2.0,-1.2,-1.25,-1.1,-1.6,44});
            row.Margin=U.M(20,0,21);return row;
        }
        void Populate()
        {
            itemRows.Children.Clear();
            var shown=Items.Where(i=>(i.Label+" "+i.Ext).IndexOf(query.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0 &&
                (filter==0 || filter==1&&layout.Pins.ContainsKey(i.Key) || filter==2&&plan.Assigned[i]==null ||
                filter==3&&plan.Overflow.Contains(i) || filter==4&&plan.NewKeys.Contains(i.Key))).OrderBy(i=>i.Label).ToArray();
            itemCount.Text=String.Format(T("Display {0}   ·   {1} of {2} items   ·   Choosing an area pins the item to that group.",
                "显示器 {0}   ·   显示 {1} / {2} 个项目   ·   选择区域即可将项目固定到该组。"),display+1,shown.Length,plan.Assigned.Count);
            if(shown.Length==0) U.Text(T("No matching items","没有匹配的项目"),15,U.Muted).Put(itemRows,30,0,20);
            var labels=layout.Areas.Select(a=>a.Title()).Concat(new[]{T("Leave in place","保留原位")}).ToArray();
            foreach(var i in shown)
            {
                U.Line().Put(itemRows);
                var row=ItemGrid();row.Height=57;itemRows.Children.Add(row);
                var name=U.Grid(null,new double[]{38,-1}).At(row);
                if(i.Icon!=null)U.Image(i.Icon,28).At(name).HorizontalAlignment=HorizontalAlignment.Left;
                var caption=U.Text(i.Label,13.5,U.Ink,true).At(name,0,1);
                caption.ToolTip=i.Label;caption.Margin=U.M(0,0,11);
                U.Text(Words.Title(i.Purpose),13,U.Muted).At(row,0,1);
                var chip=U.Row().At(row,0,2);
                var hue=Words.Palette[Array.IndexOf(Words.Categories[1],i.Hue)];
                var dot=U.Box(null,i.Hue=="neutral"?"#ABB3C9":hue,8).Put(chip,0,7);dot.Width=dot.Height=12;
                U.Text(Words.Title(i.Hue),12.5,U.Muted).Put(chip);
                U.Text(Words.Title(i.Type),13,U.Muted).At(row,0,3);
                var area=plan.Assigned[i];
                int index=area==null?layout.Areas.Count:layout.Areas.IndexOf(area);
                var choices=labels;
                if(plan.NewKeys.Contains(i.Key))
                {
                    choices=labels.Concat(new[]{T("New · Free space","新增 · 空白区域")}).ToArray();
                    index=labels.Length;
                }
                var combo=U.Combo(choices,index,idx=>{
                    if(idx>layout.Areas.Count)return;
                    Before();layout.Pins[i.Key]=idx==layout.Areas.Count?"":layout.Areas[idx].Id;
                    plan=PreviewLayout();Schedule();Populate();
                }).At(row,0,4);
                combo.VerticalAlignment=VerticalAlignment.Center;
                if(layout.Pins.ContainsKey(i.Key))
                    U.Btn(null,delegate{
                        Before();layout.Pins.Remove(i.Key);plan=PreviewLayout();Schedule();Populate();
                    },"\uE77A","active",T("Unpin and use automatic rules","取消固定并使用自动规则"),30).At(row,0,5);
            }
        }
        void SettingsPage()
        {
            var p=new StackPanel{MaxWidth=860,Margin=U.M(32,23,32,30)};
            U.Scroll(p).At(body);
            U.Text(T("Settings","设置"),26,U.Ink,true).Put(p);
            U.Copy(T("Preferences are saved locally as you edit. Layout edits are previewed before applying.",
                "编辑内容自动保存在本机，布局更改在应用前可预览。")).Put(p,4);
            var language=U.Combo(new[]{"English","简体中文"},Words.Chinese?1:0,idx=>{
                Before();prefs.Language=idx==1?"zh":"en";Rebuild();Schedule();TrayMenu();
            });language.Width=180;
            Setting(p,T("Language","语言"),T("Change the interface and default category names.","更改界面语言和默认分类名称。"),language);
            var background=U.Combo(new[]{T("Dusk","暮色山景"),T("Windows wallpaper","Windows 壁纸")},prefs.Wallpaper?1:0,idx=>{
                if(idx==1 && Scenery.Wallpaper()==null)
                {Notify(T("Windows wallpaper unavailable. Using Dusk.","无法读取 Windows 壁纸，将使用暮色山景。"),true);prefs.Wallpaper=false;return;}
                Before();prefs.Wallpaper=idx==1;Schedule();
            });background.Width=180;
            Setting(p,T("Preview background","预览背景"),T("Changing this only affects the editor.","该设置仅影响编辑器。"),background);
            var placement=new StackPanel{Width=180};
            U.Combo(PlacementChoices(),prefs.NewFiles,i=>{Before();prefs.NewFiles=i;plan=PreviewLayout();Schedule();}).Put(placement);
            var group=new CheckBox{Content=T("Group new files on refresh","刷新时按规则自动归类"),FontSize=12.5,IsChecked=prefs.GroupAdditions}.Put(placement,9);
            group.Click+=delegate{Before();prefs.GroupAdditions=group.IsChecked==true;plan=PreviewLayout();Schedule();};
            Setting(p,T("New desktop items","新增桌面项目"),
                T("Choose where new files go during restore and when refreshing an applied layout. Turn on grouping to sort them automatically on refresh. Changes wait for Apply.",
                "设置恢复存档或刷新已应用布局时新增项目的放置位置。开启自动归类后，刷新时将按规则分组。点击应用后才会移动。"),placement);
            var io=U.Row();
            U.Btn(T("Import","导入"),Import,"\uE8B5","outline").Put(io,0,8);
            U.Btn(T("Export","导出"),Export,"\uEDE1","outline").Put(io);
            Setting(p,T("Import or export settings","导入或导出设置"),
                T("Transfer your layouts, styles, rules and pins as a JSON file. Desktop backups stay on this PC.","使用 JSON 文件传输布局、样式、规则和固定项目。桌面备份仅保存在本机。"),io);
            var reset=U.Btn(T("Reset layout","重置布局"),delegate
            {
                if(!Confirm(T("Reset the current grouping mode on this display?","重置当前显示器的此分组布局？")))return;
                Before();prefs.Layouts.Remove(layout);filter=0;Navigate(0);Schedule();
            },"\uE72C","outline");
            Setting(p,T("Reset this preview","重置当前预览"),T("Restore the default areas for ","恢复以下分组的默认区域：")+prefs.Title(prefs.Mode)+"  ·  "+T("Display ","显示器 ")+(display+1),reset);
            var live=U.Row();
            U.Btn(desktop.State.Hidden?T("Show areas","显示区域"):T("Hide areas","隐藏区域"),ToggleAreas,
                "\uE7B3","outline").Put(live,0,9).IsEnabled=desktop.State.Active.Count>0;
            U.Btn(T("Exit Deskloom","退出 Deskloom"),ExitApp,null,"outline").Put(live);
            Setting(p,T("Desktop areas","桌面区域"),
                T("After Apply, closing the editor keeps Deskloom in the system tray. Exiting removes the borders and leaves icon positions as they are.",
                "应用布局后，关闭编辑器会将 Deskloom 保留在系统托盘。退出后边框消失，图标保持当前位置。"),live);
            U.Copy(T("Deskloom 1.1   ·   F5  Refresh     Ctrl+S  Save     Ctrl+F  Find items     Ctrl+Z / Ctrl+Y  Undo / redo edits",
                "Deskloom 1.1   ·   F5 刷新     Ctrl+S 保存     Ctrl+F 查找项目     Ctrl+Z / Ctrl+Y 撤销或重做编辑")).Put(p,21);
        }
        static void Setting(StackPanel parent,string title,string caption,UIElement control)
        {
            var grid=U.Grid(null,new double[]{-1,0});
            var text=new StackPanel().At(grid);text.Margin=U.M(0,0,24);
            U.Text(title,15,U.Ink,true).Put(text);U.Copy(caption).Put(text,4);
            var b=new Border{Child=control,VerticalAlignment=VerticalAlignment.Center};b.At(grid,0,1);
            U.Box(grid,U.White,11,U.Edge,18).Put(parent,13);
        }
        void Export()
        {
            var dialog=new SaveFileDialog{Filter="Deskloom (*.json)|*.json",FileName="Deskloom-settings.json",DefaultExt=".json"};
            if(dialog.ShowDialog(this)!=true)return;
            try
            {
                if(Path.GetFullPath(dialog.FileName).Equals(Store.Session,StringComparison.OrdinalIgnoreCase) ||
                    Path.GetFullPath(dialog.FileName).StartsWith(Path.Combine(Store.Root,"Saves")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(T("Choose a file outside the live backup.","请选择备份文件之外的位置。"));
                prefs.Validate();Store.Save(dialog.FileName,prefs);Notify(T("Settings exported","设置已导出"));
            }catch(Exception ex){Error(ex.Message);}
        }
        void Import()
        {
            var dialog=new OpenFileDialog{Filter="Deskloom (*.json)|*.json"};
            if(dialog.ShowDialog(this)!=true)return;
            try
            {
                var next=Store.Read(dialog.FileName);
                Before();prefs=next;disableSave=false;filter=0;rules=false;
                Navigate(0);Schedule();TrayMenu();
                Notify(T("Settings imported into the preview. Desktop unchanged.","设置已导入预览，桌面未更改。"));
            }catch(Exception ex){Error(T("Could not import settings. ","无法导入设置。 ")+ex.Message);}
        }
    }
}
