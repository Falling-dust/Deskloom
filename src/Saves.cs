using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;

namespace Deskloom
{
    // A save contains only shell identity hashes, coordinates, and the applied area's definition.
    // It never captures or restores files themselves.
    public sealed class SavePoint
    {
        public string Id=Guid.NewGuid().ToString("N"),Name="",Kind,Screen;
        public long Utc=DateTime.UtcNow.Ticks;
        public Layout Layout;
        public Dictionary<string,Pixel> Positions;
        internal int Display {get{return Layout.Display;}}
        internal string Title()
        {
            if(!String.IsNullOrWhiteSpace(Name))return Name;
            if(Kind=="original")return Words.T("Original desktop","初始桌面");
            if(Kind=="undo")return Words.T("Before Undo","撤销前");
            if(Kind=="restore")return Words.T("Before restore","恢复前");
            return Words.T("Before Apply","应用前");
        }
        internal void Validate()
        {
            Guid id;
            Look.Require(Guid.TryParseExact(Id,"N",out id) && new[]{"original","apply","undo","restore","manual","draft"}.Contains(Kind));
            Look.Require(Utc>0 && Utc<DateTime.MaxValue.Ticks-TimeSpan.TicksPerDay && !String.IsNullOrEmpty(Screen) && Layout!=null);
            Look.Require(Name!=null && Name.Length<=64 && !Name.Any(Char.IsControl) && Positions!=null && Positions.Count<=10000);
            Look.Require(Positions.Keys.All(k=>k.Length>0 && k.Length<=128));
            Layout.Validate();
        }
        internal static Layout ActiveLayout(IEnumerable<Applied> active,int d,string signature)
        {
            var current=active.FirstOrDefault(a=>a.Layout.Display==d && a.Screen==signature);
            return current==null?Layout.Create(d,"custom"):Store.Copy(current.Layout);
        }
        internal static SavePoint Capture(Catalog catalog,Session state,int d,string kind,string name="")
        {
            string signature=catalog.Screens[d].Signature();
            return new SavePoint{Kind=kind,Name=name,Screen=signature,Layout=ActiveLayout(state.Active,d,signature),
                Positions=catalog.Items.Where(i=>i.Display==d).ToDictionary(i=>i.Key,i=>i.Position)};
        }
        internal static SavePoint Draft(Layout layout,MonitorGrid grid,Plan preview,string name)
        {
            if(preview.Overlap || preview.Overflow.Count>0)
                throw new InvalidOperationException(Words.T("Resolve overlaps and overflow before saving a preview.","请先处理区域重叠或空间不足问题。"));
            return new SavePoint{Kind="draft",Name=name,Screen=grid.Signature(),Layout=Store.Copy(layout),
                Positions=preview.Assigned.Keys.ToDictionary(i=>i.Key,i=>preview.Positions.ContainsKey(i)?preview.Positions[i]:i.Position)};
        }
    }

    sealed class SaveLibrary
    {
        readonly bool persist;
        readonly string directory;
        List<SavePoint> cache;
        public int Unreadable{get;private set;}
        public SaveLibrary(bool writeFiles=true)
        {
            persist=writeFiles;directory=Path.Combine(Store.Root,"Saves");
        }
        string FileFor(SavePoint s){return Path.Combine(directory,s.Id+".json");}
        public IEnumerable<SavePoint> All
        {
            get
            {
                if(cache!=null)return cache;
                var entries=new List<SavePoint>();
                if(persist && Directory.Exists(directory))
                foreach(string file in Directory.GetFiles(directory,"*.json"))
                {
                    try
                    {
                        SavePoint s=Store.Load<SavePoint>(file);s.Validate();
                        Look.Require(String.Equals(Path.GetFileNameWithoutExtension(file),s.Id,StringComparison.OrdinalIgnoreCase));
                        entries.Add(s);
                    }
                    catch(Exception){Unreadable++;}
                }
                cache=entries;
                return cache;
            }
        }
        public void Add(SavePoint s)
        {
            s.Validate(); 
            if(All.Any(p=>p.Id==s.Id))throw new InvalidDataException("Duplicate save.");
            if(persist)Store.Save(FileFor(s),s);
            cache.Add(s);
        }
        public void Original(Catalog catalog,Session state,int display)
        {
            if(!All.Any(p=>p.Kind=="original" && p.Display==display && p.Screen==catalog.Screens[display].Signature()))
                Add(SavePoint.Capture(catalog,state,display,"original"));
        }
        public void Rename(SavePoint s,string name)
        {
            Look.Require(All.Contains(s));
            string old=s.Name;
            try {s.Name=name;s.Validate();if(persist)Store.Save(FileFor(s),s);}
            catch {s.Name=old;throw;}
        }
        public void Delete(SavePoint s)
        {
            Look.Require(All.Contains(s) && s.Kind!="original");
            s.Validate();
            if(persist)File.Delete(FileFor(s));
            cache.Remove(s);
        }
    }

