// Run from dist beside the release EXE. The harness uses synthetic data and separate
// off-screen Windows surfaces to avoid changing the user's settings and network.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using System.Globalization;
class UiSoak {
 [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr h,int kind);
 const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
 static Assembly binary;
 static Window app,main,mini,extra;
 static Type ui;
 static object Get(string name){return ui.GetField(name,Flags).GetValue(app);}
 static void Set(string name,object value){ui.GetField(name,Flags).SetValue(app,value);}
 static object Call(string name,params object[] args){return ui.GetMethod(name,Flags).Invoke(app,args);}
 static object New(string name){return Activator.CreateInstance(binary.GetType("Pulse."+name),true);}
 static void Field(object o,string key,object val){o.GetType().GetField(key,Flags).SetValue(o,val);}
 static Window Surface(int width,int height){
  return new Window{Width=width,Height=height,Left=-16000,Top=-16000,WindowStartupLocation=WindowStartupLocation.Manual,ShowInTaskbar=false,ShowActivated=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize};
 }
 static int cycle,seconds,opened;
 static Stopwatch watch;
 static readonly List<WeakReference> roots=new List<WeakReference>(),windows=new List<WeakReference>();
 static StreamWriter log;
 static void Update(){
  var s=New("Sample");
  Field(s,"At",DateTime.Now);Field(s,"Id","demo");Field(s,"Adapter","Synthetic");Field(s,"Ip","192.0.2.2");Field(s,"Gateway","192.0.2.1");
  Field(s,"Probe",true);Field(s,"Wifi",true);Field(s,"Ping",8.0+cycle%12);Field(s,"Down",12.0+cycle%40);Field(s,"Up",2.0+cycle%3);Field(s,"Signal",76.0+cycle%15);
  Set("now",s);var data=(IList)Get("history");data.Add(s);if(data.Count>480)data.RemoveAt(0);
 }
 static void Step(){
  cycle++;
  if(cycle%4==0)Update();
  if(main.Content!=null)roots.Add(new WeakReference(main.Content));
  main.Content=null;
  Set("mode",cycle%5);Set("page",cycle%11==0?5:0);Set("labTab",4);
  Call("Draw");
  var tree=app.Content;app.Content=null;main.Content=tree;
  main.Width=cycle%2==0?960:720;
  if(cycle%3==0)main.Hide();else main.Show();
  if(cycle%2==0)mini.Hide();else mini.Show();
  if(cycle%10==0){
   roots.Add(new WeakReference(mini.Content));mini.Content=Call("MiniBody");
  }
  Call("SelectMini",cycle%5);
  if(cycle%4==0)((Button)Get("pulseKey")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(extra!=null){windows.Add(new WeakReference(extra));extra.Close();extra=null;}
  if(cycle%6==1){
   extra=Surface(790,500);extra.Content=Call("CapturePanel",extra,null);extra.Show();opened++;
  }
  if(cycle%10==0||cycle==1||watch.Elapsed.TotalSeconds>=seconds)Sample();
  if(watch.Elapsed.TotalSeconds>=seconds){
   log.Dispose();Application.Current.Shutdown();
  }
 }
 static int Count(List<WeakReference> list){list.RemoveAll(x=>!x.IsAlive);return list.Count;}
 static void Sample(){
  bool collect=cycle%60==0||watch.Elapsed.TotalSeconds>=seconds;
  if(collect){GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();}
  using(var p=Process.GetCurrentProcess()){
   p.Refresh();
   log.WriteLine(string.Join(",",new object[]{(int)watch.Elapsed.TotalSeconds,cycle,opened,p.WorkingSet64,p.PrivateMemorySize64,GC.GetTotalMemory(false),p.HandleCount,GetGuiResources(p.Handle,0),GetGuiResources(p.Handle,1),Count(roots),Count(windows),collect?1:0}));
   log.Flush();
  }
 }
 [STAThread] static void Main(string[] args){
  seconds=int.Parse(args[0]);Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
  RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
  var loop=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  binary=Assembly.LoadFrom("Pinglo.exe");app=(Window)New("MainWindow");ui=app.GetType();
  Set("previewOnly",true);Set("light",false);Set("winter",false);
  for(int j=0;j<480;j++)Update();
  main=Surface(960,590);mini=Surface(336,250);mini.Content=Call("MiniBody");
  log=new StreamWriter("soak.csv",false);
  log.WriteLine("seconds,cycles,dialogs,working,private,managed,handles,gdi,user,oldViews,closedDialogs,afterGC");
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(950)};
  timer.Tick+=delegate{try{Step();}catch(Exception e){File.WriteAllText("soak-error.txt",e.ToString());Environment.Exit(1);}};
  watch=Stopwatch.StartNew();timer.Start();loop.Run();
 }
}
