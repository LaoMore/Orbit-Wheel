using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using Microsoft.Win32;
using System.Windows.Forms;
using System.Threading;
using System.Reflection;
using System.Drawing;
using System.Security.Principal;
[assembly:AssemblyTitle("Orbit Wheel")]
[assembly:AssemblyProduct("Orbit Wheel")]
[assembly:AssemblyVersion("1.0.0.0")]
[assembly:AssemblyFileVersion("1.0.0.0")]
[assembly:AssemblyInformationalVersion("1.0.0")]
namespace OrbitWin {
internal static class Setup {
    static readonly string Root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    internal static readonly string Dir=Path.Combine(Root,"Programs","OrbitWheel");
    internal static readonly string Data=Path.Combine(Root,"OrbitWheel");
    internal static readonly string Json=Path.Combine(Data,"config.json");
    internal static readonly string App=Path.Combine(Dir,"Orbit Wheel.exe");
    static readonly string Legacy=Path.Combine(Dir,"Orbit.exe");
    internal static readonly string Backup=Path.Combine(Dir,"Previous.bin");
    static readonly string Link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Orbit Wheel.lnk");
    static void Shortcut(bool remove){
        try{
            if(remove&&!File.Exists(Link))return;
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic l=shell.CreateShortcut(Link);
            if(File.Exists(Link)&&!W.Same((string)l.TargetPath,App)&&!W.Same((string)l.TargetPath,Legacy))return;
            if(remove){File.Delete(Link);return;}
            l.TargetPath=App;l.WorkingDirectory=Dir;l.Description="Orbit Wheel";l.Save();
        }catch{ /* Installation remains accessible from the per-user program folder. */ }
    }
    static string Group{get{return @"Local\OrbitWheel."+WindowsIdentity.GetCurrent().User.Value;}}
    public static string Single{get{return Group+".Instance";}}
    public static string StopKey{get{return Group+".Stop";}}
    public static string ShowKey{get{return Group+".Show";}}
    const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool Login {
        get{using(var k=Registry.CurrentUser.OpenSubKey(Run))return k!=null&&String.Equals(k.GetValue("OrbitWheel") as string,Quote(App)+" --tray",StringComparison.OrdinalIgnoreCase);}
        set{using(var k=Registry.CurrentUser.CreateSubKey(Run)){if(value)k.SetValue("OrbitWheel",Quote(App)+" --tray");else if(Login)k.DeleteValue("OrbitWheel",false);}}
    }
    static string Quote(string a){return "\""+a+"\"";}
    public static void Signal(string key){try{using(var e=EventWaitHandle.OpenExisting(key))e.Set();}catch(WaitHandleCannotBeOpenedException){}}
    const string UninstallKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\OrbitWheel";
    static void Register(){
        using(var k=Registry.CurrentUser.CreateSubKey(UninstallKey)){
            k.SetValue("DisplayName","Orbit Wheel");
            k.SetValue("DisplayVersion",FileVersionInfo.GetVersionInfo(App).ProductVersion);
            k.SetValue("DisplayIcon",Quote(App)+",0");
            k.SetValue("InstallLocation",Dir);
            k.SetValue("UninstallString",Quote(App)+" --uninstall");
            k.SetValue("NoModify",1);k.SetValue("NoRepair",1);
        }
    }
    static void Verify(string p){
        if(!File.Exists(p)||(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("找不到有效的程序文件。");
        string product=FileVersionInfo.GetVersionInfo(p).ProductName, name=AssemblyName.GetAssemblyName(p).Name;
        if(!((product=="Orbit Wheel"&&name=="Orbit Wheel")||(product=="Orbit Windows"&&name=="Orbit")))
            throw new Exception("未识别的程序或未找到备份，操作已停止。");
    }
    public static void Install(bool back){
        bool created;
        using(var lockFile=new Mutex(true,Group+".Install",out created)){
            if(!created)throw new Exception("有其他安装正在进行。");
            Directory.CreateDirectory(Dir);Directory.CreateDirectory(Data);
            if((File.GetAttributes(Dir)&FileAttributes.ReparsePoint)!=0)throw new Exception("安装目录不能为链接。");
            string src=back?Backup:Application.ExecutablePath;
            Verify(src);
            bool migrate=!File.Exists(App)&&File.Exists(Legacy);
            string original=migrate?Legacy:App;
            bool old=File.Exists(original);if(old)Verify(original);
            bool autoStart=false;
            if(migrate)using(var key=Registry.CurrentUser.OpenSubKey(Run))
                autoStart=key!=null&&W.Same(key.GetValue("OrbitWheel") as string,Quote(Legacy)+" --tray");
            if(back&&!old)throw new Exception("当前未安装 Orbit Wheel。");
            if(old&&MessageBox.Show(back?"回退到上一个 Windows 版本并保留配置？":"替换现有 Windows 版本？应用将自动退出，配置将保留。","Orbit Wheel",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            string staged=Path.Combine(Dir,Guid.NewGuid().ToString("N")+".tmp");
            string prior=staged+".old";
            try{
                File.Copy(src,staged);Verify(staged);
                Signal(StopKey);
                using(var single=new Mutex(false,Single)){
                    bool got=false;
                    try{got=single.WaitOne(9000);}catch(AbandonedMutexException){got=true;}
                    if(!got)throw new Exception("请先从托盘退出 Orbit Wheel 再重试。");
                    try{
                        if(migrate){
                            File.Move(Legacy,prior);
                            try{File.Move(staged,App);}catch{File.Move(prior,Legacy);throw;}
                        }else if(old){
                            for(int i=0;;i++){
                                try{File.Replace(staged,App,prior);break;}
                                catch(IOException){if(i>=40)throw;Thread.Sleep(100);}
                            }
                        }else File.Move(staged,App);
                    }finally{single.ReleaseMutex();}
                }
                try{
                    Verify(App);
                    Process p=Process.Start(App);
                    if(p.WaitForExit(1600))throw new Exception("新版未保持运行，已尝试恢复原版本。");
                }catch{
                    if(old&&File.Exists(prior)){
                        File.Replace(prior,App,null);
                        if(migrate)File.Move(App,Legacy);
                        Process.Start(original);
                    }
                    throw;
                }
                if(old){File.Copy(prior,Backup,true);File.Delete(prior);}
                Shortcut(false);if(autoStart)Login=true;Register();
            }finally{if(File.Exists(staged))File.Delete(staged);}
        }
    }
    public static void BeginRemoval(){
        Verify(App);
        string helper=Path.Combine(Path.GetTempPath(),"OrbitRemove-"+Guid.NewGuid().ToString("N")+".exe");
        File.Copy(App,helper);
        Process.Start(new ProcessStartInfo(helper,"--remove "+Process.GetCurrentProcess().Id){UseShellExecute=false,WorkingDirectory=Path.GetTempPath()});
    }
    static void IfEmpty(string path){if(Directory.Exists(path)&&Directory.GetFileSystemEntries(path).Length==0)Directory.Delete(path);}
    public static bool IsRemovalCopy(){
        string n=Path.GetFileNameWithoutExtension(Application.ExecutablePath);
        Guid token;
        return n.StartsWith("OrbitRemove-")&&Guid.TryParseExact(n.Substring(12),"N",out token)
            &&W.Same(Path.GetDirectoryName(Application.ExecutablePath),Path.GetTempPath().TrimEnd('\\'));
    }
    public static void Remove(int pid){
        if(!IsRemovalCopy())throw new InvalidOperationException("请从设置中启动卸载。");
        Verify(App);
        try{using(var owner=Process.GetProcessById(pid)){
            if(!owner.WaitForExit(12000))throw new Exception("主程序仍在运行，卸载已停止。");
        }}catch(ArgumentException){}
        using(var single=new Mutex(false,Single)){
            try{if(!single.WaitOne(9000))throw new Exception("请退出 Orbit Wheel。");}catch(AbandonedMutexException){}
            try{
                Login=false;Shortcut(true);Registry.CurrentUser.DeleteSubKey(UninstallKey,false);
                foreach(string path in new[]{App,Backup,Json,Json+".tmp",Json+".bak"})File.Delete(path);
                IfEmpty(Dir);IfEmpty(Data);
            }finally{single.ReleaseMutex();}
        }
        MessageBox.Show("已卸载 Orbit Wheel 并清除设置。安装包和其他应用已保留。","Orbit Wheel");
    }
    public static void Cleanup(){
        string name=Path.GetFileName(Application.ExecutablePath);
        if(!name.StartsWith("OrbitRemove-")||!W.Same(Path.GetDirectoryName(Application.ExecutablePath),Path.GetTempPath().TrimEnd('\\')))return;
        Guid token;if(!Guid.TryParseExact(Path.GetFileNameWithoutExtension(name).Substring(12),"N",out token))return;
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /c %SystemRoot%\\System32\\ping.exe -n 3 127.0.0.1 >nul & del /q "+name){
            WorkingDirectory=Path.GetTempPath(),UseShellExecute=false,CreateNoWindow=true});
    }
}
internal sealed class Tray:ApplicationContext {
    readonly NotifyIcon icon;
    readonly Settings form;
    readonly Engine engine;
    readonly System.Windows.Forms.Timer check=new System.Windows.Forms.Timer{Interval=250};
    readonly EventWaitHandle stop=new EventWaitHandle(false,EventResetMode.AutoReset,Setup.StopKey);
    readonly EventWaitHandle show=new EventWaitHandle(false,EventResetMode.AutoReset,Setup.ShowKey);
    readonly ToolStripMenuItem pause;
    public Tray(bool hidden){
        var c=Config.Read();form=new Settings(c);
        IntPtr window=form.Handle;
        engine=new Engine(c,form);form.E=engine;
        engine.CanTest=delegate(Point p){return form.Visible&&form.ContainsFocus&&form.Bounds.Contains(p);};
        engine.Report=delegate(string msg){};
        engine.Error=delegate(string msg){form.StateText();Notify(msg);};
        form.Toggle=Toggle;form.Uninstall=Uninstall;
        var menu=new ContextMenuStrip();
        menu.Items.Add("轮盘设置…",null,delegate{Open();});
        pause=new ToolStripMenuItem("暂停轮盘",null,delegate{Toggle();});menu.Items.Add(pause);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出 Orbit Wheel",null,delegate{ExitThread();});
        icon=new NotifyIcon{Icon=form.Icon,ContextMenuStrip=menu,Text="Orbit Wheel  ·  右键轮盘",Visible=true};
        icon.MouseClick+=delegate(object sender,MouseEventArgs ev){if(ev.Button==MouseButtons.Left)Open();};
        check.Tick+=delegate{if(stop.WaitOne(0)){ExitThread();return;}if(show.WaitOne(0))Open();};check.Start();
        engine.Start();form.Switch(0);if(!hidden)Open();
    }
    void Open(){form.Show();form.WindowState=FormWindowState.Normal;form.Activate();}
    void Notify(string text){icon.ShowBalloonTip(3500,"Orbit Wheel",text,ToolTipIcon.Warning);}
    void Toggle(){
        if(engine.Paused)engine.Start();else engine.Pause();
        pause.Text=engine.Paused?"恢复轮盘":"暂停轮盘";form.StateText();
    }
    void Uninstall(){
        if(MessageBox.Show(form,"退出 Orbit Wheel，删除程序、上一版备份和全部轮盘设置，并移除登录启动项？不会删除绑定的应用。","卸载 Orbit Wheel",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
        Setup.BeginRemoval();ExitThread();
    }
    protected override void ExitThreadCore(){
        check.Stop();form.Quitting=true;engine.Dispose();icon.Visible=false;icon.Dispose();
        form.Dispose();Art.Clear();stop.Dispose();show.Dispose();base.ExitThreadCore();
    }
}
internal static class Program {
    [STAThread] static int Main(string[] args){
        try{
            try{W.SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{W.SetProcessDPIAware();}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException+=delegate(object sender,ThreadExceptionEventArgs e){MessageBox.Show(e.Exception.Message,"Orbit Wheel");};
            string op=args.Length>0?args[0]:"";
            if(op=="--uninstall"){
                if(!W.Same(Application.ExecutablePath,Setup.App))return 1;
                if(MessageBox.Show("退出并卸载 Orbit Wheel？将清除轮盘设置、登录项和回退备份。","Orbit Wheel",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.OK){
                    Setup.Signal(Setup.StopKey);Setup.BeginRemoval();
                }
                return 0;
            }
            if(op==""&&!W.Same(Application.ExecutablePath,Setup.App)){
                if(!File.Exists(Setup.App)&&MessageBox.Show("将 Orbit Wheel 1.0.0 安装到当前用户的程序目录，并创建开始菜单快捷方式？","安装 Orbit Wheel",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return 0;
                op="--install";
            }
            if(op=="--remove"&&args.Length==2){
                try{Setup.Remove(Int32.Parse(args[1]));}finally{Setup.Cleanup();}
                return 0;
            }
            if(op=="--install"||op=="--rollback"||op=="--test"){
                Geo.Test();W.PageTests();if(op!="--test")Setup.Install(op=="--rollback");
                else {
                    Config preview=new Config();
                    using(var ui=new Settings(preview)){
                        using(var engine=new Engine(preview,ui)){
                            ui.E=engine;
                            for(int i=0;i<4;i++){ui.Switch(i);using(var b=new Bitmap(ui.Width,ui.Height))ui.DrawToBitmap(b,new Rectangle(Point.Empty,ui.Size));}
                            ui.Switch(0);
                        }
                    }
                    MessageBox.Show("配置、前台窗口判定、手势及四个设置页面自检完成。未安装或启用鼠标监听。","Orbit Wheel");
                }
                return 0;
            }
            bool fresh;
            using(var mutex=new Mutex(true,Setup.Single,out fresh)){
                if(!fresh){Setup.Signal(Setup.ShowKey);return 0;}
                try{Application.Run(new Tray(op=="--tray"));}finally{mutex.ReleaseMutex();}
            }
            return 0;
        }catch(Exception ex){MessageBox.Show(ex.ToString(),"Orbit Wheel · 操作未完成",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
    }
}
}
