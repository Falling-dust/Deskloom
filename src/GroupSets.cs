using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using U=Deskloom.UI;

namespace Deskloom
{
    sealed partial class Editor
    {
        // Shared name dialog for the grouping editor and local saves.
        string AskName(string title,string initial,string caption,Action<string> validate,CheckBox copy=null,int max=40)
        {
            var dlg=new Window{Owner=this,Title=title,Width=430,SizeToContent=SizeToContent.Height,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,
                ResizeMode=ResizeMode.NoResize,Background=Brushes.White,FontFamily=FontFamily,FontSize=14};
            var body=new StackPanel{Margin=new Thickness(23)};
            U.Text(title,20,U.Ink,true).Put(body);
            U.Copy(caption).Put(body,7);
            var box=new TextBox{Text=initial,MaxLength=max}.Put(body,13);
            if(copy!=null)copy.Put(body,14);
            var error=U.Copy("");error.Foreground=U.C(U.Red);error.Put(body,7);
            var actions=U.Row().Put(body,10);actions.HorizontalAlignment=HorizontalAlignment.Right;
            U.Btn(T("Cancel","取消"),()=>dlg.DialogResult=false,null,"muted").Put(actions,0,8).IsCancel=true;
            U.Btn(T("Save","保存"),delegate{
                try
                {
                    string name=box.Text.Trim();
                    if(name.Length==0 || name.Length>max || name.Any(Char.IsControl))throw new ArgumentException(T("Enter a name.","请输入名称。"));
                    if(validate!=null)validate(name);
                    dlg.DialogResult=true;
                }catch(ArgumentException ex){error.Text=ex.Message;}
            },null,"primary").Put(actions).IsDefault=true;
            dlg.Content=body;dlg.Loaded+=delegate{box.Focus();box.SelectAll();};
            return dlg.ShowDialog()==true?box.Text.Trim():null;
        }
        static void ReplaceLassoIcon(Button button)
        {
            var row=(StackPanel)button.Content;row.Children.RemoveAt(0);
            row.Children.Insert(0,new System.Windows.Shapes.Path{
                Data=Geometry.Parse("M 7,12 C 0,11 -1,5 4,2 C 9,-1 16,1 16,6 C 16,10 12,12 8,12 M 6,12 C 6,9 10,9 10,12 C 10,15 6,14 6,12 M 8,14 Q 8,18 13,15"),
                Stroke=U.C(U.Accent),StrokeThickness=1.5,VerticalAlignment=VerticalAlignment.Center,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Margin=U.M(0,0,7)});
        }
        void NewSet()
        {
            if(prefs.Presets.Count>=128){Notify(T("Up to 128 group sets are supported.","最多可创建 128 个分组方案。"),true);return;}
            var copy=new CheckBox{Content=T("Copy the current groups, rules and pins","复制当前分组、规则和固定项目"),IsChecked=false};
            string name=AskName(T("New group set","新建分组方案"),"",
                T("Give this Group by option a name, such as Study, Design or Gaming.","为分组方案命名，例如学习、设计或游戏。"),s=>prefs.CheckName(s,null),copy);
            if(name==null)return;
            Before();prefs.AddPreset(name,copy.IsChecked==true?layout:null,display);
            rules=false;selected=null;Rebuild();Schedule();
        }
        void ManageSets(Button anchor)
        {
            var menu=new ContextMenu{PlacementTarget=anchor,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
            Action<string,Action> add=(label,action)=>{
                var entry=new MenuItem{Header=label};entry.Click+=delegate{action();};menu.Items.Add(entry);};
            add(T("New group set…","新建分组方案…"),NewSet);
            var current=prefs.Presets.FirstOrDefault(p=>p.Id==prefs.Mode);
            if(current!=null)
            {
                add(T("Rename set…","重命名方案…"),delegate{
                    string name=AskName(T("Rename group set","重命名分组方案"),current.Name,T("Group set name","方案名称"),s=>prefs.CheckName(s,current.Id));
                    if(name==null)return;
                    Before();current.Name=name;Rebuild();Schedule();
                });
                add(T("Delete set…","删除分组方案…"),delegate{
                    if(!Confirm(T("Remove this set from all displays? Saved snapshots will remain available.","从所有显示器移除此分组方案？已存的快照仍可使用。")))return;
                    Before();prefs.RemovePreset(current.Id);Rebuild();Schedule();
                });
            }
            menu.Items.Add(new Separator());
            foreach(string id in new[]{"custom"}.Concat(prefs.Presets.Select(p=>p.Id)))
            {
                var m=new MenuItem{Header=prefs.Title(id),IsChecked=id==prefs.Mode};
                m.Click+=delegate{SwitchMode(id);};menu.Items.Add(m);
            }
            menu.IsOpen=true;
        }
        void GroupStrip(Grid main)
        {
            bool custom=prefs.Mode=="custom" || prefs.Presets.Any(p=>p.Id==prefs.Mode);
            if(!custom && prefs.Presets.Count==0)return;
            var bar=U.Grid(null,new double[]{-1,0,0}).At(main,2);bar.Margin=U.M(0,0,0,12);
            var list=U.Row();
            var scroll=new ScrollViewer{Content=list,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled}.At(bar);
            scroll.PreviewMouseWheel+=delegate(object s,MouseWheelEventArgs e){scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset-e.Delta);e.Handled=true;};
            if(prefs.Presets.Count==0)
                U.Text(T("Custom groups","自定义分组"),13,U.Muted,true).Put(list);
            else foreach(var preset in prefs.Presets)
            {
                bool current=prefs.Mode==preset.Id;
                var b=U.Btn(preset.Name,()=>SwitchMode(preset.Id),null,current?"active":"outline",preset.Name,32).Put(list,0,7);
                var text=(TextBlock)((StackPanel)b.Content).Children[0];
                text.MaxWidth=145;
                if(current)b.Loaded+=delegate{b.BringIntoView();};
                b.MouseRightButtonUp+=delegate{if(current)ManageSets(b);};
            }
            var more=U.Btn(null,null,"\uE712","muted",T("Manage group sets","管理分组方案"),32).At(bar,0,1);
            more.Margin=U.M(8,0,8);
            more.Click+=delegate{ManageSets(more);};
            U.Btn(T("Add group","添加分组"),NewGroup,"\uE710","outline",T("Create another area and set its rules","创建区域并设置规则"),32).At(bar,0,2);
        }
        void NewGroup()
        {
            if(layout.Areas.Count>=32){Notify(T("This layout has 32 areas.","此布局已有 32 个区域。"),true);return;}
            string name=AskName(T("Add group","添加分组"),"",T("Name the area, then add rules or drag icons into it.","为区域命名，然后设置规则或拖入图标。"),
                s=>{if(layout.Areas.Any(x=>x.Title().Equals(s,StringComparison.OrdinalIgnoreCase)))throw new ArgumentException(T("Choose a different group name.","请输入不同的分组名称。"));},null,48);
            if(name==null)return;
            Before();
            var a=new Area{Name=name};a.Style.Color=Words.Palette[layout.Areas.Count%Words.Palette.Length];
            if(layout.Areas.Count==0)layout.AutoFit=true;
            if(!layout.AutoFit)
            {
                // Prefer an empty part of the preview without moving any hand-drawn areas.
                a.Set(new Rect(.34,.3,.32,.38));
                foreach(double size in new[]{.34,.26,.18,.12})
                {
                    var gap=(from row in Enumerable.Range(0,19) from col in Enumerable.Range(0,19)
                             let box=new Rect(.02+col*.05,.02+row*.05,size,size*1.25)
                             where box.Right<.99 && box.Bottom<.99 && !layout.Areas.Any(ar=>ar.Bounds().IntersectsWith(box))
                             select box).FirstOrDefault();
                    if(gap.Width>0){a.Set(gap);break;}
                }
            }
            layout.Areas.Add(a);rules=true;selected=a;
            Rebuild();Schedule();
            if(plan.Overlap)Notify(T("Resize the new group or use Auto-fit before applying.","请调整新区域的大小或使用自动布局。"),true);
        }
        void AddTrace(Area a)
        {
            if(layout.Areas.Count>=32){Notify(T("This layout has 32 areas.","此布局已有 32 个区域。"),true);Draw(false);return;}
            foreach(var item in plan.Assigned.Keys)
            {
                Pixel p;
                if(!plan.Positions.TryGetValue(item,out p))
                {
                    if(!plan.Unassigned.Contains(item))continue;
                    p=item.Position;
                }
                var center=Screen.Center(p);
                if(Boundaries.Contains(a,center))a.Places[item.Key]=Mark.Relative(center,a.Bounds());
            }
            if(a.Places.Count==0){ShowHint(T("No icons selected. Loop around the icon centers.","未选中图标，请圈住图标中心。"));return;}
            Before();
            layout.AutoFit=false;
            a.Name=T("Selection ","圈选区域 ")+(layout.Areas.Count(t=>t.Traced)+1);
            a.Style.Color=Words.Palette[layout.Areas.Count%Words.Palette.Length];
            layout.Areas.Add(a);
            foreach(string key in a.Places.Keys)layout.Pins[key]=a.Id;
            Draw(false);rules=false;Relayout();Select(a);Schedule();
            if(nameBox!=null){nameBox.Focus();nameBox.SelectAll();}
            if(plan.Overlap)Notify(T("Two freehand areas overlap. Separate them before applying.","两个自由区域重叠，请调整后再应用。"),true);
            else Notify(String.Format(T("Selected {0} icons. Drag the tag to reposition it.","已圈选 {0} 个图标，可拖动标签调整位置。"),a.Places.Count));
        }
    }
}
