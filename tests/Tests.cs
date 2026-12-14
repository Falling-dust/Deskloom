using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Deskloom
{
    sealed class Stub : IPositioner
    {
        public Catalog Snapshot{get;set;}
        public int Calls;
        public bool Fail, AlwaysFail;
        public void Move(Dictionary<string,Pixel> points)
        {
            Calls++;
            if(!File.Exists(Store.Session) || Session.Load().Undo==null)throw new Exception("No saved backup");
            foreach(var i in Snapshot.Items.Where(k=>points.ContainsKey(k.Key)))
            {
                i.Position=points[i.Key];
                if(AlwaysFail || (Fail && Calls==1))throw new Exception("Forced partial failure");
            }
        }
        public void Dispose(){}
    }
    static partial class Tests
    {
        static int assertions;
        static void Ok(bool test,string name)
        {
            if(!test) throw new Exception("Failed: "+name);
            assertions++;
        }
        static void Reject(Action action,string name)
        {
            try{action();}catch{assertions++;return;}
            throw new Exception("Must reject "+name);
        }
        static MonitorGrid DefaultGrid()
        {
            return new MonitorGrid{Width=1920,Height=1040,StepX=76,StepY=101,Icon=48,FirstX=14,FirstY=2};
        }
        static BitmapSource SampleIcon(string name,string color)
        {
            var b=new DrawingVisual();
            using(var dc=b.RenderOpen())
            {
                var c=UI.C("#"+color).Color;
                string[] labels=name.Split('/');
                var shape=new LinearGradientBrush(Color.FromRgb((byte)Math.Min(255,c.R+42),(byte)Math.Min(255,c.G+42),(byte)Math.Min(255,c.B+40)),c,60);
                if(labels[1].StartsWith("!"))
                {
                    dc.DrawEllipse(shape,null,new Point(32,32),30,30);
                    labels[1]=labels[1].Substring(1);
                }
                else
                {
                    dc.DrawRoundedRectangle(shape,null,new Rect(2,3,60,58),13,13);
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(30,255,255,255)),null,new Rect(28,4,33,56),10,10);
                }
                string s=labels[1];
                var text=new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                    new Typeface(new FontFamily(s[0]>=0xE000?"Segoe MDL2 Assets":"Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),
                    s.Length==1?39:30,Brushes.White,1);
                dc.DrawText(text,new Point(32-text.Width*.5,31-text.Height*.5));
            }
            var bmp=new RenderTargetBitmap(64,64,96,96,PixelFormats.Pbgra32);bmp.Render(b);bmp.Freeze();return bmp;
        }
        static Catalog Samples()
        {
            string[][] data={
                new[]{"Word/W/115AC7","Excel/X/088755","Notes/N/8137AF","Slides/P/D5552A","Tasks/!\uE73E/2367D9","PDF/\uE8A5/ED3A38","Calendar/\uE787/2676EA","Cloud/!\uE753/189BDE"},
                new[]{"Draw/\uE790/FF4F78","Photo/Ps/064480","Vector/Ai/B55308","Studio/!\uE7B8/634CE5","Paint/!\uE771/009EAE","Layout/Id/C6216D"},
                new[]{"Browser/!\uE774/265BE1","Mail/\uE715/0074CD","Teams/T/5E4CC6","Chat/!\uE8BD/16B461","Meet/!\uE714/268CF3","Social/!S/C64B9B"},
                new[]{"Code/\uE943/0077BB","Terminal/>_/191B23","Git/!\uE8AB/E75532","Build/\uE90F/5664B7","Python/Py/376F9A","Data/!\uE950/058273"},
                new[]{"Music/!\uE8D6/0AAE68","Player/!\uE768/E85828","Video/\uE714/B73874","Sound/!\uE767/6754E8"},
                new[]{"Files/\uE8B7/E4A01C","Settings/!\uE713/54596A","Capture/\uE722/2187D2","Clock/!\uE823/424575","Zip/Z/8053A9","Calculator/\uE8EF/256D85"}
            };
            Catalog result=new Catalog();result.Screens.Add(DefaultGrid());
            for(int group=0;group<data.Length;group++)
            foreach(string dataItem in data[group])
            {
                string[] names=dataItem.Split('/');
                var image=SampleIcon(dataItem,names[2]);
                int n=result.Items.Count;
                result.Items.Add(new DesktopItem{Label=names[0],Key=Catalog.Key(names[0]),Type="apps",Ext=".lnk",
                    Icon=image,Purpose=Words.Categories[0][group],Hue=Classifier.Hue(image),Position=new Pixel(14+(n/10)*76,2+(n%10)*101)});
            }
            return result;
        }
        static void ModelTests()
        {
            Ok(Classifier.Type(".LNK",false)=="apps" && Classifier.Type(".PDF",false)=="docs" && Classifier.Type("",true)=="folders","file types");
            Ok(Classifier.Purpose("微信",".lnk","apps")=="web" && Classifier.Purpose("Visual Studio Code",".lnk","apps")=="code","functions");
            string[] colors={"DF44FA","38E65B","E89C28","2268EE","F31414","BBBBBB"};
            for(int i=0;i<colors.Length;i++) Ok(Classifier.Hue(SampleIcon("Test/T",colors[i]))==Words.Categories[1][i],"hue "+i);
            var catalog=Samples();var grid=catalog.Screens[0];
            var prefs=new Preferences();var l=prefs.Get(0);
            var plan=new Plan(l,grid,catalog.Items);
            Ok(plan.Positions.Count==catalog.Items.Count && !plan.Overlap,"sample fit");
            var file=catalog.Items.First();var a=l.Areas.Last();
            a.Match="  .PDF，word";
            Ok(l.Assign(file)==a,"keyword");
            file.Ext=".pdf";a.Match="*.pdf, .txt";Ok(l.Assign(file)==a,"file rule");
            l.Pins[file.Key]=l.Areas[2].Id;
            Ok(l.Assign(file)==l.Areas[2],"pin priority");
            l.Pins[file.Key]="";Ok(l.Assign(file)==null,"leave in place");
            l.Pins[file.Key]=a.Id;a.Style.Shape=1;a.Style.Italic=true;a.Name="图表 🌙";prefs.Language="zh";
            prefs.Validate();Store.Save(Store.Settings,prefs);Store.Save(Store.Settings,prefs);
            var imported=Store.Read(Store.Settings);
            Ok(imported.Get(0).Areas.Last().Style.Italic && imported.Get(0).Assign(file).Name==a.Name && imported.Language=="zh","settings round trip");
            l.Remove(a);Ok(!l.Pins.ContainsKey(file.Key),"release pins");
            imported.Get(0).Areas[0].X=Double.NaN;Reject(imported.Validate,"NaN");
            imported=Store.Read(Store.Settings);imported.Get(0).Areas[0].Style.Font="http://invalid";Reject(imported.Validate,"font URI");
            imported=Store.Read(Store.Settings);imported.Get(0).Areas[0].Style.Color="red";Reject(imported.Validate,"invalid color");
            imported=Store.Read(Store.Settings);imported.Version=999;Reject(imported.Validate,"future settings");
            File.WriteAllText(Store.Settings,"{ \"Version\":1 }");Reject(()=>Store.Read(Store.Settings),"incomplete settings");
            var empty=Layout.Create(0,"custom");
            var custom=new Plan(empty,grid,catalog.Items);Ok(custom.Moves==0 && custom.Unassigned.Count==catalog.Items.Count,"custom starts untouched");
            var tiny=new Area{Name="Tiny",X=.02,Y=.05,H=.08,W=.06};empty.Areas.Add(tiny);empty.Pins[file.Key]=tiny.Id;
            custom=new Plan(empty,grid,catalog.Items);Ok(custom.Overflow.Count==1,"too small");
            empty.Areas.Add(new Area{X=.03,Y=.07,W=.11,H=.32});Ok(empty.Overlaps(),"overlap");
            catalog=Samples();var random=new Random(7);
            foreach(var dims in new[]{new[]{1920,1040},new[]{1366,728},new[]{1024,680},new[]{1080,1880},new[]{2560,1400}})
            for(int pass=0;pass<20;pass++)
            {
                grid=DefaultGrid();grid.Width=dims[0];grid.Height=dims[1];grid.Left=-dims[0];grid.Top=-125;
                l=Layout.Create(0,"purpose");
                foreach(var i in catalog.Items)i.Purpose=Words.Categories[0][random.Next(6)];
                plan=new Plan(l,grid,catalog.Items);l.Validate();
                Ok(!plan.Overlap && plan.Positions.Count+plan.Overflow.Count==catalog.Items.Count,"area fit or explicit overflow");
                Ok(plan.Positions.Values.Distinct().Count()==plan.Positions.Count,"unique");
                Ok(plan.Positions.All(k=>plan.Assigned[k.Key].Bounds().Contains(grid.Center(k.Value))),"in bounds");
            }
        }
        static void TransactionTests()
        {
            var live=Samples();var original=live.Items.Select(i=>i.Position).ToArray();
            Catalog preview=Samples();var grid=preview.Screens[0];var layout=Layout.Create(0,"purpose");var plan=new Plan(layout,grid,preview.Items);
            var api=new Stub{Snapshot=live};
            var desktop=new Desktop(new Session()){Open=()=>api};
            live.AutoArrange=true;Reject(()=>desktop.Apply(layout,grid,plan),"auto arrange");live.AutoArrange=false;
            live.Items[0].Position=new Pixel(200,200);Reject(()=>desktop.Apply(layout,grid,plan),"stale snapshot");
            live.Items[0].Position=original[0];Ok(api.Calls==0,"no early movement");
            api.Fail=true;Reject(()=>desktop.Apply(layout,grid,plan),"partial failure");
            Ok(api.Calls==2 && original.SequenceEqual(live.Items.Select(i=>i.Position)),"automatic rollback");
            api.Fail=false;desktop.Apply(layout,grid,plan);
            Ok(live.Items.All(i=>plan.Positions[preview.Items.First(o=>o.Key==i.Key)].Equals(i.Position)),"positioned");
            var same=new Plan(layout,grid,live.Items);
            Ok(same.Moves==0,"stable reapply");
            desktop.Apply(layout,grid,same);
            Ok(Session.Load().Undo.Before.Count>0,"identical Apply preserves undo");
            var again=new Desktop(Session.Load()){Open=()=>api};
            Ok(again.State.Active.Count==1 && again.State.Undo!=null,"backup survives restart");
            again.Undo();Ok(original.SequenceEqual(live.Items.Select(i=>i.Position)) && Session.Load().Undo==null,"restore after restart");
            api.AlwaysFail=true;Reject(()=>again.Apply(layout,grid,plan),"rollback failure");api.AlwaysFail=false;
            Ok(Session.Load().Undo!=null,"backup after failed rollback");again.Undo();
            Ok(original.SequenceEqual(live.Items.Select(i=>i.Position)),"recovery available");
            var manual=Layout.Create(0,"custom");
            var zone=new Area{Name="Custom",X=.2,Y=.1,W=.4,H=.6};manual.Areas.Add(zone);
            manual.Pins[preview.Items[0].Key]=zone.Id;
            var custom=new Plan(manual,grid,preview.Items);
            Ok(custom.Positions.Count==1 && custom.Moves==1 && custom.Unassigned.Count==preview.Items.Count-1,"only pin moves");
            again.Apply(manual,grid,custom);
            Ok(original.Skip(1).SequenceEqual(live.Items.Skip(1).Select(i=>i.Position)),"unassigned positions preserved");
            var collision=new DesktopItem{Key="new",Position=original[0]};
            live.Items.Add(collision);
            again.Undo();
            Ok(!original.Contains(collision.Position) && Math.Abs(collision.Position.X-grid.Width/2)<grid.StepX,"new icon moved away from restored position");
            live.Items.Remove(collision);
            Ok(original.SequenceEqual(live.Items.Select(i=>i.Position)),"custom undo");
        }
        static void Render(Editor window,string file,int width,int height,int page)
        {
            var el=(FrameworkElement)window.Content;
            window.Width=width;window.Height=height;
            typeof(Editor).GetMethod("Navigate",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(window,new object[]{page});
            el=(FrameworkElement)window.Content;
            el.Measure(new Size(width,height));el.Arrange(new Rect(0,0,width,height));el.UpdateLayout();
            if(page==0)Ok(window.board.ActualWidth>400 && window.board.ActualHeight>200,"board arranged");
            var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            var dv=new DrawingVisual();
            using(var dc=dv.RenderOpen()){dc.DrawRectangle(UI.C(UI.Soft),null,new Rect(0,0,width,height));}
            bmp.Render(dv);bmp.Render(el);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
            using(var stream=File.Create("artifacts/"+file+".png"))png.Save(stream);
        }
        [STAThread] static int Main()
        {
            try
            {
                Store.Root=Path.GetFullPath(@"artifacts\test-data");
                Program.Start();
                ModelTests();TransactionTests();SaveTests();GroupTests();
                var editor=new Editor(Samples());
                Render(editor,"preview",1340,838,0);
                editor.prefs.Language="zh";
                Render(editor,"chinese",1100,710,0);
                editor.prefs.Language="en";
                Render(editor,"small",980,600,0);
                Render(editor,"items",1200,760,1);
                Render(editor,"settings",1200,796,2);
                InteractionTests();
                Console.WriteLine("Passed "+assertions+" assertions and rendered 10 offline previews.");
                return 0;
            }
            catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
    }
}
