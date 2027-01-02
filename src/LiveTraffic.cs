using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;

namespace Pulse {
internal partial class MainWindow {
 CancellationTokenSource rateSession;
 StackPanel liveList;
 FlowRow lastLeader;DateTime leaderAt;
 List<FlowRow> liveRates=new List<FlowRow>();
 bool ratesReady,rateBusy;
 string rateError="";
 bool TrafficVisible(){
  return !previewOnly&&!paused&&!exiting&&
   ((page==6&&IsVisible&&WindowState!=WindowState.Minimized)||
    (mini!=null&&mini.IsVisible&&CurrentMode==1));
 }
 void SyncRates(){
  if(!TrafficVisible()){if(rateSession!=null||ratesReady||liveRates.Count>0)StopRates();rateError="";}
 }
 void StopRates(){
  var session=rateSession;
  rateSession=null;liveList=null;ratesReady=false;liveRates.Clear();
  if(session!=null)session.Cancel();
 }
 string RateStatus(){
  return ratesReady?Bi("Сейчас тихо","No recent traffic"):Bi("Считаю скорость…","Measuring…");
 }
 string Speed(double bytes){
  return bytes<1250?F(bytes/1000)+Bi(" КБ/с"," kB/s"):F(bytes*8e-6)+" "+Locale.Mbps;
 }
 async void StartRates(){
  if(rateBusy||!TrafficVisible())return;
  var session=new CancellationTokenSource();
  rateSession=session;rateBusy=true;rateError="";ratesReady=false;
  bool admin=Elevated();
  var owner=new WindowInteropHelper(page==6&&IsVisible?this:mini).Handle;
  DrawRates();
  try{
   await Task.Run(()=>CaptureSession.Run(IPAddress.Loopback,session.Token,null,admin,owner,rows=>{
    if(session.IsCancellationRequested)return;
    Dispatcher.BeginInvoke(new Action(()=>{
     if(rateSession!=session||!TrafficVisible())return;
     ratesReady=true;liveRates=rows;
     lastLeader=rows.OrderByDescending(r=>r.Down+r.Up).FirstOrDefault();leaderAt=DateTime.UtcNow;
     DrawRates();
    }));
   }));
  }catch(Exception e){
   if(!session.IsCancellationRequested){
    var error=e as System.ComponentModel.Win32Exception;
    rateError=error!=null&&error.NativeErrorCode==1223?
     Bi("Разрешение отменено","Permission cancelled"):
     Bi("Не удалось измерить скорость","Live readings unavailable");
   }
  }finally{
   if(rateSession==session)StopRates();
   session.Dispose();rateBusy=false;
   if(!exiting&&TrafficVisible())DrawRates();
  }
 }
 void DrawRates(){
  if(page==6&&IsVisible){
   if(rateSession!=null&&liveList!=null&&liveList.IsVisible)RenderRates();
   else Draw();
  }
  if(mini!=null&&mini.IsVisible&&CurrentMode==1)RefreshMini();
 }
 void RatesPanel(System.Windows.Controls.StackPanel panel){
  var daily=Btn(Bi("За сутки","24 hours"),()=>{StopRates();DrawRates();});
  panel.Children.Add(Between(T(Bi("Сейчас","Live traffic"),18,fg,true),daily));
  panel.Children.Add(T(Bi("★ Больше всего трафика · включая локальную сеть","★ Most traffic · includes local network"),12,sub));
  liveList=Stack();panel.Children.Add(liveList);
  RenderRates();
 }
 void RenderRates(){
  var panel=liveList;
  panel.Children.Clear();
  if(liveRates.Count==0){panel.Children.Add(Desc(RateStatus()));return;}
  bool top=true;
  foreach(var row in liveRates.OrderByDescending(r=>r.Down+r.Up)){
   var line=Columns(new[]{2.1,1.3,1.3},T((top?"★  ":"")+row.App,14,top?green:fg,true),
    Mono("↓ "+Speed(row.Down),13,purple),Mono("↑ "+Speed(row.Up),13,blue));
   line.ToolTip=row.App;line.Margin=M(8,8);
   if(top)panel.Children.Add(PanelBox(line,5));else panel.Children.Add(line);
   top=false;
  }
 }
}
}
