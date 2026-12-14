using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Deskloom
{
    sealed class Board : FrameworkElement
    {
        public MonitorGrid Screen;
        public Layout Layout;
        public Plan Plan;
        public Area Selected;
        public bool Live, Drawing, OverDesktop, UseWallpaper, Comparing;
        public Action<Area> Choose, AddTrace;
        public bool Lasso;
        public HashSet<string> NewKeys;
        public bool ReadOnly;
        readonly List<Point> trace=new List<Point>();
        readonly Dictionary<Area,Rect> tags=new Dictionary<Area,Rect>();
        Area dragTag;
        Vector tagOffset;
        public Action<Rect> Add;
        public Action<DesktopItem,Area> Pin;
        public Action Begin,Changed,Finished,Cancel;
        public Action<string> Hint;
        public IEnumerable<Pixel> LivePositions;
        readonly Dictionary<DesktopItem,Rect> hit=new Dictionary<DesktopItem,Rect>();
        Area dragArea;
        DesktopItem dragIcon;
        Rect original;
        Point anchor,current;
        int corner;
        bool dragged;
        string lastHint;
        double SX {get{return ActualWidth/Screen.Width;}}
        double SY {get{return ActualHeight/Screen.Height;}}
        double Unit {get{return Math.Min(SX,SY)*Screen.Scale;}}
        double MinSize(double actual,double min) {return Live ? actual : Math.Max(actual,min);}
        static SolidColorBrush BrushOf(Color color,double opacity)
        {
            SolidColorBrush b=new SolidColorBrush(color){Opacity=Math.Min(1,Math.Max(0,opacity))};
            b.Freeze(); return b;
        }
        public static SolidColorBrush B(string color)
        { return BrushOf((Color)ColorConverter.ConvertFromString(color),1); }
        static FormattedText TextRun(string text,string font,double size,Brush ink,bool bold,bool italic)
        {
            Typeface face=new Typeface(new FontFamily(font),italic?FontStyles.Italic:FontStyles.Normal,
                bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal);
            return new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,size,ink,1.0);
        }
        Rect Box(Area a) { return new Rect(a.X*ActualWidth,a.Y*ActualHeight,a.W*ActualWidth,a.H*ActualHeight); }
        Rect Normalize(Rect r) { return new Rect(r.X/ActualWidth,r.Y/ActualHeight,r.Width/ActualWidth,r.Height/ActualHeight); }
        public static Geometry Shape(Rect bounds,int shape,double radius)
        {
            double r=Math.Min(radius,Math.Min(bounds.Width,bounds.Height)*.4);
            if(shape!=2) return new RectangleGeometry(bounds,shape==0?r:0,shape==0?r:0);
            StreamGeometry g=new StreamGeometry();
            double l=bounds.Left, t=bounds.Top, b=bounds.Bottom, right=bounds.Right;
            using(var path=g.Open())
            {
                path.BeginFigure(new Point(l+r,t),true,true);
                path.PolyLineTo(new []{new Point(right-r,t),new Point(right,t+r),new Point(right,b-r),new Point(right-r,b),
                    new Point(l+r,b),new Point(l,b-r),new Point(l,t+r)},true,false);
            }
            g.Freeze();return g;
        }
        public static string Glyph(string kind)
        {
            switch(kind)
            {
                case "work":return "\uE821";
                case "design":return "\uE790";
                case "web":return "\uE774";
                case "code":return "\uE943";
                case "media":case "av":return "\uE8D6";
                case "tools":return "\uE90F";
                case "apps":return "\uECAA";
                case "folders":return "\uE8B7";
                case "images":return "\uEB9F";
                case "docs":return "\uE8A5";
                case "manual":return "\uE8B7";
                default:return "\uE91F";
            }
        }
        Geometry Outline(Area a)
        {
            return a.Traced?Boundaries.Path(a.Trace,Box(a)):Shape(Box(a),a.Style.Shape,MinSize(24*Unit,10));
        }
        void PaintArea(DrawingContext dc,Area a)
        {
            var style=a.Style;
            Rect box=Box(a);
            Color tint=(Color)ColorConverter.ConvertFromString(style.Color);
            double opacity=style.Opacity*.01;
            var stroke=BrushOf(tint,opacity);
            var pen=new Pen(stroke,MinSize(style.Width*Unit,1.1));
            if(style.Line==1)pen.DashStyle=DashStyles.Dash;
            if(style.Line==2){pen.DashStyle=DashStyles.Dot;pen.DashCap=PenLineCap.Round;}
            Geometry geom=Outline(a);
            if(!a.Traced)
            {
                foreach(var t in Layout.Areas.Where(t=>t.Traced && Box(t).IntersectsWith(box)))
                    geom=new CombinedGeometry(GeometryCombineMode.Exclude,geom,Outline(t));
            }
            bool protect=Live && style.Fill>30 && LivePositions!=null;
            if(protect)
            {
                GeometryGroup mask=new GeometryGroup{FillRule=FillRule.EvenOdd};
                mask.Children.Add(new RectangleGeometry(new Rect(RenderSize)));
                foreach(Pixel pos in LivePositions)
                {
                    double w=(Screen.StepX-2)*SX,cellH=(Screen.StepY-2)*SY;
                    Rect cell=new Rect((pos.X-Screen.Left+Screen.Icon*.5)*SX-w/2,(pos.Y-Screen.Top)*SY-2*Unit,w,cellH);
                    if(box.IntersectsWith(cell)) mask.Children.Add(new RectangleGeometry(cell,8*Unit,8*Unit));
                }
                dc.PushClip(mask);
            }
            dc.DrawGeometry(BrushOf(tint,style.Fill*.01),null,geom);
            if(protect) dc.Pop();
            dc.DrawGeometry(null,pen,geom);
        }
        void PaintTag(DrawingContext dc,Area a)
        {
            Look style=a.Style;
            Rect box=Box(a);
            Color tint=(Color)ColorConverter.ConvertFromString(style.Color);
            double opacity=style.Opacity*.01;
            double size=MinSize(style.Size*Unit,Math.Min(12,style.Size*.72));
            Brush ink=(.299*tint.R+.587*tint.G+.114*tint.B)>156 ? B("#191B32"):Brushes.White;
            FormattedText text=TextRun(a.Title(),style.Font,size,ink,style.Bold,style.Italic);
            double inset=MinSize(22*Unit,11), pad=MinSize(12*Unit,8);
            double h=text.Height+MinSize(10*Unit,6);
            bool vertical=false;
            Point anchor=box.TopLeft;
            if(a.Tag!=null)anchor=Boundaries.Nearest(Outline(a),a.Tag.In(box),out vertical);
            else if(a.Traced)
            {
                // Prefer a clear edge where a label will not sit directly over a selected icon.
                var atTop=box.Top>=h*.7;
                var center=new Point(box.X+box.Width*.5,atTop?box.Top:box.Bottom);
                anchor=Boundaries.Nearest(Outline(a),center,out vertical);
            }
            double span=vertical?box.Height:box.Width;
            if(a.Traced || a.Tag!=null)span=Math.Max(span,Math.Min(170,ActualWidth*.28));
            if(span<2*inset+size+pad*3) {inset=3;pad=3;}
            bool showGlyph=span>size*5+pad*2+inset*2;
            double leading=showGlyph?size+pad*.7:0;
            double max=Math.Max(1,span-2*inset-pad*2-leading);
            if(text.Width>max) {text.MaxTextWidth=max; text.MaxLineCount=1; text.Trimming=TextTrimming.CharacterEllipsis;}
            double labelW=Math.Min(span-2*inset,text.Width+pad*2+leading+1);
            if(labelW>1)
            {
                if(a.Tag==null && !a.Traced)anchor.X=box.X+inset+labelW*.5;
                double dx=(vertical?h:labelW)*.5,dy=(vertical?labelW:h)*.5;
                anchor.X=Clamp(anchor.X,dx,ActualWidth-dx);anchor.Y=Clamp(anchor.Y,dy,ActualHeight-dy);
                tags[a]=new Rect(anchor.X-dx,anchor.Y-dy,dx*2,dy*2);
                if(vertical)dc.PushTransform(new RotateTransform(-90,anchor.X,anchor.Y));
                double y=anchor.Y-h*.5;
                Rect label=new Rect(anchor.X-labelW*.5,y,labelW,h);
                double radius=style.Shape==1?0:MinSize(10*Unit,5);
                dc.PushOpacity(.35+.65*opacity);
                dc.DrawGeometry(BrushOf(tint,1),null,Shape(label,style.Shape,radius));
                dc.PushClip(new RectangleGeometry(label));
                if(showGlyph)
                {
                    var glyph=TextRun(Glyph(a.Kind),"Segoe MDL2 Assets",size,ink,false,false);
                    dc.DrawText(glyph,new Point(label.X+pad,y+(h-glyph.Height)*.5));
                }
                dc.DrawText(text,new Point(label.X+pad+leading,y+(h-text.Height)*.5-0.5));
                dc.Pop(); dc.Pop();
                if(vertical)dc.Pop();
            }
        }
        static Point[] Corners(Rect r) {return new[]{r.TopLeft,r.TopRight,r.BottomLeft,r.BottomRight};}
        void PaintIcon(DrawingContext dc, DesktopItem icon,Pixel pos,bool loose,bool spaced=false)
        {
            double w=Screen.Icon*SX, pitch=Screen.StepX*SX;
            double x=(pos.X-Screen.Left)*SX,y=(pos.Y-Screen.Top)*SY;
            double cx=x+w*.5;
            double size=Math.Min(w,Screen.StepY*SY*.57);
            if(NewKeys!=null && NewKeys.Contains(icon.Key))
                dc.DrawRoundedRectangle(BrushOf(Colors.White,.19),new Pen(B("#FFDD80"),1.6),new Rect(cx-size*.5-3,y-2,size+6,size+5),5,5);
            if(loose || icon==dragIcon && dragged) dc.PushOpacity(.56);
            if(icon.Icon!=null) dc.DrawImage(icon.Icon,new Rect(cx-size*.5,y,size,size));
            else dc.DrawRoundedRectangle(Brushes.White,null,new Rect(cx-size*.4,y,size*.8,size),2,2);
            double fh=Math.Min(Screen.StepY*SY*.28,Math.Max(spaced?10.7:9.5,12*Unit));
            var label=TextRun(icon.Label,"Segoe UI",fh,Brushes.White,false,false);
            label.TextAlignment=TextAlignment.Center;
            label.MaxTextWidth=Math.Max(2,pitch*(spaced?1.47:1.02));
            label.Trimming=TextTrimming.CharacterEllipsis;
            label.MaxLineCount=1;
            double baseline=y+size+Math.Max(1,2*Unit);
            var shadow=BrushOf(Colors.Black,.75);
            label.SetForegroundBrush(shadow);
            dc.DrawText(label,new Point(cx-label.MaxTextWidth*.5,baseline+1));
            dc.DrawText(label,new Point(cx-label.MaxTextWidth*.5+.5,baseline+.5));
            label.SetForegroundBrush(Brushes.White);
            dc.DrawText(label,new Point(cx-label.MaxTextWidth*.5,baseline));
            if(loose || icon==dragIcon && dragged) dc.Pop();
            hit[icon]=new Rect(cx-pitch*.46,y,pitch*.92,size+label.Height+1);
        }
        protected override void OnRender(DrawingContext dc)
        {
            if(Screen==null || Layout==null || ActualWidth<2 || ActualHeight<2) return;
            var rect=new Rect(RenderSize);
            double radius=Live||OverDesktop?0:13;
            dc.PushClip(new RectangleGeometry(rect,radius,radius));
            if(!Live)
            {
                if(OverDesktop) dc.DrawRectangle(BrushOf(Colors.Black,.23),null,rect);
                else
                {
                    dc.DrawRectangle((UseWallpaper?Scenery.Wallpaper():null)??Scenery.Dusk(),null,rect);
                    dc.DrawRectangle(BrushOf(Color.FromRgb(14,14,47),.14),null,rect);
                }
            }
            hit.Clear();tags.Clear();
            if(Comparing && Plan!=null)
            {
                foreach(var i in Plan.Assigned.Keys) PaintIcon(dc,i,i.Position,false);
                dc.Pop();return;
            }
            foreach(Area a in Layout.Areas.OrderBy(t=>t.Traced)) PaintArea(dc,a);
            if(!Live)
            {
                if(!OverDesktop && Plan!=null)
                {
                    foreach(var i in Plan.Unassigned) PaintIcon(dc,i,i.Position,true);
                    var cells=new HashSet<Pixel>(Plan.Positions.Values);
                    foreach(var i in Plan.Unassigned)cells.Add(i.Position);
                    foreach(var kv in Plan.Positions)
                    {
                        bool spaced=!cells.Contains(kv.Value.Offset(-Screen.StepX,0)) && !cells.Contains(kv.Value.Offset(Screen.StepX,0));
                        PaintIcon(dc,kv.Key,kv.Value,false,spaced);
                    }
                }
                if(Selected!=null && !Drawing)
                {
                    foreach(Point p in Corners(Box(Selected)))
                        dc.DrawEllipse(Brushes.White,new Pen(B("#7057DF"),1.3),p,4.2,4.2);
                }
                if(dragIcon!=null && dragged && dragIcon.Icon!=null)
                    dc.DrawImage(dragIcon.Icon,new Rect(current.X-17,current.Y-17,34,34));
            }
            foreach(Area a in Layout.Areas.OrderBy(t=>t==Selected))PaintTag(dc,a);
            if(Drawing && IsMouseCaptured)
            {
                if(!Lasso)dc.DrawRectangle(BrushOf(Colors.White,.12),new Pen(Brushes.White,2){DashStyle=DashStyles.Dash},new Rect(anchor,current));
                else PaintTrace(dc);
            }
            dc.Pop();
        }
        void PaintTrace(DrawingContext dc)
        {
            if(trace.Count<2)return;
            var shape=Boundaries.Path(trace);
            dc.DrawGeometry(BrushOf(Colors.AliceBlue,.14),new Pen(Brushes.White,1.8){DashStyle=DashStyles.Dash},shape);
            int count=0;
            foreach(var kv in hit)
            {
                var r=kv.Value;
                Point center=new Point(r.X+r.Width/2,r.Y+Screen.Icon*SX*.5);
                if(!shape.FillContains(center))continue;
                count++;r.Inflate(1,2);
                dc.DrawRoundedRectangle(BrushOf(Colors.White,.15),new Pen(B("#8FFFE1"),1.5),r,5,5);
            }
            var caption=TextRun(count+Words.T(" selected"," 个已选"),"Segoe UI",12,Brushes.White,true,false);
            var bubble=new Rect(Math.Max(0,Math.Min(ActualWidth-caption.Width-18,current.X+12)),
                Math.Max(0,Math.Min(ActualHeight-27,current.Y-31)),caption.Width+16,caption.Height+8);
            dc.DrawRoundedRectangle(B("#252044"),null,bubble,6,6);
            dc.DrawText(caption,new Point(bubble.X+8,bubble.Y+4));
        }
        Area TagAt(Point p)
        {return tags.Where(k=>k.Value.Contains(p)).Select(k=>k.Key).LastOrDefault();}
        Area Find(Point p)
        {
            var relative=new Point(p.X/ActualWidth,p.Y/ActualHeight);
            return Layout.Areas.OrderBy(t=>t.Traced).LastOrDefault(a=>Boundaries.Contains(a,relative));
        }
        DesktopItem IconAt(Point p){return hit.FirstOrDefault(pair=>pair.Value.Contains(p)).Key;}
        int Handle(Point p)
        {
            if(Selected==null)return -1;
            return Array.FindIndex(Corners(Box(Selected)),v=>(v-p).Length<10);
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if(Live || ReadOnly || Comparing || Screen==null)return;
            Focus();StartDrag(e.GetPosition(this));e.Handled=IsMouseCaptured;
        }
        internal void StartDrag(Point point)
        {
            anchor=current=point;dragged=false;
            trace.Clear();
            if(Drawing && Lasso)trace.Add(anchor);
            corner=Handle(anchor);
            dragTag=Drawing || corner>=0 ? null:TagAt(anchor);
            if(dragTag!=null)
            {
                var r=tags[dragTag];
                tagOffset=new Point(r.X+r.Width*.5,r.Y+r.Height*.5)-anchor;
                if(Selected!=dragTag && Choose!=null)Choose(dragTag);
                CaptureMouse();return;
            }
            if(!Drawing)
            {
                dragIcon=corner<0?IconAt(anchor):null;
                dragArea=corner>=0 ? Selected : Find(anchor);
                if(dragArea==null && dragIcon==null)return;
                if(dragArea!=null)
                {
                    original=Box(dragArea);
                    if(Selected!=dragArea && Choose!=null) Choose(dragArea);
                }
            }
            CaptureMouse();
        }
        static double Clamp(double x,double lo,double hi){return Math.Max(lo,Math.Min(hi,x));}
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if(Live || ReadOnly || Comparing || Screen==null)return;
            Point p=e.GetPosition(this);
            if(!IsMouseCaptured)
            {
                int h=Handle(p);
                Area tag=TagAt(p);
                DesktopItem item=IconAt(p);
                Cursor=Drawing ? Cursors.Cross:h>=0?(h==0||h==3?Cursors.SizeNWSE:Cursors.SizeNESW):
                    tag!=null ? Cursors.ScrollAll:item!=null ? Cursors.Hand:Find(p)!=null ? Cursors.SizeAll:Cursors.Arrow;
                string hint=tag!=null && !Drawing?Words.T("Drag the tag along the border  ·  Right-click to reset","沿边框拖动标签  ·  右击重置"):
                    item!=null && !Drawing?item.Label:null;
                if(hint!=lastHint && Hint!=null){Hint(hint);lastHint=hint;}
                return;
            }
            MoveDrag(p);
        }
        internal void MoveDrag(Point p)
        {
            current=new Point(Clamp(p.X,0,ActualWidth),Clamp(p.Y,0,ActualHeight));
            if(Drawing && Lasso && trace.Count<5000 && (trace.Count==0 || (trace.Last()-current).Length>1.6))trace.Add(current);
            if(!dragged && (current-anchor).Length<3)return;
            if(!dragged && !Drawing && dragIcon==null && Begin!=null) Begin();
            dragged=true;
            if(dragTag!=null)
            {
                bool vertical;
                Point next=Boundaries.Nearest(Outline(dragTag),current+tagOffset,out vertical);
                dragTag.Tag=Mark.Relative(next,Box(dragTag));
            }
            else if(!Drawing && dragIcon==null && dragArea!=null)
            {
                Rect rect=original;
                Vector v=current-anchor;
                if(corner==-1)
                {
                    rect.X=Clamp(original.X+v.X,0,ActualWidth-original.Width);
                    rect.Y=Clamp(original.Y+v.Y,0,ActualHeight-original.Height);
                }
                else
                {
                    double w=Math.Min(original.Width,Math.Max(ActualWidth*.035,Screen.StepX*SX));
                    double h=Math.Min(original.Height,Math.Max(ActualHeight*.06,Screen.StepY*SY));
                    Point fixedPt=Corners(original)[3-corner];
                    rect=new Rect(fixedPt,new Point(corner%2==0?Math.Min(current.X,fixedPt.X-w):Math.Max(current.X,fixedPt.X+w),
                        corner<2?Math.Min(current.Y,fixedPt.Y-h):Math.Max(current.Y,fixedPt.Y+h)));
                }
                Layout.AutoFit=false;
                dragArea.Set(Normalize(rect));
                if(Changed!=null)Changed();
            }
            InvalidateVisual();
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if(!IsMouseCaptured)return;
            MoveDrag(e.GetPosition(this));
            EndDrag();
        }
        public void StopDrawing()
        {
            Drawing=false;Lasso=false;trace.Clear();dragTag=dragArea=null;dragIcon=null;dragged=false;
            if(IsMouseCaptured)ReleaseMouseCapture();
            InvalidateVisual();
        }
        internal void EndDrag()
        {
            var item=dragIcon;
            dragArea=dragTag=null;dragIcon=null;
            if(IsMouseCaptured)ReleaseMouseCapture();
            if(Drawing && Lasso)
            {
                var points=Boundaries.Simplify(trace,1.1);
                trace.Clear();
                var area=Boundaries.TraceArea(points,RenderSize);
                if(area!=null && AddTrace!=null)AddTrace(area);
                else if(Hint!=null)Hint(Words.T("Trace a loop around at least one icon.","请沿至少一个图标周围画圈。"));
            }
            else if(Drawing)
            {
                Rect area=Normalize(new Rect(anchor,current));
                if(dragged && area.Width>=.035 && area.Height>=.06) Add(area);
                else if(Hint!=null) Hint(Words.T("Drag a larger rectangle to draw an area.","请拖动绘制更大的区域。"));
            }
            else if(dragged && item!=null)
            {
                Area a=Find(current);
                if(a!=null && Pin!=null) Pin(item,a);
            }
            else if(dragged && Finished!=null)Finished();
            InvalidateVisual();
        }
        protected override void OnMouseLeave(MouseEventArgs e)
        {
            if(Hint!=null)Hint(null);
            lastHint=null;
        }
        protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
        {
            if(Live || ReadOnly || Comparing) return;
            if(Drawing && Cancel!=null) {Cancel();return;}
            Area tag=TagAt(e.GetPosition(this));
            if(tag!=null)
            {
                if(tag.Tag!=null)
                {
                    if(Begin!=null)Begin();
                    tag.Tag=null;InvalidateVisual();if(Finished!=null)Finished();
                }
                return;
            }
            var i=IconAt(e.GetPosition(this));
            if(i==null || Pin==null)return;
            var menu=new ContextMenu();
            var info=new MenuItem{Header=i.Label,IsEnabled=false};menu.Items.Add(info);
            foreach(Area target in Layout.Areas)
            {
                var m=new MenuItem{Header=target.Title(),IsChecked=Plan.Assigned[i]==target};
                m.Click+=delegate{Pin(i,target);};menu.Items.Add(m);
            }
            var reset=new MenuItem{Header=Words.T("Use automatic rule","使用自动规则")};
            reset.Click+=delegate{Pin(i,null);};menu.Items.Add(reset);
            menu.IsOpen=true;
        }
    }
}
