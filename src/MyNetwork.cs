using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Input;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;

namespace Pulse {
internal partial class MainWindow {
 string watchNetwork,watchIp,watchMac;
 bool watchPinned,watchBusy,watchMeasured;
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
  ClearWatch();watchNetwork=now.Id;watchIp=d.Ip;watchMac=d.Mac;
  if(page==9&&networkView==0&&RefreshNetworkList()){view.ScrollToTop();var focus=networkCheck!=null&&networkCheck.IsEnabled?networkCheck:networkDetails;if(focus!=null)focus.Focus();}
  else NetworkTab(0);
 }
 bool Returned(bool reply){
  if(!reply){misses=Math.Min(3,misses+1);return false;}
  bool returned=wasResponding&&misses>=3;
  wasResponding=true;misses=0;return returned;
 }
 void ClearWatch(){
  misses=0;wasResponding=false;watchRevision++;watchNetwork=watchIp=watchMac=null;watchPinned=false;
  watchAt=watchNext=DateTime.MinValue;watchDelay=null;watchMeasured=false;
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
    if(DateTime.UtcNow>=watchNext){wasResponding=false;misses=0;watchNext=DateTime.UtcNow.AddSeconds(5);}
    return;
   }
   watchIp=match.Ip;
  }
  if(watchPinned&&DateTime.UtcNow>=watchNext)CheckDevice();
 }
 async void CheckDevice(){
  if(exiting||previewOnly||!HasFreshSample||watchBusy||discoveryCancel!=null||watchNetwork!=now.Id||!SameLan(now.Ip,now.Mask,watchIp)||DateTime.UtcNow<watchNext)return;
  int revision=watchRevision,networkRevision=NetworkRevision;var sample=now;var targetMac=watchMac;
  watchBusy=true;watchNext=DateTime.UtcNow.AddSeconds(5);
  long? delay=null;bool measured=false;DateTime measuredAt=DateTime.MinValue;
  try{
   var targetIp=IPAddress.Parse(watchIp);
   if(!await System.Threading.Tasks.Task.Run(()=>Network.DeviceRouteMatches(sample,targetIp))||
    revision!=watchRevision||networkRevision!=NetworkRevision||!HasFreshSample||watchNetwork!=now.Id)return;
   long started=Stopwatch.GetTimestamp();DateTime startedAt=DateTime.Now;watchNext=DateTime.UtcNow.AddSeconds(5);
   using(var ping=new Ping()){
    var result=await ping.SendPingAsync(targetIp,1000);
    measuredAt=DateTime.Now;
    bool replyMatches=result.Status!=IPStatus.Success||targetIp.Equals(result.Address);
    bool routeMatches=await System.Threading.Tasks.Task.Run(()=>Network.DeviceRouteMatches(sample,targetIp)&&Network.DeviceMacMatches(sample,targetIp,targetMac));
    measured=Network.DeviceProbeMeasured(result.Status,replyMatches,routeMatches,started,startedAt,Stopwatch.GetTimestamp(),DateTime.Now);
    if(measured&&result.Status==IPStatus.Success)delay=result.RoundtripTime;
   }
  }catch(PingException){}catch(System.Net.Sockets.SocketException){}catch(InvalidOperationException){}
  finally{
   watchBusy=false;
   if(!exiting&&revision==watchRevision&&networkRevision==NetworkRevision&&HasFreshSample&&watchNetwork==now.Id){
    watchAt=measured?measuredAt:DateTime.Now;watchMeasured=measured;watchDelay=measured?delay:null;if(!measured){wasResponding=false;misses=0;}
    var target=now.Devices.FirstOrDefault(d=>d.Ip==watchIp&&d.Mac==watchMac);
    if(watchPinned&&target!=null&&measured&&Returned(delay.HasValue)){
     var msg=DeviceName(target)+Bi(" снова отвечает"," is responding again");
     Note(msg,watchIp);Alert(msg);
    }
    if(page==9&&IsVisible&&WindowState!=WindowState.Minimized)DrawView(true);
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
   if(watchBusy&&HasFreshSample)return Bi("Проверяю…","Checking…");
   if(watchAt!=DateTime.MinValue&&(observation==null||watchAt>=observation.At))return watchMeasured?LanCheckedText(watchDelay.HasValue,watchAt):Bi("Нет данных","No data")+" · "+watchAt.ToString("HH:mm");
  }
  if(device.Ip==now.Gateway&&HasFreshSample&&now.Probe)return LanCheckedText(!double.IsNaN(now.Ping),now.At);
  if(observation!=null)return LanCheckedText(observation.Replied,observation.At);
  return Bi("Не проверено","Not checked");
 }
 bool olderExpanded;
 void MyNetwork(){
  var refresh=QuietBtn("↻",()=>{
   if(running||paused||DateTime.UtcNow<manualNext)return;
   manualNext=DateTime.UtcNow.AddSeconds(2);SampleNow();DrawView(true);
  },Bi("Обновить записи Windows","Refresh Windows records"));
  System.Windows.Automation.AutomationProperties.SetName(refresh,Bi("Обновить записи Windows","Refresh Windows records"));
  refresh.Tag="network-refresh";refresh.IsEnabled=!paused&&!running&&DateTime.UtcNow>=manualNext;
  var views=new[]{Bi("Список","List"),Bi("Карта","Map"),Bi("Радар","Radar"),Bi("Трафик","Traffic")};
  var viewMenu=PanelMenu();var selectView=QuietBtn(views[networkView]+"  ▾",()=>viewMenu.IsOpen=true,Bi("Вид сети","Network view"));
  selectView.Tag="network-view";System.Windows.Automation.AutomationProperties.SetName(selectView,Bi("Вид сети · ","Network view · ")+views[networkView]);viewMenu.PlacementTarget=selectView;
  for(int n=0;n<views.Length;n++){
   int slot=n;var item=new MenuItem{Header=views[n],IsCheckable=true,IsChecked=networkView==n};
   item.Click+=delegate{NetworkTab(slot);};viewMenu.Items.Add(item);
  }
  var scan=PrimaryBtn(discoveryCancel!=null?Bi("Стоп","Stop"):Bi("Найти устройства","Find devices"),()=>{
   if(discoveryCancel!=null){CancelDiscovery();return;}
   StartDiscovery();
  },Bi("Одна проверка своей частной сети. Без ответа не означает, что устройство отключено.","One check of your own private network. No reply does not mean offline."));
  scan.Tag="network-scan";scan.IsEnabled=discoveryCancel!=null||HasFreshSample&&!previewOnly&&!watchBusy;
  var searchBtn=QuietBtn(Bi("Поиск","Search"),()=>Navigate(1),Bi("Все записи · поиск","Search all devices"));searchBtn.Tag="network-search";
  var pageTitle=T(Bi("Устройства","Devices"),19,fg,true);
  var controls=networkView==3?Line(selectView):Line(searchBtn,refresh,selectView,scan);
  var top=Between(pageTitle,controls);top.Margin=new Thickness(4,0,2,7);body.Children.Add(top);
  if(networkView==0&&now!=null){BuildNetworkList(refresh,scan);return;}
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
    row.Content=Columns(new[]{-1.0,1,-1},DeviceIcon(d,RecentlyReplied(d)?green:purple,15),T(DeviceName(d),13,fg,true),T(DeviceState(d),12,RecentlyReplied(d)?green:sub));
    row.Margin=M(1);row.Padding=new Thickness(6,5,6,5);legend.Children.Add(row);
   }
   body.Children.Add(Columns(new[]{.41,.59},Radar(),legend));return;
  }
  if(networkView==3){RouterUsage();return;}
 }
 StackPanel networkListBody,networkRowsPanel,networkOlderPanel,networkSelectionPanel;
 string networkListId,networkSelectionKey;
 TextBlock networkHint,networkDiscovery,networkProfile,networkSelectedName,networkSelectedState;
 Button networkRefresh,networkScan,networkSettings,networkPast,networkAll,networkCheck,networkPin,networkDetails;
 sealed class NetworkRow {
  internal Button Button; internal TextBlock Name,Type,State; internal Grid Content;
  internal DeviceKind Kind; internal bool Replied; internal string Hint,Accessible;
 }
 readonly Dictionary<string,NetworkRow> networkRows=new Dictionary<string,NetworkRow>();
 static string NetworkRowKey(Device d){return d.Ip+"/"+d.Mac;}
 Device NetworkDevice(string key){return now==null?null:now.Devices.FirstOrDefault(d=>NetworkRowKey(d)==key);}
 Button NetworkSettingsButton(){
  var button=QuietBtn(Bi("Настройки сети Windows ↗","Windows network settings ↗"),()=>{
   try{Process.Start(new ProcessStartInfo("ms-settings:network-status"){UseShellExecute=true});}
   catch{MessageBox.Show(this,Bi("Откройте Параметры → Сеть и Интернет в Windows.","Open Settings → Network & Internet in Windows."),"Pinglo");}
  });button.HorizontalAlignment=HorizontalAlignment.Left;button.Tag="network-settings";button.IsEnabled=!previewOnly;return button;
 }
 void BuildNetworkList(Button refresh,Button scan){
  networkListBody=body;networkListId=now.Id;networkRefresh=refresh;networkScan=scan;
  networkDiscovery=T("",12,sub);networkDiscovery.TextWrapping=TextWrapping.Wrap;networkDiscovery.Margin=M(1,4);body.Children.Add(networkDiscovery);
  networkSettings=NetworkSettingsButton();body.Children.Add(networkSettings);
  var panel=Stack();networkHint=T("",12,sub);networkHint.TextWrapping=TextWrapping.Wrap;networkHint.Margin=M(0,5);panel.Children.Add(networkHint);
  networkProfile=T("",12,amber);networkProfile.TextWrapping=TextWrapping.Wrap;panel.Children.Add(networkProfile);
  networkSelectionPanel=Stack();panel.Children.Add(networkSelectionPanel);networkSelectionKey=null;
  networkRows.Clear();networkRowsPanel=Stack();networkOlderPanel=Stack();panel.Children.Add(networkRowsPanel);
  networkPast=QuietBtn("",()=>{olderExpanded=!olderExpanded;DrawView(true);});networkPast.Tag="network-older";networkPast.Margin=M(4,0);panel.Children.Add(networkPast);
  panel.Children.Add(networkOlderPanel);networkAll=Btn(Bi("Все записи","All records"),()=>Navigate(1));panel.Children.Add(networkAll);
  body.Children.Add(Lens(panel));RefreshNetworkList();
 }
 bool RefreshNetworkList(){
  if(page!=9||networkView!=0||now==null||networkListBody==null||body!=networkListBody||networkListId!=now.Id)return false;
  SetEnabled(networkRefresh,!paused&&!running&&DateTime.UtcNow>=manualNext);
  SetLabel(networkScan,discoveryCancel!=null?Bi("Стоп","Stop"):Bi("Найти устройства","Find devices"));
  SetEnabled(networkScan,discoveryCancel!=null||HasFreshSample&&!previewOnly&&!watchBusy);
  var discovery=DiscoveryStatus();SetText(networkDiscovery,discovery);SetVisible(networkDiscovery,discovery.Length>0);
  SetVisible(networkSettings,discoveryPhase=="profile-failed");SetEnabled(networkSettings,!previewOnly);
  string prompt=watchPinned?Bi("Сообщим, когда устройство снова ответит","We’ll tell you when it replies again"):
   Bi("Записи Windows · ","Windows records · ")+now.Devices.Count+"   ·   "+now.At.ToString("HH:mm:ss")+"   ·   "+Bi("Список может включать отключённые устройства","Some devices may be offline");
  SetText(networkHint,paused?L("Замеры на паузе"):!HasFreshSample?Bi("Последний список Windows · ","Last Windows list · ")+now.At.ToString("HH:mm")+"\n"+Bi("Сейчас нет свежих данных.","No recent network data."):prompt);SetText(networkProfile,profileMessage??"");SetVisible(networkProfile,profileMessage!=null);
  var selected=now.Devices.FirstOrDefault(d=>d.Ip==watchIp&&d.Mac==watchMac);UpdateNetworkSelection(selected);
  var focused=Keyboard.FocusedElement as Button;var oldOffset=view==null?0:view.VerticalOffset;
  var active=new List<Button>();var older=new List<Button>();var retained=new HashSet<string>();
  int oldCount=0,displayed=0;
  var ordered=now.Devices.OrderByDescending(RecentlyReplied).ThenByDescending(IsFresh)
   .ThenByDescending(d=>firstSeen.ContainsKey(d.Mac)?firstSeen[d.Mac]:DateTime.MinValue)
   .ThenBy(d=>d.Ip,StringComparer.Ordinal).ThenBy(d=>d.Mac,StringComparer.Ordinal);
  foreach(var d in ordered){
   if(d==selected)continue;bool current=CurrentDevice(d);
   if(!current){oldCount++;if(!olderExpanded||oldCount>100)continue;}
   if(current&&displayed++>=100&&!IsFresh(d))continue;
   var key=NetworkRowKey(d);if(!retained.Add(key))continue;
   NetworkRow row;if(!networkRows.TryGetValue(key,out row)){row=MakeNetworkRow(d,key);networkRows[key]=row;}
   UpdateNetworkRow(row,d);(current?active:older).Add(row.Button);
  }
  var activeSet=new HashSet<Button>(active);var olderSet=new HashSet<Button>(older);
  bool changed=RemoveMissingNetworkRows(networkRowsPanel,activeSet)|RemoveMissingNetworkRows(networkOlderPanel,olderSet);
  changed|=PositionNetworkRows(networkRowsPanel,active);changed|=PositionNetworkRows(networkOlderPanel,older);
  foreach(var key in networkRows.Keys.Where(k=>!retained.Contains(k)).ToArray())networkRows.Remove(key);
  SetLabel(networkPast,(olderExpanded?"−  ":"+  ")+Bi("Видели раньше","Seen before")+" · "+oldCount);SetVisible(networkPast,oldCount>0);
  SetVisible(networkAll,olderExpanded&&oldCount>100);
  if(changed&&view!=null){if(focused!=null&&focused.IsEnabled&&(activeSet.Contains(focused)||olderSet.Contains(focused))&&!focused.IsKeyboardFocused)focused.Focus();view.ScrollToVerticalOffset(oldOffset);}
  return true;
 }
 static bool RemoveMissingNetworkRows(StackPanel panel,HashSet<Button> keep){
  bool changed=false;for(int i=panel.Children.Count-1;i>=0;i--)if(!keep.Contains((Button)panel.Children[i])){panel.Children.RemoveAt(i);changed=true;}return changed;
 }
 static bool PositionNetworkRows(StackPanel panel,List<Button> wanted){
  bool changed=false;for(int i=0;i<wanted.Count;i++){
   if(i<panel.Children.Count&&ReferenceEquals(panel.Children[i],wanted[i]))continue;
   int existing=panel.Children.IndexOf(wanted[i]);if(existing>=0)panel.Children.RemoveAt(existing);
   panel.Children.Insert(i,wanted[i]);changed=true;
  }return changed;
 }
 NetworkRow MakeNetworkRow(Device d,string key){
  var row=new NetworkRow();row.Button=QuietBtn("",()=>{
   var current=NetworkDevice(key);if(current==null||watchBusy)return;
   if(watchPinned){DeviceInfo(current);return;}SelectDevice(current);
  },null,true);
  row.Button.Tag="network-device-"+key;row.Name=T("",13,fg,true);row.Type=T("",12,sub);row.State=T("",12,sub,true);
  row.Kind=KindOf(d);row.Replied=RecentlyReplied(d);row.Content=Columns(new[]{-1.0,1,-1.0,-1},DeviceIcon(d,row.Replied?green:purple,17),Stack(row.Name,row.Type),row.State,T(" ›",15,sub));row.Button.Content=row.Content;
  row.Button.MouseEnter+=delegate{SetColor(row.Name,B(purple));};row.Button.MouseLeave+=delegate{SetColor(row.Name,B(fg));};
  row.Button.Padding=new Thickness(7,4,7,4);row.Button.Margin=M(0,0);row.Button.BorderThickness=new Thickness(0,0,0,1);row.Button.BorderBrush=B(edge);
  if(IsFresh(d)&&!labels.ContainsKey(d.Mac)&&firstSeen.ContainsKey(d.Mac)&&firstSeen[d.Mac]==now.At&&MotionEnabled)row.Button.Loaded+=delegate{FadeIn(row.Button);};
  return row;
 }
 void UpdateNetworkRow(NetworkRow row,Device d){
  var name=DeviceName(d);var type=DeviceTypeName(d);var state=DeviceState(d);bool reply=RecentlyReplied(d);var kind=KindOf(d);
  bool fresh=HasFreshSample&&IsFresh(d)&&!labels.ContainsKey(d.Mac)&&d.Ip!=now.Ip&&d.Ip!=now.Gateway;
  if(fresh)type=Bi("Новое устройство","New device")+" · "+type;
  SetColor(row.Type,B(fresh?green:sub));
  SetText(row.Name,name);SetText(row.Type,type);SetText(row.State,state);SetColor(row.State,B(reply?green:sub));
  if(row.Kind!=kind||row.Replied!=reply){row.Content.Children.RemoveAt(0);var icon=DeviceIcon(d,reply?green:purple,17);Grid.SetColumn(icon,0);row.Content.Children.Insert(0,icon);row.Kind=kind;row.Replied=reply;}
  var hint=d.Ip+" · "+IdentityHint(d)+(fresh?Bi(" · адрес мог измениться"," · address may have changed"):"");if(row.Hint!=hint){row.Hint=hint;row.Button.ToolTip=hint;}
  var accessible=name+" "+type+" "+state;if(row.Accessible!=accessible){row.Accessible=accessible;System.Windows.Automation.AutomationProperties.SetName(row.Button,accessible);}
  SetEnabled(row.Button,!watchBusy);
 }
 void UpdateNetworkSelection(Device selected){
  bool can=selected!=null&&(CanWatch(selected)||previewOnly);string key=selected==null?(watchPinned&&watchIp==null?"waiting":"none"):NetworkRowKey(selected)+"|"+watchPinned+"|"+can;
  if(networkSelectionKey!=key){
   networkSelectionKey=key;networkSelectionPanel.Children.Clear();networkCheck=networkPin=networkDetails=null;
   if(selected==null){if(watchPinned&&watchIp==null)networkSelectionPanel.Children.Add(Between(T(Bi("Ждём устройство","Waiting for device"),13,sub),Btn(Bi("Не следить","Stop monitoring"),()=>{ClearWatch();DrawView(true);})) );return;}
   networkCheck=PrimaryBtn(Bi("Проверить связь","Check connection"),()=>{CheckDevice();DrawView(true);},Bi("Один запрос ответа. Нет ответа не означает, что устройство отключено.","One echo request. No reply does not mean offline."));networkCheck.Tag="network-check";
   networkPin=QuietBtn(watchPinned?Bi("Не следить","Stop monitoring"):Bi("Следить за связью","Monitor replies"),()=>{watchPinned=!watchPinned;misses=0;wasResponding=watchDelay.HasValue;if(watchPinned)CheckDevice();DrawView(true);},Bi("Уведомление, когда устройство снова ответит. До смены сети или выхода.","Notify when the device replies again. Until network changes or Pinglo exits."));networkPin.Tag="network-pin";
   var selectedKey=NetworkRowKey(selected);networkDetails=QuietBtn(Bi("Подробнее","Details"),()=>{var d=NetworkDevice(selectedKey);if(d!=null)DeviceInfo(d);});networkDetails.Tag="network-details";
   var keys=can?Line(networkCheck,networkPin,networkDetails):Line(networkDetails);
   networkSelectedName=T("",14,fg,true);networkSelectedState=T("",12,sub);var details=Stack(networkSelectedName,networkSelectedState);
   var close=QuietBtn("×",()=>{ClearWatch();DrawView(true);},Bi("Скрыть","Collapse"));System.Windows.Automation.AutomationProperties.SetName(close,Bi("Скрыть выбранное устройство","Collapse selected device"));
   networkSelectionPanel.Children.Add(PanelBox(Stack(watchPinned?(UIElement)details:Between(details,close),keys),6));
  }
  if(selected==null)return;
  SetEnabled(networkCheck,HasFreshSample&&CanWatch(selected)&&!paused&&!watchBusy&&discoveryCancel==null&&DateTime.UtcNow>=watchNext);
  SetEnabled(networkPin,CanWatch(selected)&&((HasFreshSample&&discoveryCancel==null)||watchPinned));
  SetText(networkSelectedName,DeviceName(selected));var hint=IdentityHint(selected);if(!Equals(networkSelectedName.ToolTip,hint))networkSelectedName.ToolTip=hint;
  var reply=DeviceState(selected);var observation=DiscoveryObservation(selected);
  if(watchDelay.HasValue&&watchAt!=DateTime.MinValue&&(observation==null||watchAt>=observation.At))reply+=" · "+watchDelay.Value+" "+Locale.Ms;
  SetText(networkSelectedState,DeviceTypeName(selected)+" · "+reply);
 }
}
}
