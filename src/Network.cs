using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;

namespace Pulse {
internal class Device {
 public string Ip,Name,Status;
 public bool Cached,Recent;
 string mac;
 public string Mac{get{return mac;}set{mac=value;Identity=DeviceIdentity.Lookup(value);}}
 internal DeviceIdentity Identity{get;private set;}
 public Device(string ip,string mac,string name,string status,bool cached=false){Ip=ip;Mac=mac;Name=name;Status=status;Cached=cached;}
}
internal class Sample {
 public long CounterTick;
 public int AlertThreshold=100;
 public DateTime At=DateTime.Now;
 public NetworkInterface Nic;
 public string AdapterId,Ssid,Bssid;
 public int Auth,Cipher,MHz,Channel;
 public string Tunnel="",PrivacyDns="";
 public string Ip,Gateway,Mask,Adapter,Dns,Id,Mac;
 public bool Wifi,Probe;
 public long Rx,Tx,Link;
 public double Down=double.NaN,Up=double.NaN,Ping=double.NaN,Signal=double.NaN;
 public List<Device> Devices=new List<Device>();
 // Keep only numeric history. Adapter objects and ARP rows belong to the current reading.
 public Sample Measurement(){
  return new Sample{At=At,CounterTick=CounterTick,AlertThreshold=AlertThreshold,Id=Id,Wifi=Wifi,Probe=Probe,Down=Down,Up=Up,Ping=Ping,Signal=Signal,Link=Link};
 }
 public void Rates(Sample old){
  Down=Up=double.NaN;
  if(old==null||!MeasurementTiming.Continuous(old,this))return;
  double dt=MeasurementTiming.Seconds(old.CounterTick,old.At,CounterTick,At);
  if(Rx>=0&&old.Rx>=0&&Rx>=old.Rx)Down=(Rx-old.Rx)*8e-6/dt;
  if(Tx>=0&&old.Tx>=0&&Tx>=old.Tx)Up=(Tx-old.Tx)*8e-6/dt;
 }
}
internal static partial class Network {
 [DllImport("iphlpapi.dll")] static extern int GetIpNetTable2(ushort family,out IntPtr table);
 [DllImport("iphlpapi.dll")] static extern void FreeMibTable(IntPtr table);
 [DllImport("iphlpapi.dll")] static extern int GetBestInterface(uint address,out int index);
 [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(uint ver,IntPtr unused,out uint actual,out IntPtr handle);
 [DllImport("wlanapi.dll")] static extern int WlanQueryInterface(IntPtr handle,ref Guid id,int opcode,IntPtr unused,out int size,out IntPtr data,IntPtr type);
 [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr data);
 [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr handle,IntPtr unused);
 static double Signal(string adapter,Sample s){
  IntPtr handle=IntPtr.Zero,ptr=IntPtr.Zero;
  double quality=double.NaN;
  try{
   Guid id=new Guid(adapter);uint ver;int size;
   if(WlanOpenHandle(2,IntPtr.Zero,out ver,out handle)==0&&WlanQueryInterface(handle,ref id,7,IntPtr.Zero,out size,out ptr,IntPtr.Zero)==0){
    // Channel and frequency are optional. A failed lookup must not discard the measured signal.
    quality=ConnectedSignal(ptr,size);
    if(ptr!=IntPtr.Zero)RadioInfo(s,handle,ref id,ptr,size);
   }
  }catch(Exception){}finally{if(ptr!=IntPtr.Zero)WlanFreeMemory(ptr);if(handle!=IntPtr.Zero)WlanCloseHandle(handle,IntPtr.Zero);}
  return quality;
 }
 static string Mac(byte[] bytes){return BitConverter.ToString(bytes).Replace('-',':');}
 static List<Device> Neighbors(int index,Sample s) {
  var rows=new List<Device>();
  IntPtr table;
  if(GetIpNetTable2(2,out table)!=0)return rows;
  try{
   // MIB_IPNET_TABLE2: aligned count followed by 88-byte MIB_IPNET_ROW2 entries.
   int count=Marshal.ReadInt32(table);
   for(int i=0;i<count;i++){
    var row=IntPtr.Add(table,8+i*88);
    if(Marshal.ReadInt32(row,28)!=index||Marshal.ReadInt32(row,72)!=6)continue;
    int state=Marshal.ReadInt32(row,76);
    if(state<2)continue;
    var bytes=new byte[6];Marshal.Copy(IntPtr.Add(row,40),bytes,0,6);
    if((bytes[0]&1)!=0||bytes.All(v=>v==0))continue;
    string ip=new IPAddress((long)(uint)Marshal.ReadInt32(row,4)).ToString();
    if(ip==s.Ip)continue;
    bool gateway=ip==s.Gateway;
    bool replied=gateway&&!double.IsNaN(s.Ping);
    rows.Add(new Device(ip,Mac(bytes),gateway?"Шлюз":"Без имени",replied?"Отвечает":"В кэше",!replied){
     Recent=state==5||replied
    });
   }
  }finally{FreeMibTable(table);}
  return rows;
 }
 static bool Local(IPAddress ip){
  var b=ip.GetAddressBytes();
  return b[0]==10||(b[0]==192&&b[1]==168)||(b[0]==172&&b[1]>=16&&b[1]<=31);
 }
 internal static bool ProbeStillTimely(long started,DateTime at,long finished,DateTime finishedAt){
  // Avoid crediting an interrupted probe after suspension, or a stale read.
  return MeasurementTiming.Fresh(started,at,finished,finishedAt,3);
 }
 internal static bool MeasuredReply(IPStatus status){return status==IPStatus.Success||status==IPStatus.TimedOut;}
 internal static string ConnectionIdentity(string adapter,string ssid,string ip,string mask,string gateway,int routeIndex,string tunnel){
  // Length prefixes avoid collisions for arbitrary SSIDs/tunnel names.
  return string.Concat(new[]{adapter,ssid,ip,mask,gateway,routeIndex.ToString(System.Globalization.CultureInfo.InvariantCulture),tunnel}
   .Select(value=>{var v=value??"";return v.Length+":"+v;}));
 }
 static bool GatewayRouteMatches(IPAddress gateway,int index){
  int current;return GetBestInterface(BitConverter.ToUInt32(gateway.GetAddressBytes(),0),out current)==0&&current==index;
 }
 static bool AdapterStillMatches(Sample sample,int index){
  var adapter=NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n=>n.Id==sample.AdapterId);
  if(adapter==null||adapter.OperationalStatus!=OperationalStatus.Up)return false;
  var properties=adapter.GetIPProperties();
  return properties.GetIPv4Properties().Index==index&&properties.UnicastAddresses.Any(x=>x.Address.AddressFamily==AddressFamily.InterNetwork&&
   x.Address.ToString()==sample.Ip&&x.IPv4Mask.ToString()==sample.Mask)&&
   properties.GatewayAddresses.Any(x=>x.Address.ToString()==sample.Gateway);
 }
 public static Sample Read(string preferred){
  // Windows routes are queried locally. This address is never contacted.
  int best;if(GetBestInterface(0x01010101,out best)!=0)best=-1;
  var candidates=new List<Tuple<NetworkInterface,int,UnicastIPAddressInformation,IPAddress>>();
  var adapters=NetworkInterface.GetAllNetworkInterfaces();
  foreach(var n in adapters){
   try{
    if(n.OperationalStatus!=OperationalStatus.Up||!(n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211||n.NetworkInterfaceType==NetworkInterfaceType.Ethernet||n.NetworkInterfaceType==NetworkInterfaceType.GigabitEthernet))continue;
    var prop=n.GetIPProperties();
    var ip=prop.UnicastAddresses.FirstOrDefault(x=>x.Address.AddressFamily==AddressFamily.InterNetwork);
    var gw=prop.GatewayAddresses.FirstOrDefault(x=>x.Address.AddressFamily==AddressFamily.InterNetwork);
    if(ip==null||gw==null)continue;
    candidates.Add(Tuple.Create(n,prop.GetIPv4Properties().Index,ip,gw.Address));
   }catch(NetworkInformationException){}
  }
  if(candidates.Count==0)return null;
  var chosen=candidates.OrderByDescending(c=>c.Item1.Id==preferred).ThenByDescending(c=>c.Item2==best).ThenByDescending(c=>c.Item1.NetworkInterfaceType==NetworkInterfaceType.Wireless80211).First();
  var a=chosen.Item1;var gateway=chosen.Item4;
  var s=new Sample{Nic=a,AdapterId=a.Id,Ip=chosen.Item3.Address.ToString(),Gateway=gateway.ToString(),Mask=chosen.Item3.IPv4Mask.ToString(),Mac=Mac(a.GetPhysicalAddress().GetAddressBytes()),Adapter=a.Description,Wifi=a.NetworkInterfaceType==NetworkInterfaceType.Wireless80211,Link=a.Speed/1000000};
  var stats=a.GetIPStatistics();s.CounterTick=System.Diagnostics.Stopwatch.GetTimestamp();s.At=DateTime.Now;s.Rx=stats.BytesReceived;s.Tx=stats.BytesSent;
  var dns=a.GetIPProperties().DnsAddresses;
  s.Dns=string.Join(", ",dns.Where(x=>x.AddressFamily==AddressFamily.InterNetwork).Select(x=>x.ToString()));
  s.PrivacyDns=string.Join(", ",dns.Select(ip=>ip.ToString()));
  try{
   s.Tunnel=string.Join(", ",adapters.Where(n=>n.OperationalStatus==OperationalStatus.Up&&
    (n.NetworkInterfaceType==NetworkInterfaceType.Ppp||n.NetworkInterfaceType==NetworkInterfaceType.Tunnel||
     System.Text.RegularExpressions.Regex.IsMatch(n.Name+" "+n.Description,@"VPN|WireGuard|Tailscale|Wintun|TAP-Windows|ZeroTier",System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
    .Select(n=>n.Name).OrderBy(n=>n));
  }catch{ s.Tunnel="Нет данных"; }
  if(s.Wifi)s.Signal=Signal(a.Id,s);
  // An ICMP timeout is measured; routing errors and unavailable APIs are not loss.
  // Local route metadata is consulted before and after the probe; never send a
  // gateway probe over a different adapter or credit a stale result after a switch.
  if(Local(gateway)&&GatewayRouteMatches(gateway,chosen.Item2)){
   try{using(var ping=new Ping()){
    var r=ping.Send(gateway,1100);
    if(ProbeStillTimely(s.CounterTick,s.At,System.Diagnostics.Stopwatch.GetTimestamp(),DateTime.Now)&&
     GatewayRouteMatches(gateway,chosen.Item2)&&AdapterStillMatches(s,chosen.Item2)){
     s.Probe=MeasuredReply(r.Status);
     if(r.Status==IPStatus.Success){
      if(gateway.Equals(r.Address))s.Ping=r.RoundtripTime;else s.Probe=false;
     }
    }
   }}catch(PingException){}catch(NetworkInformationException){}
  }
  s.Devices=Neighbors(chosen.Item2,s);
  var router=s.Devices.FirstOrDefault(x=>x.Ip==s.Gateway);
  if(router==null)s.Devices.Insert(0,new Device(s.Gateway,"—","Шлюз",double.IsNaN(s.Ping)?"Нет данных":"Отвечает",double.IsNaN(s.Ping)));
  s.Devices.Insert(0,new Device(s.Ip,s.Mac,"Этот компьютер","Адаптер"));
  s.Id=ConnectionIdentity(a.Id,s.Ssid,s.Ip,s.Mask,s.Gateway,best,s.Tunnel);
  return s;
 }
}
}
