using System;
using System.Diagnostics;
namespace Pulse {
internal static class MeasurementTiming {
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
  double dt=Seconds(before,after);
  return before.Id==after.Id&&dt>0&&dt<=15;
 }
 internal static bool IsSlow(double ping,int threshold){return !double.IsNaN(ping)&&ping>threshold;}
}
}
