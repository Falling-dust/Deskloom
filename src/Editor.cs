using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using U=Deskloom.UI;

namespace Deskloom
{
    sealed partial class Editor
    {
        Border panel;
        TextBlock status,subtitle,hint,capacityText;
        Button drawButton,lassoButton;
        Grid canvas;
        bool compact;
        Plan PreviewLayout(){return Restoration.PreviewLayout(layout,Screen,Items,desktop.State,prefs);}
        void Navigate(int target)
        {
            int prior=page;page=target;Rebuild();
            if(target==3 && prior!=3 && !testing)RefreshDesktop();
        }
        internal void Rebuild()
        {
            Words.Chinese=prefs.Language=="zh";
            compact=(ActualWidth>0?ActualWidth:Width)<1150;
            string id=selected==null?"":selected.Id;
            layout=prefs.Get(display);
            selected=layout.Areas.FirstOrDefault(a=>a.Id==id)??layout.Areas.FirstOrDefault();
            plan=PreviewLayout();
            board=null;capacityText=null;undoEdit=redoEdit=null;searchBox=null;
            root=U.Grid(new double[]{66,-1});
            if(WindowState==WindowState.Maximized)root.Margin=new Thickness(7);
            Header().At(root);
            body=U.Grid().At(root,1);
            if(page==0)LayoutPage();
            if(page==1)ItemsPage();
            if(page==2)SettingsPage();
            if(page==3)SavesPage();
            notice=U.Box(null,"#282840",10).At(root,1);
            notice.VerticalAlignment=VerticalAlignment.Bottom;notice.HorizontalAlignment=HorizontalAlignment.Center;
            notice.MaxWidth=690;notice.Padding=U.M(18,12,18,12);notice.Margin=U.M(0,0,0,24);
            notice.IsHitTestVisible=false;notice.Visibility=Visibility.Collapsed;
            Content=root;UpdateButtons();
        }
        Border Header()
        {
            var bar=U.Grid(null,new double[]{0,0,-1,0,0});
            var logo=U.Row().At(bar);logo.Margin=U.M(23,0,compact?21:41);
            U.Image(Program.Logo,33).Put(logo,0,10);
            U.Text("Deskloom",21,U.Ink,true).Put(logo,0,0,0,2);
            var nav=U.Row().At(bar,0,1);
            WindowChrome.SetIsHitTestVisibleInChrome(nav,true);
            string[] names={T("Layout","布局"),T("Items","桌面项目"),T("Saves","存档"),T("Settings","设置")};
            string[] glyphs={"\uECA5","\uE8FD","\uE81C","\uE713"};
            int[] destinations={0,1,3,2};
            for(int i=0;i<names.Length;i++)
            {
                int dest=destinations[i];
                var b=U.Btn(names[i],()=>Navigate(dest),glyphs[i],dest==page?"active":"muted").Put(nav,0,4);
                b.Padding=U.M(compact?8:13,0,compact?8:13,0);
            }
            var actions=U.Row().At(bar,0,3);
            WindowChrome.SetIsHitTestVisibleInChrome(actions,true);
            undoDesktop=U.Btn(compact?null:T("Undo desktop","撤销桌面更改"),UndoDesktop,"\uE777","muted",
                T("Restore the positions and areas from before the last Apply","还原上一次应用前的图标位置和区域")).Put(actions,0,10);
            applyButton=page==3?U.Btn(T("Apply restore","应用恢复"),ApplyRestore,"\uE73E","primary",T("Restore the selected save","恢复所选存档"),38).Put(actions):
                U.Btn(T("Apply layout","应用布局"),Apply,"\uE73E","primary",T("Reposition the icons on this display. Files stay in place.","调整本显示器的图标位置，保留文件路径。"),38).Put(actions);
            U.Line(true).Put(actions,0,9,19);
            var sys=U.Row().At(bar,0,4);
            WindowChrome.SetIsHitTestVisibleInChrome(sys,true);
            string[] symbols={"\uE921",WindowState==WindowState.Maximized?"\uE923":"\uE922","\uE8BB"};
            Action[] ops={delegate{WindowState=WindowState.Minimized;},delegate{WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;},Close};
            string[] tips={T("Minimize","最小化"),T("Maximize or restore","最大化或还原"),T("Close","关闭")};
            for(int i=0;i<3;i++)
            {
                var button=U.Btn(null,ops[i],symbols[i],"",tips[i],40).Put(sys);
                button.Content=U.Icon(symbols[i],12);
                button.Width=compact?33:41;
            }
            sys.Margin=U.M(0,0,8);
            var frame=U.Box(bar,U.White,0,U.Edge);frame.BorderThickness=U.M(0,0,0,1);return frame;
        }
        void LayoutPage()
        {
            body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(compact?288:313)});
            var main=U.Grid(new double[]{0,0,0,-1,0}).At(body);
            double side=compact?16:30;
            main.Margin=U.M(side,23,side,19);
            var header=U.Grid(null,new double[]{-1,0}).At(main);
            var lead=new StackPanel().At(header);
            U.Text(T("Desktop layout","桌面布局"),compact?23:27,U.Ink,true).Put(lead);
            subtitle=U.Text("",13.5,U.Muted).Put(lead,5);
            var tools=U.Row().At(header,0,1);
            undoEdit=U.Btn(null,()=>Travel(false),"\uE7A7","muted",T("Undo edit  ·  Ctrl+Z","撤销编辑  ·  Ctrl+Z"),33).Put(tools);
            redoEdit=U.Btn(null,()=>Travel(true),"\uE7A6","muted",T("Redo edit  ·  Ctrl+Y","重做编辑  ·  Ctrl+Y"),33).Put(tools);
            U.Line(true).Put(tools,0,12,12);
            U.Btn(T("Auto-fit","自动布局"),Fit,"\uE8A9","outline",T("Fit all areas to the icon grid","将所有区域适配到桌面网格"),37).Put(tools,0,9);
            drawButton=U.Btn(T("Draw area","绘制区域"),()=>Draw(!board.Drawing || board.Lasso),"\uE710","outline",null,37).Put(tools);
            drawButton.Foreground=U.C(U.Accent);
            drawButton.BorderBrush=U.C("#CEC8F4");
            lassoButton=U.Btn(T("Lasso","自由圈选"),()=>Draw(!board.Lasso,true),"\uE7A5","outline",
                T("Trace around icons to form a freehand area","沿图标周围描绘自由区域"),37).Put(tools,0,0,8);
            lassoButton.Foreground=U.C(U.Accent);lassoButton.BorderBrush=U.C("#CEC8F4");
            ReplaceLassoIcon(lassoButton);
            var options=U.Grid(null,new double[]{0,0,-1,0}).At(main,1);
            options.Margin=U.M(0,21,0,16);
            U.Text(T("Group by","分组方式"),13,U.Muted,true).At(options).Margin=U.M(0,0,12);
            var modes=U.Row();
            string[] icons={"\uE821","\uE790","\uE8A5","\uE71D"};
            for(int i=0;i<4;i++)
            {
                string key=Words.Modes[i];
                bool active=prefs.Mode==key;
                var b=U.Btn(Words.Title(key),()=>SwitchMode(key),compact?null:icons[i],"",null,33).Put(modes);
                b.Padding=U.M(compact?9:13,0,compact?9:13);b.FontSize=13;
                b.Foreground=U.C(active?U.Accent:"#606780");
                if(active)
                {
                    b.Background=Brushes.White;b.BorderBrush=U.C("#DDE0E9");b.BorderThickness=new Thickness(1);
                }
            }
            U.Btn(null,NewSet,"\uE710","muted",T("New group set","新建分组方案"),32).Put(modes,0,0,2);
            U.Box(modes,"#E9EBF4",10,null,3).At(options,0,1);
            var right=U.Row().At(options,0,3);
            var compare=U.Btn(null,null,"\uE7B3","muted",T("Hold to compare with current positions","按住以对比当前图标位置"),34).Put(right,0,3);
            compare.PreviewMouseLeftButtonDown+=delegate{Compare(true);};
            compare.PreviewMouseLeftButtonUp+=delegate{Compare(false);};
            compare.LostMouseCapture+=delegate{Compare(false);};
            compare.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Space)Compare(true);};
            compare.PreviewKeyUp+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Space)Compare(false);};
            compare.LostKeyboardFocus+=delegate{Compare(false);};
            U.Btn(null,()=>RefreshDesktop(T("Desktop refreshed","桌面已刷新")),"\uE72C","muted",T("Refresh desktop  ·  F5","刷新桌面  ·  F5"),34).Put(right,0,3);
            U.Btn(compact?null:T("Draw on desktop","在桌面绘制"),FullDraw,"\uE740","muted",
                T("Draw directly on this display, then preview the result","在当前显示器上直接框选并预览结果")).Put(right);
            GroupStrip(main);
            canvas=U.Grid().At(main,3);
            var center=U.Grid().At(canvas);
            board=new Board{Screen=Screen,Layout=layout,Plan=plan,Selected=selected,NewKeys=plan.NewKeys,UseWallpaper=prefs.Wallpaper,Focusable=true};
            board.HorizontalAlignment=HorizontalAlignment.Center;board.VerticalAlignment=VerticalAlignment.Center;
            board.At(center);
            canvas.SizeChanged+=delegate{ResizeCanvas();};
            board.Choose=Select;board.Pin=Pin;board.Add=AddArea;board.AddTrace=AddTrace;board.Cancel=()=>Draw(false);
            board.Begin=Before;board.Changed=Relayout;board.Finished=Schedule;
            board.Hint=ShowHint;
            var footer=U.Grid(null,new double[]{0,-1,0}).At(main,4);
            footer.Margin=U.M(0,13,0,0);
            var info=U.Row().At(footer);
            U.Icon("\uE7F4",16,U.Muted).Put(info,0,7);
            if(catalog.Screens.Count==1)
                U.Text(T("Display 1","显示器 1"),12.5,U.Muted,true).Put(info);
            else
                U.Combo(Enumerable.Range(1,catalog.Screens.Count).Select(i=>T("Display ","显示器 ")+i).ToArray(),display,i=>{display=i;Rebuild();}).Put(info);
            U.Text(Screen.Width+" × "+Screen.Height,12.5,U.Muted).Put(info,0,0,9);
            hint=U.Text("",12.5,U.Muted).At(footer,0,1);hint.HorizontalAlignment=HorizontalAlignment.Center;hint.Margin=U.M(12,0,12);
            status=U.Text("",12.5,U.Muted,true).At(footer,0,2);
            panel=U.Box(null,U.White,0,U.Edge).At(body,0,1);
            panel.BorderThickness=U.M(1,0,0,0);
            Inspector();UpdateInfo();ShowHint(null);
        }
        void Compare(bool current)
        {
            if(board==null || board.Comparing==current)return;
            board.Comparing=current;board.InvalidateVisual();
            ShowHint(current?T("Current icon positions  ·  Release to return","当前图标位置  ·  松开返回预览"):null);
            if(current)status.Text=T("Current desktop","当前桌面");else UpdateInfo();
        }
        void ResizeCanvas()
        {
            if(board==null || canvas.ActualHeight<=0)return;
            double s=Math.Min(canvas.ActualWidth/Screen.Width,canvas.ActualHeight/Screen.Height);
            board.Width=Math.Max(1,Screen.Width*s);board.Height=Math.Max(1,Screen.Height*s);
        }
        void ShowHint(string text)
        {
            if(board==null)return;
            hint.Text=text??(board.Lasso?T("Loop around icons  ·  Release to finish  ·  Esc to cancel","圈选图标  ·  松开完成  ·  Esc 取消"):
                board.Drawing?T("Drag to draw an area  ·  Esc to cancel","拖动绘制区域  ·  Esc 取消"):
                plan.NewKeys.Count>0?T("New icons are outlined in gold. Drag them to assign a group.","金色轮廓为新增图标，拖动即可分组。"):
                T("Drag a tag along its border or move an icon to another area","沿边框拖动标签，或将图标拖到其他区域"));
        }
        void UpdateInfo()
        {
            if(board==null)return;
            subtitle.Text=String.Format(T("{0} items  ·  {1} areas","{0} 个项目  ·  {1} 个区域"),plan.Assigned.Count,layout.Areas.Count);
            status.Text=plan.Overlap?T("Areas overlap","区域重叠"):plan.Overflow.Count>0?plan.Overflow.Count+T(" won't fit"," 个放不下"):
                plan.NewKeys.Count>0?plan.NewKeys.Count+T(" new"," 个新增项目"):
                plan.Unassigned.Count>0?plan.Unassigned.Count+T(" unassigned"," 个未分配"):T("All items placed","全部已分配");
            status.Foreground=U.C(plan.Overlap || plan.Overflow.Count>0?U.Red:plan.Unassigned.Count>0?"#926422":"#277B67");
            if(capacityText!=null && selected!=null)
            {
                int n=plan.Groups[selected].Count,m=plan.Capacity[selected];
                capacityText.Text=String.Format(T("{0} items  ·  {1} spaces","{0} 个项目  ·  {1} 个位置"),n,m);
                capacityText.Foreground=U.C(n>m?U.Red:U.Muted);
            }
        }
        void Relayout()
        {
            plan=PreviewLayout();board.Plan=plan;board.NewKeys=plan.NewKeys;board.InvalidateVisual();UpdateInfo();ShowHint(null);
        }
        void SwitchMode(string mode)
        {
            if(prefs.Mode==mode)return;
            Before();prefs.Mode=mode;rules=false;Rebuild();Schedule();
        }
        void Fit()
        {
            if(layout.Areas.Count==0){Draw(true);return;}
            Before();layout.AutoFit=true;Relayout();Schedule();
        }
        void Select(Area a){selected=board.Selected=a;Inspector();UpdateInfo();board.InvalidateVisual();}
        void Pin(DesktopItem item,Area a)
        {
            Before();
            if(a==null)layout.Pins.Remove(item.Key);else layout.Pins[item.Key]=a.Id;
            Relayout();if(a!=null)Select(a);Schedule();
            Notify(a==null?T("Automatic rule restored","已恢复自动规则"):item.Label+"  →  "+a.Title());
        }
        void Draw(bool on,bool lasso=false)
        {
            board.StopDrawing();
            board.Drawing=on;board.Lasso=lasso && on;board.Cursor=on?Cursors.Cross:Cursors.Arrow;board.InvalidateVisual();
            drawButton.Background=U.C(on && !lasso?U.Purple:U.White);
            lassoButton.Background=U.C(on && lasso?U.Purple:U.White);
            ShowHint(null);
            if(on)board.Focus();
        }
        void AddArea(Rect r) { AddArea(r,false); }
        void AddArea(Rect r,bool desktopDraw)
        {
            if(layout.Areas.Count>=32){Notify(T("Each layout supports up to 32 areas.","每个布局最多支持 32 个区域。"),true);return;}
            Before();
            layout.AutoFit=false;
            var a=new Area{Name=T("New area ","新区域 ")+(layout.Areas.Count+1)};
            a.Style.Color=Words.Palette[layout.Areas.Count%Words.Palette.Length];a.Set(r);layout.Areas.Add(a);
            foreach(var i in plan.Assigned.Keys)
            {
                Pixel p;
                if(desktopDraw || !plan.Positions.TryGetValue(i,out p))p=i.Position;
                if(r.Contains(Screen.Center(p)))layout.Pins[i.Key]=a.Id;
            }
            Draw(false);rules=false;Relayout();Select(a);Schedule();
            if(nameBox!=null){nameBox.Focus();nameBox.SelectAll();}
            if(plan.Overlap)Notify(T("Use Auto-fit or resize to remove overlaps before applying.","应用前请调整区域大小或使用自动布局以消除重叠。"),true);
        }
        void FullDraw()
        {
            if(testing)return;
            Draw(false);overlays.Clear();Hide();
            var surface=new Board{Screen=Screen,Layout=layout,OverDesktop=true,Drawing=true,Cursor=Cursors.Cross,Focusable=true};
            var w=OverlayManager.Surface(Screen,surface,false);
            var host=U.Grid();w.Content=null;surface.At(host);
            var note=U.Box(U.Text(T("Drag to draw an area     ·     Esc to cancel","拖动绘制区域     ·     Esc 取消"),14,U.White,true),"#262743",10,null,12).At(host);
            note.IsHitTestVisible=false;note.VerticalAlignment=VerticalAlignment.Top;note.HorizontalAlignment=HorizontalAlignment.Center;note.Margin=U.M(0,14);
            w.Content=host;
            Rect chosen=Rect.Empty;
            surface.Add=delegate(Rect r){chosen=r;w.Close();};surface.Cancel=w.Close;
            w.PreviewKeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Escape)w.Close();};
            try {w.ShowDialog();}
            finally {Reopen();overlays.Display(desktop.State,catalog);}
            if(!chosen.IsEmpty)AddArea(chosen,true);
        }
    }
}
