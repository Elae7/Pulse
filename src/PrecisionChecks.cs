using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
namespace Pulse {
internal static class PrecisionChecks {
 static Sample Reading(int second,long ms,double ping,int limit=100,bool probe=true){
  return new Sample{At=new DateTime(2026,1,1).AddSeconds(second),CounterTick=Stopwatch.Frequency+(long)(ms/1000.0*Stopwatch.Frequency),
   Id="a",Probe=probe,Ping=ping,AlertThreshold=limit};
 }
 static IncidentPoint Point(Sample s){return new IncidentPoint(s,s.At);}
 static bool CheckSignal(){
  IntPtr data=Marshal.AllocHGlobal(604);
  try{
   Marshal.WriteInt32(data,0,1);Marshal.WriteInt32(data,576,0);
   if(Network.ConnectedSignal(data,604)!=0||!double.IsNaN(Network.ConnectedSignal(data,579)))return false;
   Marshal.WriteInt32(data,576,100);
   if(Network.ConnectedSignal(data,604)!=100)return false;
   Marshal.WriteInt32(data,0,4);
   if(!double.IsNaN(Network.ConnectedSignal(data,604)))return false;
   Marshal.WriteInt32(data,0,1);Marshal.WriteInt32(data,576,101);
   return double.IsNaN(Network.ConnectedSignal(data,604));
  }finally{Marshal.FreeHGlobal(data);}
 }
 internal static bool Run(){
  if(!CheckSignal())return false;
  if(!Network.MeasuredReply(IPStatus.Success)||!Network.MeasuredReply(IPStatus.TimedOut)||
   Network.MeasuredReply(IPStatus.DestinationHostUnreachable)||Network.MeasuredReply(IPStatus.Unknown))return false;
  var check=Reading(0,0,1);
  if(!Network.ProbeStillTimely(check.CounterTick,check.At,check.CounterTick+Stopwatch.Frequency,check.At.AddSeconds(1))||
   Network.ProbeStillTimely(check.CounterTick,check.At,check.CounterTick+Stopwatch.Frequency,check.At.AddSeconds(-1))||
   Network.ProbeStillTimely(check.CounterTick,check.At,check.CounterTick+Stopwatch.Frequency/2,check.At.AddSeconds(3))||
   Network.ProbeStillTimely(check.CounterTick,check.At,check.CounterTick+Stopwatch.Frequency*20,check.At.AddSeconds(20))||
   Network.ProbeStillTimely(check.CounterTick,check.At,check.CounterTick+Stopwatch.Frequency,check.At.AddSeconds(20)))return false;
  var good=Reading(0,0,150,150);var bad=Reading(4,4000,151,150);var missed=Reading(8,8000,double.NaN,150);
  var unknown=Reading(12,12000,double.NaN,150,false);
  if(Point(good).IsBad||!Point(bad).IsBad||!Point(missed).IsBad||Point(unknown).IsBad)return false;
  var episode=ConnectionIncident.Find(new List<IncidentPoint>{Point(good),Point(bad),Point(missed),Point(unknown)});
  if(episode.Count!=1||episode[0].Recovered||episode[0].Start!=bad.At||episode[0].Diagnosis!=Diagnosis.RouterSilent)return false;
  // Preferences at the time of each observation are retained; changing the
  // current threshold cannot turn previously normal readings into incidents.
  var points=new List<IncidentPoint>{Point(Reading(0,0,120,150)),Point(Reading(4,4000,120,100))};
  if(ConnectionIncident.Find(points).Count!=1||ConnectionIncident.Find(points)[0].Start!=points[1].At)return false;
  // Raising the setting cannot turn unchanged latency into a recovery;
  // lowering it starts a separate incident, even if a probe remains bad.
  var raised=ConnectionIncident.Find(new List<IncidentPoint>{Point(Reading(0,0,120,100)),Point(Reading(4,4000,120,150))});
  if(raised.Count!=1||raised[0].Recovered||raised[0].Open)return false;
  var lowered=ConnectionIncident.Find(new List<IncidentPoint>{Point(Reading(0,0,160,150)),Point(Reading(4,4000,160,100))});
  if(lowered.Count!=2||lowered[1].Recovered||lowered[1].Open||!lowered[0].Open)return false;
  var jumpOld=Reading(0,0,200);var jumpNew=Reading(120,4000,200);
  jumpOld.AdapterId="A";jumpNew.AdapterId="B";
  var jumped=new List<IncidentPoint>{Point(jumpOld),Point(jumpNew)};
  if(ConnectionIncident.Find(jumped).Count!=2||NetworkDiff.Compare(jumped,0,1).Changes.Count!=0||
   !NetworkDiff.Compare(jumped,0,1).Incomplete||
   Point(jumpNew).IsContinuousWith(Point(jumpOld))||Point(Reading(-120,4000,200)).IsContinuousWith(Point(jumpOld)))return false;
  var adjusted=Reading(-30,4000,152,150);
  if(MeasurementTiming.Continuous(good,adjusted)||good.Measurement().CounterTick!=good.CounterTick||
   MeasurementTiming.Continuous(good,Reading(1,16000,1)))return false;
  var quality=LinkQuality.Measure(new[]{good,bad,missed,unknown,Reading(16,16000,200,150)});
  if(quality.Attempts!=4||quality.Missed!=1||quality.Jitter!=1)return false;
  var tracker=new LiveConnection();
  for(int n=0;n<3;n++)tracker.Observe(Reading(n,n*1000,150,150),false,150);
  if(tracker.Status!=Diagnosis.RouterSteady)return false;
  tracker.Observe(Reading(3,3000,double.NaN,150,false),false,150);
  if(tracker.Status!=Diagnosis.NoProbe)return false;
  tracker.Observe(Reading(4,21000,151,150),false,150);
  if(tracker.Status!=Diagnosis.Starting)return false;
  string id=Network.ConnectionIdentity("adapter","ssid","ip","mask","gw",1,"");
  if(id==Network.ConnectionIdentity("adapter","ssid","ip","mask","gw",2,"")||
   id==Network.ConnectionIdentity("adapter","ssid","ip","mask","gw",1,"VPN")||
   id==Network.ConnectionIdentity("adapter","other","ip","mask","gw",1,""))return false;
  var success=new SiteCheck{Host=ExternalCheck.Host,Result=ExternalResult.SiteReached,Milliseconds=12,DnsMilliseconds=3};
  var fail=new SiteCheck{Host=ExternalCheck.OtherHost,Result=ExternalResult.DnsUnavailable};
  var external=ExternalCheck.Summarize(fail,success);
  if(external.Result!=ExternalResult.SiteReached||external.SiteCount!=2||external.ReachedCount!=1||external.Milliseconds!=12||
   ExternalCheck.Summarize(fail,fail).Result!=ExternalResult.DnsUnavailable||
   ExternalCheck.Summarize(fail,new SiteCheck{Result=ExternalResult.Unavailable}).Result!=ExternalResult.Unavailable)return false;
  return true;
 }
}
}
