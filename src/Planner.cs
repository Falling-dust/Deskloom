using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Deskloom
{
    // Work-area bounds and Explorer icon positions are physical screen pixels.
    // Areas are stored as fractions so an exported layout can scale to another display.
    sealed class MonitorGrid
    {
        public int Left, Top, Width, Height, StepX, StepY, Icon, FirstX, FirstY;
        public double Scale = 1;
        public int Cols { get { return Math.Max(1,(Width-FirstX-Icon+StepX)/StepX); } }
        public int Rows { get { return Math.Max(1,(Height-FirstY+(int)(10*Scale))/StepY); } }
        public Rect Local(Area a) { return new Rect(a.X*Width,a.Y*Height,a.W*Width,a.H*Height); }
        public Rect Relative(Rect r) { return new Rect(r.X/Width,r.Y/Height,r.Width/Width,r.Height/Height); }
        public Point Center(Pixel p) { return new Point((p.X+Icon*.5-Left)/Width,(p.Y+Icon*.5-Top)/Height); }
        public string Signature() { return String.Join(",",Left,Top,Width,Height,StepX,StepY,Icon); }
        public IEnumerable<Pixel> Cells()
        {
            for(int row=0;row<Rows;row++)
                for(int col=0;col<Cols;col++)
                {
                    int x=FirstX+col*StepX, y=FirstY+row*StepY;
                    if(x>=0 && y>=0 && x+Icon<=Width && y+Icon<=Height)
                        yield return new Pixel(Left+x,Top+y);
                }
        }
        public bool Crowded(Pixel p,Pixel q)
        {return Math.Abs((double)q.X-p.X)<StepX*.91 && Math.Abs((double)q.Y-p.Y)<StepY*.91;}
        public bool Visible(Pixel p)
        {return p.X>=Left && p.Y>=Top && p.X<=Left+Width-Icon && p.Y<=Top+Height-Icon;}
        public List<Pixel> Slots(Area a)
        {
            if(a.Traced)return Cells().Where(p=>Boundaries.Contains(a,Center(p))).ToList();
            var result=new List<Pixel>();
            Rect r=Local(a);
            double title=(a.Style.Size*.75+11)*Scale;
            double margin = Math.Min(8*Scale,StepX*.12);
            for (int y=FirstY; y+StepY-10*Scale<=r.Bottom+.01; y+=StepY)
            {
                if (y<r.Top+title-.01) continue;
                for (int x=FirstX; x+Icon+margin<=r.Right+.01; x+=StepX)
                    if (x>=r.Left+margin-.01) result.Add(new Pixel(Left+x,Top+y));
            }
            return result;
        }

        // Split the Explorer lattice into rows of regions. Try equal widths first, then
        // allocate additional columns to busier groups. Keep a strip above each row for labels.
        public void Fit(List<Area> areas, int[] counts)
        {
            if (areas.Count==0) return;
            int n=areas.Count;
            int idealCols = Math.Max(1,(int)Math.Round(Math.Sqrt(n*Width/(double)Height/1.25)));
            if(n==6 && Width>=Height) idealCols=3;
            double best=Double.MaxValue;
            Rect[] chosen=null;
            for (int per=1; per<=Math.Min(n,Cols); per++)
            {
                int rows=(n+per-1)/per;
                if (Rows<2*rows) continue;
                for (int pad=1; pad>=0; pad--)
                for (int gap=1; gap>=0; gap--)
                {
                    int available=Cols-2*pad-(per-1)*gap;
                    if (available<per) continue;
                    int[] heights=new int[rows];
                    for (int row=0;row<rows;row++)
                    {
                        int[] demand=counts.Skip(row*per).Take(per).ToArray();
                        int capacity=Cols-2*pad-(demand.Length-1)*gap;
                        int h=1;
                        while (h<Rows && demand.Sum(k=>Math.Max(1,(k+h-1)/h))>capacity) h++;
                        heights[row]=h;
                    }
                    int spare=Rows-rows-heights.Sum();
                    if(spare<0)
                        for(int row=0;row<rows;row++) heights[row]=(Rows-rows)/rows+(row<(Rows-rows)%rows?1:0);
                    else while(spare-->0) heights[Array.IndexOf(heights,heights.Min())]++;
                    int startY=1;
                    double score=Math.Abs(per-idealCols)*6+(per*rows-n)*2+(1-pad)*2+(1-gap)*3;
                    Rect[] trial=new Rect[n];
                    for(int row=0;row<rows;row++)
                    {
                        int h=heights[row], c=Math.Min(per,n-row*per), startX=pad;
                        int[] widths=counts.Skip(row*per).Take(c).Select(k=>Math.Max(1,(k+h-1)/h)).ToArray();
                        int room=Cols-2*pad-(c-1)*gap;
                        if (widths.Sum()>room) widths=Enumerable.Repeat(1,c).ToArray();
                        while(widths.Sum()<room) widths[Array.IndexOf(widths,widths.Min())]++;
                        for (int col=0;col<c;col++)
                        {
                            int index=row*per+col, w=widths[col];
                            double center=FirstX+startX*StepX+Icon*.5;
                            double side=gap==1 ? StepX*.72 : StepX*.46;
                            double x1=Math.Max(2*Scale,center-side);
                            double x2=Math.Min(Width-2*Scale,center+(w-1)*StepX+side);
                            double top=Math.Max(2*Scale,FirstY+startY*StepY-Math.Max(StepY*.43,(areas[index].Style.Size*.75+12)*Scale));
                            double end=Math.Min(Height-3*Scale,FirstY+(startY+h)*StepY+StepY*.04);
                            Rect box=Relative(new Rect(new Point(x1,top),new Point(x2,end)));
                            if (box.Width<.015 || box.Height<.015) score=Double.PositiveInfinity;
                            trial[index]=box;
                            score+=10000*Math.Max(0,counts[index]-w*h);
                            startX+=w+gap;
                        }
                        startY+=h+1;
                    }
                    if(score<best){ chosen=trial; best=score; }
                }
            }
            if(chosen==null)
            {
                int cols=Math.Max(1,idealCols),rows=(n+cols-1)/cols;
                chosen=Enumerable.Range(0,n).Select(i=>new Rect((i%cols+.045)/cols,(i/cols+.06)/rows,.91/cols,.88/rows)).ToArray();
            }
            for(int i=0;i<n;i++) areas[i].Set(chosen[i]);
        }
    }

    sealed class Plan
    {
        public readonly Dictionary<Area,List<DesktopItem>> Groups = new Dictionary<Area,List<DesktopItem>>();
        public readonly Dictionary<DesktopItem,Area> Assigned = new Dictionary<DesktopItem,Area>();
        public readonly Dictionary<DesktopItem,Pixel> Positions = new Dictionary<DesktopItem,Pixel>();
        public readonly Dictionary<Area,int> Capacity = new Dictionary<Area,int>();
        public readonly List<DesktopItem> Unassigned = new List<DesktopItem>(), Overflow = new List<DesktopItem>();
        public readonly bool Overlap;
        public readonly HashSet<string> NewKeys = new HashSet<string>();
        public int Moves { get { return Positions.Count(kv=>!kv.Value.Equals(kv.Key.Position)); } }
        static double Distance(MonitorGrid screen,Pixel p,Point preferred)
        {
            Vector offset=screen.Center(p)-preferred;
            return offset.X*offset.X*screen.Width*screen.Width+offset.Y*offset.Y*screen.Height*screen.Height;
        }
        public Plan() {}
        public Plan(Layout layout, MonitorGrid screen, IEnumerable<DesktopItem> items)
        {
            foreach(Area a in layout.Areas) Groups[a]=new List<DesktopItem>();
            foreach (DesktopItem item in items.OrderBy(i=>i.Label,StringComparer.CurrentCultureIgnoreCase))
            {
                Area a=layout.Assign(item);
                Assigned[item]=a;
                if (a==null) Unassigned.Add(item);
                else Groups[a].Add(item);
            }
            var rectangular=layout.Areas.Where(a=>!a.Traced).ToList();
            var traced=layout.Areas.Where(a=>a.Traced).ToList();
            if(layout.AutoFit) screen.Fit(rectangular,rectangular.Select(a=>Groups[a].Count).ToArray());
            Overlap=layout.Overlaps();
            List<Pixel> fixedItems=Unassigned.Select(i=>i.Position).ToList();
            foreach(Area a in traced)
            {
                var slots=screen.Slots(a).Where(p=>!fixedItems.Any(q=>screen.Crowded(p,q))).ToList();
                // Honor the exact centers selected in the preview. Preserve off-grid icons
                // when possible, then find the nearest inside cell after a move or resize.
                foreach(var icon in Groups[a].OrderByDescending(i=>a.Places!=null && a.Places.ContainsKey(i.Key)))
                {
                    Mark mark;
                    bool captured=a.Places!=null && a.Places.TryGetValue(icon.Key,out mark);
                    Point preferred=screen.Center(icon.Position);
                    if(captured)preferred=a.Places[icon.Key].In(a.Bounds());
                    Pixel at=icon.Position;
                    if(!screen.Visible(at) || !Boundaries.Contains(a,screen.Center(at)) ||
                        (captured && Distance(screen,at,preferred)>1) || fixedItems.Any(q=>screen.Crowded(at,q)))
                    {
                        if(slots.Count==0){Overflow.Add(icon);continue;}
                        at=slots.OrderBy(p=>Distance(screen,p,preferred)).First();
                    }
                    Positions[icon]=at;fixedItems.Add(at);slots.RemoveAll(p=>screen.Crowded(at,p));
                }
                Capacity[a]=Groups[a].Count(Positions.ContainsKey)+slots.Count;
            }
            foreach(Area a in rectangular)
            {
                var points=screen.Slots(a).Where(p=>!fixedItems.Any(q=>screen.Crowded(p,q)) &&
                    !traced.Any(t=>Boundaries.Contains(t,screen.Center(p)))).ToList();
                int count=Groups[a].Count;
                Capacity[a]=points.Count;
                if (points.Count==0) { Overflow.AddRange(Groups[a]); continue; }
                int cols=points.Count(p=>p.Y==points[0].Y);
                // Prefer a little horizontal space when a group has room to spare.
                int stride=(count>2 && cols>=5 && ((cols+1)/2)*(points.Count/cols)>=count) ? 2 : 1;
                int across=(cols+stride-1)/stride;
                int rowStep=points.Count%cols==0 && count>across && (count+across-1)/across*2<=points.Count/cols ? 2 : 1;
                for(int i=0;i<count;i++)
                {
                    int index=i/across*cols*rowStep+i%across*stride;
                    if(index>=points.Count) Overflow.Add(Groups[a][i]);
                    else Positions[Groups[a][i]]=points[index];
                }
            }
        }
    }
}
