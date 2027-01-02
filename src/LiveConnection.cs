using System;

namespace Pulse {
// Tracks current conditions. Incident cards keep their own history of individual spikes.
internal sealed class LiveConnection {
 const int RequiredSamples = 3;
 Diagnosis status, candidate;
 int consecutive;
 DateTime lastAt, recoveredAt;
 long lastTick,recoveredTick;
 int lastThreshold;
 string connection;
 bool wasDisconnected;

 internal Diagnosis Status {
  get {
   if(status==Diagnosis.Recovered&&MeasurementTiming.Seconds(recoveredTick,recoveredAt,lastTick,lastAt)>=45)
    return Diagnosis.RouterSteady;
   return status;
  }
 }

 internal static bool IsProblem(Diagnosis value){
  return value==Diagnosis.NoAdapter||value==Diagnosis.WeakWifi||value==Diagnosis.WifiAndDelay||
    value==Diagnosis.RouterSilent||value==Diagnosis.RouterSlow;
 }

 internal void Reset(){
  status=candidate=Diagnosis.Starting;
  connection=null;
  lastAt=recoveredAt=DateTime.MinValue;
  lastTick=recoveredTick=0;lastThreshold=0;
  consecutive=0;
  wasDisconnected=false;
 }

 internal void Observe(Sample sample, bool readFailed, int threshold){
  if(sample==null){
   wasDisconnected=(!readFailed&&connection!=null)||wasDisconnected;
   status=readFailed?Diagnosis.ReadUnavailable:Diagnosis.NoAdapter;
   candidate=Diagnosis.Starting;
   consecutive=0;
   lastAt=DateTime.MinValue;lastTick=0;
   return;
  }
  bool changed=connection!=null&&sample.Id!=connection;
  double elapsed=MeasurementTiming.Seconds(lastTick,lastAt,sample.CounterTick,sample.At);
  bool gap=lastAt!=DateTime.MinValue&&(elapsed<=0||elapsed>15);
  if(changed||gap||lastThreshold!=0&&lastThreshold!=threshold)Reset();
  lastThreshold=threshold;
  connection=sample.Id;
  lastAt=sample.At;lastTick=sample.CounterTick;

  if(!sample.Probe){
   candidate=status=Diagnosis.NoProbe;
   consecutive=0;
   return;
  }

  if(status==Diagnosis.NoAdapter||status==Diagnosis.ReadUnavailable||status==Diagnosis.NoProbe)
   status=Diagnosis.Starting;

  bool weak=sample.Wifi&&sample.Signal>=0&&sample.Signal<45;
  bool silent=double.IsNaN(sample.Ping);
  bool slow=MeasurementTiming.IsSlow(sample.Ping,threshold);
  var observed=weak&&(silent||slow)?Diagnosis.WifiAndDelay:
   silent?Diagnosis.RouterSilent:slow?Diagnosis.RouterSlow:weak?Diagnosis.WeakWifi:Diagnosis.RouterSteady;

  if(candidate!=observed){candidate=observed;consecutive=1;}
  else if(consecutive<RequiredSamples)consecutive++;
  if(consecutive<RequiredSamples)return;
  if(observed==Diagnosis.RouterSteady){
   if(IsProblem(status)||wasDisconnected){
    recoveredAt=sample.At;recoveredTick=sample.CounterTick;
    status=Diagnosis.Recovered;
    wasDisconnected=false;
   }else if(status!=Diagnosis.Recovered)status=observed;
  }else{
   status=observed;
   wasDisconnected=false;
  }
 }
}
}
