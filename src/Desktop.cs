using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Deskloom
{
    public class Applied
    {
        public string Screen;
        public Layout Layout;
        public List<string> Known;
    }

    public class Backup
    {
        public int Display;
        public string Screen;
        public List<Applied> Previous;
        public Dictionary<string,Pixel> Before = new Dictionary<string,Pixel>();
        // Old v1.0 undo records only have Before (the changed subset).
        public Dictionary<string,Pixel> Original;
        public bool WasHidden;
    }

    public class Session
    {
        public List<Applied> Active = new List<Applied>();
        public Backup Undo;
        public bool Hidden;
        public static Session Load()
        {
            if (!File.Exists(Store.Session)) return new Session();
            Session value=Store.Load<Session>(Store.Session);
            Look.Require(value.Active!=null && value.Active.Count<=64);
            foreach (var a in value.Active) a.Layout.Validate();
            if(value.Undo!=null)
            {
                Look.Require(value.Undo.Before!=null && value.Undo.Previous!=null);
                foreach (var a in value.Undo.Previous) a.Layout.Validate();
            }
            return value;
        }
    }

    interface IPositioner : IDisposable
    {
        Catalog Snapshot {get;}
        void Move(Dictionary<string,Pixel> targets);
    }

    sealed class WindowsPositioner : IPositioner
    {
        readonly Shell shell;
        readonly Dictionary<string,Entry> entries;
        public Catalog Snapshot {get; private set;}
        public WindowsPositioner()
        {
            shell=new Shell();
            try
            {
                Snapshot=Catalog.Read(shell,false);
                entries=shell.Entries.ToDictionary(e=>Catalog.Key(e.Path));
            }
            catch { shell.Dispose(); throw; }
        }
        public void Move(Dictionary<string,Pixel> targets)
        {
            string[] keys=targets.Keys.ToArray();
            var batch=keys.Select(k=>entries[k]).ToArray();
            shell.Reposition(batch,keys.Select(k=>targets[k]).ToArray());
            // Explorer may process the shell call asynchronously or snap to a different grid.
            for(int attempt=0;attempt<5;attempt++)
            {
                if(attempt!=0) System.Threading.Thread.Sleep(65);
                if(keys.All(k=>shell.ReadPosition(entries[k]).Equals(targets[k]))) return;
            }
            throw new InvalidOperationException(Words.T("Explorer did not keep the requested positions. Check grid alignment or try turning off Align icons to grid.",
                "资源管理器未保留指定的坐标，请检查桌面网格对齐设置，或尝试关闭“将图标与网格对齐”。"));
        }
        public void Dispose(){ shell.Dispose(); }
    }

    sealed class Desktop
    {
        public Session State;
        public Func<IPositioner> Open = ()=>new WindowsPositioner();
        public readonly SaveLibrary Library;
        public Desktop(Session current,bool persist=true) {State=current;Library=new SaveLibrary(persist);}
        public void Save(Session next)
        {
            Store.Save(Store.Session,next);
            State=next;
        }
        static string T(string en,string zh){return Words.T(en,zh);}
        static void Ensure(bool value,string description)
        { if(!value) throw new InvalidOperationException(description); }
        static void CheckView(Catalog snapshot,int d,string signature)
        {
            Ensure(d>=0 && d<snapshot.Screens.Count && snapshot.Screens[d].Signature()==signature,
                T("The display or icon size changed. Restore the original display settings or refresh the preview.","显示器或图标大小已更改，请恢复显示设置或刷新预览。"));
            Ensure(!snapshot.AutoArrange,T("Right-click the desktop, open View and uncheck Auto arrange icons, then try again.","请右击桌面，在“查看”中取消勾选“自动排列图标”，然后重试。"));
            Ensure(!snapshot.IconsHidden,T("Turn on View → Show desktop icons, then try again.","请开启“查看 → 显示桌面图标”，然后重试。"));
        }
        public void Apply(Layout layout, MonitorGrid grid, Plan plan,bool restoring=false)
        {
            layout.Validate();
            Ensure(!plan.Overlap,T("Areas overlap. Move them apart or use Auto-fit.","区域重叠，请将其分开或使用自动布局。"));
            Ensure(plan.Overflow.Count==0,T("Some icons won't fit. Enlarge the area or use Auto-fit.","部分图标放不下，请扩大区域或使用自动布局。"));
            Ensure(plan.Positions.Values.Distinct().Count()==plan.Positions.Count,T("Duplicate icon positions.","图标坐标重复。"));
            int d=layout.Display;
            var before = plan.Assigned.Keys.ToDictionary(i=>i.Key,i=>i.Position);
            var targets = plan.Positions.Where(kv=>!kv.Value.Equals(kv.Key.Position)).ToDictionary(kv=>kv.Key.Key,kv=>kv.Value);
            using (var api=Open())
            {
                var now=api.Snapshot;
                if(targets.Count>0) CheckView(now,d,grid.Signature());
                Ensure(d<now.Screens.Count && now.Screens[d].Signature()==grid.Signature() &&
                    now.Items.Count(i=>i.Display==d)==before.Count &&
                    now.Items.Where(i=>i.Display==d).All(i=>before.ContainsKey(i.Key) && before[i.Key].Equals(i.Position)),
                    T("The desktop changed since the preview. Refresh before applying.","预览后桌面发生变化，请刷新后再应用。"));
                var current=State.Active.FirstOrDefault(a=>a.Layout.Display==d);
                var known=plan.Assigned.Keys.Where(i=>!plan.NewKeys.Contains(i.Key)).Select(i=>i.Key).OrderBy(k=>k,StringComparer.Ordinal).ToList();
                if(targets.Count==0 && !State.Hidden &&
                    ((current==null && layout.Areas.Count==0) || (current!=null && current.Screen==grid.Signature() &&
                        current.Known!=null && current.Known.SequenceEqual(known) &&
                        Store.Bytes(current.Layout).SequenceEqual(Store.Bytes(layout)))))return;
                Library.Original(now,State,d);
                Library.Add(SavePoint.Capture(now,State,d,restoring?"restore":"apply"));
                var pending=Store.Copy(State);
                var backup=new Backup { Display=d, Screen=grid.Signature(), Previous=Store.Copy(State.Active),
                    Before=targets.Keys.ToDictionary(key=>key,key=>before[key]),Original=before,WasHidden=State.Hidden };
                // Save recovery information before the first possible change to Explorer.
                pending.Undo=backup;
                var old=State;
                Save(pending);
                try
                {
                    if(targets.Count>0) api.Move(targets);
                    var next=Store.Copy(pending);
                    next.Active.RemoveAll(a=>a.Layout.Display==d);
                    if(layout.Areas.Count>0) next.Active.Add(new Applied {Screen=backup.Screen,Layout=Store.Copy(layout),Known=known});
                    next.Hidden=false;
                    Save(next);
                }
                catch(Exception failure)
                {
                    try
                    {
                        if(backup.Before.Count>0) api.Move(backup.Before);
                        Save(old);
                    }
                    catch(Exception)
                    {
                        throw new InvalidOperationException(T("Undo is available. Windows could not confirm a full rollback. ","Windows 无法确认已完全还原，请使用“撤销桌面更改”。 ")+failure.Message);
                    }
                    throw new InvalidOperationException(T("Original positions restored. ","已恢复原始位置。 ")+failure.Message);
                }
            }
        }
        public int Undo(int side=0)
        {
            Backup backup=State.Undo;
            if(backup==null) return 0;
            int missing=0;
            using(var api=Open())
            {
                int d=backup.Display;
                var now=api.Snapshot;
                Ensure(d>=0 && d<now.Screens.Count && now.Screens[d].Signature()==backup.Screen,
                    T("Restore the original display settings before using Undo.","请先恢复原显示设置。"));
                var items=now.Items.Where(i=>i.Display==d).ToList();
                var grid=now.Screens[d];
                var layout=SavePoint.ActiveLayout(backup.Previous,d,backup.Screen);
                var previous=new SavePoint{Kind="undo",Layout=layout,Screen=backup.Screen,
                    Positions=backup.Original??new Dictionary<string,Pixel>(backup.Before)};
                if(backup.Original==null)
                {
                    // Backward compatibility. Keep unmoved v1.0 icons unless they occupy a target.
                    foreach(var i in items.Where(k=>!backup.Before.ContainsKey(k.Key)))
                        if(!backup.Before.Values.Any(p=>grid.Crowded(p,i.Position)))previous.Positions[i.Key]=i.Position;
                }
                var restore=new Restoration(previous,grid,items,side);
                Ensure(restore.Ready,restore.Error);
                missing=restore.Missing;
                var moved=restore.Preview.Positions.Where(k=>!k.Value.Equals(k.Key.Position)).ToList();
                var targets=moved.ToDictionary(k=>k.Key.Key,k=>k.Value);
                var rollback=moved.ToDictionary(k=>k.Key.Key,k=>k.Key.Position);
                if(targets.Count>0)CheckView(now,d,backup.Screen);
                Library.Original(now,State,d);
                Library.Add(SavePoint.Capture(now,State,d,"undo"));
                var next=Store.Copy(State);
                next.Active=backup.Previous;next.Hidden=backup.WasHidden;next.Undo=null;
                try
                {
                    if(targets.Count>0)api.Move(targets);
                    Save(next);
                }
                catch(Exception failure)
                {
                    try {if(targets.Count>0)api.Move(rollback);}
                    catch {throw new InvalidOperationException(T("Use the Before Undo save to recover. ","请使用撤销前的存档恢复。 ")+failure.Message);}
                    throw;
                }
            }
            return missing;
        }
    }
}
