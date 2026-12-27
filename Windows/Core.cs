using System;
using System.IO;
using System.Text;
using System.Runtime.Serialization.Json;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Collections.Generic;

namespace OrbitWin {
public class Slot {
    public string App="", Title="", Symbol="★", ImageData="";
    public int ColorValue;
    public string[] Children;
    [System.Runtime.Serialization.IgnoreDataMember]
    public bool Folder {get{return Children!=null;}}
    public int[] Members() {
        List<int> ids=new List<int>();
        if(Folder)for(int i=0;i<5;i++)if(!String.IsNullOrEmpty(Children[i]))ids.Add(i);
        return ids.ToArray();
    }
    public void MakeFolder(){
        if(Folder)return;
        Children=new string[]{App,"","","",""};App="";Title="应用夹";Symbol="★";
    }
}
public class Config {
    public Slot[] Slots;
    public int Delay=280, Tolerance=16, Radius=40, Percent=100, Extra=0;
    public bool Zoom=true;
    public Config(){
        Slots=new Slot[8];
        string win=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string[] defaults={"explorer.exe","notepad.exe","calc.exe","mspaint.exe","cmd.exe","taskmgr.exe","control.exe","charmap.exe"};
        for(int i=0;i<8;i++){
            Slots[i]=new Slot();
            string path=Path.Combine(i==0?win:Environment.SystemDirectory,defaults[i]);
            if(File.Exists(path))Slots[i].App=path;
        }
    }
    public bool Valid(){
        if(Slots==null||Slots.Length!=8||Delay<80||Delay>800||Tolerance<4||Tolerance>100||Radius<20||Radius>64||Percent<60||Percent>150||Extra<0||Extra>4||Extra==1)return false;
        foreach(Slot s in Slots)if(s==null||(s.Folder&&s.Children.Length!=5))return false;
        return true;
    }
    public string PathAt(int p,int i){return p<0?Slots[i].App:Slots[p].Children[i];}
    public void Assign(int p,int i,string path){if(p<0)Slots[i]=new Slot{App=path};else Slots[p].Children[i]=path;}
    public void Swap(int p,int a,int b){
        if(p<0){Slot t=Slots[a];Slots[a]=Slots[b];Slots[b]=t;}
        else {string t=PathAt(p,a);Assign(p,a,PathAt(p,b));Assign(p,b,t);}
    }
    public byte[] Encode(){
        using(var m=new MemoryStream()){new DataContractJsonSerializer(typeof(Config)).WriteObject(m,this);return m.ToArray();}
    }
    public static Config Decode(byte[] bytes){
        using(var m=new MemoryStream(bytes)){
            Config c=(Config)new DataContractJsonSerializer(typeof(Config)).ReadObject(m);
            if(c==null||!c.Valid())throw new InvalidDataException("配置格式不正确");
            return c;
        }
    }
    public static Config Read(){return File.Exists(Setup.Json)?Decode(File.ReadAllBytes(Setup.Json)):new Config();}
    public void Save(){
        Directory.CreateDirectory(Setup.Data);
        string tmp=Setup.Json+".tmp";
        File.WriteAllBytes(tmp,Encode());
        if(File.Exists(Setup.Json))File.Replace(tmp,Setup.Json,Setup.Json+".bak");else File.Move(tmp,Setup.Json);
    }
}
internal static class Geo {
    internal const double Step=Math.PI/8;
    internal static double Limit(double x,double low,double high){return Math.Max(low,Math.Min(high,x));}
    internal static double Length(double x,double y){return Math.Sqrt(x*x+y*y);}
    internal static double X(double a,double r){return Math.Sin(a)*r;}
    internal static double Y(double a,double r){return -Math.Cos(a)*r;}
    internal static double Angle(int folder,int rank,int count){return folder*Step*2+(rank-(count-1)*0.5)*Step;}
    internal static bool Hit(double a,double x,double y,double dist,double r){return Length(x-X(a,dist),y-Y(a,dist))<=r;}
    internal static int Sector(double x,double y,double travel,double radius){
        if(travel<12||Length(x,y)<radius)return -1;
        return (int)Math.Floor(Math.Atan2(x,-y)/(Step*2)+8.5)%8;
    }
    internal static int Fan(int p,int count,double x,double y,int armed){
        if(p<0||count<1||count>5)return -1;
        double r=Length(x,y);if(r<160||r>277)return -1;
        double d=Math.IEEERemainder(Math.Atan2(x,-y)-p*Step*2,2*Math.PI);
        int k=(int)Math.Floor(d/Step+count*0.5);
        if(k<0||k>=count)return -1;
        if(r>232)return k==armed?k:-1;
        if(Math.Abs(d)>(count-1)*Step/2&&!Hit(Angle(p,k,count),x,y,196,36))return -1;
        return k;
    }
    internal static int Press(double elapsed,int delay,double travel,bool up,int tolerance){
        return elapsed>=delay?1:(up||travel>=tolerance?2:0);
    }
    internal static double Ease(double x){x=Limit(x,0,1);return x*x*(3-2*x);}
    internal static void Check(bool value){if(!value)throw new Exception("Orbit Wheel 自检失败");}
    internal static void Test(){
        Config c=new Config();c.Slots[0].App="sample.exe";c.Slots[0].MakeFolder();c.Swap(0,0,4);c.Swap(-1,0,7);
        c.Delay=80;c.Percent=150;c.Tolerance=100;c.Extra=4;
        Config next=Config.Decode(c.Encode());Check(next.PathAt(7,4)=="sample.exe"&&next.Percent==150&&next.Extra==4);
        Check(Press(79,80,99,false,100)==0&&Press(80,80,100,false,100)==1&&Press(79,80,100,false,100)==2&&Press(20,80,0,true,16)==2);
        Config full=new Config();
        for(int p=0;p<8;p++){
            full.Slots[p].MakeFolder();
            full.Slots[p].Title="工具 "+p;
            for(int k=0;k<5;k++)full.Assign(p,k,"D:\\应用\\"+p+"-"+k+".exe");
        }
        Config decoded=Config.Decode(full.Encode());
        for(int p=0;p<8;p++)for(int k=0;k<5;k++)Check(decoded.PathAt(p,k)==full.PathAt(p,k));
        for(int limit=4;limit<=100;limit+=2)for(int delay=80;delay<=800;delay+=10){
            Check(Press(delay-1,delay,limit-1,false,limit)==0);
            Check(Press(delay,delay,limit,false,limit)==1);
            Check(Press(delay-1,delay,limit,false,limit)==2);
            Check(Press(delay-1,delay,0,true,limit)==2);
        }
        for(int i=0;i<8;i++)for(int n=1;n<=5;n++)for(int j=0;j<n;j++){
            double a=Angle(i,j,n);
            Check(Sector(X(i*Step*2,104),Y(i*Step*2,104),104,40)==i);
            Check(Fan(i,n,X(a,196),Y(a,196),-1)==j);
            Check(Fan(i,n,X(a,258),Y(a,258),j)==j);
            Check(Fan(i,n,X(a,258),Y(a,258),-1)==-1);
            for(int percent=60;percent<=150;percent+=5){
                double scale=percent/100.0;
                for(int dpi=96;dpi<=192;dpi+=24){
                    double z=scale*dpi/96;
                    double x=Math.Round(X(a,196)*z)/z,y=Math.Round(Y(a,196)*z)/z;
                    Check(Fan(i,n,x,y,-1)==j);
                    Check(Hit(a,x,y,196,30));
                    Check(!Hit(a,x,y,258,18));
                    Check(Fan(i,n,X(a,150),Y(a,150),j)==-1);
                }
            }
        }
    }
}
internal class Tween {
    public double Start,End,At,Duration=1;
    public double Value(double t){return Start+(End-Start)*Geo.Ease((t-At)/Duration);}
    public void To(double v,double now,double ms){
        if(v==End)return; Start=Value(now);End=v;At=now;Duration=ms;
    }
    public bool Moving(double t){return t<At+Duration&&Start!=End;}
    public void Snap(double v){Start=End=v;At=0;}
}
}
