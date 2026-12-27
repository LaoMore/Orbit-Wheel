using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;
using System.Collections.Generic;

namespace OrbitWin {
internal class Surface:Panel {
    internal Surface(){DoubleBuffered=true;ResizeRedraw=true;}
}
internal sealed class Settings:Form {
    readonly string[] directions={"上","右上","右","右下","下","左下","左","左上"};
    readonly string[] tabs={"应用布局","轮盘大小","通用设置","鼠标检测"};
    int parent=-1,slot;
    public Engine E;
    readonly Surface content=new Surface();
    readonly Label status=new Label();
    readonly List<Button> nav=new List<Button>();
    readonly Config c;
    public Action Uninstall,Toggle;
    public bool Quitting;
    const string Symbols="★☆✦✧✪✿❀✎✂✉☎☏☀☁☂☃☄☾☽♠♡♢♣♤♥♦♧♩♪♫♬♭♮♯⚙⚡⚑⚐⚓⚖⚒⚔⚛⚜⚠⚕⚽⛳✈⛵⌂⌘⌨⌚⌛⏰⏱⏳▶◀▷◁◉◎◌◍●○◐◑◒◓◔◕◈◆◇◊▲△▼▽◢◣◤◥■□▣▤▥▦▧▨▩▪▫✚✖✔✓☑☐☕☘☯☮☼∞∑∫∆πΩαβγδλΦΣΨ√≈≡∂∇∏⊕⊗⊙⊞⊠←↑→↓↔↕↖↗↘↙↻↺⇄⇆⇧⇩⇒⇐⇔➜➤";
    public Settings(Config config){
        c=config;
        AutoScaleMode=AutoScaleMode.None;Font=new Font("Microsoft YaHei UI",9f);Text="Orbit Wheel   ·   轮盘设置";
        Icon=Art.TrayIcon();StartPosition=FormStartPosition.CenterScreen;BackColor=Color.White;
        ClientSize=new Size(820,570);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        double dpi=W.Scale(Cursor.Position);Rectangle work=Screen.FromPoint(Cursor.Position).WorkingArea;
        unit=(float)Math.Min(dpi,Math.Min((work.Width-16)/820.0,(work.Height-55)/570.0));
        if(unit<=0)unit=1;
        ClientSize=new Size(U(820),U(570));
        LabelAt(this,"Orbit Wheel",26,13,166,44,22,true);
        LabelAt(this,"WINDOWS    /    1.0.0",196,24,180,26,11,false).ForeColor=Art.Muted;
        Put(this,status,400,19,386,36);status.TextAlign=ContentAlignment.MiddleRight;
        for(int i=0;i<4;i++){int local=i;nav.Add(Btn(this,tabs[i],28+i*145,73,136,37,delegate{Switch(local);}));}
        Btn(this,"恢复默认",682,73,108,37,delegate{
            if(!Ask("恢复默认应用和手势设置？应用夹及自定义图标将清除。登录启动保持不变。"))return;
            Config d=new Config();c.Slots=d.Slots;c.Delay=d.Delay;c.Radius=d.Radius;c.Tolerance=d.Tolerance;c.Extra=0;c.Zoom=true;c.Percent=100;
            parent=-1;slot=0;Save();Switch(0);
        });
        Put(this,content,0,120,820,450);
        FormClosing+=delegate(object o,FormClosingEventArgs a){
            if(!Quitting&&a.CloseReason==CloseReason.UserClosing){a.Cancel=true;Hide();E.Testing=false;}
        };
    }
    float unit;
    int U(double v){return (int)Math.Round(v*unit);}
    Font F(float size,bool bold){return new Font("Microsoft YaHei UI",size*unit,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    void Put(Control p,Control v,int x,int y,int w,int h){
        v.SetBounds(U(x),U(y),U(w),U(h));v.Font=F(14,false);v.ForeColor=Art.Ink;p.Controls.Add(v);
    }
    Label LabelAt(Control p,string text,int x,int y,int w,int h,float size,bool bold){
        var l=new Label{Text=text,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
        Put(p,l,x,y,w,h);l.Font=F(size,bold);return l;
    }
    Button Btn(Control p,string text,int x,int y,int w,int h,Action action){
        var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=Art.Light,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;Put(p,b,x,y,w,h);b.Click+=delegate{action();};return b;
    }
    void Primary(Button b){b.BackColor=Art.Blue;b.ForeColor=Color.White;}
    bool Ask(string text){return MessageBox.Show(this,text,"Orbit Wheel",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK;}
    public void StateText(){status.Text=E.Paused?"已暂停":"●   右键轮盘已启用    ·    更改自动保存";status.ForeColor=E.Paused?Color.DarkOrange:Color.Teal;}
    void Save(){
        E.Changed();
        try{c.Save();StateText();}catch(Exception ex){status.ForeColor=Color.Firebrick;status.Text="保存失败  "+ex.Message;}
    }
    public void Switch(int tab){
        if(E==null)return;
        E.Testing=false;content.SuspendLayout();
        while(content.Controls.Count>0)content.Controls[0].Dispose();
        for(int i=0;i<nav.Count;i++){nav[i].BackColor=i==tab?Art.Ink:Art.Light;nav[i].ForeColor=i==tab?Color.White:Art.Ink;}
        if(tab==0)LayoutTab();else if(tab==1)SizeTab();else if(tab==2)General();else MouseTab();
        content.ResumeLayout();StateText();
    }
    void RefreshLayout(){Art.Clear();Switch(0);Save();}
    void LayoutTab(){
        var ring=new Surface{BackColor=Art.Light};Put(content,ring,28,12,420,412);
        bool nested=parent>=0;
        ring.Paint+=delegate(object o,PaintEventArgs ev){
            Graphics g=ev.Graphics;Art.Quality(g);g.TranslateTransform(ring.Width/2,ring.Height/2+(nested?U(77):0));g.ScaleTransform(unit,unit);
            if(nested){
                using(var pen=new Pen(Color.FromArgb(41,34,65,100),72)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawArc(pen,-196,-196,392,392,-135,90);}
            }
            for(int i=0;i<(nested?5:8);i++)
                Art.DrawSlot(g,c,parent,i,nested?Geo.Angle(0,i,5):i*Math.PI/4,nested?196:139,i==slot?1:0,true);
        };
        if(nested){
            Btn(ring,"‹  主轮盘",142,224,136,38,delegate{slot=parent;parent=-1;Switch(0);});
            LabelAt(ring,"空位在实际轮盘中自动收起",92,285,250,30,13,false).ForeColor=Art.Muted;
        }else {
            var label=LabelAt(ring,"选择位置",155,186,110,36,16,true);label.TextAlign=ContentAlignment.MiddleCenter;
        }
        ring.MouseClick+=delegate(object o,MouseEventArgs ev){
            double x=(ev.X-ring.Width/2)/unit,y=(ev.Y-ring.Height/2-(nested?U(77):0))/unit;
            for(int i=0;i<(nested?5:8);i++)
                if(Geo.Hit(nested?Geo.Angle(0,i,5):i*Math.PI/4,x,y,nested?196:139,34)){
                    slot=i;Switch(0);break;
                }
        };
        string labelText=nested?c.Slots[parent].Title+"    /    位置 "+(slot+1):"主轮盘    /    "+directions[slot];
        LabelAt(content,labelText,480,18,308,30,14,false).ForeColor=Art.Muted;
        Slot s=nested?null:c.Slots[slot];
        if(!nested&&s.Folder){
            var name=new TextBox{Text=s.Title,MaxLength=32};Put(content,name,480,59,302,32);
            name.TextChanged+=delegate{s.Title=name.Text;Save();};
            Btn(content,"选择图标",480,106,142,36,delegate{PickSymbol(s);});
            Btn(content,"本地图片…",632,106,150,36,delegate{
                using(var dlg=new OpenFileDialog{Filter="图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif"}){
                    if(dlg.ShowDialog(this)==DialogResult.OK)try{s.ImageData=Art.Import(dlg.FileName);s.ColorValue=0;RefreshLayout();}catch(Exception ex){MessageBox.Show(ex.Message);}
                }
            });
            Button tint=Btn(content,"图标颜色…",480,155,142,36,delegate{
                using(var d=new ColorDialog{Color=Art.Tint(s),FullOpen=true})if(d.ShowDialog(this)==DialogResult.OK){s.ColorValue=d.Color.ToArgb();RefreshLayout();}
            });tint.ForeColor=Art.Tint(s);tint.BackColor=Art.Ink;
            Btn(content,"还原颜色",632,155,150,36,delegate{s.ColorValue=0;RefreshLayout();});
            Primary(Btn(content,"编辑内容    "+s.Members().Length+" / 5",480,210,188,40,delegate{parent=slot;slot=0;Switch(0);}));
            Btn(content,"移除",680,210,102,40,delegate{if(Ask("移除此应用夹及其快捷方式？不会删除应用。")){c.Slots[slot]=new Slot();RefreshLayout();}});
            LabelAt(content,"选中方向 120 ms 后展开扇环。",480,265,303,42,14,false).ForeColor=Art.Muted;
        }else{
            string path=c.PathAt(parent,slot);
            LabelAt(content,String.IsNullOrEmpty(path)?"空位":Path.GetFileNameWithoutExtension(path),480,55,304,45,22,true);
            LabelAt(content,String.IsNullOrEmpty(path)?"选择应用或快捷方式":path,480,103,305,72,13,false).ForeColor=Art.Muted;
            Primary(Btn(content,"选择应用…",480,189,186,40,PickApp));
            Btn(content,"清空",680,189,102,40,delegate{c.Assign(parent,slot,"");RefreshLayout();});
            if(!nested){
                Btn(content,"＋  新建应用夹",480,247,302,38,delegate{s.MakeFolder();RefreshLayout();});
                LabelAt(content,"现有应用将移至夹内第一格。",480,292,303,30,13,false).ForeColor=Art.Muted;
            }
        }
        LabelAt(content,"与相邻位置交换",480,338,295,25,13,false).ForeColor=Art.Muted;
        Btn(content,"↶  逆时针",480,374,142,39,delegate{MoveSlot(-1);});
        Btn(content,"↷  顺时针",632,374,150,39,delegate{MoveSlot(1);});
    }
    void MoveSlot(int step){int n=parent<0?8:5,next=(slot+step+n)%n;c.Swap(parent,slot,next);slot=next;RefreshLayout();}
    void PickApp(){
        using(var d=new OpenFileDialog{Title="选择 Windows 程序或快捷方式",Filter="应用和快捷方式|*.exe;*.lnk|程序|*.exe|快捷方式|*.lnk",DereferenceLinks=false,CheckFileExists=true}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            string ext=Path.GetExtension(d.FileName);
            if(!W.Same(ext,".exe")&&!W.Same(ext,".lnk"))return;
            c.Assign(parent,slot,d.FileName);RefreshLayout();
        }
    }
    void PickSymbol(Slot s){
        using(var dlg=new Form{Text="应用夹图标",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(U(540),U(430)),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            var box=new TextBox{MaxLength=20};Put(dlg,box,20,17,266,32);
            Btn(dlg,"使用自定义符号",300,13,214,34,delegate{if(box.Text.Trim().Length>0){s.Symbol=box.Text.Trim();dlg.DialogResult=DialogResult.OK;}});
            var flow=new FlowLayoutPanel{AutoScroll=true,BackColor=Art.Light};Put(dlg,flow,18,80,504,335);
            LabelAt(dlg,"按名称、符号或 U+ 编号搜索",20,53,490,24,13,false).ForeColor=Art.Muted;
            flow.SuspendLayout();
            string[] common="E8B7文件夹 E80F家庭 E821办公工作 E7BE学习教育 E7FC游戏娱乐 E90B音乐音频 E8B2电影视频 E91B照片相册 E8BD聊天社交 E715邮件 E716朋友联系人 E717电话 E774网络浏览器 E753云盘 E896下载 E734收藏 E787日历日程 E73A待办任务 E70F笔记写作 E736阅读书籍 E8A5文档 E943编程开发 E8EF计算器 E90F工具维修 E722相机摄影 E714录像视频 E720录音麦克风 E7F6耳机 E977电脑 E701无线网络 E72E安全锁 E749打印 E7BF购物车 E8C7银行卡支付 EC32咖啡餐饮 E95E健康医疗 E707地图定位 E804汽车出行 E709飞机旅行 EB51爱心喜欢".Split(' ');
            foreach(string entry in common){
                string value=((char)Convert.ToInt32(entry.Substring(0,4),16)).ToString();
                string title=entry.Substring(4,entry.StartsWith("E8B7")||entry.StartsWith("E8EF")||entry.StartsWith("E7BF")||entry.StartsWith("E8C7")?3:2);
                var tile=new Panel{BackColor=Art.Ink,Margin=new Padding(U(2))};
                Put(flow,tile,0,0,55,58);
                tile.Tag=entry+value;
                var icon=Btn(tile,value,0,0,55,35,delegate{s.Symbol=value;dlg.DialogResult=DialogResult.OK;});
                icon.Font=new Font(Art.SymbolFont(value),21*unit,FontStyle.Regular,GraphicsUnit.Pixel);
                icon.ForeColor=Art.Tint(s);icon.BackColor=Art.Ink;icon.AccessibleName=title;
                var label=LabelAt(tile,title,0,35,55,22,12,false);
                label.TextAlign=ContentAlignment.MiddleCenter;label.ForeColor=Color.White;label.Cursor=Cursors.Hand;
                label.Click+=delegate{icon.PerformClick();};
            }
            foreach(char ch in Symbols){
                string value=ch.ToString();var b=Btn(flow,value,0,0,46,44,delegate{s.Symbol=value;dlg.DialogResult=DialogResult.OK;});
                b.Tag=((int)ch).ToString("X4");b.Font=new Font("Segoe UI Symbol",22*unit,FontStyle.Regular,GraphicsUnit.Pixel);b.BackColor=Art.Ink;b.ForeColor=Art.Tint(s);
            }
            flow.ResumeLayout();
            box.TextChanged+=delegate{
                string term=box.Text.Trim().ToUpperInvariant().Replace("U+","");
                flow.AutoScrollPosition=Point.Empty;flow.SuspendLayout();
                foreach(Control item in flow.Controls)item.Visible=term.Length==0||item.Text.Contains(term)||((string)item.Tag).Contains(term);
                flow.ResumeLayout();
            };
            if(dlg.ShowDialog(this)==DialogResult.OK){s.ImageData="";RefreshLayout();}
        }
    }
    TrackBar Slider(int x,int y,int width,int min,int max,int step,int value,string suffix,Action<int> update){
        var l=LabelAt(content,value+suffix,x+width+6,y,90,34,15,true);
        var t=new TrackBar{Minimum=min/step,Maximum=max/step,Value=value/step,TickStyle=TickStyle.None,SmallChange=1,LargeChange=2,AutoSize=false};
        Put(content,t,x,y,width,40);
        t.ValueChanged+=delegate{int v=t.Value*step;l.Text=v+suffix;update(v);};
        t.MouseUp+=delegate{Save();};t.KeyUp+=delegate{Save();};t.MouseWheel+=delegate{Save();};t.Leave+=delegate{if(!t.IsDisposed)Save();};
        return t;
    }
    void SizeTab(){
        var view=new Surface{BackColor=Art.Light};Put(content,view,28,12,420,420);
        view.Paint+=delegate(object o,PaintEventArgs ev){
            Graphics g=ev.Graphics;Art.Quality(g);g.TranslateTransform(view.Width/2,view.Height/2);
            float k=unit*c.Percent/100f;g.ScaleTransform(k,k);
            for(int i=0;i<8;i++)Art.DrawSlot(g,c,-1,i,i*Math.PI/4,104,0,false);
        };
        LabelAt(content,"轮盘大小",475,60,305,48,22,true);
        var t=Slider(470,130,218,60,150,5,c.Percent,"%",delegate(int v){c.Percent=v;view.Invalidate();});
        Btn(content,"恢复 100%",475,197,148,37,delegate{t.Value=20;Save();});
        LabelAt(content,"拖动滑块实时预览。应用图标、扇环、退出按钮和选中范围同步缩放。\n\n屏幕空间不足时会自动缩小。",475,248,298,143,14,false).ForeColor=Art.Muted;
    }
    void General(){
        LabelAt(content,"长按时间",40,25,149,36,15,true);
        Slider(192,25,487,80,800,10,c.Delay," ms",delegate(int v){c.Delay=v;});
        LabelAt(content,"中心取消半径",40,87,149,36,15,true);
        Slider(192,87,487,20,64,2,c.Radius," pt",delegate(int v){c.Radius=v;});
        LabelAt(content,"再次选中前台应用发送 Ctrl+W。停留 120 ms 后移到红色 × 松开，请求关闭窗口。",40,135,752,42,14,false).ForeColor=Art.Muted;
        var zoom=new CheckBox{Text="选中时放大应用图标",Checked=c.Zoom};Put(content,zoom,40,192,354,34);
        zoom.CheckedChanged+=delegate{c.Zoom=zoom.Checked;Save();};
        var login=new CheckBox{Text="登录 Windows 时启动 Orbit Wheel",Checked=Setup.Login};Put(content,login,40,243,354,34);
        login.CheckedChanged+=delegate{try{Setup.Login=login.Checked;}catch(Exception ex){MessageBox.Show(ex.Message);}};
        LabelAt(content,"关闭窗口后仍在通知区域运行。右键单击托盘图标可暂停或退出。",40,302,733,36,14,false).ForeColor=Art.Muted;
        Btn(content,E.Paused?"恢复轮盘":"暂停轮盘",40,365,160,42,delegate{Toggle();Switch(2);});
        Btn(content,"卸载 Orbit Wheel…",602,365,177,42,delegate{Uninstall();}).ForeColor=Color.Firebrick;
    }
    void MouseTab(){
        LabelAt(content,"按键检测",40,11,320,43,22,true);
        LabelAt(content,"点击开始后，在窗口内按住 ThinkBook 鼠标右键半秒再松开。测试期间不会打开轮盘。",40,58,740,38,14,false);
        var result=LabelAt(content,"标准右键始终可用。额外绑定    "+Engine.ButtonName(c.Extra),40,112,739,57,15,true);result.BackColor=Art.Light;
        var bind=Btn(content,"绑定检测到的按键",225,190,210,40,delegate{
            if(E.Candidate>1){c.Extra=E.Candidate;Save();Switch(3);}
        });bind.Enabled=false;
        E.Report=delegate(string message){if(!result.IsDisposed){result.Text=message;bind.Enabled=E.Candidate>1;}};
        Primary(Btn(content,"开始检测",40,190,169,40,delegate{E.Detect();}));
        Btn(content,"仅使用右键",596,190,183,40,delegate{c.Extra=0;Save();Switch(3);});
        LabelAt(content,"移动容差",40,285,149,36,15,true);
        Slider(192,285,480,4,100,2,c.Tolerance," pt",delegate(int v){c.Tolerance=v;});
        LabelAt(content,"长按前移动达到此距离会转为普通拖动。误触时可减小，轻微移动就取消时可调大。",40,342,740,53,14,false).ForeColor=Art.Muted;
    }
}
}
