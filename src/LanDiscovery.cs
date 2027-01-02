using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Pulse {
// User-initiated, one-shot discovery. No service detection, no public targets,
// no new privileges. IP addresses are never taken from editable text.
internal sealed class LanScope {
 internal const int MaximumTargets=252, Parallelism=12, WaveSpacingMs=500, TimeoutMs=750, DeadlineMs=25000;
 internal readonly string Local,Mask,Gateway,AdapterId,Id,Network;
 internal readonly int InterfaceIndex,Prefix;
 internal readonly IPAddress[] Targets;
 LanScope(string local,string mask,string gateway,string adapter,string id,int index,int prefix,uint network,IPAddress[] targets){
  Local=local;Mask=mask;Gateway=gateway;AdapterId=adapter;Id=id;InterfaceIndex=index;Prefix=prefix;
  Network=Address(network).ToString()+"/"+prefix;Targets=targets;
 }
 static bool TryIPv4(string s,out uint n){
  n=0;IPAddress ip;
  if(!IPAddress.TryParse(s,out ip)||ip.AddressFamily!=AddressFamily.InterNetwork||ip.ToString()!=s)return false;
  byte[] a=ip.GetAddressBytes();n=((uint)a[0]<<24)|((uint)a[1]<<16)|((uint)a[2]<<8)|a[3];return true;
 }
 static IPAddress Address(uint n){return new IPAddress(new[]{(byte)(n>>24),(byte)(n>>16),(byte)(n>>8),(byte)n});}
 static bool Private(uint n){return (n&0xff000000)==0x0a000000||(n&0xfff00000)==0xac100000||(n&0xffff0000)==0xc0a80000;}
 internal static LanScope Plan(string local,string mask,string gateway,string adapter,string id,int index){
  uint ip,bits,gw;
  if(string.IsNullOrEmpty(adapter)||string.IsNullOrEmpty(id)||index<=0||!TryIPv4(local,out ip)||!TryIPv4(mask,out bits)||!TryIPv4(gateway,out gw))return null;
  uint hosts=~bits;
  // Contiguous masks /24 through /30 only: never truncate a bigger network.
  if(hosts<3||hosts>255||(hosts&(hosts+1))!=0)return null;
  uint network=ip&bits,broadcast=network|hosts;
  if(!Private(network)||!Private(broadcast)||!Private(ip)||!Private(gw)||gw==ip||gw<=network||gw>=broadcast||ip<=network||ip>=broadcast)return null;
  var targets=new List<IPAddress>();int prefix=32;
  for(uint h=hosts;h!=0;h>>=1)prefix--;
  for(uint h=network+1;h<broadcast;h++)if(h!=ip&&h!=gw)targets.Add(Address(h));
  if(targets.Count>MaximumTargets)return null;
  return new LanScope(local,mask,gateway,adapter,id,index,prefix,network,targets.ToArray());
 }
 internal bool Matches(string local,string mask,string gateway,string adapter,string id){
  return Local==local&&Mask==mask&&Gateway==gateway&&AdapterId==adapter&&Id==id;
 }
}
internal sealed class LanObservation {
 internal readonly string Ip,Mac;
 internal readonly DateTime At;
 internal readonly bool Attempted,Replied;
 internal LanObservation(string ip,string mac,DateTime at,bool attempted,bool replied){
  Ip=ip;Mac=mac;At=at;Attempted=attempted;Replied=attempted&&replied;
 }
 internal bool Matches(string ip,string mac){
  return Attempted&&!string.IsNullOrEmpty(Mac)&&Mac!="—"&&Ip==ip&&string.Equals(Mac,mac,StringComparison.OrdinalIgnoreCase);
 }
}
internal static class LanDiscovery {
 // Injected probe is also used by offline tests; no probe is made after cancellation.
 internal static async Task<bool> Run(LanScope scope,Func<IPAddress,CancellationToken,Task<LanObservation>> probe,
  Func<CancellationToken,Task<bool>> authorizeWave,Action<LanObservation> observe,CancellationToken cancel){
  int index=0;
  while(index<scope.Targets.Length&&!cancel.IsCancellationRequested){
   // Re-check the OS scope before starting each paced wave. Even instantaneous
   // replies cannot accelerate the starts of the next wave.
   if(!await authorizeWave(cancel)||cancel.IsCancellationRequested)return false;
   var started=Stopwatch.StartNew();
   var pending=new List<Task<LanObservation>>();
   while(!cancel.IsCancellationRequested&&index<scope.Targets.Length&&pending.Count<LanScope.Parallelism)
    pending.Add(probe(scope.Targets[index++],cancel));
   while(pending.Count>0){
    var completed=await Task.WhenAny(pending);
    pending.Remove(completed);
    try{
     var result=await completed;
     if(!cancel.IsCancellationRequested&&result!=null)observe(result);
    }catch(OperationCanceledException){}
   }
   if(cancel.IsCancellationRequested)return false;
   if(index<scope.Targets.Length){
    int remaining=Math.Max(0,LanScope.WaveSpacingMs-(int)started.ElapsedMilliseconds);
    if(remaining>0)try{await Task.Delay(remaining,cancel);}catch(OperationCanceledException){return false;}
   }
  }
  return !cancel.IsCancellationRequested&&index==scope.Targets.Length;
 }
 internal static async Task<LanObservation> Probe(LanScope scope,IPAddress target,CancellationToken cancel){
  string ip=target.ToString();bool attempted=false,replied=false;
  try{
   if(cancel.IsCancellationRequested||!scope.Targets.Contains(target)||!Network.LanRouteMatches(target,scope))
    return new LanObservation(ip,null,DateTime.Now,false,false);
   cancel.ThrowIfCancellationRequested();
   // Normal Windows ICMP Echo API, one request per target. The OS may learn new MACs.
   using(var ping=new Ping()){
    var reply=await ping.SendPingAsync(target,LanScope.TimeoutMs).ConfigureAwait(false);
    replied=reply.Status==IPStatus.Success&&target.Equals(reply.Address);
    attempted=Network.MeasuredReply(reply.Status)&&(reply.Status!=IPStatus.Success||replied);
   }
  }catch(OperationCanceledException){return null;}
  catch(Exception){attempted=false;}
  if(cancel.IsCancellationRequested)return null;
  if(!Network.LanRouteMatches(target,scope))return new LanObservation(ip,null,DateTime.Now,false,false);
  // MAC association is taken from the OS at check time; do not attach address-only
  // observations to device identities (the address could be reassigned).
  string mac=attempted?Network.LanMac(target,scope.InterfaceIndex):null;
  return new LanObservation(ip,mac,DateTime.Now,attempted,replied);
 }
}
internal static partial class Network {
 internal static bool LanInterfaceMatches(LanScope scope){
  try{
   var nic=NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n=>n.Id==scope.AdapterId);
   if(nic==null||nic.OperationalStatus!=OperationalStatus.Up||
    !(nic.NetworkInterfaceType==NetworkInterfaceType.Wireless80211||nic.NetworkInterfaceType==NetworkInterfaceType.Ethernet||nic.NetworkInterfaceType==NetworkInterfaceType.GigabitEthernet))return false;
   var properties=nic.GetIPProperties();
   return properties.GetIPv4Properties().Index==scope.InterfaceIndex&&
    properties.UnicastAddresses.Any(u=>u.Address.AddressFamily==AddressFamily.InterNetwork&&u.Address.ToString()==scope.Local&&u.IPv4Mask!=null&&u.IPv4Mask.ToString()==scope.Mask)&&
    properties.GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetwork&&g.Address.ToString()==scope.Gateway);
  }catch{return false;}
 }
 [StructLayout(LayoutKind.Sequential)]
 struct LanForwardRow {
  internal uint Destination,Mask,Policy,NextHop,IfIndex,Type,Protocol,Age,NextHopAS,Metric1,Metric2,Metric3,Metric4,Metric5;
 }
 [DllImport("iphlpapi.dll")] static extern uint GetBestRoute(uint destination,uint source,out LanForwardRow route);
 // MIB_IPFORWARDROW: type 3 means DIRECT and a non-remote next hop is 0.0.0.0.
 // Check actual route, not merely that the outgoing interface matches.
 // https://learn.microsoft.com/windows/win32/api/ipmib/ns-ipmib-mib_ipforwardrow
 internal static bool LanRouteIsDirect(uint target,uint expectedIndex,uint destination,uint mask,uint nextHop,uint ifIndex,uint type){
  return expectedIndex!=0&&expectedIndex==ifIndex&&type==3&&nextHop==0&&mask!=0&&(target&mask)==(destination&mask);
 }
 static bool LanRouteIsDirect(uint target,uint expectedIndex,LanForwardRow route){
  return LanRouteIsDirect(target,expectedIndex,route.Destination,route.Mask,route.NextHop,route.IfIndex,route.Type);
 }
 internal static bool LanRouteMatches(IPAddress target,LanScope scope){
  return scope!=null&&LanRouteMatches(target,IPAddress.Parse(scope.Local),scope.InterfaceIndex);
 }
 static bool LanRouteMatches(IPAddress target,IPAddress sourceAddress,int interfaceIndex){
  try{
   if(interfaceIndex<=0)return false;
   int best;byte[] b=target.GetAddressBytes(),source=sourceAddress.GetAddressBytes();
   if(b.Length!=4||source.Length!=4)return false;
   uint address=BitConverter.ToUInt32(b,0),local=BitConverter.ToUInt32(source,0),index=(uint)interfaceIndex;
   LanForwardRow standard,preferred;
   return GetBestInterface(address,out best)==0&&best==interfaceIndex&&
    GetBestRoute(address,0,out standard)==0&&LanRouteIsDirect(address,index,standard)&&
    GetBestRoute(address,local,out preferred)==0&&LanRouteIsDirect(address,index,preferred);
  }catch{return false;}
 }
 internal static bool DeviceProbeMeasured(IPStatus status,bool replyMatches,bool routeMatches,long started,DateTime at,long finished,DateTime finishedAt){return replyMatches&&routeMatches&&MeasuredReply(status)&&ProbeStillTimely(started,at,finished,finishedAt);}
 internal static bool DeviceRouteMatches(Sample sample,IPAddress target){
  try{if(sample==null||sample.Nic==null)return false;int index=sample.Nic.GetIPProperties().GetIPv4Properties().Index;
   return AdapterStillMatches(sample,index)&&LanRouteMatches(target,IPAddress.Parse(sample.Ip),index);
  }catch{return false;}
 }
 internal static bool DeviceMacMatches(Sample sample,IPAddress target,string expected){
  if(string.IsNullOrEmpty(expected)||expected=="—")return true;
  try{return string.Equals(expected,LanMac(target,sample.Nic.GetIPProperties().GetIPv4Properties().Index),StringComparison.OrdinalIgnoreCase);}catch{return false;}
 }
 internal static string LanMac(IPAddress target,int index){
  IntPtr table;
  try{
   if(GetIpNetTable2(2,out table)!=0)return null;
   try{
    byte[] address=target.GetAddressBytes();if(address.Length!=4)return null;
    int count=Marshal.ReadInt32(table);uint value=BitConverter.ToUInt32(address,0);
    for(int i=0;i<count;i++){
     var row=IntPtr.Add(table,8+i*88);
     if(Marshal.ReadInt32(row,28)!=index||Marshal.ReadInt32(row,72)!=6||
      (uint)Marshal.ReadInt32(row,4)!=value||Marshal.ReadInt32(row,76)<2)continue;
     var bytes=new byte[6];Marshal.Copy(IntPtr.Add(row,40),bytes,0,6);
     if((bytes[0]&1)!=0||bytes.All(v=>v==0))return null;
     return Mac(bytes);
    }
    return null;
   }finally{FreeMibTable(table);}
  }catch{return null;}
 }
}
internal partial class MainWindow {
 readonly Dictionary<string,LanObservation> lanObservations=new Dictionary<string,LanObservation>();
 LanScope discoveryScope;
 CancellationTokenSource discoveryCancel;
 string discoveryPhase="";
 int discoveryDone,discoveryChecked,discoveryReplies,discoverySkipped;
 DateTime discoveryDraw,discoveryEnd;