    sealed class Restoration
    {
        public readonly Plan Preview=new Plan();
        public HashSet<string> Added {get{return Preview.NewKeys;}}
        public int Missing;
        public string Error;
        public bool Ready {get{return Error==null && Preview.Overflow.Count==0;}}
        static bool InGroup(MonitorGrid grid,Layout layout,Pixel pos)
        {
            var center=grid.Center(pos);
            Point text=new Point(center.X,(pos.Y-grid.Top+grid.StepY*.76)/grid.Height);
            return layout.Areas.Any(a=>Boundaries.Contains(a,center) || Boundaries.Contains(a,text));
        }
        public static Plan PreviewLayout(Layout layout,MonitorGrid grid,IEnumerable<DesktopItem> items,Session state,Preferences prefs)
        {
            var active=state.Active.FirstOrDefault(a=>a.Layout.Display==layout.Display && a.Screen==grid.Signature()
                && a.Layout.Key()==layout.Key());
            if(prefs.GroupAdditions || active==null || active.Known==null)return new Plan(layout,grid,items);
            var known=new HashSet<string>(active.Known);
            var extra=items.Where(i=>!known.Contains(i.Key) && !layout.Pins.ContainsKey(i.Key) && layout.Rule(i)==null).ToList();
            var plan=new Plan(layout,grid,items.Except(extra));
            if(extra.Count==0)return plan;
            foreach(var i in extra){plan.Assigned[i]=null;plan.NewKeys.Add(i.Key);}
            var taken=plan.Positions.Values.Concat(plan.Unassigned.Select(i=>i.Position)).ToList();
            PlaceNew(plan,extra,taken,grid,layout,prefs.NewFiles);
            return plan;
        }

        public Restoration(SavePoint saved,MonitorGrid grid,IEnumerable<DesktopItem> items,int side)
        {
            if(saved.Screen!=grid.Signature())
            {
                Error=Words.T("Restore the original screen resolution and icon size to use this save.","请还原保存时的屏幕分辨率和图标大小。");
                return;
            }
            var taken=new List<Pixel>();
            var extra=new List<DesktopItem>();
            foreach(Area a in saved.Layout.Areas)Preview.Groups[a]=new List<DesktopItem>();
            foreach(DesktopItem icon in items.Where(i=>i.Display==saved.Display))
            {
                Pixel pos;
                // No reclassification here. Current rules must never shift an old coordinate.
                Preview.Assigned[icon]=null;
                if(!saved.Positions.TryGetValue(icon.Key,out pos)){extra.Add(icon);Added.Add(icon.Key);continue;}
                if(!grid.Visible(pos) || taken.Contains(pos))
                {
                    Error=Words.T("The saved coordinates overlap or fall outside this work area.","保存的坐标重复或已超出当前工作区。");
                    return;
                }
                Preview.Positions.Add(icon,pos);taken.Add(pos);
            }
            Missing=saved.Positions.Count-Preview.Positions.Count;
            PlaceNew(Preview,extra,taken,grid,saved.Layout,side);
            if(Preview.Overflow.Count>0)Error=Words.T("No free grid space for the new items. Restore is paused to prevent overlap.",
                "桌面网格没有足够空位放置新增项目，已暂停恢复以防止重叠。");
        }
        static void PlaceNew(Plan plan,List<DesktopItem> extra,List<Pixel> taken,MonitorGrid grid,Layout layout,int side)
        {
            if(extra.Count==0)return;
            // Prefer unused space between groups. Grow a central cluster or fill
            // side columns from the top, keeping all existing cells untouched.
            var available=grid.Cells().Where(p=>!taken.Any(q=>grid.Crowded(p,q)))
                .OrderBy(p=>InGroup(grid,layout,p))
                .ThenBy(p=>side==0 ? (grid.Center(p)-new Point(.5,.5)).LengthSquared : side==1 ? -p.X : p.X)
                .ThenBy(p=>p.Y).ThenBy(p=>p.X).ToList();
            int next=0;
            foreach(var i in extra.OrderBy(i=>i.Key,StringComparer.Ordinal))
            {
                if(next<available.Count)plan.Positions[i]=available[next++];
                else plan.Overflow.Add(i);
            }
        }
    }
}
