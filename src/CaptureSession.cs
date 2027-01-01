using System;
using System.Diagnostics;
using System.ComponentModel;
using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Pulse {
// The elevated process has no file commands. It accepts a single start byte,
// streams counters, then sends only a bounded set of aggregate records.
internal static class CaptureSession {
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out uint id);
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out uint id);
 static string Executable{get{return typeof(CaptureSession).Assembly.Location;}}
 static string Name(Guid id){return "Pinglo.Capture."+id.ToString("N");}
 static PipeSecurity Access(){
  var acl=new PipeSecurity();
  using(var identity=WindowsIdentity.GetCurrent()){
   acl.SetAccessRuleProtection(true,false);
   acl.AddAccessRule(new PipeAccessRule(identity.User,PipeAccessRights.FullControl,AccessControlType.Allow));
   acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null),PipeAccessRights.ReadWrite,AccessControlType.Allow));
   acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
  }
  return acl;
 }
 internal static int Worker(string[] args){
  Guid id;int parent;IPAddress ip;
  if(args.Length!=4||!Guid.TryParseExact(args[1],"N",out id)||!int.TryParse(args[2],out parent)||parent<=0||
     !IPAddress.TryParse(args[3],out ip)||ip.AddressFamily!=AddressFamily.InterNetwork||ip.Equals(IPAddress.Any))return 2;
  try{
   using(var pipe=new NamedPipeClientStream(".",Name(id),PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Anonymous))
   using(var cancel=new CancellationTokenSource()){
    pipe.Connect(5000);
    uint pid;
    if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out pid)||pid!=parent)return 3;
    using(var host=Process.GetProcessById(parent)){
     if(!string.Equals(host.MainModule.FileName,Executable,StringComparison.OrdinalIgnoreCase))return 3;
    }
    var control=new byte[1];
    var start=pipe.ReadAsync(control,0,1);
    if(!start.Wait(6000)||start.Result!=1||control[0]!=1)return 4;
    var stop=pipe.ReadAsync(control,0,1);
    stop.ContinueWith(t=>{if(t.IsFaulted)GC.KeepAlive(t.Exception);try{cancel.Cancel();}catch(ObjectDisposedException){}},TaskScheduler.Default);
    using(var writer=new BinaryWriter(pipe,Encoding.UTF8,true)){
     try{
      if(args[0]=="--rates-worker"){
       new AppRates().Run(cancel.Token,rows=>{
        writer.Write(rows.Count);
        foreach(var row in rows){writer.Write(row.App);writer.Write(row.Down);writer.Write(row.Up);}
        writer.Flush();
       });
       return 0;
      }
      var stats=PacketSummary.Capture(ip,cancel.Token,(count,bytes)=>{
       writer.Write((byte)1);writer.Write(count);writer.Write(bytes);writer.Flush();
      });
      writer.Write((byte)2);writer.Write(stats.Packets);writer.Write(stats.Bytes);writer.Write(stats.Skipped);
      writer.Write(stats.Flows.Count);
      foreach(var row in stats.Flows){writer.Write(row.Key);writer.Write(row.Value[0]);writer.Write(row.Value[1]);}
      writer.Flush();
     }catch(SocketException e){writer.Write((byte)3);writer.Write(e.ErrorCode);writer.Flush();}
    }
   }
   return 0;
  }catch(Exception){return 5;}
 }
 internal static string Failure(Exception e){
  var native=e as Win32Exception;
  if(native!=null&&native.NativeErrorCode==1223)return "Запрос отменён. Захват не начался. Можно открыть PCAP.";
  if(e is UnauthorizedAccessException||native!=null&&(native.NativeErrorCode==5||native.NativeErrorCode==10013||native.NativeErrorCode==740))
   return "Нет разрешения на захват. Проверь права или открой PCAP.";
  if(e is TimeoutException)return "Модуль захвата не ответил. Повтори попытку.";
  if(e is SocketException)return "Захват недоступен. Проверь подключение. Код Windows "+native.NativeErrorCode+".";
  if(e is InvalidDataException)return e.Message;
  return "Не удалось получить сводку. Проверь подключение или выбери другой файл.";
 }
 internal static PacketSummary Run(IPAddress ip,CancellationToken cancel,Action<long,long> progress,bool admin,IntPtr owner,Action<System.Collections.Generic.List<FlowRow>> rates=null){
  if(admin&&rates!=null){new AppRates().Run(cancel,rates);return null;}
  if(admin)return PacketSummary.Capture(ip,cancel,progress);
  var id=Guid.NewGuid();
  using(var server=new NamedPipeServerStream(Name(id),PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,Access()))
  using(var host=Process.GetCurrentProcess()){
   var ready=server.WaitForConnectionAsync();
   var info=new ProcessStartInfo(Executable,(rates==null?"--capture-worker ":"--rates-worker ")+id.ToString("N")+" "+host.Id+" "+ip){
    UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory,ErrorDialogParentHandle=owner
   };
   cancel.ThrowIfCancellationRequested();
   using(var worker=Process.Start(info)){
    if(worker==null)throw new IOException();
    try{
     var wait=Stopwatch.StartNew();
     while(!ready.Wait(100)){
      cancel.ThrowIfCancellationRequested();
      if(wait.ElapsedMilliseconds>7500)throw new TimeoutException();
      if(worker.HasExited&&!ready.IsCompleted)throw new IOException();
     }
     uint pid;
     if(!GetNamedPipeClientProcessId(server.SafePipeHandle,out pid)||pid!=worker.Id)throw new UnauthorizedAccessException();
     cancel.ThrowIfCancellationRequested();
     server.WriteByte(1);server.Flush();
     using(var deadline=new Timer(o=>{try{server.Dispose();}catch{}},null,rates==null?41000:Timeout.Infinite,Timeout.Infinite))
     using(cancel.Register(()=>{try{server.WriteByte(0);server.Flush();}catch{}}))
     using(var reader=new BinaryReader(server,Encoding.UTF8,true)){
      while(true){
       if(rates!=null){
        int count;
        try{count=reader.ReadInt32();}
        catch(EndOfStreamException){if(cancel.IsCancellationRequested)return null;throw;}
        if(count<0||count>1024)throw new IOException();
        var rows=new System.Collections.Generic.List<FlowRow>(count);
        for(int i=0;i<count;i++)rows.Add(new FlowRow(reader.ReadString(),reader.ReadDouble(),reader.ReadDouble()));
        rates(rows);
        continue;
       }
       byte code=reader.ReadByte();
       if(code==1){progress(reader.ReadInt64(),reader.ReadInt64());continue;}
       if(code==3)throw new SocketException(reader.ReadInt32());
       if(code!=2)throw new IOException();
       var result=new PacketSummary{Packets=reader.ReadInt64(),Bytes=reader.ReadInt64(),Skipped=reader.ReadInt64()};
       int n=reader.ReadInt32();if(n<0||n>257)throw new IOException();
       for(int i=0;i<n;i++)result.Flows.Add(reader.ReadString(),new[]{reader.ReadInt64(),reader.ReadInt64()});
       return result;
      }
     }
    }finally{server.Dispose();}
   }
  }
 }
}
}
