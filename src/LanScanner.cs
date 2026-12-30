using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Linq;
namespace Pulse {
// Passive lookup only. The existing IP Helper snapshot is the sole list of neighbours.
internal static class LanScanner {
 internal static string Vendor(string mac){
  var key=(mac??"").Replace(":","").Replace("-","").ToUpperInvariant();
  if(key.Length!=12)return "—";
  if((Convert.ToByte(key.Substring(0,2),16)&2)!=0)return "Локальный MAC";
  using(var resource=typeof(LanScanner).Assembly.GetManifestResourceStream("vendors.gz"))
  using(var reader=new StreamReader(new GZipStream(resource,CompressionMode.Decompress))){
   string line;
   while((line=reader.ReadLine())!=null)if(line.StartsWith(key.Substring(0,6),StringComparison.Ordinal))return line.Substring(6);
  }
  return "Неизвестно";
 }
 internal static byte[] Packet(string mac){
  var address=mac.Split(':').Select(b=>Convert.ToByte(b,16)).ToArray();
  if(address.Length!=6||(address[0]&1)!=0)throw new FormatException();
  var bytes=new byte[102];
  for(int n=0;n<6;n++)bytes[n]=255;
  for(int n=0;n<16;n++)Array.Copy(address,0,bytes,6+n*6,6);
  return bytes;
 }
 internal static void Wake(string mac,string local){
  byte[] bytes=Packet(mac);
  using(var socket=new UdpClient(new IPEndPoint(IPAddress.Parse(local),0))){
   socket.EnableBroadcast=true;socket.Send(bytes,bytes.Length,new IPEndPoint(IPAddress.Broadcast,9));
  }
 }
}
}
