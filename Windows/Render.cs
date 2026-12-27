using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace OrbitWin {
internal static class Art {
    public static Color Ink=Color.FromArgb(31,39,55),Muted=Color.FromArgb(96,111,133),Blue=Color.FromArgb(20,104,198),Light=Color.FromArgb(245,247,251);
    public static Color Tint(Slot s){return s.ColorValue==0?Color.FromArgb(89,217,255):Color.FromArgb(s.ColorValue);}
    static Dictionary<string,Bitmap> images=new Dictionary<string,Bitmap>(StringComparer.Ordinal);
    public static void Clear(){foreach(var b in images.Values)b.Dispose();images.Clear();}
    public static Bitmap Picture(string path,string data){
        string key=String.IsNullOrEmpty(data)?path:data;
        if(String.IsNullOrEmpty(key))return null;
        Bitmap b;
        if(images.TryGetValue(key,out b))return b;
        try{
            if(!String.IsNullOrEmpty(data)){
                using(var mem=new MemoryStream(Convert.FromBase64String(data)))using(var src=Image.FromStream(mem))b=new Bitmap(src);
            }else if(File.Exists(path)){
                b=W.FileIcon(path);
            }
        }catch{}
        images[key]=b;return b;
    }
    public static string Import(string p){
        using(var image=Image.FromFile(p))using(var b=new Bitmap(192,192))using(var g=Graphics.FromImage(b))using(var ms=new MemoryStream()){
            double f=192.0/Math.Min(image.Width,image.Height);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(image,(float)(96-image.Width*f/2),(float)(96-image.Height*f/2),(float)(image.Width*f),(float)(image.Height*f));
            b.Save(ms,ImageFormat.Png);return Convert.ToBase64String(ms.ToArray());
        }
    }
    public static void Quality(Graphics g){
        g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
    }
    public static void Disk(Graphics g,float x,float y,float size,Color fill,Color line,float width){
        using(var b=new SolidBrush(fill))g.FillEllipse(b,x-size/2,y-size/2,size,size);
        using(var pen=new Pen(line,width))g.DrawEllipse(pen,x-size/2,y-size/2,size,size);
    }
    public static string SymbolFont(string text){
        return text!=null&&text.Length==1&&text[0]>=0xE000&&text[0]<=0xF8FF?"Segoe MDL2 Assets":"Segoe UI Symbol";
    }
    public static void Glyph(Graphics g,string text,float size,Color color){
        using(var font=new Font(SymbolFont(text),size,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(color))using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
            g.DrawString(text,font,brush,new RectangleF(-30,-30,60,60),fmt);
    }
    public static void DrawSlot(Graphics g,Config c,int parent,int idx,double angle,double r,double emphasis,bool edit){
        var state=g.Save();g.TranslateTransform((float)Geo.X(angle,r),(float)Geo.Y(angle,r));
        float z=1+(c.Zoom&&!edit?0.18f:0.04f)*(float)emphasis;g.ScaleTransform(z,z);
        Disk(g,0,1,61,Color.FromArgb(34,0,0,0),Color.Transparent,1);
        Disk(g,0,0,60,Color.FromArgb(222,21,27,39),Color.FromArgb(110,255,255,255),1);
        if(emphasis>0)Disk(g,0,0,59,Color.FromArgb((int)(80*emphasis),0,199,251),Color.FromArgb((int)(250*emphasis),61,215,255),2);
        Slot folder=parent<0?c.Slots[idx]:null;
        bool isFolder=folder!=null&&folder.Folder;
        string path=c.PathAt(parent,idx);
        Bitmap b=Picture(path,isFolder?folder.ImageData:null);
        if(b!=null){
            if(isFolder){
                using(var clip=new GraphicsPath())using(var attr=new ImageAttributes()){
                    clip.AddEllipse(-21,-21,42,42);g.SetClip(clip,CombineMode.Intersect);
                    if(folder.ColorValue!=0){Color k=Tint(folder);var matrix=new ColorMatrix();matrix.Matrix00=k.R/255f;matrix.Matrix11=k.G/255f;matrix.Matrix22=k.B/255f;attr.SetColorMatrix(matrix);}
                    g.DrawImage(b,new Rectangle(-21,-21,42,42),0,0,b.Width,b.Height,GraphicsUnit.Pixel,attr);
                }
            }else g.DrawImage(b,-20,-20,40,40);
        }else if(isFolder)Glyph(g,folder.Symbol,31,Tint(folder));
        else Glyph(g,String.IsNullOrEmpty(path)?(edit?"+":"−"):"?",22,Color.WhiteSmoke);
        g.Restore(state);
    }
    public static Icon TrayIcon(){
        using(var bitmap=new Bitmap(48,48))using(var g=Graphics.FromImage(bitmap)){
            Quality(g);Disk(g,24,24,46,Ink,Color.White,1);
            for(int i=0;i<8;i++)Disk(g,24+(float)Geo.X(i*Math.PI/4,15),24+(float)Geo.Y(i*Math.PI/4,15),7,Color.Cyan,Color.Transparent,1);
            IntPtr icon=bitmap.GetHicon();try{return (Icon)Icon.FromHandle(icon).Clone();}finally{DestroyIcon(icon);}
        }
    }
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
}
internal sealed class Overlay:Form {
    [StructLayout(LayoutKind.Sequential)]struct Header {
        public int size,width,height;public ushort planes,depth;public uint compression,imageSize;public int x,y;public uint used,important;
    }
    [DllImport("gdi32.dll")]static extern IntPtr CreateDIBSection(IntPtr dc,ref Header info,uint use,out IntPtr bits,IntPtr section,uint offset);
    IntPtr dc,dib,old;
    Bitmap canvas;
    Graphics graphics;
    public Overlay(){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;}
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams {get{var cp=base.CreateParams;cp.ExStyle|=0x80000|0x20|0x08000000|0x80;return cp;}}
    void Free(){
        if(graphics!=null){graphics.Dispose();graphics=null;}if(canvas!=null){canvas.Dispose();canvas=null;}
        if(dc!=IntPtr.Zero){W.SelectObject(dc,old);W.DeleteObject(dib);W.DeleteDC(dc);dc=IntPtr.Zero;}
    }
    protected override void Dispose(bool disposing){if(disposing)Free();base.Dispose(disposing);}
    public void PaintFrame(Engine e,double now){
        double show=e.Opening.Value(now);
        if(show<0.002){if(Visible)Hide();return;}
        double sc=e.Scale;
        int half=(int)Math.Ceiling(284*sc),n=2*half;
        if(canvas==null||canvas.Width!=n){
            Free();dc=W.CreateCompatibleDC(IntPtr.Zero);
            var info=new Header{size=40,width=n,height=-n,planes=1,depth=32};IntPtr bits;
            dib=CreateDIBSection(dc,ref info,0,out bits,IntPtr.Zero,0);
            if(dib==IntPtr.Zero)throw new InvalidOperationException("无法创建轮盘绘图表面");
            old=W.SelectObject(dc,dib);
            canvas=new Bitmap(n,n,n*4,PixelFormat.Format32bppPArgb,bits);
            graphics=Graphics.FromImage(canvas);Art.Quality(graphics);
        }
        Graphics g=graphics;g.ResetTransform();g.Clear(Color.Transparent);g.TranslateTransform(half,half);
        g.ScaleTransform((float)sc,(float)sc);
        PaintFan(g,e,now);
        var state=g.Save();float main=(float)(0.18+0.82*show);g.ScaleTransform(main,main);
        for(int i=0;i<8;i++)Art.DrawSlot(g,e.C,-1,i,i*Math.PI/4,104,e.Lights[i].Value(now),false);
        g.Restore(state);
        double q=e.Cross.Value(now);
        if(q>0.001){
            state=g.Save();double r=e.CrossRadius-23*(1-q),a=e.CrossAngle;
            g.TranslateTransform((float)Geo.X(a,r),(float)Geo.Y(a,r));g.ScaleTransform((float)q,(float)q);
            double h=e.Hot.Value(now);
            Art.Disk(g,0,0,36,Color.FromArgb((int)(245*q),(int)(136+116*h),36,46),Color.FromArgb((int)(123+120*h),255,255,255),1.5f);
            Art.Glyph(g,"×",24,Color.White);g.Restore(state);
        }
        g.Flush();
        Point pos=new Point(e.Center.X-half,e.Center.Y-half),zero=Point.Empty;Size sz=new Size(n,n);
        if(!Visible){Bounds=new Rectangle(pos,sz);Show();}
        var blend=new W.Blend{alpha=(byte)Math.Round(show*255),format=1};
        IntPtr screen=W.GetDC(IntPtr.Zero);
        try{if(!W.UpdateLayeredWindow(Handle,screen,ref pos,ref sz,dc,ref zero,0,ref blend,2))throw new System.ComponentModel.Win32Exception();}
        finally{W.ReleaseDC(IntPtr.Zero,screen);}
    }
    void PaintFan(Graphics g,Engine e,double t){
        double k=e.FanOpen.Value(t);
        if(k<0.005||e.Last<0||!e.C.Slots[e.Last].Folder)return;
        int[] list=e.C.Slots[e.Last].Members();if(list.Length==0)return;
        var st=g.Save();
        double a=e.Heading.Value(t), x=e.MidX.Value(t),y=e.MidY.Value(t);
        double ax=Geo.X(a,104),ay=Geo.Y(a,104);
        g.TranslateTransform((float)(ax*(1-k)+k*(x-Geo.X(a,196))),(float)(ay*(1-k)+k*(y-Geo.Y(a,196))));
        g.ScaleTransform((float)k,(float)k);
        float span=(float)((list.Length-1)*22.5);
        using(var pen=new Pen(Color.FromArgb((int)(133*k),14,20,31),72)){
            pen.StartCap=pen.EndCap=LineCap.Round;
            if(list.Length==1)Art.Disk(g,(float)Geo.X(a,196),(float)Geo.Y(a,196),72,pen.Color,Color.Transparent,1);
            else g.DrawArc(pen,-196,-196,392,392,(float)(a*180/Math.PI)-90-span/2,span);
        }
        for(int i=0;i<list.Length;i++)Art.DrawSlot(g,e.C,e.Last,list[i],a+(i-(list.Length-1)*0.5)*Geo.Step,196,e.Lights[8+list[i]].Value(t),false);
        g.Restore(st);
    }
}
}
