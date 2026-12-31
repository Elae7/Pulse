using System;
using System.Collections.Generic;

namespace Pulse {
internal struct LinkQuality {
 internal int Attempts, Missed;
 internal double Jitter;
 internal double MissedPercent {get{return Attempts==0?double.NaN:100.0*Missed/Attempts;}}

 internal static LinkQuality Measure(IEnumerable<Sample> readings) {
  var result=new LinkQuality{Jitter=double.NaN};
  Sample previous=null;
  double delta=0;
  int pairs=0;
  foreach(var sample in readings){
   if(sample.Probe){
    result.Attempts++;
    if(double.IsNaN(sample.Ping))result.Missed++;
    else if(previous!=null&&previous.Probe&&!double.IsNaN(previous.Ping)&&
      sample.Id==previous.Id&&sample.At>previous.At&&(sample.At-previous.At).TotalSeconds<=15){
     delta+=Math.Abs(sample.Ping-previous.Ping);
     pairs++;
    }
   }
   previous=sample;
  }
  if(pairs>0)result.Jitter=delta/pairs;
  return result;
 }
}
}
