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
  watchAt=watchNext=DateTime.MinValue;watchDelay=null;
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
 void MyNetwork(){
  var refresh=Btn(Bi("Обновить","Refresh"),()=>{
   if(running||paused||DateTime.UtcNow<manualNext)return;
   manualNext=DateTime.UtcNow.AddSeconds(2);SampleNow();Draw();
  });
  refresh.IsEnabled=!paused&&!running&&DateTime.UtcNow>=manualNext;
  var panel=Stack(Between(T(Bi("Моя сеть","My Network"),18,fg,true),Line(Btn(Bi("Карта","Map"),()=>Navigate(3)),refresh)));
  panel.Children.Add(Desc(watchPinned?Bi("Проверяю один адрес до смены сети. Открепи, чтобы выбрать другой.","Checking one address until the network changes. Unpin to select another."):paused?L("Замеры на паузе"):Bi("Данные Windows. Выбери устройство для проверки. Оно может не отвечать на пинг.","Windows cache. Select a device to check it. Some devices ignore ping.")));
  if(now==null){panel.Children.Add(Desc(L(DiagnosisTitle(CurrentDiagnosis()))));body.Children.Add(Lens(panel));return;}
  var selected=now.Devices.FirstOrDefault(d=>d.Ip==watchIp&&d.Mac==watchMac);
  if(selected!=null){
   string result=watchBusy?Bi("Проверяю…","Checking…"):watchAt==DateTime.MinValue?"—":(watchDelay.HasValue?watchDelay.Value+" "+Locale.Ms:Bi("Нет ответа","No reply"))+"  ·  "+watchAt.ToString("HH:mm:ss");
   var pin=Btn(watchPinned?Bi("Открепить","Unpin"):Bi("Закрепить","Pin"),()=>{
    watchPinned=!watchPinned;if(watchPinned)CheckDevice();Draw();
   },watchPinned,Bi("Один адрес до смены сети или выхода","One address until network change or exit"));
   var check=Btn("Ping",()=>{CheckDevice();Draw();});
   check.IsEnabled=!paused&&!watchBusy&&DateTime.UtcNow>=watchNext;
   var focus=Between(T(selected.Ip+"   "+result,13,purple,true),Line(check,pin));focus.Margin=M(6,5);panel.Children.Add(focus);
  }
  foreach(var entry in now.Devices.OrderByDescending(d=>d==selected).Take(100)){
   var d=entry;
   bool self=d.Ip==now.Ip,eligible=CanWatch(d);
   string state=self?Bi("Этот ПК","This PC"):d==selected&&watchAt!=DateTime.MinValue?(watchDelay.HasValue?watchDelay.Value+" "+Locale.Ms:Bi("Нет ответа","No reply")):d.Ip==now.Gateway&&now.Probe?(!double.IsNaN(now.Ping)?F(now.Ping)+" "+Locale.Ms:Bi("Нет ответа","No reply")):Bi("В кэше","Cached");
   string name=Label(d);
   if(name==d.Name)name=self?Bi("Этот ПК","This PC"):d.Ip==now.Gateway?Bi("Роутер","Router"):name=="Без имени"?Bi("Устройство","Device"):name;
   var row=Btn("",()=>{
    if(!eligible||paused||watchBusy||watchPinned&&d!=selected)return;
    if(d==selected){CheckDevice();Draw();return;}
    ClearWatch();watchNetwork=now.Id;watchIp=d.Ip;watchMac=d.Mac;CheckDevice();Draw();
   },d==selected,name+" · "+d.Ip+" · "+d.Mac,true);
   row.Content=Columns(new[]{1.15,1.15,1.5,1.0},T((watchPinned&&d==selected?"★ ":"")+name,13,fg,true),T(d.Ip,12,fg),T(d.Mac,12,sub),T(state,12,purple));
   row.IsEnabled=eligible&&!paused&&!watchBusy&&(!watchPinned||d==selected);row.Padding=new Thickness(7,8,7,8);row.Margin=M(2,1);
   System.Windows.Automation.AutomationProperties.SetName(row,name+" "+d.Ip+" "+state);
   panel.Children.Add(row);
  }
  panel.Children.Add(Btn(Bi("Все записи · поиск","All entries · search"),()=>Navigate(1)));
  body.Children.Add(Lens(panel));
 }
}
}
