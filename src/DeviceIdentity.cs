using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Globalization;

namespace Pulse {
// Platform-neutral. No network calls, UI dependencies or stored hardware addresses.
internal enum DeviceKind { Unknown, Computer, Router, Phone, Printer, Camera, TV, Audio }
internal sealed class DeviceIdentity {
 internal readonly string Make;
 internal readonly DeviceKind Kind;
 internal readonly bool Local;
 DeviceIdentity(string make,DeviceKind kind=DeviceKind.Unknown,bool local=false){
  Make=make;Kind=kind;Local=local;
 }
 static readonly DeviceIdentity Unknown=new DeviceIdentity("");
 static readonly DeviceIdentity Randomized=new DeviceIdentity("",DeviceKind.Unknown,true);
 static readonly Lazy<Registry> Vendors=new Lazy<Registry>(()=>new Registry());
 sealed class Registry {
  readonly long[] keys;
  readonly byte[] data;
  readonly int[] offsets;
  readonly DeviceIdentity[] entries;
  internal Registry(){
   // Keep the UTF-8 table packed. Decode names only for prefixes observed on this PC.
   int count=0,length;
   using(var stream=typeof(DeviceIdentity).Assembly.GetManifestResourceStream("vendors.gz"))
   using(var input=new GZipStream(stream,CompressionMode.Decompress))
   using(var buffer=new MemoryStream(2*1024*1024)){
    input.CopyTo(buffer);data=buffer.GetBuffer();length=(int)buffer.Length;
   }
   for(int i=0;i<length;i++)if(data[i]==10)count++;
   keys=new long[count];offsets=new int[count];entries=new DeviceIdentity[count];
   int pos=0;
   for(int i=0;i<count;i++){
    // The leading 1 separates 24, 28 and 36 bit prefixes, including leading zeroes.
    long id=1;
    while(pos<length&&data[pos]!=32){
     int c=data[pos++];
     int digit=c>='0'&&c<='9'?c-'0':c>='A'&&c<='F'?c-'A'+10:-1;
     if(digit<0)throw new InvalidDataException();
     id=(id<<4)+digit;
    }
    if(i>0&&id<=keys[i-1])throw new InvalidDataException();
    keys[i]=id;offsets[i]=++pos;
    pos=Array.IndexOf(data,(byte)10,pos)+1;
    if(pos==0)throw new InvalidDataException();
   }
  }
  internal DeviceIdentity Find(long mac){
   int i=Array.BinarySearch(keys,(1L<<36)|(mac>>12));
   if(i<0)i=Array.BinarySearch(keys,(1L<<28)|(mac>>20));
   if(i<0)i=Array.BinarySearch(keys,(1L<<24)|(mac>>24));
   if(i<0)return Unknown;
   if(entries[i]!=null)return entries[i];
   int start=offsets[i],end=Array.IndexOf(data,(byte)10,start);
   return entries[i]=Classify(Encoding.UTF8.GetString(data,start,end-start));
  }
 }
 static DeviceIdentity Classify(string name){
  var s=name.ToUpperInvariant();
  if(s.StartsWith("BROTHER INDUSTRIES")||s.StartsWith("BROTHER INDUSTRY"))return new DeviceIdentity("Brother",DeviceKind.Printer);
  if(s.StartsWith("SEIKO EPSON"))return new DeviceIdentity("Epson",DeviceKind.Printer);
  if(s.StartsWith("XEROX CORPORATION"))return new DeviceIdentity("Xerox",DeviceKind.Printer);
  if(s.StartsWith("AXIS COMMUNICATIONS"))return new DeviceIdentity("Axis",DeviceKind.Camera);
  if(s.StartsWith("HANGZHOU HIKVISION"))return new DeviceIdentity("Hikvision",DeviceKind.Camera);
  if(s.StartsWith("ROKU,")||s.StartsWith("ROKU INC"))return new DeviceIdentity("Roku",DeviceKind.TV);
  if(s.StartsWith("VIZIO,"))return new DeviceIdentity("Vizio",DeviceKind.TV);
  if(s.StartsWith("SONOS,"))return new DeviceIdentity("Sonos",DeviceKind.Audio);
  if(s.StartsWith("RASPBERRY PI "))return new DeviceIdentity("Raspberry Pi",DeviceKind.Computer);
  if(s=="APPLE, INC."||s=="APPLE INC.")return new DeviceIdentity("Apple");
  if(s.StartsWith("SAMSUNG ELECTRONICS"))return new DeviceIdentity("Samsung");
  return new DeviceIdentity(name);
 }
 internal static DeviceIdentity Lookup(string address){
  if(string.IsNullOrEmpty(address))return Unknown;
  string s=address.Replace(":","").Replace("-","").Replace(".","");
  long mac;
  if(s.Length!=12||!long.TryParse(s,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out mac)
     ||mac==0||(mac&(1L<<40))!=0)return Unknown;
  if((mac&(2L<<40))!=0)return Randomized;
  return Vendors.Value.Find(mac);
 }
}
}
