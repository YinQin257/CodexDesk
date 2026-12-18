using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

class DeskIcon {
    static Color C(string hex){return ColorTranslator.FromHtml("#"+hex);}
    static GraphicsPath Tile(){
        var p=new GraphicsPath();
        p.AddArc(5,5,108,108,180,90);
        p.AddArc(143,5,108,108,270,90);
        p.AddArc(143,143,108,108,0,90);
        p.AddArc(5,143,108,108,90,90);
        p.CloseFigure();return p;
    }
    static GraphicsPath Arrow(bool tiny){
        var p=new GraphicsPath();
        float w=tiny?24:21;
        p.AddBezier(35,124,35,79,67,46,111,46);
        p.AddLine(111,46,146,46);
        p.AddLine(146,46,146,38);
        p.AddBezier(146,38,146,33,151,32,154,35);
        p.AddLine(154,35,186,54);
        p.AddBezier(186,54,190,57,190,60,186,63);
        p.AddLine(186,63,154,79);
        p.AddBezier(154,79,151,82,146,81,146,78);
        p.AddLine(146,78,146,46+w);
        p.AddLine(146,46+w,111,46+w);
        p.AddBezier(111,46+w,80,46+w,35+w,94,35+w,124);
        p.AddArc(35,124-w/2,w,w,0,180);
        p.CloseFigure();return p;
    }
    static byte[] Render(int size){
        bool tiny=size<=24;
        using(var img=new Bitmap(size*4,size*4))
        using(var g=Graphics.FromImage(img)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(size/64f,size/64f);
            using(var tile=Tile())
            using(var fill=new LinearGradientBrush(new Point(50,0),new Point(192,256),C("10AB95"),C("013449"))){
                fill.InterpolationColors=new ColorBlend{Colors=new[]{C("10A993"),C("006961"),C("032C43")},Positions=new[]{0f,.52f,1f}};
                g.FillPath(fill,tile);
            }
            using(var arrow=Arrow(tiny))
            using(var mint=new SolidBrush(C("74FCD5"))){
                g.FillPath(Brushes.White,arrow);
                g.TranslateTransform(256,256);g.RotateTransform(180);
                g.FillPath(mint,arrow);
                g.ResetTransform();g.ScaleTransform(size/64f,size/64f);
            }
            float r=tiny?23:20;
            g.FillEllipse(Brushes.White,128-r,111-r,2*r,2*r);
            using(var body=new GraphicsPath()){
                body.AddBezier(91,163,94,130,162,130,165,163);
                body.AddBezier(165,163,166,173,90,173,91,163);
                g.FillPath(Brushes.White,body);
            }
            using(var bmp=new Bitmap(size,size))
            using(var dst=Graphics.FromImage(bmp))
            using(var ms=new MemoryStream()){
                dst.InterpolationMode=InterpolationMode.HighQualityBicubic;
                dst.PixelOffsetMode=PixelOffsetMode.HighQuality;
                dst.DrawImage(img,new Rectangle(0,0,size,size));
                bmp.Save(ms,ImageFormat.Png);return ms.ToArray();
            }
        }
    }
    static void Main(){
        int[] sizes={16,20,24,32,40,48,64,96,128,256};
        using(var w=new BinaryWriter(File.Create("CodexDesk.ico"))){
            w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            var frames=new List<byte[]>();
            foreach(int s in sizes){
                byte[] b=Render(s);frames.Add(b);
                w.Write((byte)s);w.Write((byte)s);w.Write((short)0);
                w.Write((short)1);w.Write((short)32);w.Write(b.Length);w.Write(offset);offset+=b.Length;
                if(s==256)File.WriteAllBytes("CodexDesk.png",b);
            }
            foreach(var b in frames)w.Write(b);
        }
    }
}

