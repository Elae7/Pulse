using System;
using System.Runtime.InteropServices;
using System.Text;
namespace Pulse {
internal static partial class Network {
 [DllImport("wlanapi.dll")] static extern int WlanGetNetworkBssList(IntPtr handle,ref Guid id,IntPtr ssid,int bssType,bool secured,IntPtr unused,out IntPtr list);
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
    int entries=Math.Min((Marshal.ReadInt32(bss)-8)/360,Marshal.ReadInt32(bss,4));
    for(int n=0;n<entries;n++){
     var row=IntPtr.Add(bss,8+n*360);Marshal.Copy(IntPtr.Add(row,40),mac,0,6);
     if(Mac(mac)==s.Bssid){s.MHz=Marshal.ReadInt32(row,92)/1000;break;}
    }
   }
  }finally{if(extra!=IntPtr.Zero)WlanFreeMemory(extra);if(bss!=IntPtr.Zero)WlanFreeMemory(bss);}
 }
}
}
