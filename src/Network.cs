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
  return new Sample{At=At,Id=Id,Wifi=Wifi,Probe=Probe,Down=Down,Up=Up,Ping=Ping,Signal=Signal,Link=Link};
 }
 public void Rates(Sample old){
  if(old==null||old.Id!=Id)return;
  double dt=CounterTick>0&&old.CounterTick>0?(CounterTick-old.CounterTick)/(double)System.Diagnostics.Stopwatch.Frequency:(At-old.At).TotalSeconds;
  if(dt<=0||dt>15)return;
  if(Rx>=old.Rx)Down=(Rx-old.Rx)*8e-6/dt;
  if(Tx>=old.Tx)Up=(Tx-old.Tx)*8e-6/dt;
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
  try{
   Guid id=new Guid(adapter);uint ver;int size;
   if(WlanOpenHandle(2,IntPtr.Zero,out ver,out handle)==0&&WlanQueryInterface(handle,ref id,7,IntPtr.Zero,out size,out ptr,IntPtr.Zero)==0&&size>=584){
    RadioInfo(s,handle,ref id,ptr,size);
    int q=Marshal.ReadInt32(ptr,576);
    if(q>=0&&q<=100)return q;
   }
  }catch(Exception){}finally{if(ptr!=IntPtr.Zero)WlanFreeMemory(ptr);if(handle!=IntPtr.Zero)WlanCloseHandle(handle,IntPtr.Zero);}
  return double.NaN;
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
  s.Dns=string.Join(", ",a.GetIPProperties().DnsAddresses.Where(x=>x.AddressFamily==AddressFamily.InterNetwork).Select(x=>x.ToString()));
  s.PrivacyDns=string.Join(", ",a.GetIPProperties().DnsAddresses.Select(ip=>ip.ToString()));
  try{
   s.Tunnel=string.Join(", ",adapters.Where(n=>n.OperationalStatus==OperationalStatus.Up&&
    (n.NetworkInterfaceType==NetworkInterfaceType.Ppp||n.NetworkInterfaceType==NetworkInterfaceType.Tunnel||
     System.Text.RegularExpressions.Regex.IsMatch(n.Name+" "+n.Description,@"VPN|WireGuard|Tailscale|Wintun|TAP-Windows|ZeroTier",System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
    .Select(n=>n.Name).OrderBy(n=>n));
  }catch{ s.Tunnel="Нет данных"; }
  if(s.Wifi)s.Signal=Signal(a.Id,s);
  if(Local(gateway)){
   s.Probe=true;
   try{using(var ping=new Ping()){var r=ping.Send(gateway,1100);if(r.Status==IPStatus.Success)s.Ping=r.RoundtripTime;}}catch(PingException){}
  }
  s.Devices=Neighbors(chosen.Item2,s);
  var router=s.Devices.FirstOrDefault(x=>x.Ip==s.Gateway);
  if(router==null)s.Devices.Insert(0,new Device(s.Gateway,"—","Шлюз",double.IsNaN(s.Ping)?"Нет данных":"Отвечает",double.IsNaN(s.Ping)));
  s.Devices.Insert(0,new Device(s.Ip,s.Mac,"Этот компьютер","Адаптер"));
  s.Id=a.Id+"|"+s.Ssid+"|"+s.Ip+"|"+s.Gateway+"|"+(router==null?"":router.Mac);
  return s;
 }
}
}