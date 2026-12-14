using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Deskloom
{
    static partial class Tests
    {
        static void SaveTests()
        {
            var oldRoot=Store.Root;
            Store.Root=Path.Combine(Store.Root,"history-"+Guid.NewGuid().ToString("N"));
            var data=Samples();var screen=data.Screens[0];
            var api=new Stub{Snapshot=data};
            var desktop=new Desktop(new Session()){Open=()=>api};
            desktop.Library.Original(data,desktop.State,0);
            desktop.Library.Original(data,desktop.State,0);
            var original=desktop.Library.All.Single();
            Ok(original.Kind=="original" && original.Positions.Count==data.Items.Count,"protected baseline");
            Reject(()=>desktop.Library.Delete(original),"protected baseline deletion");
            var layout=Layout.Create(0,"purpose");
            var plan=new Plan(layout,screen,data.Items);
            var draft=SavePoint.Draft(layout,screen,plan,"Draft");
            desktop.Library.Add(draft);desktop.Apply(layout,screen,plan);
            var manual=SavePoint.Capture(data,desktop.State,0,"manual","Name");
            desktop.Library.Add(manual);
            desktop.Library.Rename(manual,"Research");
            var second=Layout.Create(0,"color");
            desktop.Apply(second,screen,new Plan(second,screen,data.Items));
            desktop=new Desktop(Session.Load()){Open=()=>api};
            Ok(desktop.Library.All.Count(a=>a.Kind=="apply")==2,"multiple automatic save slots across restarts");
            Ok(desktop.Library.All.Single(a=>a.Kind=="manual").Name=="Research","manual save retained");
            var saved=desktop.Library.All.Single(a=>a.Kind=="original");
            Ok(desktop.State.Active.Single().Known.Count==data.Items.Count,"remember all known desktop items");
            var newFile=new DesktopItem{Key="fresh",Label="Fresh",Position=new Pixel(14,2),Type="docs",Ext=".docx",Hue="blue",Purpose="work"};
            data.Items.Add(newFile);
            var preferences=new Preferences{NewFiles=1};
            var extended=Restoration.PreviewLayout(second,screen,data.Items,desktop.State,preferences);
            Ok(extended.NewKeys.Contains("fresh") && extended.Positions[newFile].X>screen.Width-2*screen.StepX,"new file in free side column");
            Ok(extended.Positions.Where(kv=>kv.Key!=newFile).All(kv=>kv.Key.Position.Equals(kv.Value)),"new file does not reorder applied groups");
            var through=Store.Copy(second);through.Pins[newFile.Key]=through.Areas[0].Id;
            var explicitPin=Restoration.PreviewLayout(through,screen,data.Items,desktop.State,preferences);
            Ok(!explicitPin.NewKeys.Contains("fresh") && explicitPin.Assigned[newFile]==through.Areas[0],"pin overrides new placement");
            through.Pins.Clear();through.Areas[1].Match=".docx";
            Ok(Restoration.PreviewLayout(through,screen,data.Items,desktop.State,preferences).Assigned[newFile]==through.Areas[1],"keyword overrides new placement");
            preferences.GroupAdditions=true;
            Ok(Restoration.PreviewLayout(second,screen,data.Items,desktop.State,preferences).Assigned[newFile]==second.Areas[3],"opt in to auto grouping new files");
            data.Items.Remove(newFile);
            var removed=data.Items.Last();data.Items.Remove(removed);
            var extra=new DesktopItem{Key="new-icon",Position=original.Positions.First().Value};
            data.Items.Add(extra);
            foreach(int side in new[]{0,1,2})
            {
                var restore=new Restoration(saved,screen,data.Items,side);
                Ok(restore.Ready && restore.Added.Count==1 && restore.Missing==1,"new and missing");
                Pixel pos=restore.Preview.Positions[extra];
                Ok(side==0 ? Math.Abs(pos.X-screen.Width/2)<screen.StepX : side==1 ? pos.X>screen.Width-2*screen.StepX : pos.X<5*screen.StepX,"empty column");
                Ok(restore.Preview.Positions.Values.Distinct().Count()==data.Items.Count,"no collision");
            }
            var restoration=new Restoration(saved,screen,data.Items,1);
            desktop.Apply(saved.Layout,screen,restoration.Preview,true);
            Ok(desktop.Library.All.Any(p=>p.Kind=="restore"),"pre-restore snapshot");
            Ok(data.Items.Where(i=>i!=extra).All(i=>i.Position.Equals(saved.Positions[i.Key])),"every saved coordinate restored");
            Ok(desktop.State.Active.Count==0,"removed applied boundaries");
            var draftPreview=new Restoration(draft,screen,data.Items,0);
            desktop.Apply(draft.Layout,screen,draftPreview.Preview,true);
            Ok(data.Items.Where(i=>i!=extra).All(i=>i.Position.Equals(draft.Positions[i.Key])) && desktop.State.Active.Single().Layout.Areas.Count==6,"restored placements and boundaries");
            desktop.Undo();
            Ok(desktop.Library.All.Any(p=>p.Kind=="undo"),"undo memory");
            var small=DefaultGrid();small.Width=76;small.Height=101;
            Ok(!new Restoration(saved,small,data.Items,0).Ready,"mismatched screen rejected");
            var full=new SavePoint{Screen=small.Signature(),Layout=Layout.Create(0,"custom"),Positions=new Dictionary<string,Pixel>()};
            full.Positions.Add(data.Items[0].Key,new Pixel(14,2));
            Ok(!new Restoration(full,small,data.Items.Take(2),0).Ready,"full screen fails safely");
            var corrupt=Path.Combine(Store.Root,"Saves","bad.json");
            File.WriteAllText(corrupt,"{");
            var reload=new SaveLibrary();Ok(reload.All.Any() && reload.Unreadable==1,"skip corrupt snapshot");
            reload.Delete(reload.All.Single(a=>a.Kind=="manual"));
            Ok(!new SaveLibrary().All.Any(a=>a.Kind=="manual"),"delete single save");
            Store.Root=oldRoot;
        }

        static void GroupTests()
        {
            var data=Samples();var screen=data.Screens[0];
            var legacy=Store.Parse<Preferences>(System.Text.Encoding.UTF8.GetBytes("{\"Version\":1,\"Mode\":\"custom\",\"Language\":\"en\",\"Wallpaper\":false,\"Layouts\":[]}"));
            legacy.Validate();Ok(legacy.Version==2 && legacy.Presets.Count==0,"read version 1");
            legacy.AddPreset("Study",null,0);string first=legacy.Mode;
            var area=new Area{X=.02,Y=.02,W=.4,H=.4,Name="Projects",TypeRule="docs",PurposeRule="code",ColorRule="purple"};
            legacy.Get(0).Areas.Add(area);
            Ok(legacy.Get(0).Assign(new DesktopItem{Key="test",Purpose="code"})==area && legacy.Get(0).Assign(new DesktopItem{Key="test",Type="docs"})==area &&
                legacy.Get(0).Assign(new DesktopItem{Key="test",Hue="purple"})==area,"rules combine");
            legacy.AddPreset("Reading",legacy.Get(0),0);
            var second=legacy.Get(0);second.Areas.First().Name="Reading group";
            Ok(second.Key()!=first && area.Name=="Projects","independent copies");
            Reject(()=>legacy.AddPreset("study",null,0),"duplicate group");
            legacy.AddPreset("Leisure",null,0);
            legacy.Mode=first;
            Ok(legacy.Get(0).Areas.Single().Name=="Projects" && legacy.Get(1).Areas.Count==0,"sets per display");
            legacy.Validate();
            Store.Save(Store.Settings,legacy);
            var read=Store.Read(Store.Settings);
            Ok(read.Presets.Count==3 && read.Title(first)=="Study" && read.Get(0).Areas.Single().TypeRule=="docs","multiple exported groups");
            read.RemovePreset(first);read.Validate();Ok(read.Mode=="custom" && read.Layouts.All(a=>a.Key()!=first),"remove set");
            var l=Layout.Create(0,"purpose");
            var p=new Plan(l,screen,data.Items);
            var path=new List<Point>{new Point(0,0),new Point(300,0),new Point(300,100),new Point(130,100),
                new Point(130,300),new Point(0,300),new Point(0,0)};
            var trace=Boundaries.TraceArea(Boundaries.Simplify(path,1),new Size(1920,1040));
            Ok(trace.Trace.Count==6 && Boundaries.Contains(trace,new Point(50.0/1920,200.0/1040)) &&
                !Boundaries.Contains(trace,new Point(220.0/1920,250.0/1040)),"concave cutout retained");
            var inset=Store.Copy(trace);inset.X=.075;inset.Y=.115;inset.W=.04;inset.H=.09;
            Ok(!Boundaries.Intersects(trace,inset),"nested bounds without overlapping contours");
            inset.X=.005;Ok(Boundaries.Intersects(trace,inset),"intersecting contours");
            foreach(int shape in new[]{0,1,2})
            {
                Geometry outline=Board.Shape(new Rect(0,0,500,220),shape,20);
                bool vertical;
                Point tag=Boundaries.Nearest(outline,new Point(498,112),out vertical);
                Ok(vertical && tag.X==500 && Math.Abs(tag.Y-112)<.01,"right edge projection");
                tag=Boundaries.Nearest(outline,new Point(204,237),out vertical);
                Ok(!vertical && tag.Y==220,"bottom projection");
            }
            l.Areas.Add(trace);
            var inside=p.Positions.First(k=>Boundaries.Contains(trace,screen.Center(k.Value)));
            l.Pins[inside.Key.Key]=trace.Id;
            trace.Places.Add(inside.Key.Key,Mark.Relative(screen.Center(inside.Value),trace.Bounds()));
            l.AutoFit=false;
            var over=new Plan(l,screen,data.Items);
            Ok(!over.Overlap && over.Positions[inside.Key].Equals(inside.Value),"lasso over an automatic area");
            Ok(over.Positions.Values.Count==over.Positions.Values.Distinct().Count(),"cutout not double-booked");
            var bad=Store.Copy(l);bad.Areas.Last().Trace[0].X=Double.NaN;Reject(bad.Validate,"malformed trace");
            bad=Store.Copy(l);bad.Areas[0].Tag=new Mark(2,0);Reject(bad.Validate,"bad tag");
        }

        static void InteractionTests()
        {
            var data=Samples();var grid=data.Screens[0];
            var initial=new Plan(Layout.Create(0,"purpose"),grid,data.Items);
            foreach(var k in initial.Positions)k.Key.Position=k.Value;
            var editor=new Editor(data);
            editor.prefs.AddPreset("Work",null,0);editor.prefs.AddPreset("Personal",null,0);editor.prefs.AddPreset("Studio",null,0);
            editor.Rebuild();
            Render(editor,"sets",1340,838,0);
            var board=editor.board;
            var path=new Point[]{
                new Point(64,101),new Point(81,71),new Point(119,55),new Point(292,54),new Point(321,69),new Point(335,105),
                new Point(333,171),new Point(322,201),new Point(291,222),new Point(227,226),new Point(191,248),new Point(177,282),
                new Point(175,384),new Point(160,409),new Point(124,420),new Point(82,412),new Point(59,380),new Point(55,158),new Point(64,101)};
            Action<Point[]> loop=coords=>{
                var points=coords.Select(k=>new Point(k.X*board.ActualWidth/grid.Width,k.Y*board.ActualHeight/grid.Height)).ToList();
                board.Drawing=board.Lasso=true;board.StartDrag(points[0]);
                foreach(var v in points.Skip(1))board.MoveDrag(v);
                board.EndDrag();
            };
            loop(path);
            var traced=editor.layout.Areas.Single();
            Ok(traced.Traced && traced.Places.Count==3 && editor.plan.Moves==0,"trace selects exact three icons and preserves coordinates");
            traced.Name="Focus";
            loop(new Point[]{new Point(391,84),new Point(433,58),new Point(549,48),new Point(597,63),new Point(621,83),
                new Point(637,128),new Point(627,199),new Point(643,333),new Point(628,388),new Point(591,420),new Point(298,427),
                new Point(242,417),new Point(214,391),new Point(206,329),new Point(226,288),new Point(259,266),new Point(310,255),
                new Point(352,232),new Point(374,183),new Point(377,119),new Point(391,84)});
            editor.selected.Name="Research";
            editor.selected.Style.Color="#71DECA";
            Ok(editor.layout.Areas.Count==2 && !editor.plan.Overlap && editor.plan.Moves==0,"second lasso");
            editor.selected.Tag=new Mark(.7,1);
            loop(new Point[]{new Point(682,121),new Point(706,77),new Point(798,60),new Point(950,71),new Point(1116,56),
                new Point(1196,64),new Point(1237,93),new Point(1246,153),new Point(1229,201),new Point(1186,218),
                new Point(1050,212),new Point(994,222),new Point(956,255),new Point(939,332),new Point(923,386),
                new Point(893,410),new Point(788,429),new Point(717,411),new Point(683,365),new Point(677,239),new Point(682,121)});
            editor.selected.Name="Design";
            editor.selected.Tag=new Mark(.75,0);
            loop(new Point[]{new Point(1283,87),new Point(1323,61),new Point(1768,57),new Point(1820,69),new Point(1851,111),
                new Point(1847,176),new Point(1819,207),new Point(1774,223),new Point(1627,241),new Point(1583,272),
                new Point(1549,361),new Point(1506,405),new Point(1428,429),new Point(1337,418),new Point(1278,372),
                new Point(1267,227),new Point(1278,111),new Point(1283,87)});
            editor.selected.Name="Social";
            editor.selected.Tag=new Mark(1,.26);
            loop(new Point[]{new Point(686,613),new Point(717,573),new Point(777,555),new Point(1095,557),new Point(1185,567),
                new Point(1225,588),new Point(1244,639),new Point(1221,690),new Point(1159,718),new Point(745,715),
                new Point(692,684),new Point(676,646),new Point(686,613)});
            editor.selected.Name="Music";
            editor.selected.Tag=new Mark(.54,1);
            Ok(!editor.plan.Overlap && editor.plan.Moves==0,"multiple non-overlapping traces");
            editor.selected=traced;editor.Rebuild();
            Render(editor,"lasso",1340,838,0);
            var tags=(Dictionary<Area,Rect>)typeof(Board).GetField("tags",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(editor.board);
            var tag=tags[traced];
            Rect original=traced.Bounds();
            editor.board.StartDrag(new Point(tag.X+tag.Width*.5,tag.Y+tag.Height*.5));
            editor.board.MoveDrag(new Point(traced.X*editor.board.ActualWidth,(traced.Y+traced.H*.6)*editor.board.ActualHeight));
            editor.board.EndDrag();
            Ok(traced.Tag!=null && traced.Tag.X<.05 && traced.Bounds()==original && editor.plan.Moves==0,"tag drag leaves area fixed");
            var prefs=Store.Copy(editor.prefs);prefs.Validate();
            Ok(prefs.Get(0).Areas[0].Tag.X==traced.Tag.X && prefs.Get(0).Areas[0].Trace.Count==traced.Trace.Count,"trace and tag persistence");
            editor.prefs.Language="zh";
            Render(editor,"lasso-zh",1080,705,0);
            editor.prefs.Language="en";
            var baseline=new Session();editor.desktop.Library.Original(data,baseline,0);
            var draft=SavePoint.Draft(editor.layout,grid,editor.plan,"Design sprint");
            editor.desktop.Library.Add(draft);
            editor.desktop.Library.Add(SavePoint.Capture(data,baseline,0,"apply"));
            data.Items.Add(new DesktopItem{Key="extra",Label="Notes",Position=new Pixel(14,2),Icon=SampleIcon("Notes/N","5264D6")});
            Render(editor,"saves",1340,838,3);
            Render(editor,"saves-small",980,600,3);
        }
    }
}
