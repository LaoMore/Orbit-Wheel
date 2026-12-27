using System;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;
using System.Collections.Generic;
namespace OrbitWin {
internal static class W {
    [StructLayout(LayoutKind.Sequential)] internal struct Mouse {public Point pt;public uint data,flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Sequential)] internal struct Blend {public byte op,flags,alpha,format;}
    internal delegate IntPtr MouseProc(int code,IntPtr msg,IntPtr data);
    internal delegate bool EnumProc(IntPtr hwnd,IntPtr data);
    [DllImport("user32.dll",SetLastError=true)]internal static extern IntPtr SetWindowsHookEx(int kind,MouseProc proc,IntPtr mod,uint thread);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]internal static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")]internal static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")]internal static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr msg,IntPtr data);
    [DllImport("user32.dll")]internal static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);
    [DllImport("user32.dll")]internal static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")]internal static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll")]internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")]internal static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")]internal static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")]internal static extern IntPtr SelectObject(IntPtr dc,IntPtr o);
    [DllImport("user32.dll",SetLastError=true)]internal static extern bool UpdateLayeredWindow(IntPtr h,IntPtr screen,ref Point pos,ref Size sz,IntPtr src,ref Point zero,int key,ref Blend blend,int flags);
    [DllImport("user32.dll")]internal static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")]internal static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]internal static extern IntPtr MonitorFromPoint(Point p,uint flags);
    [DllImport("shcore.dll")]internal static extern int GetDpiForMonitor(IntPtr h,int type,out uint x,out uint y);
    [DllImport("user32.dll")]internal static extern bool EnumWindows(EnumProc proc,IntPtr data);
    [DllImport("user32.dll")]internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]internal static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")]internal static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32.dll")]internal static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]internal static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")]internal static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
    [DllImport("kernel32.dll")]internal static extern IntPtr OpenProcess(uint access,bool inherit,uint id);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]internal static extern bool QueryFullProcessImageName(IntPtr h,uint flags,StringBuilder path,ref int len);
    [DllImport("kernel32.dll")]internal static extern bool CloseHandle(IntPtr h);
    internal static double Scale(Point p){
        try{uint x,y;if(GetDpiForMonitor(MonitorFromPoint(p,2),0,out x,out y)==0&&x>0)return x/96.0;}catch{}
        return 1;
    }
    internal static string ProcessPath(IntPtr h){
        uint pid;GetWindowThreadProcessId(h,out pid);
        if(pid==0||pid==Self)return "";
        IntPtr ph=OpenProcess(0x1000,false,pid);if(ph==IntPtr.Zero)return "";
        try{int n=4096;StringBuilder b=new StringBuilder(n);return QueryFullProcessImageName(ph,0,b,ref n)?b.ToString():"";}finally{CloseHandle(ph);}
    }
    static readonly uint Self=(uint)Process.GetCurrentProcess().Id;
    internal static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    internal static IntPtr Find(string exe){
        if(String.IsNullOrEmpty(exe)||Same(Path.GetFileName(exe),"explorer.exe"))return IntPtr.Zero;
        IntPtr result=IntPtr.Zero;
        EnumWindows(delegate(IntPtr h,IntPtr unused){
            if(IsWindowVisible(h)&&Same(ProcessPath(h),exe)){result=h;return false;}return true;
        },IntPtr.Zero);
        return result;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct ShellInfo {
        internal IntPtr icon;
        internal int index;
        internal uint attributes;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string display;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] public string kind;
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SHGetFileInfo(string path,uint attrs,out ShellInfo info,uint size,uint flags);
    [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
    internal static Bitmap FileIcon(string path){
        ShellInfo info;
        if(SHGetFileInfo(path,0,out info,(uint)Marshal.SizeOf(typeof(ShellInfo)),0x100)==IntPtr.Zero||info.icon==IntPtr.Zero)return null;
        try{using(Icon icon=Icon.FromHandle(info.icon))return icon.ToBitmap();}
        finally{DestroyIcon(info.icon);}
    }
    internal static string Resolve(string path){
        if(String.IsNullOrEmpty(path))return "";
        if(Same(Path.GetExtension(path),".exe"))return path;
        if(!Same(Path.GetExtension(path),".lnk"))return "";
        try{
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link=shell.CreateShortcut(path);
            string target=link.TargetPath;
            return Same(Path.GetExtension(target),".exe")?target:"";
        }catch{return "";}
    }
    [DllImport("user32.dll")]internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder name,int length);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll",SetLastError=true)]static extern uint SendInput(uint count,[In] KeyInput[] events,int size);
    // INPUT contains a pointer-aligned union whose largest member is MOUSEINPUT.
    [StructLayout(LayoutKind.Sequential)]internal struct Keyboard {
        public ushort key,scan;public uint flags,time;public UIntPtr extra;
    }
    [StructLayout(LayoutKind.Explicit)]internal struct InputUnion {
        [FieldOffset(0)]public Mouse mouse;
        [FieldOffset(0)]public Keyboard key;
    }
    [StructLayout(LayoutKind.Sequential)]internal struct KeyInput {
        public uint kind;public InputUnion payload;
    }
    static KeyInput Stroke(ushort key,bool up){
        return new KeyInput{kind=1,payload=new InputUnion{key=new Keyboard{key=key,flags=up?2u:0u}}};
    }
    internal static uint WindowPid(IntPtr h){
        uint pid=0;if(h!=IntPtr.Zero)GetWindowThreadProcessId(h,out pid);return pid;
    }
    internal static bool Stable(IntPtr before,IntPtr released,IntPtr current,uint pid,uint now){
        return before!=IntPtr.Zero&&before==released&&before==current&&pid!=0&&pid==now;
    }
    internal static bool MatchesPage(string exe,string actual,string kind){
        if(String.IsNullOrEmpty(exe)||!Same(exe,actual)||String.IsNullOrEmpty(kind)||kind=="#32770")return false;
        return !Same(Path.GetFileName(exe),"explorer.exe")||kind=="CabinetWClass"||kind=="ExploreWClass";
    }
    internal static void SelectPage(string path,IntPtr before,uint pid,IntPtr released){
        if(!Stable(before,released,GetForegroundWindow(),pid,WindowPid(before)))return;
        string exe=Resolve(path),actual=ProcessPath(before);
        if(String.IsNullOrEmpty(exe)||!Same(exe,actual)){Open(path);return;}
        StringBuilder name=new StringBuilder(256);
        GetClassName(before,name,name.Capacity);
        if(!MatchesPage(exe,actual,name.ToString())){
            if(name.ToString()=="Progman"||name.ToString()=="WorkerW")Open(path);
            return;
        }
        KeyInput[] keys={Stroke(0x11,false),Stroke(0x57,false),Stroke(0x57,true),Stroke(0x11,true)};
        foreach(int k in new int[]{0x10,0x11,0x12,0x5B,0x5C,0x57})
            if(GetAsyncKeyState(k)<0)return;
        if(!Stable(before,released,GetForegroundWindow(),pid,WindowPid(before)))return;
        int size=Marshal.SizeOf(typeof(KeyInput));
        uint sent=SendInput(4,keys,size);
        if(sent==4)return;
        if(sent==2)SendInput(2,new KeyInput[]{keys[2],keys[3]},size);
        else if(sent==1||sent==3)SendInput(1,new KeyInput[]{keys[3]},size);
        throw new InvalidOperationException("未能发送 Ctrl+W，请检查目标应用的权限。");
    }
    internal static void PageTests(){
        IntPtr a=new IntPtr(1),b=new IntPtr(2);
        Geo.Check(Stable(a,a,a,10,10));
        Geo.Check(!Stable(a,b,a,10,10)&&!Stable(a,a,b,10,10)&&!Stable(a,a,a,10,11));
        Geo.Check(!Stable(IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,0,0));
        Geo.Check(MatchesPage("Browser.exe","browser.EXE","Chrome_WidgetWin_1"));
        Geo.Check(!MatchesPage("a.exe","b.exe","Window")&&!MatchesPage("a.exe","a.exe","#32770"));
        Geo.Check(!MatchesPage("explorer.exe","explorer.exe","Progman"));
        Geo.Check(MatchesPage("explorer.exe","explorer.exe","CabinetWClass"));
        Geo.Check(Marshal.SizeOf(typeof(KeyInput))==(IntPtr.Size==8?40:28));
        Geo.Check(Stroke(0x57,true).payload.key.flags==2);
    }
    internal static void Open(string path){
        if(!File.Exists(path))throw new FileNotFoundException("应用已移走，请重新选择。",path);
        IntPtr h=Same(Path.GetExtension(path),".exe")?Find(path):IntPtr.Zero;
        if(h!=IntPtr.Zero){if(IsIconic(h))ShowWindowAsync(h,9);SetForegroundWindow(h);return;}
        Process.Start(new ProcessStartInfo(path){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(path)});
    }
    internal static void CloseWindow(IntPtr h,string exe){
        if(h==IntPtr.Zero||String.IsNullOrEmpty(exe)||!Same(ProcessPath(h),exe)||Same(Path.GetFileName(exe),"explorer.exe"))return;
        if(!PostMessage(h,0x10,IntPtr.Zero,IntPtr.Zero))throw new InvalidOperationException("窗口未接受关闭请求，请检查程序权限。");
    }
}
}
