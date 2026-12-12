using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

// Code-native icon artwork, drawn at each output size from the same vector geometry.
class MakeIcon {
    static GraphicsPath Rounded(float x,float y,float w,float h,float r) {
        var p=new GraphicsPath();p.AddArc(x,y,r*2,r*2,180,90);p.AddArc(x+w-r*2,y,r*2,r*2,270,90);
        p.AddArc(x+w-r*2,y+h-r*2,r*2,r*2,0,90);p.AddArc(x,y+h-r*2,r*2,r*2,90,90);p.CloseFigure();return p;
    }
    static GraphicsPath Bolt(){
        var p=new GraphicsPath();p.StartFigure();
        p.AddBezier(146,30,151,30,151,33,148,40);p.AddLine(148,40,130,91);p.AddLine(130,91,179,91);
        p.AddBezier(179,91,186,91,187,94,182,101);p.AddLine(182,101,110,210);
        p.AddBezier(110,210,105,218,102,216,105,206);p.AddLine(105,206,120,143);p.AddLine(120,143,79,143);
        p.AddBezier(79,143,72,143,72,140,77,132);p.AddLine(77,132,137,36);p.AddBezier(137,36,140,31,142,30,146,30);p.CloseFigure();return p;
    }
    static void Star(Graphics g,float x,float y,float radius,Color color){
        using(var p=new GraphicsPath())using(var b=new SolidBrush(color)){
            p.AddPolygon(new[]{new PointF(x,y-radius),new PointF(x+radius*.25f,y-radius*.25f),new PointF(x+radius,y),
                new PointF(x+radius*.25f,y+radius*.25f),new PointF(x,y+radius),new PointF(x-radius*.25f,y+radius*.25f),
                new PointF(x-radius,y),new PointF(x-radius*.25f,y-radius*.25f)});g.FillPath(b,p);
        }
    }
    static Bitmap Render(int size){
        int sample=4;var big=new Bitmap(size*sample,size*sample,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(big)){
            g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.ScaleTransform(size*sample/256f,size*sample/256f);
            using(var shadow=Rounded(12,17,232,232,54))using(var brush=new SolidBrush(Color.FromArgb(45,2,30,38)))g.FillPath(brush,shadow);
            using(var tile=Rounded(12,9,232,232,54)){
                using(var bg=new LinearGradientBrush(new PointF(25,9),new PointF(225,241),Color.FromArgb(14,90,103),Color.FromArgb(4,53,64)))g.FillPath(bg,tile);
                using(var line=new Pen(Color.FromArgb(100,84,188,179),2))g.DrawPath(line,tile);
            }
            if(size>=24){Star(g,199,65,10,Color.FromArgb(208,245,243,217));Star(g,53,175,8,Color.FromArgb(120,100,223,200));}
            using(var bolt=Bolt()){
                var save=g.Save();g.TranslateTransform(1,7);using(var shadow=new SolidBrush(Color.FromArgb(95,0,29,34)))g.FillPath(shadow,bolt);g.Restore(save);
                using(var fill=new LinearGradientBrush(new PointF(105,38),new PointF(148,200),Color.FromArgb(255,232,102),Color.FromArgb(255,174,37)))g.FillPath(fill,bolt);
                using(var outline=new Pen(Color.FromArgb(5,44,55),size<24?9:7)){outline.LineJoin=LineJoin.Round;g.DrawPath(outline,bolt);}
            }
            if(size>=32){
                using(var highlight=new Pen(Color.FromArgb(180,255,255,222),5)){highlight.StartCap=highlight.EndCap=LineCap.Round;g.DrawLine(highlight,137,49,111,92);}
            }
            using(var ink=new SolidBrush(Color.FromArgb(5,44,55))){g.FillEllipse(ink,108,108,9,12);g.FillEllipse(ink,134,108,9,12);}
            if(size>=24){using(var cheeks=new SolidBrush(Color.FromArgb(235,245,119,59))){g.FillEllipse(cheeks,100,123,12,7);g.FillEllipse(cheeks,143,123,12,7);}}
            using(var smile=new GraphicsPath())using(var pen=new Pen(Color.FromArgb(5,44,55),4)){
                smile.AddBezier(119,126,123,133,132,134,137,126);pen.StartCap=pen.EndCap=LineCap.Round;g.DrawPath(pen,smile);
            }
        }
        var result=new Bitmap(size,size,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(result)){
            g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            using(var attributes=new ImageAttributes()){attributes.SetWrapMode(WrapMode.TileFlipXY);g.DrawImage(big,new Rectangle(0,0,size,size),0,0,big.Width,big.Height,GraphicsUnit.Pixel,attributes);}
        }
        big.Dispose();return result;
    }
    static int Main(string[] args){
        string output=args[0];Directory.CreateDirectory(output);int[] sizes={16,20,24,32,40,48,64,96,128,256};var frames=new byte[sizes.Length][];
        for(int i=0;i<sizes.Length;i++)using(var bmp=Render(sizes[i]))using(var bytes=new MemoryStream()){
            bmp.Save(bytes,ImageFormat.Png);frames[i]=bytes.ToArray();bmp.Save(Path.Combine(output,"lightning-"+sizes[i]+".png"),ImageFormat.Png);
        }
        using(var file=File.Create(Path.Combine(output,"lightning.ico")))using(var writer=new BinaryWriter(file)){
            writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);int offset=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++){
                writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((byte)0);writer.Write((byte)0);
                writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(frames[i].Length);writer.Write(offset);offset+=frames[i].Length;
            }
            foreach(var bytes in frames)writer.Write(bytes);
        }
        using(var contact=new Bitmap(600,236))using(var g=Graphics.FromImage(contact)){
            g.Clear(Color.FromArgb(242,246,248));
            using(var icon=Render(196))g.DrawImageUnscaled(icon,20,20);
            int x=244;foreach(int size in new[]{16,24,32,48,64})using(var icon=Render(size)){g.DrawImageUnscaled(icon,x,108-size/2);x+=size+12;}
            using(var font=new Font("Segoe UI",11))g.DrawString("16 / 24 / 32 / 48 / 64 px",font,Brushes.SlateGray,244,166);
            contact.Save(Path.Combine(output,"icon-preview.png"),ImageFormat.Png);
        }
        Console.WriteLine("Created 10-resolution ICO and PNG previews.");return 0;
    }
}
