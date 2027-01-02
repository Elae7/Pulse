using System;
using System.Collections.Generic;

namespace Pulse {
internal struct IncidentPoint {
 internal readonly DateTime At;
 internal readonly long Tick;
 internal readonly int Threshold;
 internal readonly string Connection;
 internal readonly double Ping,Signal;
 internal readonly bool Probe,Wifi;
 internal readonly NetworkSnapshot Network;

 internal IncidentPoint(Sample sample,DateTime observedAt){
  At=sample==null?observedAt:sample.At;
  Tick=sample==null?0:sample.CounterTick;
  Threshold=sample==null?100:sample.AlertThreshold;
  Connection=sample==null?null:sample.Id;
  Ping=sample==null?double.NaN:sample.Ping;
  Signal=sample==null?double.NaN:sample.Signal;
  Probe=sample!=null&&sample.Probe;
  Wifi=sample!=null&&sample.Wifi;
  Network=sample==null?null:new NetworkSnapshot(sample);
 }

 internal bool IsBad {get{return Probe&&(double.IsNaN(Ping)||MeasurementTiming.IsSlow(Ping,Threshold));}}

 internal bool IsContinuousWith(IncidentPoint previous){
  return Connection!=null&&Connection==previous.Connection&&MeasurementTiming.WallContinuous(previous.Tick,previous.At,Tick,At);
 }
 internal bool Follows(IncidentPoint previous){
  // A changed threshold is a new classification epoch, not recovered latency.
  return Probe&&previous.Probe&&Threshold==previous.Threshold&&IsContinuousWith(previous);
 }
}

internal sealed class ConnectionIncident {
 internal readonly DateTime Start,End,LastBad,Marker;
 internal readonly string Connection;
 internal readonly double Peak,LowestWifi;
 internal readonly bool HasWifi,Open,Recovered;
 internal readonly NetworkDiff Diff;
 internal readonly IncidentPoint[] Segment;

 internal ConnectionIncident(List<IncidentPoint> points,int first,int last,int recovered){
  Start=points[first].At;
  Connection=points[first].Connection;
  LastBad=points[last].At;
  Recovered=recovered>=0;
  End=points[Recovered?recovered:last].At;
  Open=last==points.Count-1;
  Peak=double.NaN;
  LowestWifi=double.NaN;
  Marker=Start;

  for(int i=first;i<=last;i++){
   var point=points[i];
   if(!double.IsNaN(point.Ping)&&(double.IsNaN(Peak)||point.Ping>Peak)){
    Peak=point.Ping;
    Marker=point.At;
   }
   if(!point.Wifi)continue;
   HasWifi=true;
   if(!double.IsNaN(point.Signal)&&(double.IsNaN(LowestWifi)||point.Signal<LowestWifi))LowestWifi=point.Signal;
  }

  // Only genuinely measured, contiguous probes on this connection belong on the graph.
  int from=first,through=Recovered?recovered:last;
  while(from>0&&points[from-1].At>=Start.AddSeconds(-30)&&points[from].Follows(points[from-1]))from--;
  while(through+1<points.Count&&points[through+1].At<=LastBad.AddSeconds(30)&&points[through+1].Follows(points[through]))through++;
  Segment=points.GetRange(from,through-from+1).ToArray();
  // Configuration changes can explain why a connection changed, so compare adjacent
  // observed settings across connection IDs too. NetworkDiff never bridges missing reads or gaps.
  int before=first,after=Recovered?recovered:last;
  while(before>0&&points[before-1].At>=Start.AddSeconds(-30)&&points[before-1].At<points[before].At)before--;
  while(after+1<points.Count&&points[after+1].At<=LastBad.AddSeconds(30)&&points[after+1].At>points[after].At)after++;
  Diff=NetworkDiff.Compare(points,before,after);
 }

 internal Diagnosis Diagnosis {
  get {
   int first=Array.FindIndex(Segment,x=>x.At==Start);
   int last=Array.FindIndex(Segment,x=>x.At==LastBad);
   return Diagnostics.Assess(Segment,first,last);
  }
 }

 // Dashboard only needs a timestamp. Build full segments and diffs when the user opens history.
 internal static DateTime? LatestStart(List<IncidentPoint> points){
  if(points.Count==0)return null;
  int end=points.Count-1;
  var cutoff=points[end].At.AddMinutes(-5);
  for(int i=end;i>=0;i--){
   if(i<end&&points[i].At>=points[i+1].At)return null;
   if(points[i].IsBad){
    bool recovered=i<end&&points[i+1].Follows(points[i]);
    if(points[recovered?i+1:i].At<cutoff)return null;
    while(i>0&&points[i-1].IsBad&&points[i].Follows(points[i-1]))i--;
    return points[i].At;
   }
   if(points[i].At<cutoff)return null;
  }
  return null;
 }
 internal static List<ConnectionIncident> Find(List<IncidentPoint> points){
  var incidents=new List<ConnectionIncident>();
  if(points.Count==0)return incidents;
  DateTime cutoff=points[points.Count-1].At.AddMinutes(-5);
  // A wall-clock correction must not pull future-stamped readings from an earlier clock epoch into the latest five minutes.
  int i=points.Count-1;
  while(i>0&&points[i-1].At<points[i].At)i--;
  while(i<points.Count){
   if(!points[i].IsBad){i++;continue;}
   int first=i++;
   while(i<points.Count&&points[i].IsBad&&points[i].Follows(points[i-1]))i++;
   int last=i-1;
   int recovered=i<points.Count&&!points[i].IsBad&&points[i].Follows(points[last])?i:-1;
   if(points[recovered>=0?recovered:last].At>=cutoff)incidents.Add(new ConnectionIncident(points,first,last,recovered));
  }
  incidents.Reverse();
  return incidents;
 }
}

}
