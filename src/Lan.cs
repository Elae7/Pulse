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
  return d.Ip==now.Ip||d.Ip==now.Gateway||d.Recent||IsFresh(d)||(watchPinned&&watchMac==d.Mac);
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
  widgetOptions.Lan=true;Persist();
  if(mini==null||!mini.IsVisible)ToggleMini();
  else{RefreshMini();PositionMini();mini.Activate();}
 }
 TextBlock Mono(string value,int size,string color){
  var t=T(value,size,color,true);t.FontFamily=new FontFamily("Consolas");return t;
 }
 StackPanel LanBody(){
  lanCount=Mono("",14,green);
  lanFilter=MiniButton("",()=>{onlyNew=!onlyNew;lanOffset=0;RefreshMini();},"Показать только новые записи с начала сеанса");
  lanFilter.Padding=new Thickness(7,3,7,3);
  var fold=MiniButton("−",()=>FoldLan(true),"Свернуть в одну строку");
  fold.Padding=new Thickness(8,3,8,3);
  var panel=Stack(Between(lanCount,Line(lanFilter,fold)));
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
  panel.Children.Add(rows);
  lanBack=MiniButton("‹",()=>{lanOffset=Math.Max(0,lanOffset-3);RefreshMini();},"Предыдущие записи");
  lanNext=MiniButton("›",()=>{lanOffset+=3;RefreshMini();},"Следующие записи");
  lanPage=Mono("",12,sub);lanPage.Margin=new Thickness(6,0,1,0);
  var all=MiniButton("Все ↗",()=>{Restore();Navigate(1);},"Открыть список устройств");
  all.Padding=lanBack.Padding=lanNext.Padding=new Thickness(8,2,8,2);
  panel.Children.Add(Between(Line(all,lanBack,lanPage,lanNext),Mono("Впервые ↓",11,sub)));
  return panel;
 }
 void RefreshLan(){
  var list=now==null?new List<Device>():OrderedDevices().ToList();
  int added=list.Count(IsFresh);
  lanCount.Text=now==null?L("НЕТ СЕТИ"):L(paused?"ПАУЗА":"КЭШ")+" / "+list.Count.ToString("D2");
  lanCount.ToolTip=L("Записи Windows без ПК и шлюза. Наличие записи не означает, что устройство онлайн.");
  string neon=light?"#006944":"#5EFFBB";
  string latest=list.Count==0?"—":list[0].Ip;
  compactBar.Content=Line(Mono(paused?"Ⅱ ": "LAN ",13,neon),Mono(list.Count.ToString("D2")+"   ",13,fg),Mono("+"+added+"   ",13,neon),Mono(latest,12,purple),Mono("   ▾",13,sub));
  lanFilter.Content=onlyNew?L("Все записи"):L("Новые  +")+added;
  lanFilter.IsEnabled=onlyNew||added>0;
  if(onlyNew)list=list.Where(IsFresh).ToList();
  if(lanOffset>=list.Count)lanOffset=Math.Max(0,(list.Count-1)/3*3);
  lanEmpty.Visibility=list.Count==0?Visibility.Visible:Visibility.Collapsed;
  lanEmpty.Text=L(now==null?"Жду подключения…":onlyNew?"Новых записей в кэше нет.":"В кэше Windows пока нет других записей.");
  for(int n=0;n<3;n++){
   var row=lanRows[n];var d=list.ElementAtOrDefault(n+lanOffset);
   row.Visibility=d==null?Visibility.Hidden:Visibility.Visible;
   row.Tag=d;if(d==null)continue;
   DateTime seen;var time=firstSeen.TryGetValue(d.Mac,out seen)?seen.ToString("HH:mm:ss"):"—";
   string name=DeviceName(d);
   if(name=="Без имени")name=d.Mac.Substring(Math.Max(0,d.Mac.Length-5));
   var fresh=IsFresh(d);
   var host=T(name,12,fg,true);host.Margin=new Thickness(0,0,5,0);
   row.Content=Columns(new[]{.17,1.04,1.76,1.03},Mono(fresh?"+":"·",14,fresh?neon:sub),host,Mono(d.Ip,11,purple),Mono(time,11,sub));
   row.ToolTip=DeviceName(d)+"  ·  "+d.Mac+"\n"+L("Впервые в этом сеансе: ")+time;
   System.Windows.Automation.AutomationProperties.SetName(row,DeviceName(d)+" "+d.Ip+" "+time);
  }
  lanBack.IsEnabled=lanOffset>0;lanNext.IsEnabled=lanOffset+3<list.Count;
  lanPage.Text=(list.Count==0?0:lanOffset/3+1)+"/"+((list.Count+2)/3);
 }
}
}
