using System;
using System.Collections.Generic;
using System.Linq;

namespace Pulse {
internal enum NetworkField { Adapter, Wifi, AccessPoint, LocalIp, Gateway, Dns, Tunnel }

// A small, immutable copy of settings already returned by Network.Read. No extra reads,
// interface handles, device lists, capture, network requests or persistence are needed.
internal sealed class NetworkSnapshot {
 readonly string[] values;
 internal readonly bool Wifi;
 internal NetworkSnapshot(Sample s){
  Wifi=s.Wifi;
  values=new[]{
   Known(s.AdapterId)??Known(s.Adapter),
   Wifi?Known(s.Ssid)==null?null:"Wi-Fi: "+s.Ssid:"Ethernet",
   Wifi?Known(s.Bssid)==null?null:s.Bssid.Trim().ToUpperInvariant():null,
   Known(s.Ip),Known(s.Gateway),Normalize(Known(s.PrivacyDns)??Known(s.Dns)),
   // An empty tunnel string is a valid observation: Windows reported no matching active tunnel.
   s.Tunnel==null||s.Tunnel=="Нет данных"?null:s.Tunnel.Length==0?"":Normalize(s.Tunnel)
  };
 }
 internal string Value(NetworkField field){return values[(int)field];}
 static string Known(string s){return string.IsNullOrWhiteSpace(s)||s=="—"||s=="Нет данных"?null:s.Trim();}
 static string Normalize(string s){
  return s==null?null:string.Join(", ",s.Split(',').Select(x=>x.Trim()).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase));
 }
}
internal sealed class ObservedNetworkChange {
 internal readonly NetworkField Field;
 internal readonly string Before,After;
 internal readonly DateTime At;
 internal ObservedNetworkChange(NetworkField field,string before,string after,DateTime at){Field=field;Before=before;After=after;At=at;}
}
internal sealed class NetworkDiff {
 internal readonly List<ObservedNetworkChange> Changes=new List<ObservedNetworkChange>();
 internal int Compared;
 internal bool Incomplete;
 internal static NetworkDiff Compare(IList<IncidentPoint> points,int first,int last){
  var result=new NetworkDiff();
  if(first<0||last>=points.Count||first>=last){result.Incomplete=true;return result;}
  for(int n=first+1;n<=last;n++){
   var before=points[n-1];var after=points[n];
   if(before.Network==null||after.Network==null||!MeasurementTiming.WallContinuous(before.Tick,before.At,after.Tick,after.At)){result.Incomplete=true;continue;}
   for(int i=0;i<7;i++){
    var field=(NetworkField)i;
    // Ethernet has no Wi-Fi access point; absence is not an unavailable data field.
    if(field==NetworkField.AccessPoint&&(!before.Network.Wifi||!after.Network.Wifi))continue;
    string a=before.Network.Value(field),b=after.Network.Value(field);
    if(a==null||b==null){result.Incomplete=true;continue;}
    result.Compared++;
    if(!String.Equals(a,b,StringComparison.Ordinal))result.Changes.Add(new ObservedNetworkChange(field,a,b,after.At));
   }
  }
  return result;
 }
 internal static NetworkDiff Recent(IList<IncidentPoint> points){
  int last=points.Count-1;
  if(last<0)return Compare(points,0,-1);
  int first=last;var cutoff=points[last].At.AddMinutes(-5);
  while(first>0&&points[first-1].At>=cutoff&&points[first-1].At<points[first].At)first--;
  return Compare(points,first,last);
 }
}
}
