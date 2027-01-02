using System;
using System.Diagnostics;
namespace Pulse {
internal static class MeasurementTiming {
 internal const double LiveAgeSeconds=15;
 internal static bool Fresh(long tick,DateTime at,long clock,DateTime current,double limit){
  double wall=(current-at).TotalSeconds,age=Seconds(tick,at,clock,current);
  return wall>=0&&age>=0&&wall<=limit&&age<=limit&&Math.Abs(wall-age)<=2;
 }
 internal static bool AcceptEpoch(int revision,int currentRevision,int networkRevision,int observedNetworkRevision,bool paused,bool exiting,string adapter,string currentAdapter){return !paused&&!exiting&&revision==currentRevision&&networkRevision==observedNetworkRevision&&adapter==currentAdapter;}
 internal static bool CanStart(long last,long clock){return last==0||clock<last||clock-last>=Stopwatch.Frequency;}
 internal static double Seconds(long beforeTick,DateTime before,long afterTick,DateTime after){
  return beforeTick>0&&afterTick>0?(afterTick-beforeTick)/(double)Stopwatch.Frequency:(after-before).TotalSeconds;
 }
 // The chart and incident labels use wall time. Reject jumps/reversals even
 // when the monotonic counter is healthy, and reject real sleep/read gaps.
 internal static bool WallContinuous(long beforeTick,DateTime before,long afterTick,DateTime after){
  double dt=Seconds(beforeTick,before,afterTick,after);
  double wall=(after-before).TotalSeconds;
  return dt>0&&dt<=15&&wall>0&&wall<=15&&Math.Abs(wall-dt)<=2;
 }
 internal static double Seconds(Sample before,Sample after){return Seconds(before.CounterTick,before.At,after.CounterTick,after.At);}
 internal static bool Continuous(Sample before,Sample after){
  return before.Id==after.Id&&WallContinuous(before.CounterTick,before.At,after.CounterTick,after.At);
 }
 internal static bool IsSlow(double ping,int threshold){return !double.IsNaN(ping)&&ping>threshold;}
}
}
