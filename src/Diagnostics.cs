using System;
using System.Collections.Generic;

namespace Pulse {
internal enum Diagnosis { Starting, NoAdapter, ReadUnavailable, NoProbe, WeakWifi, WifiAndDelay, RouterSilent, RouterSlow, RouterSteady, Recovered, Paused }

// Pure rules. The caller supplies observations from the selected interface.
internal static class Diagnostics {
 internal static Diagnosis Assess(IList<IncidentPoint> points, int first, int last) {
  if(first>last)return Diagnosis.Starting;
  if(!points[last].Probe)return Diagnosis.NoProbe;
  int replies=0, unanswered=0, slow=0, weak=0, weakAndBad=0;
  for(int i=last;i>=first;i--) {
   var point=points[i];
   if(i<last&&(!points[i+1].Follows(point)))break;
   bool weakSignal=point.Wifi&&!double.IsNaN(point.Signal)&&point.Signal>=0&&point.Signal<45;
   if(weakSignal)weak++;
   if(!point.Probe)break;
   if(double.IsNaN(point.Ping))unanswered++;
   else {
    replies++;
    if(MeasurementTiming.IsSlow(point.Ping,point.Threshold))slow++;
   }
   if(weakSignal&&point.IsBad)weakAndBad++;
  }
  if(weakAndBad>0)return Diagnosis.WifiAndDelay;
  if(unanswered>0)return Diagnosis.RouterSilent;
  if(slow>0)return Diagnosis.RouterSlow;
  if(weak>=2)return Diagnosis.WeakWifi;
  return replies<3?Diagnosis.Starting:Diagnosis.RouterSteady;
 }
}
}
