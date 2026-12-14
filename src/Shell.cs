using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Deskloom
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Pixel
    {
        public int X, Y;
        public Pixel(int x, int y) { X = x; Y = y; }
        public Pixel Offset(int x, int y) { return new Pixel(X+x, Y+y); }
        public override string ToString() { return X + "," + Y; }
    }

    // COM method order follows ExDisp.idl and ShObjIdl_core.idl. Unused slots are placeholders.
    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface IShellWindows
    {
        void Count(); void Item(); void NewEnum(); void Register(); void RegisterPending();
        void Revoke(); void OnNavigate(); void OnActivated();
        [PreserveSig] int FindWindowSW([In, MarshalAs(UnmanagedType.Struct)] ref object location,
            [In, MarshalAs(UnmanagedType.Struct)] ref object root, int kind, out int hwnd, int flags,
            [MarshalAs(UnmanagedType.IDispatch)] out object dispatch);
    }

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IServiceProvider
    {
        [PreserveSig] int QueryService(ref Guid service, ref Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out IShellBrowser browser);
    }

    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellBrowser
    {
        void GetWindow(); void ContextSensitiveHelp(); void InsertMenusSB(); void SetMenuSB();
        void RemoveMenusSB(); void SetStatusTextSB(); void EnableModelessSB(); void TranslateAcceleratorSB();
        void BrowseObject(); void GetViewStateStream(); void GetControlWindow(); void SendControlMsg();
        [PreserveSig] int QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object view);
    }

    [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellView { [PreserveSig] int GetWindow(out IntPtr hwnd); }

    [ComImport, Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFolderView2
    {
        void GetCurrentViewMode(); void SetCurrentViewMode(); void GetFolder();
        [PreserveSig] int Item(int index, out IntPtr child);
        [PreserveSig] int ItemCount(uint which, out int count);
        void Items(); void GetSelectionMarkedItem(); void GetFocusedItem();
        [PreserveSig] int GetItemPosition(IntPtr child, out Pixel point);
        [PreserveSig] int GetSpacing(ref Pixel spacing);
        [PreserveSig] int GetDefaultSpacing(out Pixel spacing);
        [PreserveSig] int GetAutoArrange();
        void SelectItem();
        [PreserveSig] int SelectAndPositionItems(uint count,
            [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex=0)] IntPtr[] children,
            [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex=0)] Pixel[] points, uint flags);
        void SetGroupBy(); void GetGroupBy(); void SetViewProperty(); void GetViewProperty();
        void SetTileViewProperties(); void SetExtendedTileViewProperties(); void SetText();
        void SetCurrentFolderFlags();
        [PreserveSig] int GetCurrentFolderFlags(out uint flags);
        void GetSortColumnCount(); void SetSortColumns(); void GetSortColumns(); void GetItem();
        void GetVisibleItem(); void GetSelectedItem(); void GetSelection(); void GetSelectionState();
        void InvokeVerbOnSelection(); void SetViewModeAndIconSize();
        [PreserveSig] int GetViewModeAndIconSize(out int mode, out int iconSize);
    }

    sealed class Entry
    {
        public IntPtr Pidl;
        public string Path, Label;
        public Pixel Position;
    }

    // One short-lived session per scan or apply. Never keep shell-owned identities across refreshes.
    sealed class Shell : IDisposable
    {
        [DllImport("shell32.dll")] static extern int SHGetNameFromIDList(IntPtr pidl, uint form, out IntPtr name);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd, ref Pixel point);
        IShellWindows windows;
        object desktop, view;
        IShellBrowser browser;
        IFolderView2 folder;
        public readonly List<Entry> Entries = new List<Entry>();
        public Pixel Origin, Spacing;
        public bool AutoArrange, Snap, IconsHidden;
        public int IconSize;
        public IntPtr ViewWindow;

        static void Check(int hr)
        {
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
            if (hr != 0) throw new InvalidOperationException("Explorer desktop unavailable.");
        }
        static string Name(IntPtr ptr, uint form)
        {
            IntPtr p;
            if (SHGetNameFromIDList(ptr, form, out p) != 0 || p == IntPtr.Zero) return "";
            try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); }
        }
        public Shell()
        {
            try
            {
                windows = (IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
                object loc = 0, root = null;
                int hwnd;
                Check(windows.FindWindowSW(ref loc, ref root, 8, out hwnd, 1, out desktop));
                Guid service = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
                Guid iid = typeof(IShellBrowser).GUID;
                Check(((IServiceProvider)desktop).QueryService(ref service, ref iid, out browser));
                Check(browser.QueryActiveShellView(out view));
                folder = (IFolderView2)view;
                Check(((IShellView)view).GetWindow(out ViewWindow));
                IntPtr list = FindWindowEx(ViewWindow, IntPtr.Zero, "SysListView32", null);
                if (!ClientToScreen(list == IntPtr.Zero ? ViewWindow : list, ref Origin))
                    throw new InvalidOperationException("Desktop origin unavailable.");
                if (folder.GetSpacing(ref Spacing) != 0 || Spacing.X < 16 || Spacing.Y < 16)
                    Check(folder.GetDefaultSpacing(out Spacing));
                int mode;
                if (folder.GetViewModeAndIconSize(out mode, out IconSize) != 0) IconSize = 48;
                uint flags;
                Check(folder.GetCurrentFolderFlags(out flags));
                int auto = folder.GetAutoArrange();
                if (auto < 0) Check(auto);
                AutoArrange = auto == 0 || (flags & 1) != 0;
                Snap = (flags & 4) != 0;
                IconsHidden = (flags & 0x1000) != 0;
                int count;
                Check(folder.ItemCount(2, out count));
                for (int i=0; i<count; i++)
                {
                    Entry e = new Entry();
                    Check(folder.Item(i, out e.Pidl));
                    Entries.Add(e);
                    if (e.Pidl == IntPtr.Zero) throw new InvalidOperationException("Invalid shell item.");
                    e.Path = Name(e.Pidl, 0x80028000); // SIGDN_DESKTOPABSOLUTEPARSING
                    e.Label = Name(e.Pidl, 0);
                    if (String.IsNullOrWhiteSpace(e.Path)) e.Path = e.Label;
                    if (String.IsNullOrWhiteSpace(e.Label)) e.Label = e.Path;
                    if (String.IsNullOrWhiteSpace(e.Path)) throw new InvalidOperationException("Unnamed shell item.");
                    e.Position = ReadPosition(e);
                }
            }
            catch { Dispose(); throw; }
        }

        public Pixel ReadPosition(Entry e)
        {
            Pixel point;
            Check(folder.GetItemPosition(e.Pidl, out point));
            return point.Offset(Origin.X, Origin.Y);
        }
        public void Reposition(Entry[] entries, Pixel[] points)
        {
            if (AutoArrange || IconsHidden || entries.Length != points.Length)
                throw new InvalidOperationException("Cannot position icons in the current view.");
            if (entries.Length == 0) return;
            // SVSI_POSITIONITEM | SVSI_NOTAKEFOCUS. No file operations or Explorer preference writes.
            Check(folder.SelectAndPositionItems((uint)entries.Length, entries.Select(e=>e.Pidl).ToArray(),
                points.Select(p=>p.Offset(-Origin.X,-Origin.Y)).ToArray(), 0x40000080));
        }
        public void Dispose()
        {
            foreach (Entry e in Entries) if (e.Pidl != IntPtr.Zero) Marshal.FreeCoTaskMem(e.Pidl);
            Entries.Clear();
            folder = null;
            foreach (object rcw in new object[] {view, browser, desktop, windows})
                if (rcw != null && Marshal.IsComObject(rcw)) Marshal.ReleaseComObject(rcw);
            view = desktop = null;
            windows = null;
            browser = null;
        }
    }
}
