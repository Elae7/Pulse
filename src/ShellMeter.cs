using System;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Interop;
using Forms=System.Windows.Forms;

namespace Pulse {
// One slot owned, positioned and scaled by Explorer. No other process is modified.
internal sealed class ShellMeter:IDisposable {
 const int Callback=0x8000+91,Id=721;
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Data {
  public int Size; public IntPtr Window; public int Key,Flags,Message;public IntPtr Icon;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Tip;
  public int State,Mask;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)] public string Info;
  public int Version;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)] public string Title;
  public int Kind;public Guid Guid;public IntPtr Balloon;
 }
 [StructLayout(LayoutKind.Sequential)] struct Identifier{public int Size;public IntPtr Window;public int Key;public Guid Guid;}
 [StructLayout(LayoutKind.Sequential)] struct Rect{public int L,T,R,B;}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern bool Shell_NotifyIconW(int command,ref Data data);
 [DllImport("shell32.dll")] static extern int Shell_NotifyIconGetRect(ref Identifier id,out Rect bounds);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int RegisterWindowMessage(string message);
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
 [DllImport("user32.dll")] static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Rect bounds);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
 readonly HwndSource source;
 readonly int restart=RegisterWindowMessage("TaskbarCreated");
 Data state;string last;
 internal bool Ready;
 internal Action Hover,Select,Leave;
 internal Forms.ContextMenuStrip Menu;
 internal ShellMeter(IntPtr hwnd){
  source=HwndSource.FromHwnd(hwnd);
  state=new Data{Size=Marshal.SizeOf(typeof(Data)),Window=hwnd,Key=Id,Message=Callback,Tip="Pinglo"};
  source.AddHook(Receive);
  Update("P",false,"Pinglo");
 }
 internal Rectangle Area(){
  var request=new Identifier{Size=Marshal.SizeOf(typeof(Identifier)),Window=state.Window,Key=Id};
  Rect r;
  if(Shell_NotifyIconGetRect(ref request,out r)==0&&r.R>r.L&&r.B>r.T)return Rectangle.FromLTRB(r.L,r.T,r.R,r.B);
  return Rectangle.Empty;
 }
 internal Rectangle Overflow(Rectangle icon){
  foreach(string cls in new[]{"TopLevelWindowForOverflowXamlIsland","NotifyIconOverflowWindow"}){
   var window=FindWindow(cls,null);Rect r;
   if(window==IntPtr.Zero||!IsWindowVisible(window)||!GetWindowRect(window,out r))continue;
   var box=Rectangle.FromLTRB(r.L,r.T,r.R,r.B);
   if(box.Contains(icon))return box;
  }
  return Rectangle.Empty;
 }
 IntPtr Receive(IntPtr w,int msg,IntPtr wp,IntPtr lp,ref bool handled){
  if(msg==restart&&restart!=0){Ready=false;Install();}
  if(msg!=Callback||((lp.ToInt64()>>16)&65535)!=Id)return IntPtr.Zero;
  handled=true;
  int action=(int)(lp.ToInt64()&65535);
  if(action==0x200||action==0x406){if(Hover!=null)Hover();}
  if(action==0x407&&Leave!=null)Leave();
  if(action==0x400||action==0x401){if(Select!=null)Select();}
  if(action==0x7b&&Menu!=null){
   SetForegroundWindow(state.Window);
   var a=Area();Menu.Show(a.IsEmpty?Forms.Cursor.Position:new Point(a.Left,a.Top),Forms.ToolStripDropDownDirection.AboveLeft);
  }
  return IntPtr.Zero;
 }
 void Install(){
  state.Flags=1|2|4;
  Ready=Shell_NotifyIconW(0,ref state);
  if(!Ready)Ready=Shell_NotifyIconW(1,ref state);
  if(Ready){state.Version=4;if(!Shell_NotifyIconW(4,ref state)){Shell_NotifyIconW(2,ref state);Ready=false;}}
 }
 internal void Update(string label,bool alert,string tip){
  string key=label+(alert?"!":"");
  bool changed=last!=key;
  if(!changed&&tip==state.Tip&&Ready)return;
  state.Tip=tip.Length>126?tip.Substring(0,126):tip;
  if(changed){
   IntPtr old=state.Icon;
   using(var bmp=Face(label,alert))state.Icon=bmp.GetHicon();
   if(old!=IntPtr.Zero)DestroyIcon(old);
   last=key;
  }
  if(!Ready)Install();
  else{
   state.Flags=4|(changed?2:0);
   if(!Shell_NotifyIconW(1,ref state)){Ready=false;Install();}
  }
 }
 internal static Bitmap Face(string label,bool alert){
  var bmp=new Bitmap(32,32);
  using(var g=Graphics.FromImage(bmp))
  using(var shape=new GraphicsPath())
  using(var brush=new LinearGradientBrush(new Point(0,0),new Point(12,32),alert?Color.MistyRose:Color.FromArgb(196,255,247),alert?Color.Salmon:Color.FromArgb(115,184,255)))
  using(var ink=new SolidBrush(Color.FromArgb(5,15,37)))
  using(var font=new Font("Segoe UI",label.Length>2?16:label.Length==2?21:25,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var align=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
   g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   shape.AddArc(0,0,15,15,180,90);shape.AddArc(17,0,15,15,270,90);shape.AddArc(17,17,15,15,0,90);shape.AddArc(0,17,15,15,90,90);shape.CloseFigure();
   g.FillPath(brush,shape);
   g.DrawString(label,font,ink,new PointF(16,15),align);
  }
  return bmp;
 }
 internal void Notify(string msg){
  var data=state;data.Flags=16;data.Title="Pinglo";data.Info=msg.Substring(0,Math.Min(254,msg.Length));data.Kind=1;
  Shell_NotifyIconW(1,ref data);
 }
 public void Dispose(){
  Hover=Select=Leave=null;
  Shell_NotifyIconW(2,ref state);Ready=false;
  if(state.Icon!=IntPtr.Zero){DestroyIcon(state.Icon);state.Icon=IntPtr.Zero;}
  if(Menu!=null)Menu.Dispose();
  if(!source.IsDisposed)source.RemoveHook(Receive);
 }
}
}
