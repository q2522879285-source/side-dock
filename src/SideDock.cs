using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Reflection;
[assembly: AssemblyTitle("侧键快启 · SideDock")]
[assembly: AssemblyProduct("SideDock")]
[assembly: AssemblyVersion("1.0.0.0")]
namespace SideDock {
 sealed class Entry {
  public readonly string Label, Target; public readonly int Kind;
  public Entry(string label,string target,int kind){Label=label;Target=target;Kind=kind;}
 }
 sealed class Settings {
  public static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SideDockPublic");
  public static readonly string FilePath=Path.Combine(Folder,"actions.ini");
  public int Button; public readonly List<Entry> Rows=new List<Entry>();
  public static Settings Parse(IEnumerable<string> lines){
   var c=new Settings();
   c.Rows.Add(new Entry("GPT","OpenAI.Codex_2p2nqsd0c76g0!App",0));
   c.Rows.Add(new Entry("Skydive","OpenAI.Codex_2p2nqsd0c76g0!Skydive",1));
   foreach(string line in lines){
    if(line=="button=1")c.Button=1;
    if(line=="button=2")c.Button=2;
    if(line=="button=off")c.Button=0;
    if(!line.StartsWith("action=",StringComparison.Ordinal) || c.Rows.Count>=6)continue;
    string[] parts=line.Substring(7).Split(new[]{'|'},2);
    if(parts.Length!=2)continue;
    var label=parts[0].Trim();var target=parts[1].Trim();
    if(label.Length<1||label.Length>24||!Valid(target))continue;
    c.Rows.Add(new Entry(label,target,2));
   }
   return c;
  }
  internal static bool Valid(string s){
   if(s.Length==0 || s.IndexOfAny(new[]{'\r','\n','\0','"'})>=0)return false;
   if(s.StartsWith("https://",StringComparison.OrdinalIgnoreCase)){
    Uri u;return Uri.TryCreate(s,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.Host.Length>0&&u.UserInfo.Length==0;
   }
   if(s.Length<4||!Char.IsLetter(s[0])||s[1]!=':'||s[2]!='\\')return false;
   string e;try{e=Path.GetExtension(s);}catch(ArgumentException){return false;}
   return (String.Equals(e,".exe",StringComparison.OrdinalIgnoreCase)||String.Equals(e,".lnk",StringComparison.OrdinalIgnoreCase))&&File.Exists(s);
  }
  public static void Ensure(){
   Directory.CreateDirectory(Folder);
   if(!File.Exists(FilePath))File.WriteAllText(FilePath,"; button=off / 1 (Back) / 2 (Forward)\r\nbutton=off\r\n; action=Name|https://example.com\r\n; action=Name|C:\\Path\\App.exe\r\n",new UTF8Encoding(true));
  }
 }
 static class Native {
  public delegate IntPtr Proc(int code,IntPtr msg,IntPtr data);
  [StructLayout(LayoutKind.Sequential)] public struct Mouse {public Point Point; public uint Data, Flags, Time; public UIntPtr Extra;}
  [DllImport("user32.dll",SetLastError=true)] public static extern IntPtr SetWindowsHookEx(int type,Proc proc,IntPtr mod,uint thread);
  [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
  [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr msg,IntPtr data);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);


