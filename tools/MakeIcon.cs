using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;

class MakeIcon
{
    static GraphicsPath Round(float x,float y,float w,float h,float r)
    {
        GraphicsPath p=new GraphicsPath();
        p.AddArc(x,y,2*r,2*r,180,90);
        p.AddArc(x+w-2*r,y,2*r,2*r,270,90);
        p.AddArc(x+w-2*r,y+h-2*r,2*r,2*r,0,90);
        p.AddArc(x,y+h-2*r,2*r,2*r,90,90);
        p.CloseFigure();
        return p;
    }
    static void Main()
    {
        int[] sizes={16,20,24,32,40,48,64,128,256};
        var images=new List<byte[]>();
        foreach(int size in sizes)
        using(Bitmap bitmap=new Bitmap(size,size))
        using(Graphics g=Graphics.FromImage(bitmap))
        using(var stream=new MemoryStream())
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(size/64f,size/64f);
            using(var brush=new LinearGradientBrush(new Point(8,3),new Point(59,61),Color.FromArgb(141,110,255),Color.FromArgb(77,55,205)))
                g.FillPath(brush,Round(1,1,62,62,16));
            g.FillPath(Brushes.White,Round(12,13,18,38,5));
            g.FillPath(Brushes.White,Round(35,13,17,16,4.5f));
            using(var accent=new SolidBrush(Color.FromArgb(162,250,223))) g.FillPath(accent,Round(35,34,17,17,4.5f));
            bitmap.Save(stream,ImageFormat.Png);
            images.Add(stream.ToArray());
        }
        using(BinaryWriter output=new BinaryWriter(File.Create(@"assets\Deskloom.ico")))
        {
            output.Write((ushort)0); output.Write((ushort)1); output.Write((ushort)sizes.Length);
            int offset=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++)
            {
                output.Write((byte)sizes[i]); output.Write((byte)sizes[i]); output.Write((ushort)0);
                output.Write((ushort)1); output.Write((ushort)32); output.Write(images[i].Length); output.Write(offset);
                offset+=images[i].Length;
            }
            foreach(var image in images) output.Write(image);
        }
    }
}
