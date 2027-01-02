using System;
using System.Diagnostics;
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
 int watchRevision,networkView,misses;
 bool wasResponding;
 void NetworkTab(int index){
  if(index==3)CancelDiscovery();
  bool same=page==9;networkView=index;Navigate(9);if(same)FadeIn(body);
 }
 void SelectDevice(Device d){
  if(watchPinned||watchBusy){DeviceInfo(d);return;}
  ClearWatch();watchNetwork=now.Id;watchIp=d.Ip;watchMac=d.Mac;NetworkTab(0);
 }
 bool Returned(bool reply){
  if(!reply){misses=Math.Min(3,misses+1);return false;}
  bool returned=wasResponding&&misses>=3;
  wasResponding=true;misses=0;return returned;
 }
 void ClearWatch(){
  misses=0;wasResponding=false;watchRevision++;watchNetwork=watchIp=watchMac=null;watchPinned=false;
  watchAt=watchNext=DateTime.MinValue;watchDelay=null;
 }
 bool CanWatch(Device d){
  return now!=null&&d.Ip!=now.Ip&&SameLan(now.Ip,now.Mask,d.Ip);
 }
 void TrackSelectedDevice(){
  TrackDiscovery();
  if(watchNetwork==null)return;
  if(now==null||watchNetwork!=now.Id){ClearWatch();return;}
  if(!now.Devices.Any(d=>d.Ip==watchIp&&d.Mac==watchMac)){
   if(!watchPinned||watchMac=="—"||string.IsNullOrEmpty(watchMac)){ClearWatch();return;}
   if(watchIp!=null){watchRevision++;watchIp=null;watchDelay=null;watchAt=DateTime.MinValue;watchNext=DateTime.UtcNow;}
   var match=now.Devices.FirstOrDefault(d=>d.Mac==watchMac&&CanWatch(d));
   if(match==null){
    if(DateTime.UtcNow>=watchNext){Returned(false);watchNext=DateTime.UtcNow.AddSeconds(5);}
    return;
   }
   watchIp=match.Ip;
  }
  if(watchPinned&&DateTime.UtcNow>=watchNext)CheckDevice();
 }
 async void CheckDevice(){
  if(exiting||previewOnly||paused||watchBusy||discoveryCancel!=null||now==null||watchNetwork!=now.Id||!SameLan(now.Ip,now.Mask,watchIp)||DateTime.UtcNow<watchNext)return;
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
    var target=now.Devices.FirstOrDefault(d=>d.Ip==watchIp&&d.Mac==watchMac);
    if(watchPinned&&target!=null&&Returned(delay.HasValue)){
     var msg=DeviceName(target)+Bi(" снова отвечает"," is responding again");
     Note(msg,watchIp);Alert(msg);
    }
    if(page==9&&IsVisible&&WindowState!=WindowState.Minimized)Draw();
   }
  }
 }
 DeviceKind KindOf(Device d){
  if(d.Ip==now.Ip)return DeviceKind.Computer;
  if(d.Ip==now.Gateway)return DeviceKind.Router;
  string label;
  if(labels.TryGetValue(d.Mac,out label)||d.Name!="Без имени"){
   switch((label??d.Name??"").Trim().ToLowerInvariant()){
    case "телефон":case "phone":case "iphone":return DeviceKind.Phone;
    case "ноутбук":case "laptop":case "pc":return DeviceKind.Computer;
    case "принтер":case "printer":return DeviceKind.Printer;
    case "камера":case "camera":return DeviceKind.Camera;
    case "тв":case "телевизор":case "tv":return DeviceKind.TV;
   }
   if(label!=null)return DeviceKind.Unknown;
  }
  return d.Identity.Kind;
 }
 string DeviceName(Device device){
  string label;
  if(labels.TryGetValue(device.Mac,out label))return label;
  if(device.Ip==now.Ip)return Bi("Этот ПК","This PC");
  if(device.Ip==now.Gateway)return Bi("Роутер","Router");
  if(!string.IsNullOrWhiteSpace(device.Name)&&device.Name!="Без имени")return device.Name;
  string make=device.Identity.Make;
  if(make.Length==0)return Bi("Устройство · ","Device · ")+device.Ip;
  return make;
 }
 string LikelyType(Device d){
  if(labels.ContainsKey(d.Mac)||d.Ip==now.Ip||d.Ip==now.Gateway)return "";
  switch(d.Identity.Kind){
   case DeviceKind.Printer:return Bi("Возможно, принтер","Likely printer");
   case DeviceKind.TV:return Bi("Возможно, ТВ","Likely TV device");
   case DeviceKind.Camera:return Bi("Возможно, камера","Likely camera");
   case DeviceKind.Audio:return Bi("Возможно, колонка","Likely speaker");
   case DeviceKind.Computer:return Bi("Возможно, мини-ПК","Likely mini PC");
   default:return "";
  }
 }
 string IdentityHint(Device d){
  string text=d.Identity.Local?Bi("Частный MAC · производитель неизвестен","Private MAC · vendor unknown"):
   d.Identity.Make.Length==0?Bi("Производитель неизвестен","Vendor unknown"):Bi("По MAC · ","MAC vendor · ")+d.Identity.Make;
  string type=LikelyType(d);if(type!="")text+=" · "+type;
  return text;
 }
 string DeviceState(Device device){
  if(device.Ip==now.Ip)return Bi("Этот ПК","This PC");
  var observation=DiscoveryObservation(device);
  if(device.Ip==watchIp&&device.Mac==watchMac){
   if(watchBusy)return Bi("Проверяю…","Checking…");
   if(watchAt!=DateTime.MinValue&&(observation==null||watchAt>=observation.At))return LanCheckedText(watchDelay.HasValue,watchAt);
  }
  if(device.Ip==now.Gateway&&now.Probe)return LanCheckedText(!double.IsNaN(now.Ping),now.At);
  if(observation!=null)return LanCheckedText(observation.Replied,observation.At);
  return Bi("Не проверено","Not checked");
 }
 bool olderExpanded;
 void MyNetwork(){
  var refresh=QuietBtn("↻",()=>{
   if(running||paused||DateTime.UtcNow<manualNext)return;
   manualNext=DateTime.UtcNow.AddSeconds(2);SampleNow();Draw();
  },Bi("Обновить записи Windows","Refresh Windows records"));
  System.Windows.Automation.AutomationProperties.SetName(refresh,Bi("Обновить записи Windows","Refresh Windows records"));
  refresh.Tag="network-refresh";refresh.IsEnabled=!paused&&!running&&DateTime.UtcNow>=manualNext;
  var views=new[]{Bi("Список","List"),Bi("Карта","Map"),Bi("Радар","Radar"),Bi("Трафик","Traffic")};
  var viewMenu=new ContextMenu();var selectView=QuietBtn(views[networkView]+"  ▾",()=>viewMenu.IsOpen=true,Bi("Вид сети","Network view"));
  selectView.Tag="network-view";System.Windows.Automation.AutomationProperties.SetName(selectView,Bi("Вид сети · ","Network view · ")+views[networkView]);viewMenu.PlacementTarget=selectView;
  for(int n=0;n<views.Length;n++){
   int slot=n;var item=new MenuItem{Header=views[n],IsCheckable=true,IsChecked=networkView==n};
   item.Click+=delegate{NetworkTab(slot);};viewMenu.Items.Add(item);
  }
  var scan=PrimaryBtn(discoveryCancel!=null?Bi("Стоп","Stop"):Bi("Найти устройства","Find devices"),()=>{
   if(discoveryCancel!=null){CancelDiscovery();return;}
   StartDiscovery();
  },Bi("Одна проверка своей частной сети. Без ответа не означает, что устройство отключено.","One check of your own private network. No reply does not mean offline."));
  scan.Tag="network-scan";scan.IsEnabled=discoveryCancel!=null||!paused&&!previewOnly&&!watchBusy&&now!=null;
  var searchBtn=QuietBtn(Bi("Поиск","Search"),()=>Navigate(1),Bi("Все записи · поиск","Search all devices"));searchBtn.Tag="network-search";
  var pageTitle=T(Bi("Устройства","Devices"),19,fg,true);
  var controls=networkView==3?Line(selectView):Line(searchBtn,refresh,selectView,scan);
  var top=Between(pageTitle,controls);top.Margin=new Thickness(4,0,2,7);body.Children.Add(top);
  string discovery=DiscoveryStatus();
  if(discovery.Length>0&&networkView!=3){
   var status=T(discovery,12,sub);status.TextWrapping=TextWrapping.Wrap;status.Margin=M(1,4);
   body.Children.Add(status);
   if(discoveryPhase=="profile-failed"){
    var settings=QuietBtn(Bi("Настройки сети Windows ↗","Windows network settings ↗"),()=>{
     try{Process.Start(new ProcessStartInfo("ms-settings:network-status"){UseShellExecute=true});}
     catch{MessageBox.Show(this,Bi("Откройте Параметры → Сеть и Интернет в Windows.","Open Settings → Network & Internet in Windows."),"Pinglo");}
    });settings.HorizontalAlignment=HorizontalAlignment.Left;settings.Tag="network-settings";settings.IsEnabled=!previewOnly;body.Children.Add(settings);
   }
  }
  var panel=Stack();
  if(now==null){
   panel.Children.Add(Desc(L(DiagnosisTitle(CurrentDiagnosis()))));body.Children.Add(Lens(panel));return;
  }
  if(networkView==1){body.Children.Add(Map());return;}
  if(networkView==2){
   var legend=Stack(T(Bi("Недавние устройства","Recent devices"),16,fg,true));
   legend.Margin=new Thickness(10,4,0,0);
   foreach(var d in OrderedDevices().Where(CurrentDevice).Take(24)){
    var row=Btn("",()=>SelectDevice(d),false,d.Ip,true);
    row.Content=Columns(new[]{-1.0,1,-1},DeviceIcon(d,IsFresh(d)?green:purple,15),T(DeviceName(d),13,fg,true),T(IsFresh(d)?Bi("Новое","New"):DeviceState(d),12,sub));
    row.Margin=M(1);row.Padding=new Thickness(6,5,6,5);legend.Children.Add(row);
   }
   body.Children.Add(Columns(new[]{.41,.59},Radar(),legend));return;
  }
  if(networkView==3){RouterUsage();return;}
  if(watchPinned&&watchIp==null)panel.Children.Add(Between(T(Bi("Ждём устройство","Waiting for device"),13,sub),Btn(Bi("Не следить","Stop monitoring"),()=>{ClearWatch();Draw();})));
  var selected=now.Devices.FirstOrDefault(d=>d.Ip==watchIp&&d.Mac==watchMac);
  string prompt=watchPinned?Bi("Сообщим, когда устройство снова ответит","We’ll tell you when it replies again"):
   Bi("Найдено записей: ","Device records: ")+now.Devices.Count+Bi(" · Обновлено "," · Refreshed ")+now.At.ToString("HH:mm")+"\n"+Bi("Без проверки связи нельзя узнать, в сети ли устройство.","A device record does not confirm it is online.");
  if(paused)prompt=L("Замеры на паузе");
  var hint=T(prompt,12,sub);hint.TextWrapping=TextWrapping.Wrap;hint.Margin=M(0,5);panel.Children.Add(hint);
  if(profileMessage!=null)panel.Children.Add(T(profileMessage,12,amber));
  if(selected!=null){
   var check=PrimaryBtn(Bi("Проверить связь","Check connection"),()=>{CheckDevice();Draw();},Bi("Один запрос ответа. Нет ответа не означает, что устройство отключено.","One echo request. No reply does not mean offline."));
   check.Tag="network-check";check.IsEnabled=CanWatch(selected)&&!paused&&!watchBusy&&discoveryCancel==null&&DateTime.UtcNow>=watchNext;
   var pin=QuietBtn(watchPinned?Bi("Не следить","Stop monitoring"):Bi("Следить за связью","Monitor replies"),()=>{
    watchPinned=!watchPinned;misses=0;wasResponding=watchDelay.HasValue;if(watchPinned)CheckDevice();Draw();
   },Bi("Уведомление, когда устройство снова ответит. До смены сети или выхода.","Notify when the device replies again. Until network changes or Pinglo exits."));
   pin.Tag="network-pin";pin.IsEnabled=CanWatch(selected)&&((!paused&&discoveryCancel==null)||watchPinned);
   var menu=QuietBtn(Bi("Подробнее","Details"),()=>DeviceInfo(selected));menu.Tag="network-details";
   var keys=CanWatch(selected)||previewOnly?Line(check,pin,menu):Line(menu);
   var identity=T(DeviceName(selected),14,fg,true);identity.ToolTip=IdentityHint(selected);
   var reply=DeviceState(selected);
   var observation=DiscoveryObservation(selected);
   if(watchDelay.HasValue&&watchAt!=DateTime.MinValue&&(observation==null||watchAt>=observation.At))
    reply+=" · "+watchDelay.Value+" "+Locale.Ms;
   var details=Stack(identity,T(DeviceTypeName(selected)+" · "+reply,12,sub));
   var close=QuietBtn("×",()=>{ClearWatch();Draw();},Bi("Скрыть","Collapse"));
   System.Windows.Automation.AutomationProperties.SetName(close,Bi("Скрыть выбранное устройство","Collapse selected device"));
   panel.Children.Add(PanelBox(Stack(watchPinned?(UIElement)details:Between(details,close),keys),6));
  }
  var older=Stack();
  int oldCount=0,displayed=0;
  var ordered=now.Devices.OrderByDescending(RecentlyReplied).ThenByDescending(IsFresh)
   .ThenByDescending(d=>firstSeen.ContainsKey(d.Mac)?firstSeen[d.Mac]:DateTime.MinValue)
   .ThenByDescending(d=>d==selected);
  foreach(var d in ordered){
   if(d==selected)continue;
   bool current=CurrentDevice(d);
   if(!current){oldCount++;if(!olderExpanded)continue;}
   if(current&&displayed++>=100&&!IsFresh(d))continue;
   if(!current&&oldCount>100)continue;
   var row=QuietBtn("",()=>{
    if(watchBusy)return;
    if(watchPinned){DeviceInfo(d);return;}
    SelectDevice(d);
   },null,true);
   var name=DeviceName(d);
   bool fresh=IsFresh(d)&&!labels.ContainsKey(d.Mac)&&d.Ip!=now.Ip&&d.Ip!=now.Gateway;
   var state=DeviceState(d);
   row.Tag="network-device-"+d.Ip+"/"+d.Mac;
   row.ToolTip=d.Ip+" · "+IdentityHint(d)+(fresh?Bi(" · адрес мог измениться"," · address may have changed"):"");
   var title=T(name,13,fg,true);
   var type=DeviceTypeName(d);
   string detail=type;
   var caption=T(detail,12,sub);
   var labelsPanel=Stack(title,caption);
   row.Content=Columns(new[]{-1.0,1,-1.0,-1},DeviceIcon(d,RecentlyReplied(d)?green:purple,17),
    labelsPanel,T(state,12,RecentlyReplied(d)?green:sub,true),T(" ›",15,sub));
   row.MouseEnter+=delegate{title.Foreground=B(purple);};
   row.MouseLeave+=delegate{title.Foreground=B(fg);};
   if(fresh&&firstSeen[d.Mac]==now.At&&MotionEnabled)row.Loaded+=delegate{FadeIn(row);};
   row.IsEnabled=!watchBusy;
   row.Padding=new Thickness(7,5,7,5);row.Margin=M(0,0);row.BorderThickness=new Thickness(0,0,0,1);row.BorderBrush=B(edge);
   System.Windows.Automation.AutomationProperties.SetName(row,name+" "+type+" "+state);
   if(current)panel.Children.Add(row);else older.Children.Add(row);
  }
  if(oldCount>0){
   var past=QuietBtn((olderExpanded?"−  ":"+  ")+Bi("Видели раньше","Seen before")+" · "+oldCount,()=>{olderExpanded=!olderExpanded;Draw();});
   past.Tag="network-older";past.Margin=M(6,0);panel.Children.Add(past);
   if(olderExpanded){panel.Children.Add(older);if(oldCount>100)panel.Children.Add(Btn(Bi("Все записи","All records"),()=>Navigate(1)));}
  }
  body.Children.Add(Lens(panel));
 }
}
}
