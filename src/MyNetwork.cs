using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;

namespace Pulse {
internal partial class MainWindow {
 string watchNetwork,watchIp,watchMac;
 bool watchPinned,watchBusy;
 long? watchDelay;
 DateTime watchAt,watchNext,manualNext;
 int watchRevision;
 void ClearWatch(){
  watchRevision++;watchNetwork=watchIp=watchMac=null;watchPinned=false;
  watchAt=watchNext=DateTime.MinValue;watchDelay=null;deviceDetailsExpanded=false;
 }
 bool CanWatch(Device d){
  return now!=null&&d.Ip!=now.Ip&&SameLan(now.Ip,now.Mask,d.Ip);
 }
 void TrackSelectedDevice(){
  if(watchNetwork==null)return;
  if(now==null||watchNetwork!=now.Id||!now.Devices.Any(d=>d.Ip==watchIp&&d.Mac==watchMac)){ClearWatch();return;}
  if(watchPinned&&DateTime.UtcNow>=watchNext)CheckDevice();
 }
 async void CheckDevice(){
  if(exiting||previewOnly||paused||watchBusy||now==null||watchNetwork!=now.Id||!SameLan(now.Ip,now.Mask,watchIp)||DateTime.UtcNow<watchNext)return;
  int revision=watchRevision;
  watchBusy=true;watchNext=DateTime.UtcNow.AddSeconds(5);
  long? delay=null;
  try{
   using(var ping=new Ping()){
    var result=await ping.SendPingAsync(IPAddress.Parse(watchIp),1000);
    if(result.Status==IPStatus.Success)delay=result.RoundtripTime;
   }
  }catch(PingException){}catch(System.Net.Sockets.SocketException){}catch(InvalidOperationException){}
  finally{
   watchBusy=false;
   if(!exiting&&revision==watchRevision&&!paused&&now!=null&&watchNetwork==now.Id){
    watchAt=DateTime.Now;watchDelay=delay;
    if(page==9)Draw();
   }
  }
 }
 string DeviceName(Device device){
  string name=Label(device);
  if(name!=device.Name)return name;
  if(device.Ip==now.Ip)return Bi("Этот ПК","This PC");
  if(device.Ip==now.Gateway)return Bi("Роутер","Router");
  return name=="Без имени"?Bi("Устройство ","Device ")+(now.Devices.IndexOf(device)+1):name;
 }
 string DeviceState(Device device){
  if(device.Ip==now.Ip)return Bi("Подключён","Connected");
  if(device.Ip==watchIp&&device.Mac==watchMac){
   if(watchBusy)return Bi("Проверяю…","Checking…");
   if(watchAt!=DateTime.MinValue)return watchDelay.HasValue?Bi("Отвечает","Responding"):Bi("Нет ответа","No reply");
  }
  if(device.Ip==now.Gateway&&now.Probe)return double.IsNaN(now.Ping)?Bi("Нет ответа","No reply"):Bi("Отвечает","Responding");
  return device.Recent?Bi("Недавно в сети","Recently active"):Bi("Видели раньше","Seen before");
 }
 bool deviceDetailsExpanded,networkToolsExpanded,olderExpanded;
 void MyNetwork(){
  var refresh=Btn(Bi("Обновить список","Refresh list"),()=>{
   if(running||paused||DateTime.UtcNow<manualNext)return;
   manualNext=DateTime.UtcNow.AddSeconds(2);SampleNow();Draw();
  });
  refresh.IsEnabled=!paused&&!running&&DateTime.UtcNow>=manualNext;
  var panel=Stack(Between(T(Bi("Моя сеть","My Network"),18,fg,true),refresh));
  if(now==null){
   panel.Children.Add(Desc(L(DiagnosisTitle(CurrentDiagnosis()))));body.Children.Add(Lens(panel));return;
  }
  var selected=now.Devices.FirstOrDefault(d=>d.Ip==watchIp&&d.Mac==watchMac);
  string prompt=watchPinned?Bi("Устройство закреплено. Открепи, чтобы выбрать другое.","Device pinned. Unpin it to choose another."):
   Bi("Сверху те, кого Windows видела недавно. Нажми для проверки.","Recent devices first. Select one to check it.");
  if(paused)prompt=L("Замеры на паузе");
  panel.Children.Add(Desc(prompt));
  if(selected!=null){
   var check=Btn(Bi("Проверить","Check"),()=>{CheckDevice();Draw();},true);
   check.IsEnabled=CanWatch(selected)&&!paused&&!watchBusy&&DateTime.UtcNow>=watchNext;
   var pin=Btn(watchPinned?Bi("Открепить","Unpin"):Bi("Следить","Monitor"),()=>{
    watchPinned=!watchPinned;if(watchPinned)CheckDevice();Draw();
   },watchPinned,Bi("До смены сети или выхода","Until the network changes or Pinglo exits"));
   pin.IsEnabled=CanWatch(selected)&&(!paused||watchPinned);
   var identity=T(DeviceName(selected)+" · "+DeviceState(selected),13,purple,true);
   var actions=Between(identity,Line(check,pin));actions.Margin=M(5,2);
   var facts=Stack(Desc("IP  "+selected.Ip+"    ·    MAC  "+selected.Mac));
   if(watchAt!=DateTime.MinValue)facts.Children.Add(Desc(watchAt.ToString("HH:mm:ss")+"   "+(watchDelay.HasValue?watchDelay.Value+" "+Locale.Ms:Bi("Устройство может не отвечать на запросы.","The device may ignore checks."))));
   var details=new Expander{Header=Bi("Сведения об устройстве","Device details"),Foreground=B(fg),IsExpanded=deviceDetailsExpanded,Content=facts};
   details.Expanded+=delegate{deviceDetailsExpanded=true;};details.Collapsed+=delegate{deviceDetailsExpanded=false;};
   panel.Children.Add(PanelBox(Stack(actions,details),7));
  }
  var older=Stack();
  foreach(var entry in now.Devices.OrderByDescending(d=>d==selected).ThenByDescending(d=>d.Ip==now.Ip||d.Ip==now.Gateway||d.Recent).ThenByDescending(IsFresh).Take(100)){
   var d=entry;
   var row=Btn("",()=>{
    if(d==selected||watchPinned||watchBusy)return;
    ClearWatch();watchNetwork=now.Id;watchIp=d.Ip;watchMac=d.Mac;Draw();
   },d==selected,null,true);
   var name=DeviceName(d);
   bool fresh=IsFresh(d)&&!labels.ContainsKey(d.Mac)&&d.Ip!=now.Ip&&d.Ip!=now.Gateway;
   var state=fresh?Bi("Новое устройство","New device"):DeviceState(d);
   if(fresh)row.ToolTip=Bi("Впервые замечено в этой сети. Это может быть знакомое устройство с новым адресом.","First seen here. A familiar device may be using a new address.");
   row.Content=Columns(new[]{1.3,1.0},T((watchPinned&&d==selected?"★ ":"")+name,13,fg,true),T(state,12,fresh?green:sub,true));
   row.IsEnabled=!watchBusy&&(!watchPinned||d==selected);
   row.Padding=new Thickness(7,7,7,7);row.Margin=M(2,1);
   System.Windows.Automation.AutomationProperties.SetName(row,name+" "+state);
   if(d==selected||fresh||d.Recent||d.Ip==now.Ip||d.Ip==now.Gateway)panel.Children.Add(row);
   else older.Children.Add(row);
  }
  if(older.Children.Count>0){
   var past=new Expander{Header=Bi("Видели раньше","Seen before")+" · "+older.Children.Count,
    Foreground=B(sub),Content=older,IsExpanded=olderExpanded,Margin=M(8,2)};
   past.Expanded+=delegate{olderExpanded=true;};
   past.Collapsed+=delegate{olderExpanded=false;};
   panel.Children.Add(past);
  }
  var tools=new Expander{Header=Bi("Другие действия","More actions"),Foreground=B(fg),Margin=M(9,2),IsExpanded=networkToolsExpanded,
   Content=Line(Btn(Bi("Карта","Map"),()=>Navigate(3)),Btn(Bi("Все записи · поиск","All entries · search"),()=>Navigate(1)))};
  tools.Expanded+=delegate{networkToolsExpanded=true;};tools.Collapsed+=delegate{networkToolsExpanded=false;};
  panel.Children.Add(tools);body.Children.Add(Lens(panel));
 }
}
}
