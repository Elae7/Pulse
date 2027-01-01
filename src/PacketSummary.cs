using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace Pulse {
internal sealed class PacketSummary {
 internal readonly Dictionary<string,long[]> Flows=new Dictionary<string,long[]>();
 internal long Packets,Bytes,Skipped;
 internal Action<string,string,int> Observe;
 internal void Add(byte[] b,int offset,int size){
  if(size<20||offset<0||offset>b.Length-size||b[offset]>>4!=4){Skipped++;return;}
  int h=(b[offset]&15)*4,total=b[offset+2]*256+b[offset+3];
  if(h<20||h>size||total<h){Skipped++;return;}
  string source=new IPAddress(b.Skip(offset+12).Take(4).ToArray()).ToString();
  string target=new IPAddress(b.Skip(offset+16).Take(4).ToArray()).ToString();
  if(Observe!=null)Observe(source,target,total);
  int protocol=b[offset+9],fragment=(b[offset+6]&31)*256+b[offset+7];
  string kind=protocol==6?"TCP":protocol==17?"UDP":protocol==1?"ICMP":"IP "+protocol;
  if((protocol==6||protocol==17)&&fragment==0&&size>=h+4&&total>=h+4){
   source+=":"+(b[offset+h]*256+b[offset+h+1]);
   target+=":"+(b[offset+h+2]*256+b[offset+h+3]);
  }else if(fragment!=0)kind+=" fragment";
  string key=kind+"  "+source+" → "+target;
  long[] values;
  if(!Flows.TryGetValue(key,out values)){
   if(Flows.Count>=256)key="Другие потоки";
   if(!Flows.TryGetValue(key,out values))Flows[key]=values=new long[2];
  }
  values[0]++;values[1]+=total;Packets++;Bytes+=total;
 }
 internal string Text(){
  return Packets+" пак. / "+(Bytes/1024.0).ToString("0.0")+" КиБ IPv4 / пропущено "+Skipped+
   Environment.NewLine+"Байты IP, без канального уровня. Это объём наблюдаемых пакетов."+
   Environment.NewLine+Environment.NewLine+string.Join(Environment.NewLine,Flows.OrderByDescending(x=>x.Value[1]).Select(x=>x.Key+"    "+x.Value[0]+" пак. / "+x.Value[1]+" Б"));
 }
 static uint U32(byte[] b,int i,bool little){
  return little?(uint)(b[i]|b[i+1]<<8|b[i+2]<<16|b[i+3]<<24):(uint)(b[i]<<24|b[i+1]<<16|b[i+2]<<8|b[i+3]);
 }
 internal static PacketSummary Read(string path){return Load(path,CancellationToken.None);}
 internal static PacketSummary Load(string path,CancellationToken cancel){
  return ReadWithObserver(path,cancel,null);
 }
 internal static PacketSummary ReadWithObserver(string path,CancellationToken cancel,Action<string,string,int> observe){
  var result=new PacketSummary{Observe=observe};
  using(var stream=File.OpenRead(path))
  using(var reader=new BinaryReader(stream)){
   if(stream.Length<24||stream.Length>64L*1024*1024)throw new InvalidDataException("Нужен классический PCAP до 64 МиБ.");
   byte[] h=reader.ReadBytes(24);
   uint magic=U32(h,0,true);
   bool little=magic==0xa1b2c3d4||magic==0xa1b23c4d;
   if(!little&&magic!=0xd4c3b2a1&&magic!=0x4d3cb2a1)throw new InvalidDataException("Нужен PCAP, не PCAPNG. Экспортируй файл в формат libpcap.");
   if(h[little?4:5]!=2||h[little?6:7]!=4)throw new InvalidDataException("Версия PCAP не поддерживается.");
   uint link=U32(h,20,little)&65535;
   if(link!=1&&link!=101&&link!=113&&link!=228&&link!=276)throw new InvalidDataException("Поддерживаются Ethernet, Raw IPv4 и Linux cooked.");
   int records=0;
   while(stream.Position<stream.Length){
    cancel.ThrowIfCancellationRequested();
    if(++records>200000)throw new InvalidDataException("Больше 200 000 пакетов. Раздели захват на части.");
    if(stream.Length-stream.Position<16)throw new InvalidDataException("Повреждён заголовок пакета.");
    byte[] meta=reader.ReadBytes(16);uint length=U32(meta,8,little),original=U32(meta,12,little);
    if(length>262144||length>original||length>stream.Length-stream.Position)throw new InvalidDataException("Повреждён размер пакета.");
    var b=reader.ReadBytes((int)length);int off=0,type=0x800;
    if(link==1){
     if(b.Length<14){result.Skipped++;continue;}
     type=b[12]*256+b[13];off=14;
     while((type==0x8100||type==0x88a8)&&off<=b.Length-4){type=b[off+2]*256+b[off+3];off+=4;}
    }else if(link==113){off=16;type=b.Length<16?0:b[14]*256+b[15];}
    else if(link==276){off=20;type=b.Length<20?0:b[0]*256+b[1];}
    if(type==0x800)result.Add(b,off,b.Length-off);else result.Skipped++;
   }
  }
  return result;
 }
 internal static PacketSummary Capture(IPAddress address,CancellationToken cancel,Action<long,long> progress){
  var summary=new PacketSummary();
  using(var socket=new Socket(AddressFamily.InterNetwork,SocketType.Raw,ProtocolType.IP)){
   socket.Bind(new IPEndPoint(address,0));socket.ReceiveTimeout=400;
   socket.IOControl(IOControlCode.ReceiveAll,BitConverter.GetBytes(3),null);
   var buffer=new byte[65535];var watch=Stopwatch.StartNew();long read=0,next=500;progress(0,0);
   while(!cancel.IsCancellationRequested&&watch.Elapsed.TotalSeconds<30&&read<32*1024*1024&&summary.Packets+summary.Skipped<100000){
    try{int count=socket.Receive(buffer);read+=count;summary.Add(buffer,0,count);}
    catch(SocketException e){if(e.SocketErrorCode!=SocketError.TimedOut)throw;}
    if(watch.ElapsedMilliseconds>=next){next=watch.ElapsedMilliseconds+500;progress(summary.Packets,summary.Bytes);}
   }
  }
  return summary;
 }
}
}
