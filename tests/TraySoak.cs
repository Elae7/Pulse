// Run from dist beside Pinglo.exe. Uses an isolated settings directory and the
// actual application startup, shell icon, passive readings and router ping.
using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Media;
class TraySoak {
 const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
 [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr p,int index);
 [STAThread] static int Main(string[] args){
  Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
  RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
  var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
  var t=Assembly.LoadFrom("Pinglo.exe").GetType("Pulse.MainWindow");
  var config=Path.Combine(Path.GetFullPath("tray-test"),"options.txt");
  var window=(Window)Activator.CreateInstance(t,Flags,null,new object[]{config},null);
  foreach(string key in new[]{"notify","sonar","exportAnomalies","paused"})t.GetField(key,Flags).SetValue(window,false);
  window.Left=-16000;window.Top=-16000;window.WindowStartupLocation=WindowStartupLocation.Manual;
  window.ShowInTaskbar=false;window.ShowActivated=false;
  int duration=int.Parse(args[0]);
  bool isolateShell=args.Length>1&&args[1]=="isolated";
  var clock=Stopwatch.StartNew();
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(10)};
  using(var log=new StreamWriter("tray-soak.csv",false)){
   log.WriteLine("seconds,working,private,managed,handles,gdi,user,samples,iconReady,cpuMs,windowVisible,widgetVisible");
   bool ready=false;
   window.Loaded+=delegate{
    var shell=t.GetField("tray",Flags).GetValue(window);
    if(shell!=null){
     if(isolateShell)foreach(string hook in new[]{"Hover","Leave","Select","Open"}){
      var action=shell.GetType().GetField(hook,Flags);
      if(action!=null)action.SetValue(shell,null);
     }
     var prop=shell.GetType().GetProperty("Ready",Flags);
     var field=shell.GetType().GetField("Ready",Flags);
     ready=prop!=null?(bool)prop.GetValue(shell,null):field!=null&&(bool)field.GetValue(shell);
    }
    window.Hide();timer.Start();
   };
   timer.Tick+=delegate{
    using(var p=Process.GetCurrentProcess()){
     p.Refresh();
     var history=(System.Collections.IList)t.GetField("history",Flags).GetValue(window);
     var mini=(Window)t.GetField("mini",Flags).GetValue(window);
     log.WriteLine(string.Join(",",new object[]{(int)clock.Elapsed.TotalSeconds,p.WorkingSet64,p.PrivateMemorySize64,GC.GetTotalMemory(false),p.HandleCount,GetGuiResources(p.Handle,0),GetGuiResources(p.Handle,1),history.Count,ready?1:0,(long)p.TotalProcessorTime.TotalMilliseconds,window.IsVisible?1:0,mini!=null&&mini.IsVisible?1:0}));
     log.Flush();
    }
    if(clock.Elapsed.TotalSeconds>=duration){timer.Stop();window.Close();}
   };
   app.Run(window);return !ready?2:clock.Elapsed.TotalSeconds<duration?3:0;
  }
 }
}
