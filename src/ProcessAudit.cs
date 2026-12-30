using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Pulse {
internal static partial class WinApiHelper {
 [DllImport("iphlpapi.dll")] static extern int GetExtendedTcpTable(IntPtr buffer,ref int size,bool order,int family,int kind,int reserved);
 [DllImport("iphlpapi.dll")] static extern int GetExtendedUdpTable(IntPtr buffer,ref int size,bool order,int family,int kind,int reserved);
 [StructLayout(LayoutKind.Sequential)] struct FileInfoTrust{public uint Size;public IntPtr Path,Handle,Subject;}
 [StructLayout(LayoutKind.Sequential)] struct TrustInfo{
  public uint Size;public IntPtr Callbacks,Client;public uint UI,Revocation,Choice;public IntPtr File;
  public uint State;public IntPtr StateData,Url;public uint Flags,Context;public IntPtr Signature;
 }
 [DllImport("wintrust.dll",ExactSpelling=true)] static extern int WinVerifyTrust(IntPtr window,ref Guid action,ref TrustInfo trust);
 internal static string Verify(string path){
  var file=new FileInfoTrust{Size=(uint)Marshal.SizeOf(typeof(FileInfoTrust)),Path=Marshal.StringToCoTaskMemUni(path)};
  var trust=new TrustInfo{Size=(uint)Marshal.SizeOf(typeof(TrustInfo)),UI=2,Choice=1,Flags=0x1010};
  var guid=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
  try{
   trust.File=Marshal.AllocHGlobal((int)file.Size);Marshal.StructureToPtr(file,trust.File,false);
   var result=WinVerifyTrust(new IntPtr(-1),ref guid,ref trust);
   return result==0?"Подпись проверена":result==unchecked((int)0x800B0100)?"Без подписи":"Не подтверждена";
  }finally{Marshal.FreeHGlobal(trust.File);Marshal.FreeCoTaskMem(file.Path);}
 }
 internal sealed class Owner{
  internal int Id,Tcp,Udp;
  internal string Path,Signature="Нет доступа";
  internal bool Review;
 }
 internal static List<Owner> LocalOwners(){
  var owners=new Dictionary<int,Owner>();
  foreach(int family in new[]{2,23})foreach(bool tcp in new[]{true,false}){
   int len=0;
   Func<IntPtr,int> fetch=b=>tcp?GetExtendedTcpTable(b,ref len,false,family,5,0):GetExtendedUdpTable(b,ref len,false,family,1,0);
   if(fetch(IntPtr.Zero)!=122||len<4||len>32000000)continue;
   int size=family==2?(tcp?24:12):(tcp?56:28);
   var data=Marshal.AllocHGlobal(len);
   try{
    if(fetch(data)!=0)continue;
    int rows=Math.Min(Marshal.ReadInt32(data),(len-4)/size);
    for(int i=0;i<rows;i++){
     int id=Marshal.ReadInt32(data,4+(i+1)*size-4);if(id<=0)continue;
     Owner owner;
     if(!owners.TryGetValue(id,out owner))owners[id]=owner=new Owner{Id=id};
     if(tcp)owner.Tcp++;else owner.Udp++;
    }
   }finally{Marshal.FreeHGlobal(data);}
  }
  var cache=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var owner in owners.Values){
   try{
    using(var proc=Process.GetProcessById(owner.Id))owner.Path=proc.MainModule.FileName;
    if(string.IsNullOrEmpty(owner.Path)||owner.Path.StartsWith(@"\\"))continue;
    if(!cache.TryGetValue(owner.Path,out owner.Signature))cache[owner.Path]=owner.Signature=Verify(owner.Path);
    owner.Review=owner.Signature=="Без подписи"&&new[]{@"\Temp\",@"\AppData\",@"\ProgramData\"}.Any(folder=>owner.Path.IndexOf(folder,StringComparison.OrdinalIgnoreCase)>=0);
   }catch(Exception){owner.Signature="Нет доступа";}
  }
  return owners.Values.OrderByDescending(row=>row.Review).ThenByDescending(row=>row.Tcp+row.Udp).ToList();
 }
}
internal partial class MainWindow {
 void AuditPage(){
  StackPanel p;var dialog=Popup("Программы и сеть",out p);
  dialog.Width=Math.Min(670,SystemParameters.WorkArea.Width*.94);
  var status=Desc("Снимок локальных TCP и UDP. Проверка встроенной подписи идёт без сети. Отсутствие подписи не доказывает угрозу.");
  var list=Stack();
  Button refresh=null;
  refresh=Btn("Снять список",async ()=>{
   refresh.IsEnabled=false;list.Children.Clear();status.Text="Проверяю локальные процессы…";
   try{
    var owners=await Task.Run(()=>WinApiHelper.LocalOwners());
    status.Text="Процессов: "+owners.Count+". Подсветка — нет встроенной подписи и запуск из Temp, AppData или ProgramData. Это не доказательство угрозы.";
    foreach(var item in owners){
     var path=item.Path;
     var name=Path.GetFileName(path)??"Системный процесс";
     var title=T(name+" · PID "+item.Id,14,item.Review?amber:fg,true);
     var info=Mono("TCP "+item.Tcp+" / UDP "+item.Udp+" · "+item.Signature,12,sub);
     var entry=Stack(title,info);entry.ToolTip=path;
     var button=Btn("Блокировать",()=>BlockProgram(dialog,path));
     button.IsEnabled=CanBlock(path);
     var row=Between(entry,button);row.Margin=M(6,7);list.Children.Add(row);
    }
   }catch{status.Text="Снимок недоступен.";}finally{refresh.IsEnabled=true;}
  });
  p.Children.Add(status);p.Children.Add(Line(refresh,Btn("Правила Pinglo",()=>RulesDialog(dialog))));
  p.Children.Add(new ScrollViewer{Content=list,Height=Math.Max(120,Math.Min(380,SystemParameters.WorkArea.Height-290)),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  dialog.ShowDialog();
 }
}
}
