using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Pulse {
// Microsoft-Windows-Kernel-Network v0. Only PID and byte counts leave the callback.
internal sealed class AppRates {
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode)] static extern int StartTrace(out ulong handle,string name,IntPtr properties);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode)] static extern int ControlTrace(ulong handle,string name,IntPtr properties,int operation);
 [DllImport("advapi32.dll")] static extern int EnableTraceEx2(ulong handle,ref Guid provider,int code,byte level,ulong any,ulong all,uint timeout,IntPtr options);
 [DllImport("advapi32.dll",CharSet=CharSet.Unicode)] static extern ulong OpenTrace(IntPtr log);
 [DllImport("advapi32.dll")] static extern int ProcessTrace(ref ulong handle,int count,IntPtr start,IntPtr end);
 [DllImport("advapi32.dll")] static extern int CloseTrace(ulong handle);
 delegate void Record(IntPtr record);
 sealed class Counter {internal long Down,Up;}
 readonly object gate=new object();
 Dictionary<int,Counter> counters=new Dictionary<int,Counter>();
 void Count(IntPtr record){
  // EVENT_HEADER.EventDescriptor and EVENT_RECORD.UserData
  int id=Marshal.ReadInt16(record,40);
  if(id!=10&&id!=11&&id!=26&&id!=27&&id!=42&&id!=43&&id!=58&&id!=59)return;
  if(Marshal.ReadByte(record,42)!=0||Marshal.ReadInt16(record,86)<8)return;
  var data=Marshal.ReadIntPtr(record,IntPtr.Size==8?96:92);
  if(data==IntPtr.Zero)return;
  int pid=Marshal.ReadInt32(data);
  long bytes=(uint)Marshal.ReadInt32(data,4);
  if(pid<=0||bytes==0)return;
  lock(gate){
   Counter value;
   if(!counters.TryGetValue(pid,out value)){
    if(counters.Count>=1024)return;
    counters[pid]=value=new Counter();
   }
   if((id&1)==0)value.Up+=bytes;else value.Down+=bytes;
  }
 }
 List<FlowRow> Read(double seconds){
  Dictionary<int,Counter> batch;
  lock(gate){batch=counters;counters=new Dictionary<int,Counter>();}
  var rows=new Dictionary<string,FlowRow>(StringComparer.OrdinalIgnoreCase);
  foreach(var pair in batch){
   string name;
   try{using(var process=Process.GetProcessById(pair.Key))name=process.ProcessName;}
   catch(ArgumentException){continue;}
   catch(InvalidOperationException){continue;}
   catch(Win32Exception){name="PID "+pair.Key;}
   FlowRow row;
   if(!rows.TryGetValue(name,out row))rows[name]=row=new FlowRow(name,0,0);
   row.Down+=pair.Value.Down/seconds;row.Up+=pair.Value.Up/seconds;
  }
  return new List<FlowRow>(rows.Values);
 }
 static IntPtr Buffer(int bytes){
  var memory=Marshal.AllocHGlobal(bytes);
  Marshal.Copy(new byte[bytes],0,memory,bytes);return memory;
 }
 internal void Run(CancellationToken stop,Action<List<FlowRow>> publish){
  stop.ThrowIfCancellationRequested();
  var provider=new Guid("7dd42a49-5329-4832-8dfd-43d979153a88");
  string name="Pinglo.Rates."+Guid.NewGuid().ToString("N");
  var properties=Buffer(1024);
  var log=Buffer(512);
  var logger=Marshal.StringToHGlobalUni(name);
  Record callback=Count;
  ulong session=0,consumer=ulong.MaxValue;
  Task<int> pump=null;
  bool started=false;
  try{
   // EVENT_TRACE_PROPERTIES with WNODE_FLAG_TRACED_GUID, QPC and real-time delivery.
   Marshal.WriteInt32(properties,0,1024);
   Marshal.WriteInt32(properties,40,1);
   Marshal.WriteInt32(properties,44,0x20000);
   Marshal.WriteInt32(properties,48,32);
   Marshal.WriteInt32(properties,52,4);
   Marshal.WriteInt32(properties,56,16);
   Marshal.WriteInt32(properties,64,0x10000100); // no per-CPU buffering
   Marshal.WriteInt32(properties,68,1);
   Marshal.WriteInt32(properties,IntPtr.Size==8?116:112,128);
   int error=StartTrace(out session,name,properties);
   if(error!=0)throw new Win32Exception(error);
   started=true;
   // EVENT_TRACE_LOGFILEW.LoggerName, ProcessTraceMode and EventRecordCallback.
   Marshal.WriteIntPtr(log,IntPtr.Size,logger);
   Marshal.WriteInt32(log,IntPtr.Size==8?28:20,0x10000100);
   Marshal.WriteIntPtr(log,IntPtr.Size==8?424:400,Marshal.GetFunctionPointerForDelegate(callback));
   consumer=OpenTrace(log);
   if(consumer==ulong.MaxValue||consumer==uint.MaxValue)throw new IOException();
   error=EnableTraceEx2(session,ref provider,1,5,0,0,1000,IntPtr.Zero);
   if(error!=0)throw new Win32Exception(error);
   pump=Task.Factory.StartNew(()=>ProcessTrace(ref consumer,1,IntPtr.Zero,IntPtr.Zero),
     CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
   var clock=Stopwatch.StartNew();
   while(!stop.WaitHandle.WaitOne(1200)){
    if(pump.IsCompleted)throw new IOException();
    double seconds=clock.Elapsed.TotalSeconds;clock.Restart();
    publish(Read(seconds));
   }
  }finally{
   if(started)ControlTrace(session,null,properties,1);
   if(consumer!=ulong.MaxValue&&consumer!=uint.MaxValue)CloseTrace(consumer);
   if(pump!=null)pump.Wait();
   GC.KeepAlive(callback);
   Marshal.FreeHGlobal(logger);Marshal.FreeHGlobal(log);Marshal.FreeHGlobal(properties);
  }
 }
}
}
