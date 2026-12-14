using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Deskloom
{
    sealed class OverlayManager : IDisposable
    {
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr h,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr h,int index,int style);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint direction);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int mode);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder text,int max);
        delegate bool EnumProc(IntPtr h,IntPtr arg);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback,IntPtr arg);
        readonly Dictionary<IntPtr,Window> windows=new Dictionary<IntPtr,Window>();
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.4)};
        public OverlayManager() { timer.Tick+=delegate{Anchor();}; }
        static IntPtr Host()
        {
            IntPtr found=IntPtr.Zero;
            EnumWindows(delegate(IntPtr h,IntPtr data){
                var cls=new StringBuilder(64); GetClassName(h,cls,64);
                if((cls.ToString()=="Progman" || cls.ToString()=="WorkerW") &&
                    FindWindowEx(h,IntPtr.Zero,"SHELLDLL_DefView",null)!=IntPtr.Zero && IsWindowVisible(h))
                {found=h;return false;} return true;
            },IntPtr.Zero);
            return found;
        }
        internal static IntPtr VisibleAbove(IntPtr h)
        {
            // Windows keeps a hidden WorkerW immediately in front of Progman on some desktops.
            for(int i=0;i<4096;i++)
            {
                h=GetWindow(h,3);
                if(h==IntPtr.Zero || IsWindowVisible(h)) return h;
            }
            return IntPtr.Zero;
        }
        // Keep the layered windows immediately above the desktop, below application windows.
        void Anchor()
        {
            IntPtr host=Host();
            if(host==IntPtr.Zero)
            {
                foreach(var h in windows.Keys) ShowWindow(h,0);
                return;
            }
            IntPtr prev=VisibleAbove(host);
            int anchored=0;
            while(windows.ContainsKey(prev))
            {anchored++;prev=VisibleAbove(prev);}
            foreach(var h in windows.Keys)
            {
                if(IsIconic(h)||!IsWindowVisible(h)) {ShowWindow(h,4);anchored=0;}
                if(anchored!=windows.Count) SetWindowPos(h,prev,0,0,0,0,0x0013|0x0200);
            }
        }
        public static Window Surface(MonitorGrid screen,Board board,bool live)
        {
            double s=Catalog.SystemScale();
            var w=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Background=Brushes.Transparent,
                AllowsTransparency=true,ShowActivated=!live,ShowInTaskbar=false,Topmost=!live,
                WindowStartupLocation=WindowStartupLocation.Manual,Left=screen.Left/s,Top=screen.Top/s,
                Width=screen.Width/s,Height=screen.Height/s,Content=board,Title="Deskloom"};
            w.SourceInitialized+=delegate
            {
                IntPtr handle=new WindowInteropHelper(w).Handle;
                if(live)
                {
                    // WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE
                    SetStyle(handle,-20,GetStyle(handle,-20)|0x080000A0);
                    HwndSource.FromHwnd(handle).AddHook(ClickThrough);
                }
                SetWindowPos(handle,IntPtr.Zero,screen.Left,screen.Top,screen.Width,screen.Height,0x14);
            };
            return w;
        }
        static IntPtr ClickThrough(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled)
        {
            if(msg==0x84){handled=true;return new IntPtr(-1);} // HTTRANSPARENT
            return IntPtr.Zero;
        }
        public void Display(Session state,Catalog catalog)
        {
            Clear();
            if(state.Hidden || catalog==null) return;
            foreach(var active in state.Active)
            {
                int d=active.Layout.Display;
                if(d>=catalog.Screens.Count || active.Screen!=catalog.Screens[d].Signature())continue;
                var screen=catalog.Screens[d];
                var layer=new Board{Layout=active.Layout,Screen=screen,Live=true,
                    LivePositions=catalog.Items.Where(i=>i.Display==d).Select(i=>i.Position).ToArray()};
                var w=Surface(screen,layer,true);
                w.Show();
                windows.Add(new WindowInteropHelper(w).Handle,w);
            }
            if(windows.Count>0){Anchor();timer.Start();}
        }
        public void Clear()
        {
            timer.Stop();
            foreach(var w in windows.Values) w.Close();
            windows.Clear();
        }
        public void Dispose(){ Clear(); }
    }
}