  [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(Point p,uint flags);
  [DllImport("Shcore.dll")] public static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
  [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern int MessageBox(IntPtr hwnd,string text,string caption,uint type);
  [ComImport,Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")] public class Activation {}
  [ComImport,Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  public interface IActivation {[PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string id,[MarshalAs(UnmanagedType.LPWStr)] string args,uint flags,out uint pid);}
  public static uint Dpi(Point p){uint x,y;try{if(GetDpiForMonitor(MonitorFromPoint(p,2),0,out x,out y)==0)return x;}catch{}return 96;}
  public static bool Open(Entry e){
   try{
    if(e.Kind==2){if(!Settings.Valid(e.Target))return false;Process.Start(new ProcessStartInfo(e.Target){UseShellExecute=true});return true;}
    try{var app=(IActivation)new Activation();try{uint pid;if(app.ActivateApplication(e.Target,null,0,out pid)>=0)return true;}finally{Marshal.ReleaseComObject(app);}}catch(COMException){}
    if(e.Kind!=0)return false;
    Process.Start(new ProcessStartInfo("https://chatgpt.com/"){UseShellExecute=true});return true;
   }catch{return false;}
  }
 }
 sealed class Palette:Form {
  static readonly Color Matte=Color.FromArgb(27,30,35), Rim=Color.FromArgb(65,71,78), TextColor=Color.FromArgb(245,244,239), Tint=Color.FromArgb(191,226,221);
  readonly Timer clock=new Timer{Interval=15}; readonly Stopwatch age=new Stopwatch(); List<Entry> rows;
  float scale=1; Point center,pointer; Size canvas; RectangleF[] areas=new RectangleF[0]; int direction=1; int pressed=-1; bool held, preview;
  public Action<Entry> Launch;
  public Palette(){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;BackColor=Color.Fuchsia;TransparencyKey=Color.Fuchsia;DoubleBuffered=true;clock.Tick+=(s,e)=>{if(!Visible){clock.Stop();return;}pointer=PointToClient(Cursor.Position);Invalidate();if(preview && (age.ElapsedMilliseconds>6000 || (age.ElapsedMilliseconds>450&&!ClientRectangle.Contains(pointer))))CloseWheel();};}
  protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;return p;}}
  public void Open(Point anchor,List<Entry> list,bool isPreview=false){
   held=true;preview=isPreview;pressed=-1;rows=list;var work=Screen.FromPoint(anchor).WorkingArea;scale=Native.Dpi(anchor)/96f;
   direction=anchor.X<work.Right-(int)(460*scale)?1:-1;
   int left=direction==1?anchor.X-(int)(18*scale):anchor.X-(int)(406*scale),w=(int)(424*scale),h=(int)(306*scale);
   w=Math.Min(w,work.Width);h=Math.Min(h,work.Height);
   left=Math.Max(work.Left,Math.Min(left,work.Right-w));int top=Math.Max(work.Top,Math.Min(anchor.Y-h/2,work.Bottom-h));
   Bounds=new Rectangle(left,top,w,h);canvas=ClientSize;center=new Point(Math.Max(9,Math.Min(w-9,anchor.X-left)),Math.Max(9,Math.Min(h-9,anchor.Y-top)));pointer=center;age.Restart();LayoutAt(1);Show();Invalidate();clock.Start();
  }
  public void CloseWheel(){held=false;pressed=-1;Hide();clock.Stop();}
  void LayoutAt(float t){
   if(rows==null)return; areas=new RectangleF[rows.Count];
   for(int i=0;i<rows.Count;i++){
    double step=i-(rows.Count-1)*.5;float radius=(150f-4f*(float)(step*step))*scale*(.72f+.28f*t);
    float w=(rows.Count<=3?124:109)*scale,h=(rows.Count<=3?44:35)*scale;
    float x=center.X+direction*radius+(direction==1?45:-45)*scale;
    float y=Math.Max(125*scale,Math.Min(canvas.Height-125*scale,center.Y))+(float)step*(rows.Count<=3?55:41)*scale*(.92f+.08f*t);
    x=Math.Max(w/2+1,Math.Min(canvas.Width-w/2-1,x));y=Math.Max(h/2+1,Math.Min(canvas.Height-h/2-1,y));
    areas[i]=new RectangleF(x-w/2,y-h/2,w,h);
   }
  }
  static GraphicsPath Round(RectangleF r,float d){var p=new GraphicsPath();d=Math.Min(d,Math.Min(r.Width,r.Height));p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
  int Hit(Point p){for(int i=areas.Length-1;i>=0;i--)if(areas[i].Contains(p))return i;return -1;}
  static void Glyph(Graphics g,RectangleF a,int kind,Color color,float s){
   using(var pen=new Pen(color,1.65f*s)){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;float x=a.X,y=a.Y,q=a.Width/20f;
    Func<float,float,PointF> at=(u,v)=>new PointF(x+u*q,y+v*q);
    if(kind==0){
     using(var b=Round(new RectangleF(x+2*q,y+3*q,16*q,11*q),5*q))g.DrawPath(pen,b);
     g.DrawLines(pen,new[]{at(6,14),at(6,18),at(10,14)});g.DrawLine(pen,at(7,8.5f),at(13,8.5f));
    }else if(kind==1){
     g.DrawLines(pen,new[]{at(2,8),at(10,14),at(18,8)});g.DrawLines(pen,new[]{at(3,12),at(10,17),at(17,12)});
     g.DrawLine(pen,at(10,2),at(10,9));
    }else{
     g.DrawRectangle(pen,x+3*q,y+3*q,14*q,14*q);g.DrawLines(pen,new[]{at(8,12),at(12,8),at(12,11)});g.DrawLine(pen,at(9,8),at(12,8));
    }
   }
  }
  void Draw(Graphics g,float k,int hover){
   g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   using(var centerBrush=new SolidBrush(Tint))g.FillEllipse(centerBrush,center.X-2.5f*scale,center.Y-2.5f*scale,5*scale,5*scale);
   for(int i=0;i<areas.Length;i++){
    var a=areas[i];bool hot=i==hover;
    using(var p=Round(a,17*scale))
    using(var b=new LinearGradientBrush(a,hot?Color.FromArgb(48,68,67):Color.FromArgb(38,42,48),hot?Color.FromArgb(32,48,48):Matte,90f))
    using(var rim=new Pen(hot?Color.FromArgb(117,156,151):Rim,scale)){g.FillPath(b,p);g.DrawPath(rim,p);}
    var icon=new RectangleF(a.X+12*scale,a.Y+(a.Height-18*scale)/2,18*scale,18*scale);
    Glyph(g,icon,rows[i].Kind,hot?Tint:Color.FromArgb(209,219,219),scale);
    Rectangle box=Rectangle.Round(new RectangleF(a.X+37*scale,a.Y,a.Width-43*scale,a.Height));
    using(var f=new Font("Microsoft YaHei UI",13*scale,FontStyle.Regular,GraphicsUnit.Pixel))TextRenderer.DrawText(g,rows[i].Label,f,box,TextColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
   }
  }
  protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);float a=Math.Min(1,age.ElapsedMilliseconds/155f);float ease=1-(1-a)*(1-a)*(1-a);LayoutAt(ease);Draw(e.Graphics,ease,Hit(pointer));}
  protected override void OnMouseMove(MouseEventArgs e){pointer=e.Location;Invalidate();base.OnMouseMove(e);}
  protected override void OnMouseDown(MouseEventArgs e){if(held&&e.Button==MouseButtons.Left)pressed=Hit(e.Location);}
  protected override void OnMouseUp(MouseEventArgs e){if(!held||e.Button!=MouseButtons.Left)return;int i=Hit(e.Location);if(i>=0&&i==pressed){var item=rows[i];CloseWheel();if(Launch!=null)Launch(item);}pressed=-1;}
  public static void Proof(string folder){
   using(var p=new Palette()){
    p.rows=Settings.Parse(new string[0]).Rows;p.scale=1;p.center=new Point(48,114);p.canvas=new Size(345,230);
    for(int n=0;n<24;n++){int j=n;float t=Math.Min(1,n/10f);p.LayoutAt(1-(1-t)*(1-t)*(1-t));using(var b=new Bitmap(345,230))using(var g=Graphics.FromImage(b)){g.Clear(Color.FromArgb(19,22,28));p.Draw(g,t,j>=12?0:-1);b.Save(Path.Combine(folder,"frame"+n.ToString("00")+".png"));}}
    if(p.areas.Length!=2||p.areas[0].IntersectsWith(p.areas[1]))throw new Exception("Default target geometry");
    p.rows=Settings.Parse(new[]{"action=One|https://example.org","action=Two|https://example.org","action=Three|https://example.org","action=Four|https://example.org"}).Rows;
    foreach(float dpi in new[]{1f,1.5f,2f})foreach(int side in new[]{1,-1}){
      p.scale=dpi;p.direction=side;p.canvas=new Size((int)(424*dpi),(int)(306*dpi));p.center=new Point((int)((side==1?12:412)*dpi),(int)(153*dpi));p.LayoutAt(1);
      for(int i=0;i<p.areas.Length;i++)for(int j=i+1;j<p.areas.Length;j++)if(p.areas[i].IntersectsWith(p.areas[j]))throw new Exception("Action target overlaps");
    }
   }
  }
 }
 sealed class App:ApplicationContext {
  readonly Palette panel=new Palette(); readonly NotifyIcon tray; readonly Native.Proc cb; IntPtr hook; Settings settings; bool captured;
  readonly string iconResource="SideDock.ico";
  public App(){
   var windowHandle=panel.Handle; Settings.Ensure(); settings=Settings.Parse(File.ReadAllLines(Settings.FilePath));cb=Hook;
   using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(iconResource)){
    tray=new NotifyIcon{Icon=new Icon(stream),Visible=true,Text="侧键快启 · SideDock"};
   }
   var menu=new ContextMenuStrip();
   menu.Items.Add("预览菜单",null,(s,e)=>panel.Open(Cursor.Position,settings.Rows,true));
   menu.Items.Add("绑定后退侧键（XButton1）",null,(s,e)=>Bind("1"));
   menu.Items.Add("绑定前进侧键（XButton2）",null,(s,e)=>Bind("2"));
   menu.Items.Add("暂停侧键",null,(s,e)=>Bind("off"));
   menu.Items.Add("编辑自定义入口",null,(s,e)=>Process.Start("notepad.exe","\""+Settings.FilePath+"\""));
   menu.Items.Add("重新载入设置",null,(s,e)=>Reload(true));
   menu.Items.Add("退出",null,(s,e)=>ExitThread());
   tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>panel.Open(Cursor.Position,settings.Rows,true);
   panel.Launch=e=>{if(!Native.Open(e))tray.ShowBalloonTip(3500,"打不开 "+e.Label,e.Kind==1?"请先安装并完成 Skydive 初始化。":"请检查入口设置。",ToolTipIcon.Warning);};
   panel.Deactivate+=(s,e)=>{if(!captured)panel.CloseWheel();};Reload(false);
  }
  void Bind(string value){
   if(value!="off"&&MessageBox.Show("绑定后将替换这个侧键原来的前进或后退功能。继续绑定？","侧键快启",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   try{var a=new List<string>(File.ReadAllLines(Settings.FilePath));a.RemoveAll(x=>x.StartsWith("button=",StringComparison.Ordinal));a.Add("button="+value);File.WriteAllLines(Settings.FilePath,a,new UTF8Encoding(true));Reload(true);}catch(IOException){tray.ShowBalloonTip(3000,"保存失败","请检查设置文件是否被占用。",ToolTipIcon.Warning);}
  }
  void Reload(bool feedback){
   if(captured){tray.ShowBalloonTip(2500,"侧键仍按着","松开侧键后再载入设置。",ToolTipIcon.Info);return;}
   try{settings=Settings.Parse(File.ReadAllLines(Settings.FilePath));}catch(IOException){if(feedback)tray.ShowBalloonTip(3000,"无法读取设置","请检查设置文件。",ToolTipIcon.Warning);return;}
   if(settings.Button!=0&&hook==IntPtr.Zero)hook=Native.SetWindowsHookEx(14,cb,Native.GetModuleHandle(null),0);
   if(settings.Button==0&&hook!=IntPtr.Zero){Native.UnhookWindowsHookEx(hook);hook=IntPtr.Zero;panel.CloseWheel();}
   if(settings.Button!=0&&hook==IntPtr.Zero)tray.ShowBalloonTip(3500,"侧键未启用","Windows 未能注册鼠标监听。",ToolTipIcon.Warning);
  }
  IntPtr Hook(int code,IntPtr msg,IntPtr data){
   try{int m=msg.ToInt32();if(code>=0&&(m==0x20b||m==0x20c)){
    var x=(Native.Mouse)Marshal.PtrToStructure(data,typeof(Native.Mouse));int button=(int)(x.Data>>16);
    if((x.Flags&1)==0&&settings.Button!=0&&button==settings.Button){
     if(m==0x20b){if(!captured){captured=true;panel.BeginInvoke((Action)(()=>{if(captured)panel.Open(x.Point,settings.Rows);}));}return (IntPtr)1;}
     if(captured){captured=false;panel.BeginInvoke((Action)(()=>panel.CloseWheel()));return (IntPtr)1;}
    }
   }}catch(InvalidOperationException){}
   return Native.CallNextHookEx(hook,code,msg,data);
  }
  protected override void ExitThreadCore(){if(hook!=IntPtr.Zero)Native.UnhookWindowsHookEx(hook);tray.Visible=false;tray.Dispose();panel.Dispose();base.ExitThreadCore();}
  [STAThread] static void Main(string[] args){
   try{Native.SetProcessDpiAwarenessContext((IntPtr)(-4));}catch(EntryPointNotFoundException){}
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   if(args.Length==2&&args[0]=="--proof"){
    try{var d=args[1];Directory.CreateDirectory(d);Palette.Proof(d);var c=Settings.Parse(new[]{"button=2","action=Valid|https://example.org","action=Invalid|javascript:alert(1)","action=Network|\\\\host\\share\\file.exe","action=Auth|https://user@example.org","action=No|http://example.org"});if(c.Button!=2||c.Rows.Count!=3||Settings.Parse(new string[0]).Button!=0||c.Rows[0].Label!="GPT"||c.Rows[1].Label!="Skydive")throw new Exception("config validation");File.WriteAllText(Path.Combine(d,"proof.txt"),"PASS: default actions, opt-in binding, custom URL checks, preview render, 100/150/200% layout. No hook, launch, recording or network exercised.");}catch(Exception e){File.WriteAllText(Path.Combine(args[1],"proof.txt"),e.ToString());Environment.ExitCode=1;}return;
   }
   bool first;using(var mutex=new System.Threading.Mutex(true,"Local\\SideDock.Public.1",out first)){if(!first)return;using(var app=new App())Application.Run(app);}
  }
 }
}