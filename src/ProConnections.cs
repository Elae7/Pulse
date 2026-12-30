using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Pulse {
internal static partial class WinApiHelper {
 internal static string TcpPeer(IntPtr row,bool v6){
  if(Marshal.ReadInt32(row,v6?48:0)!=5)return null;
  int off=v6?24:12;
  var bytes=new byte[v6?16:4];
  Marshal.Copy(IntPtr.Add(row,off),bytes,0,bytes.Length);
  string host=v6?"["+new IPAddress(bytes,(uint)Marshal.ReadInt32(row,40))+"]":new IPAddress(bytes).ToString();
  int port=v6?44:16;
  return host+":"+(Marshal.ReadByte(row,port)*256+Marshal.ReadByte(row,port+1));
 }
 internal static string[] Peers(){
  var names=new Dictionary<int,string>();
  var entries=new List<string>();
  foreach(bool v6 in new[]{false,true}){
   int length=0,size=v6?56:24;
   for(int attempt=0;;attempt++){
    if(attempt==3||GetExtendedTcpTable(IntPtr.Zero,ref length,false,v6?23:2,5,0)!=122||length<4||length>32000000)throw new InvalidOperationException();
    int capacity=length;
    var buffer=Marshal.AllocHGlobal(capacity);
    try{
     int result=GetExtendedTcpTable(buffer,ref length,false,v6?23:2,5,0);
     if(result==122)continue;
     if(result!=0)throw new InvalidOperationException();
     int count=Math.Min(Marshal.ReadInt32(buffer),(capacity-4)/size);
     for(int i=0;i<count;i++){
      var row=IntPtr.Add(buffer,4+i*size);
      string peer=TcpPeer(row,v6);
      if(peer==null)continue;
      int pid=Marshal.ReadInt32(row,size-4);
      string name;
      if(!names.TryGetValue(pid,out name)){
       try{using(var proc=Process.GetProcessById(pid))name=proc.ProcessName;}
       catch{name="—";}
       names[pid]=name;
      }
      entries.Add(name+"  ["+pid+"]  ↔  "+peer);
     }
     break;
    }finally{Marshal.FreeHGlobal(buffer);}
   }
  }
  return entries.OrderBy(s=>s).ToArray();
 }
}
internal partial class MainWindow {
 void Connections(){
  StackPanel p;var w=Popup("Соединения этого ПК",out p);
  w.Width=Math.Min(680,SystemParameters.WorkArea.Width*.94);
  p.Children.Add(Desc("Программа [PID] ↔ адрес и порт. Только активные TCP. Содержимое и шифрование не проверяются."));
  var status=T("Читаю таблицу Windows…",13,green);
  var list=new TextBox{IsReadOnly=true,Height=Math.Max(100,Math.Min(310,SystemParameters.WorkArea.Height-300)),Background=B(bg),Foreground=B(fg),Padding=new Thickness(10),BorderThickness=new Thickness(0),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
  var clock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
  bool busy=false,hold=false;
  Action update=async ()=>{
   if(busy||hold||!w.IsVisible)return;
   busy=true;
   try{
    var rows=await Task.Run(()=>WinApiHelper.Peers());
    if(!w.IsVisible||hold)return;
    var text=string.Join(Environment.NewLine,rows);
    if(list.Text!=text){double offset=list.VerticalOffset;list.Text=text;list.ScrollToVerticalOffset(offset);}
    status.Text=DateTime.Now.ToString("HH:mm:ss")+"   /   TCP  "+rows.Length;
   }catch{list.Clear();status.Text="Нет доступа к таблице Windows";}
   finally{busy=false;}
  };
  Button pause=null;
  pause=Btn("Пауза",()=>{hold=!hold;pause.Content=hold?"Продолжить":"Пауза";if(!hold)update();},false,"Останови обновление, чтобы скопировать строку.");
  p.Children.Add(list);p.Children.Add(Between(status,pause));
  clock.Tick+=delegate{update();};w.Loaded+=delegate{update();clock.Start();};w.Closed+=delegate{clock.Stop();};w.ShowDialog();
 }
}
}
