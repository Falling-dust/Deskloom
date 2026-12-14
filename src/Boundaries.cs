using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Deskloom
{
    public sealed class Mark
    {
        public double X,Y;
        public Mark(){}
        public Mark(double x,double y){X=x;Y=y;}
        public bool Valid(){return X>=0 && X<=1 && Y>=0 && Y<=1;}
        public Point In(Rect box){return new Point(box.Left+box.Width*X,box.Top+box.Height*Y);}
        public static Mark Relative(Point p,Rect r)
        {
            return new Mark(Math.Min(1,Math.Max(0,(p.X-r.X)/r.Width)),Math.Min(1,Math.Max(0,(p.Y-r.Y)/r.Height)));
        }
    }

    static class Boundaries
    {
        public static StreamGeometry Path(IEnumerable<Mark> marks,Rect box)
        {
            return Path(marks.Select(m=>m.In(box)).ToList());
        }
        public static StreamGeometry Path(IList<Point> points)
        {
            var path=new StreamGeometry { FillRule=FillRule.EvenOdd };
            if(points.Count>1)
            using(var c=path.Open())
            {
                c.BeginFigure(points[0],true,true);
                for(int i=1;i<points.Count;i++)c.LineTo(points[i],true,true);
            }
            path.Freeze();return path;
        }
        public static bool Intersects(Area a,Area b)
        {
            var scale=new Rect(0,0,4000,4000);
            var p=Path(a.Trace,Box(a,scale));var q=Path(b.Trace,Box(b,scale));
            return Geometry.Combine(p,q,GeometryCombineMode.Intersect,null).GetArea()>.1;
        }
        public static Rect Box(Area a,Rect screen)
        {
            return new Rect(screen.X+a.X*screen.Width,screen.Y+a.Y*screen.Height,a.W*screen.Width,a.H*screen.Height);
        }
        public static bool Contains(Area a,Point relative)
        {
            if(!a.Bounds().Contains(relative))return false;
            if(!a.Traced)return true;
            return Inside(a.Trace,Mark.Relative(relative,a.Bounds()));
        }
        public static bool Inside(List<Mark> shape,Mark p)
        {
            bool inside=false;
            for(int i=0,j=shape.Count-1;i<shape.Count;j=i++)
            {
                var a=shape[i];var b=shape[j];
                if((a.Y>p.Y)!=(b.Y>p.Y) && p.X < (b.X-a.X)*(p.Y-a.Y)/(b.Y-a.Y)+a.X) inside=!inside;
            }
            return inside;
        }
        static Point Project(Point p,Point a,Point b)
        {
            Vector v=b-a;
            if(v.LengthSquared<1e-12)return a;
            return a+v*Math.Max(0,Math.Min(1,Vector.Multiply(p-a,v)/v.LengthSquared));
        }

        // Project onto the painted contour, including cut corners and curved edges.
        public static Point Nearest(Geometry outline,Point p,out bool vertical)
        {
            double best=Double.PositiveInfinity;
            Point nearest=p;vertical=false;
            var flat=outline.GetFlattenedPathGeometry(.35,ToleranceType.Absolute);
            foreach(var f in flat.Figures)
            {
                var vertices=new List<Point>{f.StartPoint};
                foreach(var segment in f.Segments)
                {
                    var line=segment as LineSegment;
                    var poly=segment as PolyLineSegment;
                    if(line!=null)vertices.Add(line.Point);
                    else if(poly!=null)vertices.AddRange(poly.Points);
                }
                for(int i=0;i<vertices.Count;i++)
                {
                    Point a=vertices[i],b=vertices[(i+1)%vertices.Count];
                    if((b-a).LengthSquared<.00001)continue;
                    Point candidate=Project(p,a,b);
                    double dist=(p-candidate).LengthSquared;
                    if(dist>=best)continue;
                    best=dist;nearest=candidate;vertical=Math.Abs(b.Y-a.Y)>Math.Abs(b.X-a.X)*1.3;
                }
            }
            return nearest;
        }

        // Iterative polyline simplification removes hand jitter without convexifying a concave trace.
        public static List<Point> Simplify(IList<Point> source,double tolerance)
        {
            if(source.Count<4)return source.ToList();
            var points=source.ToList();
            if(points[0]!=points.Last())points.Add(points[0]);
            for(;;)
            {
                bool[] keep=new bool[points.Count];keep[0]=true;
                var stack=new Stack<Tuple<int,int>>();stack.Push(Tuple.Create(0,points.Count-1));
                while(stack.Count>0)
                {
                    var pair=stack.Pop();int start=pair.Item1,end=pair.Item2,index=-1;
                    double best=tolerance*tolerance;
                    for(int i=start+1;i<end;i++)
                    {
                        double d=(points[i]-Project(points[i],points[start],points[end])).LengthSquared;
                        if(d>best){best=d;index=i;}
                    }
                    if(index<0)continue;
                    keep[index]=true;stack.Push(Tuple.Create(start,index));stack.Push(Tuple.Create(index,end));
                }
                var result=points.Where((p,i)=>keep[i]).ToList();
                if(result.Count<=512)return result;
                tolerance=Math.Max(.1,tolerance*1.5);
            }
        }
        public static Area TraceArea(IList<Point> points,Size canvas)
        {
            if(points.Count<3 || canvas.Width<=0 || canvas.Height<=0)return null;
            var path=Path(points);
            var r=path.Bounds;
            if(r.IsEmpty || r.Width<5 || r.Height<5 || path.GetArea()<36)return null;
            var area=new Area{Trace=points.Select(p=>Mark.Relative(p,r)).ToList(),Places=new Dictionary<string,Mark>()};
            area.Set(new Rect(r.X/canvas.Width,r.Y/canvas.Height,r.Width/canvas.Width,r.Height/canvas.Height));
            return area;
        }
    }
}
