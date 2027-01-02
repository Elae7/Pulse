using System;
using System.Runtime.InteropServices;
using System.Text;
namespace Pulse {
internal static partial class Network {
 [DllImport("wlanapi.dll")] static extern int WlanGetNetworkBssList(IntPtr handle,ref Guid id,IntPtr ssid,int bssType,bool secured,IntPtr unused,out IntPtr list);
 internal static double ConnectedSignal(IntPtr data,int length){
  // WLAN_CONNECTION_ATTRIBUTES: state 1 is connected, 0% is a valid quality.
  if(data==IntPtr.Zero||length<580||Marshal.ReadInt32(data)!=1)return double.NaN;
  int quality=Marshal.ReadInt32(data,576);
  return quality>=0&&quality<=100?quality:double.NaN;
 }
 static void RadioInfo(Sample s,IntPtr h,ref Guid id,IntPtr data,int length){
  if(length<604||Marshal.ReadInt32(data,0)!=1)return;
  int count=Marshal.ReadInt32(data,520);
  if(count<1||count>32)return;
  byte[] ssid=new byte[count],mac=new byte[6];
  Marshal.Copy(IntPtr.Add(data,524),ssid,0,count);
  Marshal.Copy(IntPtr.Add(data,560),mac,0,6);
  s.Ssid=Encoding.UTF8.GetString(ssid);s.Bssid=Mac(mac);
  s.Cipher=Marshal.ReadInt32(data,600);s.Auth=Marshal.ReadInt32(data,596);
  IntPtr extra=IntPtr.Zero,bss=IntPtr.Zero;int size;
  try{
   if(WlanQueryInterface(h,ref id,8,IntPtr.Zero,out size,out extra,IntPtr.Zero)==0&&size>=4)s.Channel=Marshal.ReadInt32(extra);
   if(WlanGetNetworkBssList(h,ref id,IntPtr.Zero,3,false,IntPtr.Zero,out bss)==0&&bss!=IntPtr.Zero){
    int bytes=Marshal.ReadInt32(bss);
    if(bytes<8)return;
    int entries=Math.Min((bytes-8)/360,Marshal.ReadInt32(bss,4));
    int prefix=BitConverter.ToInt32(mac,0);short tail=BitConverter.ToInt16(mac,4);
    for(int n=0;n<entries;n++){
     var row=IntPtr.Add(bss,8+n*360);
     if(Marshal.ReadInt32(row,40)!=prefix||Marshal.ReadInt16(row,44)!=tail)continue;
     s.MHz=Marshal.ReadInt32(row,92)/1000;break;
    }
   }
  }finally{if(extra!=IntPtr.Zero)WlanFreeMemory(extra);if(bss!=IntPtr.Zero)WlanFreeMemory(bss);}
 }
}
}
