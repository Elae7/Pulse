using System;
using System.Collections.Generic;
using System.Linq;

namespace Pulse {
// Deterministic fixtures shared by the existing offline --self-test. No Windows calls.
internal static class IncidentDataChecks {
 static readonly DateTime Start=new DateTime(2026,1,1);
 static Sample Reading(int second,double ping,string connection="A",string dns="192.0.2.1, 192.0.2.2",string tunnel=""){
  return new Sample{At=Start.AddSeconds(second),Id=connection,AdapterId="adapter",Ip="192.0.2.18",Gateway="192.0.2.1",PrivacyDns=dns,
   Tunnel=tunnel,Wifi=true,Ssid="Network A",Bssid="02:00:00:00:00:02",Signal=82,Probe=true,Ping=ping};
 }
 static IncidentPoint Point(Sample s){return new IncidentPoint(s,s.At);}
 internal static bool Run(){
  var points=new List<IncidentPoint>();
  for(int second=0;second<=100;second+=4){
   string dns=second>=36?"192.0.2.53":second>=32?"192.0.2.2, 192.0.2.1":"192.0.2.1, 192.0.2.2";
   var sample=Reading(second,second==40?120:second==44?130:second==60?double.NaN:10,"A",dns,second==52?"Test VPN":"");
   if(second==60)sample.Signal=20;
   points.Add(Point(sample));
  }
  var episodes=ConnectionIncident.Find(points);
  if(episodes.Count!=2)return false;
  var first=episodes[1];
  // The graph retains ~30 seconds of real context on either side, but the diagnosis
  // and highlight exclude the unrelated later silent/weak-Wi-Fi event.
  if(first.Start!=Start.AddSeconds(40)||first.End!=Start.AddSeconds(48)||first.LastBad!=Start.AddSeconds(44)||
     first.Marker!=Start.AddSeconds(44)||first.Segment.First().At!=Start.AddSeconds(12)||first.Segment.Last().At!=Start.AddSeconds(72)||
     first.Diagnosis!=Diagnosis.RouterSlow||first.Peak!=130||first.LowestWifi!=82||!first.Recovered)return false;
  var changes=first.Diff.Changes;
  if(changes.Count!=3||changes.Count(c=>c.Field==NetworkField.Dns)!=1||changes.Count(c=>c.Field==NetworkField.Tunnel)!=2||first.Diff.Incomplete)return false;
  // Detect repeated changes returning to the original setting and compare real adjacent
  // network transitions, not only the two endpoints.
  var old=Reading(0,10);var after=Reading(4,140,"B","192.0.2.53","Test VPN");
  after.Ssid="Network B";after.AdapterId="new-adapter";after.Ip="192.0.2.44";after.Gateway="192.0.2.3";after.Bssid="02:00:00:00:00:03";
  var oldPoint=Point(old);old.PrivacyDns="mutated";
  var crossed=new List<IncidentPoint>{oldPoint,Point(after),new IncidentPoint(null,Start.AddSeconds(8)),Point(Reading(12,10,"C","192.0.2.99")),Point(Reading(32,10,"D","192.0.2.100"))};
  var crossDiff=NetworkDiff.Compare(crossed,0,crossed.Count-1);
  if(!crossDiff.Incomplete||crossDiff.Changes.Count!=7||crossDiff.Changes.First(x=>x.Field==NetworkField.Dns).Before!="192.0.2.1, 192.0.2.2")return false;
  var crossedIncident=ConnectionIncident.Find(crossed).Single();
  if(crossedIncident.Segment.Length!=1||crossedIncident.Recovered||crossedIncident.Diff.Changes.Count!=7)return false;
  // One observation, missing reads, or unknown values do not claim stability or invent changes.
  var empty=NetworkDiff.Recent(new List<IncidentPoint>());
  if(empty.Compared!=0||!empty.Incomplete||empty.Changes.Count!=0)return false;
  var missing=Reading(4,10);missing.PrivacyDns=null;missing.Tunnel="Нет данных";
  var partial=NetworkDiff.Compare(new List<IncidentPoint>{Point(Reading(0,10)),Point(missing)},0,1);
  if(!partial.Incomplete||partial.Changes.Count!=0||partial.Compared<=0)return false;
  // Identical DNS sets in a different order do not trigger notices.
  var same=NetworkDiff.Compare(new List<IncidentPoint>{Point(Reading(0,10)),Point(Reading(4,10,"A","192.0.2.2, 192.0.2.1"))},0,1);
  if(same.Changes.Count!=0||same.Incomplete||same.Compared!=7)return false;
  // A backward wall-clock adjustment creates a new observation epoch.
  var revertedClock=new List<IncidentPoint>{Point(Reading(800,150)),Point(Reading(804,10)),Point(Reading(0,10)),Point(Reading(4,180))};
  var afterClockChange=ConnectionIncident.Find(revertedClock);
  return afterClockChange.Count==1&&afterClockChange[0].Start==Start.AddSeconds(4)&&NetworkDiff.Recent(revertedClock).Changes.Count==0;
 }
}
}
