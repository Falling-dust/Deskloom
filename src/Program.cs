using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using U=Deskloom.UI;
[assembly: AssemblyTitle("Deskloom")]
[assembly: AssemblyDescription("Desktop area and icon organizer")]
[assembly: AssemblyProduct("Deskloom")]
[assembly: AssemblyVersion("1.1.0.0")]

namespace Deskloom
{
    static class Program
    {
        public static BitmapFrame Logo;
        public static Stream Resource(string name) {return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
        public static Application Start()
        {
            var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
            using(var f=Resource("Theme")) app.Resources=(ResourceDictionary)XamlReader.Load(f);
            using(var f=Resource("Deskloom.ico"))
                Logo=new IconBitmapDecoder(f,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames.Last();
            return app;
        }
        [STAThread] static void Main()
        {
            try
            {
                bool first;
                string name=@"Local\Deskloom-"+System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
                using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,name,out first))
                {
                    if(!first){signal.Set();return;}
                    Application app=Start();
                    var editor=new Editor(null);
                    var wait=ThreadPool.RegisterWaitForSingleObject(signal,delegate{
                        editor.Dispatcher.BeginInvoke(new Action(editor.Reopen));},null,Timeout.Infinite,false);
                    try {app.Run(editor);} finally {wait.Unregister(null);}
                }
            }
            catch(Exception e){MessageBox.Show(e.Message,"Deskloom",MessageBoxButton.OK,MessageBoxImage.Error);}
        }
    }

