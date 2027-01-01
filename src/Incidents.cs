using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Pulse {
internal struct IncidentPoint {
 internal readonly DateTime At;
 internal readonly string Connection;
 internal readonly double Ping,Signal;
 internal readonly bool Probe,Wifi;

 internal IncidentPoint(Sample sample,DateTime observedAt){
  At=sample==null?observedAt:sample.At;
  Connection=sample==null?null:sample.Id;
  Ping=sample==null?double.NaN:sample.Ping;
  Signal=sample==null?double.NaN:sample.Signal;
  Probe=sample!=null&&sample.Probe;
  Wifi=sample!=null&&sample.Wifi;
 }

 internal bool IsBad {get{return Probe&&(double.IsNaN(Ping)||Ping>=100);}}

 internal bool IsContinuousWith(IncidentPoint previous){
  return Connection!=null&&Connection==previous.Connection&&At>previous.At&&(At-previous.At).TotalSeconds<=15;
 }
 internal bool Follows(IncidentPoint previous){
  return Probe&&previous.Probe&&IsContinuousWith(previous);
 }
}

internal sealed class ConnectionIncident {
 internal readonly DateTime Start,End,Marker;
 internal readonly double Peak,LowestWifi;
 internal readonly bool HasWifi,Open;
 internal readonly IncidentPoint[] Segment;

 internal ConnectionIncident(List<IncidentPoint> points,int first,int last,int recovered){
  Start=points[first].At;
  End=points[recovered>=0?recovered:last].At;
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

  int from=first>0&&points[first].Follows(points[first-1])?first-1:first;
  int through=recovered>=0?recovered:last;
  Segment=points.GetRange(from,through-from+1).ToArray();
 }

 internal static List<ConnectionIncident> Find(List<IncidentPoint> points){
  var incidents=new List<ConnectionIncident>();
  if(points.Count==0)return incidents;
  DateTime cutoff=points[points.Count-1].At.AddMinutes(-5);
  int i=0;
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

internal partial class MainWindow {
 readonly List<IncidentPoint> incidentPoints=new List<IncidentPoint>();
 ConnectionIncident selectedIncident;
 Plot incidentPlot;

 void RememberIncidentPoint(Sample sample){
  incidentPoints.Add(new IncidentPoint(sample,DateTime.Now));
  if(incidentPoints.Count>480)incidentPoints.RemoveAt(0);
 }

 static string IncidentDuration(ConnectionIncident incident){
  int seconds=(int)Math.Round((incident.End-incident.Start).TotalSeconds);
  if(seconds==0)return "1 замер";
  return seconds<60?seconds+" "+(Locale.English?"s":"с"):seconds/60+" "+L("мин")+" "+seconds%60+" "+(Locale.English?"s":"с");
 }

 static string IncidentPeak(ConnectionIncident incident){
  return double.IsNaN(incident.Peak)?"Нет ответа":F(incident.Peak)+" "+Locale.Ms;
 }

 static string IncidentWifi(ConnectionIncident incident){
  if(!incident.HasWifi)return "Кабель";
  return double.IsNaN(incident.LowestWifi)?"Нет данных":F(incident.LowestWifi)+" %";
 }

 static string IncidentSummary(ConnectionIncident incident){
  return "Начало "+incident.Start.ToString("HH:mm:ss")+" · "+IncidentDuration(incident)+" · Пик "+IncidentPeak(incident)+" · Мин. Wi-Fi "+IncidentWifi(incident);
 }

 Grid IncidentFacts(ConnectionIncident incident){
  return Columns(new[]{1.0,1,1,1},IncidentFact("Начало",incident.Start.ToString("HH:mm:ss")),
   IncidentFact("Длительность",IncidentDuration(incident)),IncidentFact("Пик пинга",IncidentPeak(incident)),
   IncidentFact("Мин. Wi-Fi",IncidentWifi(incident)));
 }

 StackPanel IncidentFact(string label,string value){
  var metric=T(value,18,fg,true);metric.Margin=M(3,0);
  return Stack(T(label,12,sub),metric);
 }

 Button IncidentCard(ConnectionIncident incident){
  var title=T(incident.Open?(paused?"На последнем замере":"Сбой продолжается"):"Сбой связи",14,amber,true);
  var action=T("Открыть на графике ↗",13,purple,true);
  var facts=IncidentFacts(incident);facts.Margin=M(8,0);
  var button=Btn("",()=>OpenIncident(incident),true,null,true);
  button.Tag=incident.Start;
  button.Margin=M(0,8);
  button.Padding=new Thickness(14,10,14,12);
  button.Content=Stack(Between(title,action),facts);
  System.Windows.Automation.AutomationProperties.SetName(button,title.Text+". "+IncidentSummary(incident)+". Открыть на графике.");
  return button;
 }

 void OpenIncident(ConnectionIncident incident){
  selectedIncident=incident;incidentPlot=null;
  Draw();view.ScrollToTop();
  if(incidentPlot!=null)incidentPlot.Focus();
 }

 void IncidentGraph(ConnectionIncident incident,StackPanel panel){
  var title=T("График сбоя",18,fg,true);
  panel.Children.Add(Between(title,Btn("← К карточкам",()=>OpenIncident(null))));
  var facts=IncidentFacts(incident);facts.Margin=M(12,6);panel.Children.Add(facts);
  var readout=T("",12,sub);
  var graph=new Plot(incident.Segment.Select(x=>x.Ping).ToArray(),incident.Segment.Select(x=>double.NaN).ToArray(),purple,blue,sub,edge){
   Height=174,Margin=M(8,6),Times=incident.Segment.Select(x=>x.At).ToArray(),PingMode=true,Readout=readout,
   HighlightedStart=incident.Start,HighlightedEnd=incident.End
  };
  var oldPlot=incidentPlot;
  graph.RestoreMarker(oldPlot==null?incident.Marker:oldPlot.SelectedTime);
  incidentPlot=graph;
  panel.Children.Add(Between(T("До роутера · мс",12,sub),readout));
  panel.Children.Add(graph);
  int first=Array.FindIndex(incident.Segment,x=>x.At==incident.Start);
  int last=Array.FindLastIndex(incident.Segment,x=>x.IsBad);
  var diagnosis=Diagnostics.Assess(incident.Segment,first,last);
  string summary=diagnosis==Diagnosis.RouterSilent?"Роутер пропускал ответы":
   diagnosis==Diagnosis.RouterSlow?"Роутер отвечал медленно":DiagnosisTitle(diagnosis);
  panel.Children.Add(T(summary,16,purple,true));
  panel.Children.Add(Desc(DiagnosisAdvice(diagnosis)));
  panel.Children.Add(Desc("Цветом выделен сбой. Маркер можно двигать мышью или стрелками."));
 }
}
}
