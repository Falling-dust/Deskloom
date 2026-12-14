using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
namespace Deskloom
{
    // Read-only with respect to Explorer. All UI is off-screen, interactive Apply and Undo are disabled.
    class WindowSmoke
    {
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr h,int index);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint direction);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flag);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        static IEnumerable<T> Controls<T>(DependencyObject parent) where T:DependencyObject
        {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
            {
                var o=VisualTreeHelper.GetChild(parent,i);
                if(o is T) yield return (T)o;
                foreach(var c in Controls<T>(o))yield return c;
            }
        }
        static void Check(bool yes,string message) {if(!yes)throw new Exception(message);}
        static void Pump(Editor window)
        {
            window.UpdateLayout();
            window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
        }
        static void Click(Editor editor,string name)
        {
            Pump(editor);
            var button=Controls<Button>(editor).First(b=>AutomationProperties.GetName(b)==name);
            Check(button.IsEnabled,"disabled "+name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(editor);
        }
        [STAThread] static int Main()
        {
            try
            {
                var app=Program.Start();
                app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
                Catalog catalog;
                IntPtr desktop;
                using(var shell=new Shell())
                {
                    catalog=Catalog.Read(shell,true);
                    desktop=GetAncestor(shell.ViewWindow,2);
                }
                var editor=new Editor(catalog){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-21000,Top=-21000};
                editor.Show();Pump(editor);
                foreach(var mode in Words.Modes.Take(3))
                {
                    Click(editor,Words.Title(mode));
                    Console.WriteLine(mode+" : "+editor.plan.Positions.Count+" of "+editor.plan.Assigned.Count+", overflow "+editor.plan.Overflow.Count+", groups "+
                        String.Join(", ",editor.layout.Areas.Select(a=>editor.plan.Groups[a].Count)));
                    Check(!editor.plan.Overlap && editor.plan.Overflow.Count==0,"preview has overflow");
                }
                Click(editor,"Custom");Click(editor,"Draw area");
                Check(editor.board.Drawing,"Drawing not active");
                var drawn=new Rect(.02,.03,.36,.43);
                int enclosed=catalog.Items.Count(i=>i.Display==0 && drawn.Contains(catalog.Screens[0].Center(i.Position)));
                editor.board.Add(drawn); Pump(editor);
                Check(editor.layout.Pins.Count==enclosed,"drawn items not captured");
                Check(editor.layout.Areas.Count==1,"area not added");
                var box=Controls<TextBox>(editor).First();box.Text="Sample";
                Click(editor,"Rules");Controls<TextBox>(editor).Last().Text=".pdf";
                Click(editor,"Appearance");
                Click(editor,"Cut");
                Check(editor.selected.Style.Shape==2 && editor.selected.Match==".pdf" && editor.selected.Title()=="Sample","style and rules mismatch");
                var slider=Controls<Slider>(editor).First();slider.Value=6;
                Check(editor.selected.Style.Width==6,"slider");
                Click(editor,"Undo edit  ·  Ctrl+Z");Check(editor.selected.Style.Width==2,"undo");
                Click(editor,"Redo edit  ·  Ctrl+Y");Check(editor.selected.Style.Width==6,"redo");
                Click(editor,"Lasso");Check(editor.board.Lasso && editor.board.Drawing,"lasso tool");
                Click(editor,"Lasso");Check(!editor.board.Drawing,"cancel lasso");
                editor.desktop.Library.Original(catalog,editor.desktop.State,0);
                Click(editor,"Saves");
                Check(Controls<Button>(editor).Any(b=>AutomationProperties.GetName(b)=="Apply restore" && b.IsEnabled),"restore preview readiness");
                Controls<ComboBox>(editor).Last().SelectedIndex=1;
                Pump(editor);Check(editor.prefs.NewFiles==1,"placement choice");
                Click(editor,"Layout");
                editor.prefs.AddPreset("First group set",editor.layout,0);
                editor.prefs.AddPreset("Second group set",null,0);
                editor.Rebuild();
                Click(editor,"First group set");Check(editor.layout.Areas.Count==1,"switch group set");
                Click(editor,"Second group set");Check(editor.layout.Areas.Count==0,"independent group set");
                Click(editor,"Items");editor.searchBox.Text="__deskloom__sample__";Pump(editor);
                Click(editor,"Settings");Controls<ComboBox>(editor).First().SelectedIndex=1;Pump(editor);Check(Words.Chinese,"language switch");
                Click(editor,"布局"); Click(editor,"用途");
                Console.WriteLine("Live window and controls passed.");
                var screen=editor.ScreenForTest();
                screen.Left=-16000;screen.Top=-16000;
                var overlay=new Board{Screen=screen,Layout=editor.layout,Live=true};
                var surface=OverlayManager.Surface(screen,overlay,true);
                surface.Show();Pump(editor);
                var handle=new WindowInteropHelper(surface).Handle;
                var style=GetStyle(handle,-20);
                Check((style&0x080800A0)==0x080800A0,"missing click-through styles");
                Check(SendMessage(handle,0x84,IntPtr.Zero,IntPtr.Zero).ToInt64()==-1,"WM_NCHITTEST");
                Console.WriteLine("Click-through window checks passed.");
                surface.Close();
                using(var manager=new OverlayManager())
                {
                    var state=new Session();
                    state.Active.Add(new Applied{Layout=editor.layout,Screen=screen.Signature()});
                    manager.Display(state,catalog);Pump(editor);
                    IntPtr above=GetWindow(desktop,3);
                    while(above!=IntPtr.Zero && !IsWindowVisible(above))above=GetWindow(above,3);
                    bool anchored=app.Windows.OfType<Window>().Any(w=>w!=editor && new WindowInteropHelper(w).Handle==above);
                    Check(anchored,"overlay order");
                    Console.WriteLine("Desktop anchoring passed.");
                }
                editor.Close();app.Shutdown();
                return 0;
            }
            catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
    }
    sealed partial class Editor
    {
        public MonitorGrid ScreenForTest(){return Screen;}
    }
}