    sealed partial class Editor : Window
    {
        internal Preferences prefs=new Preferences();
        internal Catalog catalog;
        internal Desktop desktop;
        internal Layout layout;
        internal Plan plan;
        internal Area selected;
        internal Board board;
        readonly OverlayManager overlays = new OverlayManager();
        readonly DispatcherTimer saveTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(600)};
        readonly DispatcherTimer noteTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
        readonly List<byte[]> past=new List<byte[]>(),future=new List<byte[]>();
        Forms.NotifyIcon tray;
        System.Drawing.Icon trayIcon;
        int display,page;
        bool closing,loading,rules,testing,dirty,disableSave;
        string loadError;
        Grid root,body;
        Border notice;
        Button undoEdit,redoEdit,undoDesktop,applyButton;
        MonitorGrid Screen {get{return catalog.Screens[display];}}
        IEnumerable<DesktopItem> Items {get{return catalog.Items.Where(i=>i.Display==display);}}
        static string T(string en,string zh){return Words.T(en,zh);}
        public Editor(Catalog test)
        {
            testing=test!=null;
            Title="Deskloom"; Icon=Program.Logo; FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");
            FontSize=14; Foreground=U.C(U.Ink); Background=U.C(U.Soft);
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            var work=SystemParameters.WorkArea;
            Width=Math.Min(work.Width,1340);Height=Math.Min(work.Height,838);
            MinWidth=Math.Min(980,work.Width);MinHeight=Math.Min(590,work.Height);
            WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=64,GlassFrameThickness=new Thickness(0),
                CornerRadius=new CornerRadius(0),ResizeBorderThickness=new Thickness(6),UseAeroCaptionButtons=false});
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            UseLayoutRounding=true; SnapsToDevicePixels=true;
            StateChanged+=delegate{ if(root!=null) root.Margin=WindowState==WindowState.Maximized?new Thickness(7):new Thickness(0); };
            saveTimer.Tick+=delegate{SaveNow();};
            noteTimer.Tick+=delegate{noteTimer.Stop();if(notice!=null)notice.Visibility=Visibility.Collapsed;};
            PreviewKeyDown+=Keys;
            if(testing)
            {
                desktop=new Desktop(new Session(),false);catalog=test;Rebuild();return;
            }
            try { if(File.Exists(Store.Settings))prefs=Store.Read(Store.Settings); }
            catch(Exception ex){disableSave=true;loadError=ex.Message;}
            Words.Chinese=prefs.Language=="zh";
            try{desktop=new Desktop(Session.Load());}
            catch(Exception ex){desktop=new Desktop(new Session());loadError=ex.Message;}
            InitTray();
            SizeChanged+=delegate
            {
                if(!loading && catalog!=null && (ActualWidth<1150)!=compact)
                    Dispatcher.BeginInvoke(new Action(delegate{
                        if(!loading && (ActualWidth<1150)!=compact)Rebuild();
                    }));
            };
            Content=U.Text(T("   Reading desktop icons…","   正在读取桌面图标…"));
            Loaded+=delegate
            {
                RefreshDesktop();
                if(loadError!=null) Error(T("A saved file could not be loaded. ","无法读取保存的文件。 ")+loadError);
            };
            Closing+=OnClosing;
            Closed+=delegate{
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplayChanged;
                if(tray!=null){tray.Visible=false;tray.Dispose();trayIcon.Dispose();}
                overlays.Dispose();
            };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplayChanged;
        }
        void DisplayChanged(object sender,EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate{overlays.Clear();RefreshDesktop();}));
        }
        void InitTray()
        {
            using(var stream=Program.Resource("Deskloom.ico"))trayIcon=new System.Drawing.Icon(stream,32,32);
            tray=new Forms.NotifyIcon {Text="Deskloom",Icon=trayIcon,Visible=true};
            tray.DoubleClick+=delegate{Reopen();};
            TrayMenu();
        }
        void TrayMenu()
        {
            if(tray==null)return;
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add(T("Open Deskloom","打开 Deskloom"),null,delegate{Reopen();});
            menu.Items.Add(desktop.State.Hidden?T("Show areas","显示区域"):T("Hide areas","隐藏区域"),null,delegate{ToggleAreas();}).Enabled=desktop.State.Active.Count>0;
            menu.Items.Add(T("Undo desktop layout","撤销桌面布局"),null,delegate{Reopen();UndoDesktop();}).Enabled=desktop.State.Undo!=null;
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(T("Exit","退出"),null,delegate{ExitApp();});
            var old=tray.ContextMenuStrip; tray.ContextMenuStrip=menu;
            if(old!=null)old.Dispose();
        }
        public void Reopen()
        {
            Show(); if(WindowState==WindowState.Minimized) WindowState=WindowState.Normal;
            Activate();
        }
        void ExitApp(){closing=true;Close();}
        void OnClosing(object sender,CancelEventArgs e)
        {
            SaveNow();
            if(!closing && desktop.State.Active.Count>0)
            {
                e.Cancel=true; Hide();
                tray.ShowBalloonTip(2300,"Deskloom",T("Areas stay on the desktop. Double-click the tray icon to edit.","区域仍显示在桌面上，双击托盘图标可继续编辑。"),Forms.ToolTipIcon.Info);
            }
        }
        void ToggleAreas()
        {
            try
            {
                var state=Store.Copy(desktop.State);state.Hidden=!state.Hidden;
                desktop.Save(state);overlays.Display(state,catalog);TrayMenu();
                if(page==2)Rebuild();
            }catch(Exception ex){Error(ex.Message);}
        }
        void RefreshDesktop(string message=null)
        {
            if(loading || testing)return;
            loading=true;
            if(body!=null)body.IsEnabled=false;
            if(applyButton!=null)applyButton.IsEnabled=false;
            Mouse.OverrideCursor=Cursors.Wait;
            var t=new Thread(new ThreadStart(delegate
            {
                Catalog next=null;string problem=null;
                try {using(var shell=new Shell()) next=Catalog.Read(shell,true);}
                catch(Exception ex){problem=ex.Message;}
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    Mouse.OverrideCursor=null;loading=false;
                    if(next==null)
                    {
                        var p=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,MaxWidth=560};
                        U.Text(T("Can't read the Windows desktop","无法读取 Windows 桌面"),24,U.Ink,true).Put(p);
                        U.Copy(T("Run Deskloom in the same Windows session as Explorer. ","请在资源管理器所属的 Windows 会话中运行 Deskloom。 ")+problem).Put(p,12);
                        U.Btn(T("Try again","重试"),()=>RefreshDesktop(),"\uE72C","primary").Put(p,16);
                        U.Btn(T("Exit","退出"),ExitApp).Put(p,6);Content=p;
                        return;
                    }
                    catalog=next;display=Math.Min(display,catalog.Screens.Count-1);
                    try
                    {
                        for(int d=0;d<catalog.Screens.Count;d++)desktop.Library.Original(catalog,desktop.State,d);
                    }
                    catch(Exception ex){Error(T("Could not save the initial desktop. ","无法保存初始桌面。 ")+ex.Message);}
                    Rebuild();overlays.Display(desktop.State,catalog);TrayMenu();
                    if(message!=null)Notify(message);
                }));
            }));
            t.SetApartmentState(ApartmentState.STA);t.IsBackground=true;t.Start();
        }
        void Schedule()
        {
            if(testing)return;
            dirty=true;saveTimer.Stop();saveTimer.Start();
        }
        void SaveNow()
        {
            saveTimer.Stop();if(testing || !dirty || disableSave)return;
            try{prefs.Validate();Store.Save(Store.Settings,prefs);dirty=false;}
            catch(Exception ex){Error(T("Could not save preferences. ","无法保存偏好设置。 ")+ex.Message);}
        }
        void Before()
        {
            past.Add(Store.Bytes(prefs));if(past.Count>45)past.RemoveAt(0);future.Clear();
            UpdateButtons();
        }
        void Travel(bool redo)
        {
            List<byte[]> source=redo?future:past,target=redo?past:future;
            if(source.Count==0)return;
            target.Add(Store.Bytes(prefs));
            prefs=Store.Parse<Preferences>(source.Last());source.RemoveAt(source.Count-1);
            Rebuild();Schedule();TrayMenu();
        }
        void UpdateButtons()
        {
            if(undoEdit!=null)undoEdit.IsEnabled=past.Count>0;
            if(redoEdit!=null)redoEdit.IsEnabled=future.Count>0;
            if(undoDesktop!=null)undoDesktop.IsEnabled=desktop.State.Undo!=null;
            if(applyButton!=null)applyButton.IsEnabled=!loading && (page!=3 || (restorePreview!=null && restorePreview.Ready));
        }
        void Apply()
        {
            if(testing || loading)return;
            if(plan.Overlap || plan.Overflow.Count>0)
            {
                Navigate(0);
                Notify(plan.Overlap?T("Move overlapping areas apart or use Auto-fit.","请移开重叠区域或使用自动布局。"):
                    T("Make more space for the remaining icons or use Auto-fit.","请为剩余图标腾出空间或使用自动布局。"),true);
                return;
            }
            try
            {
                Mouse.OverrideCursor=Cursors.Wait;
                int n=plan.Moves;desktop.Apply(layout,Screen,plan);Schedule();SaveNow();
                TrayMenu();
                RefreshDesktop(n>0 ? String.Format(T("Applied layout · {0} icons moved. Undo is available.","布局已应用 · 已移动 {0} 个图标，可撤销。"),n):
                    T("Areas updated. No icons moved.","区域已更新，图标位置未变。"));
            }
            catch(Exception ex){Mouse.OverrideCursor=null;Error(ex.Message);RefreshDesktop();}
        }
        void UndoDesktop()
        {
            if(testing || loading || desktop.State.Undo==null)return;
            try
            {
                int n=desktop.Undo(prefs.NewFiles);
                RefreshDesktop(n==0?T("Restored the previous desktop. The preview is still editable.","已恢复原桌面。预览仍可编辑。"):
                    String.Format(T("Restored the desktop. {0} missing icons skipped.","桌面已恢复，跳过 {0} 个缺失的图标。"),n));
            }
            catch(Exception ex){ Error(ex.Message); }
        }
        void Keys(object sender, KeyEventArgs e)
        {
            if(loading || catalog==null)return;
            if(e.Key==Key.Escape && board!=null && board.Drawing){Draw(false);e.Handled=true;return;}
            if(e.Key==Key.F5){RefreshDesktop();e.Handled=true;return;}
            if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.S)
            {SaveNamed(page!=3);e.Handled=true;return;}
            if(Keyboard.Modifiers==ModifierKeys.Control && !(Keyboard.FocusedElement is TextBox))
            {
                if(e.Key==Key.Z || e.Key==Key.Y){Travel(e.Key==Key.Y);e.Handled=true;}
                if(e.Key==Key.F){Navigate(1);if(searchBox!=null)searchBox.Focus();e.Handled=true;}

            }
        }
        void Notify(string text,bool warning=false)
        {
            if(notice==null)return;
            var t=U.Text(text,13,U.White,true);t.TextWrapping=TextWrapping.Wrap;
            notice.Background=U.C(warning?"#973849":"#282840");notice.Child=t;
            notice.Visibility=Visibility.Visible;noteTimer.Stop();noteTimer.Start();
        }
        void Error(string text)
        { MessageBox.Show(this,text,"Deskloom",MessageBoxButton.OK,MessageBoxImage.Warning); }
        bool Confirm(string text)
        { return MessageBox.Show(this,text,"Deskloom",MessageBoxButton.OKCancel,MessageBoxImage.Question)==MessageBoxResult.OK; }
    }
}
