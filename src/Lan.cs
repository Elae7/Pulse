using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Pulse {
internal partial class MainWindow {

 Button compactBar;
 Button lanNext,lanBack,lanFilter;
 void FoldLan(bool compact){
  widgetOptions.Compact=compact;RefreshMini();
  if(mini!=null&&mini.IsVisible){PositionMini();if(compact)FadeIn(compactBar);else FadeIn(lanPanel);}
  Persist();
 }
 TextBlock lanCount,lanPage,lanEmpty;
 StackPanel lanPanel;
 readonly Button[] lanRows=new Button[3];
 int lanOffset;
 bool onlyNew;
 DateTime? initialCache;
 string cacheNetwork;

 static IEnumerable<Device> Neighbours(Sample s){
  return s.Devices.Where(d=>d.Ip!=s.Ip&&d.Ip!=s.Gateway&&d.Mac!="—"&&!String.IsNullOrEmpty(d.Mac))
   .GroupBy(d=>d.Mac).Select(g=>g.FirstOrDefault(d=>d.Recent)??g.First());
 }
 readonly HashSet<string> pendingDevices=new HashSet<string>();
 IEnumerable<Device> OrderedDevices(){
  return Neighbours(now).OrderByDescending(IsFresh).ThenByDescending(d=>d.Recent)
   .ThenByDescending(d=>firstSeen.ContainsKey(d.Mac)?firstSeen[d.Mac]:DateTime.MinValue).ThenBy(d=>d.Ip);
 }
 bool CurrentDevice(Device d){
  return d.Ip==now.Ip||d.Ip==now.Gateway||RecentlyReplied(d)||d.Recent||IsFresh(d)||(watchPinned&&watchMac==d.Mac);
 }
 void TrackCache(Sample s){
  if(!initialCache.HasValue||cacheNetwork!=s.Id){
   pendingDevices.Clear();firstSeen.Clear();initialCache=s.At;cacheNetwork=s.Id;lanOffset=0;onlyNew=false;
  }
  string key=string.IsNullOrEmpty(s.Ssid)?null:WifiKey(s)+"-devices";
  string stored=null;
  bool familiar=key!=null&&labels.TryGetValue(key,out stored);
  HashSet<string> known=null;
  bool changed=false;
  bool added=false;
  foreach(var d in Neighbours(s)){
   if(firstSeen.ContainsKey(d.Mac))continue;
   if(known==null)known=new HashSet<string>((stored??"").Split(',').Where(x=>x.Length>0));
   bool seen=known.Contains(d.Mac);
   if(familiar&&!seen&&s.At==initialCache.Value&&!d.Recent){pendingDevices.Add(d.Mac);continue;}
   if(pendingDevices.Contains(d.Mac)&&!d.Recent)continue;
   pendingDevices.Remove(d.Mac);
   firstSeen[d.Mac]=seen?initialCache.Value:s.At;
   if(familiar&&!seen&&s.At==initialCache.Value)firstSeen[d.Mac]=s.At.AddTicks(1);
   if(firstSeen[d.Mac]>initialCache.Value)added=true;
   if(!seen&&known.Count<256){known.Add(d.Mac);changed=true;}
  }
  if(added){lanOffset=0;mapPage=0;}
  if(key!=null&&(changed||!familiar)){
   labels[key]=known==null?"":string.Join(",",known);
   Persist();
  }
 }
 bool IsFresh(Device d){
  DateTime seen;
  return initialCache.HasValue&&firstSeen.TryGetValue(d.Mac,out seen)&&seen>initialCache.Value&&now!=null&&
   (now.At-seen).TotalSeconds<(d.Recent?600:60);
 }
 void OpenLan(){
  widgetOptions.Lan=true;SyncRates();Persist();
  if(mini==null||!mini.IsVisible)ToggleMini();
  else{RefreshMini();PositionMini();mini.Activate();}
 }
 TextBlock Mono(string value,int size,string color){
  var t=T(value,size,color,true);t.FontFamily=new FontFamily("Consolas");return t;
 }
 StackPanel LanBody(){
  lanCount=Mono("",12,green);
  lanFilter=MiniButton("",()=>{onlyNew=!onlyNew;lanOffset=0;RefreshMini();},"Показать только новые записи с начала сеанса");
  var fold=MiniButton("−",()=>FoldLan(true),"Свернуть в одну строку");
  var panel=Stack();
  lanEmpty=T("",13,sub);lanEmpty.TextWrapping=TextWrapping.Wrap;lanEmpty.Margin=M(10);
  var rows=Stack(lanEmpty);rows.Height=69;rows.Margin=M(1);
  for(int n=0;n<3;n++){
   int slot=n;
   var row=Btn("",()=>{
    var device=lanRows[slot].Tag as Device;
    if(device==null||now==null)return;
    Restore();DeviceInfo(device);RefreshMini();
   },false,null,true);
   row.Padding=new Thickness(5,2,5,2);row.Margin=M(1);row.Height=21;
   lanRows[n]=row;rows.Children.Add(row);
  }

  lanBack=MiniButton("‹",()=>{lanOffset=Math.Max(0,lanOffset-3);RefreshMini();},"Предыдущие записи");
  lanNext=MiniButton("›",()=>{lanOffset+=3;RefreshMini();},"Следующие записи");
  lanPage=Mono("",12,sub);lanPage.Margin=new Thickness(6,0,1,0);
  var all=MiniButton("Все ↗",()=>{Restore();Navigate(1);},"Открыть список устройств");
  lanPage.ToolTip=Bi("Страница · сначала новые устройства","Page · newest devices first");
  foreach(var key in new[]{all,lanBack,lanNext,fold,lanFilter}){
   key.Margin=new Thickness(3,0,0,0);key.Padding=new Thickness(4,0,4,0);
   key.FontSize=12;key.Height=26;key.MinWidth=25;
  }
  var header=Between(lanCount,Line(lanFilter,all,lanBack,lanPage,lanNext,fold));
  header.Margin=M(0,5);
  panel.Children.Add(header);
  panel.Children.Add(rows);
  return panel;
 }
 void RefreshLan(){
  bool freshCache=HasFreshSample;
  var list=freshCache?OrderedDevices().ToList():new List<Device>();
  int added=list.Count(IsFresh);
  SetText(lanCount,paused?L("ПАУЗА"):!freshCache?"—":L("КЭШ")+" / "+list.Count.ToString("D2"));
  lanCount.ToolTip=L("Записи Windows без ПК и шлюза. Наличие записи не означает, что устройство онлайн.");
  string neon=light?"#006944":"#5EFFBB";
  if(widgetOptions.Compact){
   string latest=list.Count==0?"—":list[0].Ip;
   string count=freshCache?list.Count.ToString("D2"):"—";
   string key=paused+"|"+count+"|"+added+"|"+latest;
   if(compactBar.Uid!=key){
    compactBar.Uid=key;
    compactBar.Content=Line(Mono(paused?"Ⅱ ": "LAN ",13,neon),Mono(count+"   ",13,fg),Mono("+"+added+"   ",13,neon),Mono(latest,12,purple),Mono("   ▾",13,sub));
   }
   return;
  }
  lanFilter.Content=onlyNew?Bi("Сброс","Reset"):Bi("Новые +","New +")+added;
  lanFilter.ToolTip=onlyNew?Bi("Показать все записи","Show all entries"):Bi("Только новые записи","Only new entries");
  System.Windows.Automation.AutomationProperties.SetName(lanFilter,(string)lanFilter.ToolTip);
  lanFilter.IsEnabled=onlyNew||added>0;
  if(onlyNew)list=list.Where(IsFresh).ToList();
  if(lanOffset>=list.Count)lanOffset=Math.Max(0,(list.Count-1)/3*3);
  lanEmpty.Visibility=list.Count==0?Visibility.Visible:Visibility.Collapsed;
  lanEmpty.Text=paused?L("Замеры на паузе"):!freshCache?Bi("Жду свежих данных…","Waiting for fresh data…"):L(onlyNew?"Новых записей в кэше нет.":"В кэше Windows пока нет других записей.");
  for(int n=0;n<3;n++){
   var row=lanRows[n];var d=list.ElementAtOrDefault(n+lanOffset);
   row.Visibility=d==null?Visibility.Hidden:Visibility.Visible;
   if(d==null){row.Tag=null;continue;}
   DateTime seen;var time=firstSeen.TryGetValue(d.Mac,out seen)?seen.ToString("HH:mm:ss"):"—";
   string name=DeviceName(d);
   if(name==Bi("Устройство · ","Device · ")+d.Ip)name=Bi("Устройство","Device");
   var fresh=IsFresh(d);
   string key=d.Ip+"|"+d.Mac+"|"+name+"|"+time+"|"+fresh+"|"+fg+"|"+Locale.English;
   row.Tag=d;
   if(row.Uid==key)continue;
   row.Uid=key;
   var host=T(name,12,fg,true);host.Margin=new Thickness(0,0,5,0);
   row.Content=Columns(new[]{.18,1.42,1.48,.92},Mono(fresh?"+":"·",14,fresh?neon:sub),host,Mono(d.Ip,11,purple),Mono(time,11,sub));
   row.ToolTip=DeviceName(d)+"  ·  "+d.Ip+"  ·  "+d.Mac+"\n"+L("Впервые в этом сеансе: ")+time;
   System.Windows.Automation.AutomationProperties.SetName(row,DeviceName(d)+" "+d.Ip+" "+time);
  }
  lanBack.IsEnabled=lanOffset>0;lanNext.IsEnabled=lanOffset+3<list.Count;
  lanPage.Text=(list.Count==0?0:lanOffset/3+1)+"/"+((list.Count+2)/3);
 }
}
}