 LanScope PlanDiscovery(Sample sample){
  try{
   if(sample==null||sample.Nic==null||sample.Nic.OperationalStatus!=OperationalStatus.Up)return null;
   int index=sample.Nic.GetIPProperties().GetIPv4Properties().Index;
   return LanScope.Plan(sample.Ip,sample.Mask,sample.Gateway,sample.AdapterId,sample.Id,index);
  }catch{return null;}
 }
 bool DiscoveryScopeCurrent(LanScope scope){
  return scope!=null&&now!=null&&scope.Matches(now.Ip,now.Mask,now.Gateway,now.AdapterId,now.Id);
 }
 async Task<bool> VerifyDiscoveryScope(LanScope scope,CancellationToken cancel){
  if(cancel.IsCancellationRequested||!HasFreshSample||!DiscoveryScopeCurrent(scope)||paused||exiting||page!=9||!IsVisible||WindowState==WindowState.Minimized)return false;
  var verify=Task.Run(()=>Network.LanInterfaceMatches(scope)&&ProfileCategory(scope.InterfaceIndex)==1);
  var completed=await Task.WhenAny(verify,Task.Delay(2000,cancel));
  return completed==verify&&!cancel.IsCancellationRequested&&await verify&&HasFreshSample&&DiscoveryScopeCurrent(scope)&&!paused&&!exiting&&page==9&&IsVisible&&WindowState!=WindowState.Minimized;
 }
 void CancelDiscovery(){
  if(discoveryCancel!=null)discoveryCancel.Cancel();
 }
 void TrackDiscovery(){
  if(discoveryScope!=null&&!DiscoveryScopeCurrent(discoveryScope)){
   CancelDiscovery();lanObservations.Clear();discoveryScope=null;
   discoveryPhase="changed";discoveryEnd=DateTime.MinValue;
  }
  if(discoveryCancel!=null&&(paused||exiting||page!=9||!IsVisible||WindowState==WindowState.Minimized))CancelDiscovery();
 }
 LanObservation DiscoveryObservation(Device d){
  LanObservation found;
  return DiscoveryScopeCurrent(discoveryScope)&&lanObservations.TryGetValue(d.Ip,out found)&&found.Matches(d.Ip,d.Mac)?found:null;
 }
 bool RecentlyReplied(Device d){
  if(!HasFreshSample)return false;
  var found=DiscoveryObservation(d);
  if(d.Ip==watchIp&&d.Mac==watchMac&&watchAt!=DateTime.MinValue&&(found==null||watchAt>=found.At))
   return watchMeasured&&watchDelay.HasValue&&(DateTime.Now-watchAt).TotalSeconds>=0&&(DateTime.Now-watchAt).TotalSeconds<=180;
  return found!=null&&found.Replied&&(DateTime.Now-found.At).TotalSeconds>=0&&(DateTime.Now-found.At).TotalSeconds<=180;
 }
 string LanCheckedText(bool replied,DateTime at){
  return (replied?Bi("Ответил","Replied"):Bi("Нет ответа","No reply"))+" · "+at.ToString(at.Date==DateTime.Today?"HH:mm":"dd.MM HH:mm");
 }
 string DeviceTypeName(Device d){
  if(now!=null&&d.Ip==now.Ip)return Bi("Компьютер","Computer");
  if(now!=null&&d.Ip==now.Gateway)return Bi("Роутер","Router");
  string named=LikelyType(d);
  if(!string.IsNullOrEmpty(named))return named;
  if(labels.ContainsKey(d.Mac)){
   switch(KindOf(d)){
    case DeviceKind.Phone:return Bi("Телефон · по имени","Phone · by name");
    case DeviceKind.TV:return Bi("ТВ · по имени","TV · by name");
    case DeviceKind.Printer:return Bi("Принтер · по имени","Printer · by name");
    case DeviceKind.Camera:return Bi("Камера · по имени","Camera · by name");
    case DeviceKind.Computer:return Bi("Компьютер · по имени","Computer · by name");
   }
  }
  return Bi("Тип не определён","Type not identified");
 }
 void DiscoveryRedraw(bool force=false){
  if(exiting||page!=9||!IsVisible||WindowState==WindowState.Minimized)return;
  if(!force&&(DateTime.UtcNow<discoveryDraw||Mouse.LeftButton==MouseButtonState.Pressed||Mouse.Captured is ContextMenu))return;
  discoveryDraw=DateTime.UtcNow.AddMilliseconds(450);
  DrawView(true);
 }
 async void StartDiscovery(){
  if(previewOnly||!HasFreshSample||exiting||discoveryCancel!=null||watchBusy)return;
  var sample=now;var scope=PlanDiscovery(sample);
  if(scope==null||Math.Abs((DateTime.Now-sample.At).TotalSeconds)>10){
   MessageBox.Show(this,Bi("Для поиска нужно актуальное домашнее IPv4-подключение до 254 адресов. Более крупные и внешние сети не проверяются.","Discovery requires a recent home IPv4 connection with up to 254 addresses. Larger or public networks are not checked."),"Pinglo");return;
  }
  if(scope.Targets.Length==0){MessageBox.Show(this,Bi("В подсети нет адресов кроме этого ПК и роутера.","The subnet has no addresses beyond this PC and the router."),"Pinglo");return;}
  var question=Bi("Проверить свою сеть ","Check your own network ")+scope.Network+"?\n"+
   Bi("Один запрос ответа каждому адресу. Без портов, паролей и содержимого. ПК и роутер уже видны в списке. Запускай только там, где есть разрешение.","One echo request per address; no ports, passwords or content. Your PC and router are already listed. Only run where authorized.");
  if(MessageBox.Show(this,question,Bi("Найти устройства","Find devices"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  if(!DiscoveryScopeCurrent(scope)||paused||exiting||watchBusy||page!=9||!IsVisible||WindowState==WindowState.Minimized||Math.Abs((DateTime.Now-now.At).TotalSeconds)>10)return;
  var source=new CancellationTokenSource();
  discoveryCancel=source;discoveryScope=scope;lanObservations.Clear();
  discoveryDone=discoveryChecked=discoveryReplies=discoverySkipped=0;
  discoveryPhase="profile";discoveryEnd=DateTime.MinValue;
  int networkChanged=0;
  NetworkAddressChangedEventHandler changed=(o,e)=>{Interlocked.Exchange(ref networkChanged,1);try{source.Cancel();}catch(ObjectDisposedException){}};
  DependencyPropertyChangedEventHandler visibility=(o,e)=>{if(!IsVisible)CancelDiscovery();};
  EventHandler state=(o,e)=>{if(WindowState==WindowState.Minimized)CancelDiscovery();};
  EventHandler closed=(o,e)=>CancelDiscovery();
  bool subscribed=false;
  try{
   NetworkChange.NetworkAddressChanged+=changed;subscribed=true;
   IsVisibleChanged+=visibility;StateChanged+=state;Closed+=closed;
   source.CancelAfter(LanScope.DeadlineMs);
   DiscoveryRedraw(true);
   if(!await VerifyDiscoveryScope(scope,source.Token)){
    discoveryPhase=source.IsCancellationRequested?"cancel":"profile-failed";return;
   }
   discoveryPhase="scan";DiscoveryRedraw(true);
   bool authorized=true;
   bool complete=await LanDiscovery.Run(scope,(target,cancel)=>Task.Run(()=>LanDiscovery.Probe(scope,target,cancel)),
    async cancel=>{authorized=await VerifyDiscoveryScope(scope,cancel);return authorized;},result=>{
    if(source.IsCancellationRequested||!DiscoveryScopeCurrent(scope)||paused||exiting)return;
    discoveryDone++;
    if(result.Attempted){discoveryChecked++;if(result.Replied)discoveryReplies++;}
    else discoverySkipped++;
    if(result.Attempted&&!string.IsNullOrEmpty(result.Mac))lanObservations[result.Ip]=result;
    DiscoveryRedraw();
   },source.Token);
   if(!authorized&&!source.IsCancellationRequested){
    lanObservations.Clear();discoveryScope=null;discoveryPhase="changed";
   }else discoveryPhase=complete?"done":"cancel";
  }catch{discoveryPhase="error";}
  finally{
   if(subscribed)NetworkChange.NetworkAddressChanged-=changed;IsVisibleChanged-=visibility;StateChanged-=state;Closed-=closed;
   if(discoveryCancel==source)discoveryCancel=null;
   source.Dispose();
   if(Interlocked.CompareExchange(ref networkChanged,0,0)!=0||!DiscoveryScopeCurrent(scope)){lanObservations.Clear();discoveryScope=null;discoveryPhase="changed";discoveryEnd=DateTime.MinValue;}
   else{discoveryEnd=DateTime.Now;}
   DiscoveryRedraw(true);
   if(!exiting&&!paused&&DiscoveryScopeCurrent(scope))SampleNow();
  }
 }
 string DiscoveryStatus(){
  if(discoveryPhase=="changed")return Bi("Сеть изменилась. Старые проверки скрыты.","Network changed. Previous checks hidden.");
  if(discoveryPhase=="profile")return Bi("Проверяю домашнее подключение…","Checking the home connection…");
  if(discoveryPhase=="scan"&&discoveryScope!=null)return Bi("Проверяю адреса: ","Checking addresses: ")+discoveryDone+"/"+discoveryScope.Targets.Length+" · "+Bi("ответили ","replied ")+discoveryReplies;
  if(discoveryPhase=="profile-failed")return Bi("Поиск не запущен: Windows не подтвердила частную сеть. Только для своей домашней сети выберите профиль «Частная» в настройках Windows, затем повторите поиск.","Discovery not started: Windows did not confirm a private network. Only on your own trusted home network, select Private in Windows settings, then try again.");
  if(discoveryPhase=="error")return Bi("Поиск не завершён. Попробуй обновить.","Discovery did not finish. Try refreshing.");
  if(discoveryPhase=="done"||discoveryPhase=="cancel"){
   string text=discoveryPhase=="done"?Bi("Проверка","Checked"):Bi("Поиск остановлен","Discovery stopped");
   text+=" · "+discoveryEnd.ToString("HH:mm")+" · "+Bi("Ответили ","Replied ")+discoveryReplies+"/"+discoveryChecked;
   if(discoverySkipped>0)text+=" · "+Bi("пропущено ","skipped ")+discoverySkipped;
   return text;
  }
  return "";
 }
}
}
