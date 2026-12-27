using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace OrbitWin {
internal sealed class Engine:IDisposable {
    public Config C;
    public readonly Tween Opening=new Tween(),FanOpen=new Tween(),Heading=new Tween(),MidX=new Tween(),MidY=new Tween(),Cross=new Tween(),Hot=new Tween();
    public Tween[] Lights=new Tween[13];
    public int Last=-1;
    public double Scale=1,CrossAngle,CrossRadius;
    public Point Center;
    public bool Paused,Testing;
    public int Candidate;
    public Func<Point,bool> CanTest;
    public Action<string> Report,Error;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Overlay overlay=new Overlay();
    readonly Timer ticks=new Timer{Interval=10};
    readonly W.MouseProc callback;
    readonly Control queue;
    IntPtr hook,closing,front;
    uint frontPid;
    const uint Mark=0x4f524254;
    int held,parent=-1,selected=-1,armed=-1,phase;
    double began,dpi=1,due=-1,expires,maxTravel,dirty;
    Point origin,last;
    bool hot;
    string closingPath;
    double Now{get{return clock.Elapsed.TotalMilliseconds;}}
    public Engine(Config c,Control q){
        C=c;queue=q;callback=Hook;
        for(int i=0;i<Lights.Length;i++)Lights[i]=new Tween();
        ticks.Tick+=Tick;
    }
    public void Start(){
        if(hook!=IntPtr.Zero)return;
        hook=W.SetWindowsHookEx(14,callback,W.GetModuleHandle(null),0);
        if(hook==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
        Paused=false;
    }
    public void Pause(){
        Paused=true;Testing=false;
        if(hook!=IntPtr.Zero){W.UnhookWindowsHookEx(hook);hook=IntPtr.Zero;}
        Reset(Now);
    }
    public void Dispose(){Pause();ticks.Dispose();overlay.Dispose();}
    public void Detect(){
        if(Paused){Report("请先恢复轮盘。");return;}
        Candidate=0;Testing=true;expires=Now+10000;Report("请在此窗口按下右键、中键或侧键。");ticks.Start();
    }
    public static string ButtonName(int b){return new[]{"无","右键","中键","侧键 1","侧键 2"}[b];}
    public void Changed(){if(phase!=0)Reset(Now);Last=-1;FanOpen.Snap(0);}
    void Replay(int b,bool up){
        uint flag=b==1?8u:b==2?32u:128u;
        W.mouse_event(up?flag*2:flag,0,0,b>2?(uint)(b-2):0,new UIntPtr(Mark));
    }
    void Later(Action a){if(!queue.IsDisposed)queue.BeginInvoke(a);}
    IntPtr Hook(int code,IntPtr msg,IntPtr ptr){
        if(code>=0&&!Paused){
            try{
                var ev=(W.Mouse)Marshal.PtrToStructure(ptr,typeof(W.Mouse));
                if(ev.extra.ToUInt64()!=Mark&&Handle((int)msg,ev))return new IntPtr(1);
            }catch(Exception ex){Reset(Now);Later(delegate{Error(ex.Message);});}
        }
        return W.CallNextHookEx(hook,code,msg,ptr);
    }
    bool Handle(int msg,W.Mouse ev){
        bool move=msg==0x200,down=msg==0x204||msg==0x207||msg==0x20B,up=msg==0x205||msg==0x208||msg==0x20C;
        if(!move&&!down&&!up)return false;
        if(move&&phase==0)return false;
        int b=move?held:(msg==0x204||msg==0x205?1:msg==0x207||msg==0x208?2:2+(int)(ev.data>>16));
        if(b<1||b>4)return false;
        double t=Now;Point p=ev.pt;
        if(down){
            if(phase!=0)return b==held;
            bool test=Testing&&CanTest(p);
            if(!test&&b!=1&&b!=C.Extra)return false;
            front=W.GetForegroundWindow();frontPid=W.WindowPid(front);
            held=b;phase=test?3:1;origin=last=p;began=t;dpi=W.Scale(p);maxTravel=0;
            if(test){Testing=false;expires=t+15000;Later(delegate{Report(ButtonName(b)+" 已按下，请松开。");});}
            ticks.Start();return true;
        }
        if(phase==0||b!=held)return false;
        last=p;double travel=Geo.Length(p.X-origin.X,p.Y-origin.Y)/dpi;
        if(phase==3){
            if(t-began<C.Delay)maxTravel=Math.Max(maxTravel,travel);
            if(up){
                Candidate=b;string report=ButtonName(b)+"   ·   "+(int)(t-began)+" ms   ·   最大位移 "+Math.Round(maxTravel)+" pt";
                Reset(t);Later(delegate{Report(report);});
            }
            return up;
        }
        if(phase==1){
            int action=Geo.Press(t-began,C.Delay,travel,up,C.Tolerance);
            if(action==2){
                Reset(t);Replay(b,false);if(up)Replay(b,true);return up;
            }
            if(action==1)Reveal(t);
        }
        if(phase==2){
            Track(t,up);
            if(up){
                IntPtr before=front,released=W.GetForegroundWindow();uint originalPid=frontPid;
                IntPtr target=hot?closing:IntPtr.Zero;string exe=closingPath;
                string path=selected<0?"":C.PathAt(parent,selected);
                Reset(t);
                Later(delegate{
                    try{if(target!=IntPtr.Zero)W.CloseWindow(target,exe);else if(!String.IsNullOrEmpty(path))W.SelectPage(path,before,originalPid,released);}
                    catch(Exception ex){Error(ex.Message);}
                });
            }
        }
        return up;
    }
    void Invalidate(double t){dirty=t+140;ticks.Start();}
    void ClearQuit(double t){
        due=-1;armed=-1;closing=IntPtr.Zero;hot=false;Hot.To(0,t,80);Cross.To(0,t,80);
    }
    void Light(double t){
        for(int i=0;i<13;i++)Lights[i].To((i==(parent<0?selected:parent)||(parent>=0&&selected>=0&&i==selected+8))?1:0,t,80);
        Invalidate(t);
    }
    void Reset(double t){
        phase=0;held=0;selected=parent=-1;ClearQuit(t);
        Opening.To(0,t,100);FanOpen.To(0,t,100);Light(t);
    }
    void Reveal(double t){
        Rectangle f=Screen.FromPoint(origin).WorkingArea;
        int margin=192;foreach(var s in C.Slots)if(s.Folder)margin=282;
        Scale=Math.Min(dpi*C.Percent/100.0,Math.Min(f.Width,f.Height)/(2.0*margin));
        double m=Scale*margin;
        Center=new Point((int)Math.Round(Geo.Limit(origin.X,f.Left+m,f.Right-m)),(int)Math.Round(Geo.Limit(origin.Y,f.Top+m,f.Bottom-m)));
        phase=2;Opening.To(1,t,100);Invalidate(t);Track(t,false);
    }
    void Folder(int key,double t){
        bool sliding=parent>=0;ClearQuit(t);selected=-1;parent=Last=key;
        double a=key*2*Geo.Step;
        if(sliding){
            Heading.To(Heading.Value(t)+Math.IEEERemainder(a-Heading.Value(t),2*Math.PI),t,100);
            MidX.To(Geo.X(a,196),t,100);MidY.To(Geo.Y(a,196),t,100);
        }else{Heading.Snap(a);MidX.Snap(Geo.X(a,196));MidY.Snap(Geo.Y(a,196));}
        FanOpen.To(1,t,100);Light(t);
    }
    void Track(double t,bool up){
        double x=(last.X-Center.X)/Scale,y=(last.Y-Center.Y)/Scale;
        int root=Geo.Sector(x,y,Geo.Length(last.X-origin.X,last.Y-origin.Y)/dpi,C.Radius);
        if(parent>=0&&root!=parent&&(root<0||Geo.Length(x,y)<=110||Geo.Hit(root*2*Geo.Step,x,y,104,32))){
            if(!up&&root>=0&&C.Slots[root].Members().Length>0)Folder(root,t);
            else{ClearQuit(t);parent=selected=-1;FanOpen.To(0,t,100);Light(t);}
        }
        int index=root;double angle=root*2*Geo.Step;
        if(parent>=0){
            int[] ids=C.Slots[parent].Members();
            int k=Geo.Fan(parent,ids.Length,x,y,Array.IndexOf(ids,armed));
            index=k<0?-1:ids[k];angle=Geo.Angle(parent,k,ids.Length);
        }
        if(index!=selected){ClearQuit(t);selected=index;Light(t);}
        if(index<0)return;
        double radius=parent<0?104:196;
        if(armed==index){
            bool nowHot=Geo.Hit(angle,x,y,radius+62,18);
            if(nowHot!=hot){hot=nowHot;Hot.To(hot?1:0,t,80);Invalidate(t);}
            return;
        }
        bool folder=parent<0&&C.Slots[index].Folder;
        if(up||(!folder&&(!Geo.Hit(angle,x,y,radius,C.Zoom?35.4:30)||String.IsNullOrEmpty(C.PathAt(parent,index))))){due=-1;return;}
        if(due==-1)due=t+120;
    }
    void Dwell(double t){
        due=-2;if(selected<0)return;
        if(parent<0&&C.Slots[selected].Folder){
            if(C.Slots[selected].Members().Length>0){Folder(selected,t);Track(t,false);}
            return;
        }
        closingPath=W.Resolve(C.PathAt(parent,selected));closing=W.Find(closingPath);
        if(closing==IntPtr.Zero)return;
        armed=selected;
        if(parent<0)CrossAngle=selected*2*Geo.Step;
        else{int[] ids=C.Slots[parent].Members();CrossAngle=Geo.Angle(parent,Array.IndexOf(ids,selected),ids.Length);}
        CrossRadius=parent<0?166:258;Cross.To(1,t,80);Invalidate(t);
    }
    void Tick(object sender,EventArgs args){
        try{
            double t=Now;
            if(Testing&&t>=expires){Testing=false;Report("未收到按键，请检查鼠标软件的按键映射。");}
            if(phase==3&&t>=expires){Reset(t);Report("未收到松开事件。");}
            if(phase==1&&t-began>=C.Delay)Reveal(t);
            if(phase==2&&due>=0&&t>=due)Dwell(t);
            if(dirty>0){
                overlay.PaintFrame(this,t);
                if(t>=dirty)dirty=0;
            }
            if(!Testing&&phase==0&&dirty==0)ticks.Stop();
        }catch(Exception ex){Pause();ticks.Stop();overlay.Hide();Error(ex.Message);}
    }
}
}
