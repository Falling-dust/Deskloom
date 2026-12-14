using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Deskloom
{
    // An original, local preview background. The application never sets Windows wallpaper.
    static class Scenery
    {
        static Brush dusk, wallpaper;
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern bool SystemParametersInfo(int action,int size,StringBuilder path,int flags);
        public static Brush Wallpaper()
        {
            if (wallpaper!=null) return wallpaper;
            try
            {
                var path=new StringBuilder(1024);
                if(!SystemParametersInfo(115,path.Capacity,path,0) || !File.Exists(path.ToString())) return null;
                BitmapImage image=new BitmapImage();
                using(FileStream f=File.OpenRead(path.ToString()))
                {
                    image.BeginInit(); image.StreamSource=f; image.CacheOption=BitmapCacheOption.OnLoad;
                    image.DecodePixelWidth=2048; image.EndInit(); image.Freeze();
                }
                wallpaper=new ImageBrush(image){Stretch=Stretch.UniformToFill};
                wallpaper.Freeze();
            }
            catch {return null;}
            return wallpaper;
        }
        static Color Col(string hex) {return (Color)ColorConverter.ConvertFromString(hex);}
        static LinearGradientBrush Fade(string top,string bottom)
        { return new LinearGradientBrush(Col(top),Col(bottom),90); }
        static void Ridge(DrawingContext dc,Random random,string top,string bottom,int rough, int trees, params int[] shape)
        {
            int last=shape.Length-1;
            double noise=0,fine=0;
            StreamGeometry hill=new StreamGeometry();
            using(var g=hill.Open())
            {
                g.BeginFigure(new Point(0,900),true,true);
                for(int x=0;x<=1600;x+=2)
                {
                    double t=x*last/1600.0;
                    int i=Math.Min(last-1,(int)t);
                    noise=.94*noise+(random.NextDouble()-.5)*rough;
                    fine=.61*fine+(random.NextDouble()-.5)*rough*.5;
                    double y=shape[i]+(shape[i+1]-shape[i])*(t-i)+noise+fine;
                    g.LineTo(new Point(x,y),true,false);
                    if(trees>0 && random.NextDouble()<.45)
                    {
                        double h=trees*(.12+random.NextDouble()*.88);
                        double w=h*.15;
                        for(int j=0;j<3;j++)
                        {
                            g.LineTo(new Point(x-w*(1-j*.26),y-h*(.12+.25*j)),true,false);
                            g.LineTo(new Point(x-w*(.44-.12*j),y-h*(.36+.21*j)),true,false);
                        }
                        g.LineTo(new Point(x,y-h),true,false);
                        for(int j=2;j>=0;j--)
                        {
                            g.LineTo(new Point(x+w*(.43-.12*j),y-h*(.36+.21*j)),true,false);
                            g.LineTo(new Point(x+w*(1-j*.26),y-h*(.12+.25*j)),true,false);
                        }
                    }
                }
                g.LineTo(new Point(1600,900),true,false);
            }
            dc.DrawGeometry(Fade(top,bottom),null,hill);
        }
        public static Brush Dusk()
        {
            if(dusk!=null) return dusk;
            var v=new DrawingVisual();
            Random r=new Random(213);
            using(var dc=v.RenderOpen())
            {
                var sky=new LinearGradientBrush {StartPoint=new Point(.5,0),EndPoint=new Point(.5,1)};
                string[] colors={"#494680","#7364A7","#B686C2","#F2A8B2","#FFBE93","#E994A3"};
                double[] stops={0,.26,.52,.72,.88,1};
                for(int i=0;i<stops.Length;i++) sky.GradientStops.Add(new GradientStop(Col(colors[i]),stops[i]));
                dc.DrawRectangle(sky,null,new Rect(0,0,1600,655));
                var glow=new RadialGradientBrush(Col("#FBFFCB96"),Col("#00FFAD9A"));
                dc.DrawEllipse(glow,null,new Point(790,430),525,340);
                for(int i=0;i<160;i++)
                {
                    var white=new SolidColorBrush(Color.FromArgb((byte)r.Next(50,185),255,245,239));
                    double radius=r.NextDouble()*1.45;
                    dc.DrawEllipse(white,null,new Point(r.Next(1600),r.Next(275)),radius,radius);
                }
                for(int i=0;i<54;i++)
                {
                    double x=r.Next(1600),y=245+r.Next(200);
                    dc.DrawEllipse(new RadialGradientBrush(Col("#35FFE3D5"),Col("#00FFC1CD")),null,new Point(x,y),r.Next(40,320),r.Next(3,20));
                }
                dc.DrawEllipse(Fade("#FFF6D7","#FFE3B0"),null,new Point(800,435),52,52);
                Ridge(dc,r,"#B27C9F","#F5A493",6,0,388,408,375,451,403,453,442,471,507,488,461,428,457,423,466,343,367,301,405);
                Ridge(dc,r,"#815F94","#E791A3",6,0,275,324,370,407,466,481,520,539,565,521,497,486,459,495,468,460,412,395,361,328);
                Ridge(dc,r,"#72528D","#A477AC",4,0,437,412,438,471,446,546,560,578,598,604,556,532,527,466,431,397,371);
                Ridge(dc,r,"#55487E","#8C6FA6",3,8,424,472,537,543,572,615,657,649,623,573,556,521,474,432,456,414);
                Ridge(dc,r,"#373462","#665387",3,17,520,567,598,652,668,695,737,712,665,644,617,582,539);
                Ridge(dc,r,"#292952","#514473",2,32,548,610,658,723,772,789,827,775,748,680,618,596);
                Ridge(dc,r,"#1B2044","#272B55",2,67,637,696,761,811,838,871,914,933,869,822,768,686,637);
                Ridge(dc,r,"#131B39","#121B36",2,126,765,831,927,1012,1002,993,935,846,764);
            }
            var bmp=new RenderTargetBitmap(1600,900,96,96,PixelFormats.Pbgra32);
            bmp.Render(v); bmp.Freeze();
            dusk=new ImageBrush(bmp) {Stretch=Stretch.UniformToFill}; dusk.Freeze();
            return dusk;
        }
    }
}
