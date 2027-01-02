using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Pulse {
internal partial class MainWindow {
 readonly List<IncidentPoint> incidentPoints=new List<IncidentPoint>();
 ConnectionIncident selectedIncident;
 Plot incidentPlot;
 bool incidentDetailsExpanded,selectedIncidentFrozen;

 void RememberIncidentPoint(Sample sample){
  if(sample!=null)sample.AlertThreshold=widgetOptions.AlertThreshold;
  var point=new IncidentPoint(sample,DateTime.Now);
  if(incidentPoints.Count>0&&point.At<=incidentPoints.Last().At){
   incidentPoints.Clear();selectedIncidentFrozen=selectedIncident!=null;
  }
  incidentPoints.Add(point);
  if(incidentPoints.Count>480)incidentPoints.RemoveAt(0);
 }

 static string IncidentDuration(ConnectionIncident incident){
  int seconds=(int)Math.Round((incident.LastBad-incident.Start).TotalSeconds);
  if(seconds==0)return Bi("1 замер","1 reading");
  return seconds<60?seconds+" "+(Locale.English?"s":"с"):seconds/60+" "+L("мин")+" "+seconds%60+" "+(Locale.English?"s":"с");
 }

 static string IncidentPeak(ConnectionIncident incident){
  return double.IsNaN(incident.Peak)?L("Нет ответа"):F(incident.Peak)+" "+Locale.Ms;
 }

 static string IncidentWifi(ConnectionIncident incident){
  if(!incident.HasWifi)return L("Кабель");
  return double.IsNaN(incident.LowestWifi)?L("Нет данных"):F(incident.LowestWifi)+" %";
 }

 static string IncidentSummary(ConnectionIncident incident){
  return L("Начало")+" "+incident.Start.ToString("HH:mm:ss")+" · "+IncidentDuration(incident)+" · "+Bi("Пик","Peak")+" "+IncidentPeak(incident)+" · "+L("Мин. Wi-Fi")+" "+IncidentWifi(incident);
 }

 Grid IncidentFacts(ConnectionIncident incident){
  return Columns(new[]{1.0,1,1,1},IncidentFact("Начало",incident.Start.ToString("HH:mm:ss")),
   IncidentFact(Bi("Интервал замеров","Reading span"),IncidentDuration(incident)),IncidentFact("Пик пинга",IncidentPeak(incident)),
   IncidentFact("Мин. Wi-Fi",IncidentWifi(incident)));
 }

 StackPanel IncidentFact(string label,string value){
  var metric=T(value,18,fg,true);metric.Margin=M(3,0);
  return Stack(T(label,12,sub),metric);
 }

 static string IncidentObservation(ConnectionIncident incident){
  switch(incident.Diagnosis){
   case Diagnosis.WifiAndDelay:return Bi("Слабый Wi-Fi совпал со сбоем.","Weak Wi-Fi coincided with the disruption.");
   case Diagnosis.RouterSilent:return Bi("Роутер пропускал ответы.","The router missed replies.");
   case Diagnosis.RouterSlow:return Bi("Роутер отвечал медленнее.","The router responded more slowly.");
   default:return L(DiagnosisTitle(incident.Diagnosis));
  }
 }
 Button IncidentCard(ConnectionIncident incident){
  var title=T(incident.Open?(paused?Bi("Последний замер","Last reading"):Bi("Сбой продолжается","Disruption ongoing")):Bi("Сбой связи","Connection disruption"),14,amber,true);
  var action=T(Bi("Посмотреть сбой ↗","View disruption ↗"),13,purple,true);
  var button=Btn("",()=>OpenIncident(incident),true,null,true);
  button.Tag=incident.Start;
  button.Margin=M(0,8);
  button.Padding=new Thickness(14,10,14,10);
  button.Content=Stack(Between(title,action),CompactNote(incident.Start.ToString("HH:mm:ss")+" · "+IncidentObservation(incident)));
  System.Windows.Automation.AutomationProperties.SetName(button,title.Text+". "+incident.Start.ToString("HH:mm:ss")+". "+IncidentObservation(incident)+" "+action.Text);
  return button;
 }

 void OpenIncident(ConnectionIncident incident){
  selectedIncident=incident;incidentPlot=null;incidentDetailsExpanded=false;selectedIncidentFrozen=false;
  Draw();view.ScrollToTop();
 }

 void RefreshSelectedIncident(){
  if(selectedIncident==null||selectedIncidentFrozen)return;
  var latest=ConnectionIncident.Find(incidentPoints).FirstOrDefault(i=>i.Start==selectedIncident.Start&&i.Connection==selectedIncident.Connection);
  // While the card is open, update the post-incident window as real readings arrive.
  // Retain the already observed snapshot if it ages out of the list.
  if(latest!=null)selectedIncident=latest;
 }

 string IncidentContext(ConnectionIncident incident){
  int before=(int)Math.Round((incident.Start-incident.Segment.First().At).TotalSeconds);
  int after=(int)Math.Round((incident.Segment.Last().At-incident.LastBad).TotalSeconds);
  string seconds=Locale.English?" s":" с";
  string missing=L("Нет данных");
  return Bi("Запись до сбоя: ","Before: ")+(before>0?before+seconds:missing)+
   Bi(" · После: "," · After: ")+(after>0?after+seconds:incident.Open?(paused?Bi("замеры на паузе","readings paused"):selectedIncidentFrozen?missing:Bi("ещё идёт","in progress")):missing);
 }

 void IncidentGraph(ConnectionIncident incident,StackPanel panel){
  panel.Children.Add(Between(T(Bi("Сбой связи · ","Disruption · ")+incident.Start.ToString("HH:mm:ss"),18,fg,true),Btn("← К карточкам",()=>OpenIncident(null))));
  panel.Children.Add(T(Bi("Что заметил Pinglo","What Pinglo observed"),13,sub,true));
  panel.Children.Add(CompactNote(IncidentObservation(incident)));
  panel.Children.Add(T(Bi("Что изменилось","What changed"),13,sub,true));
  var changes=NetworkDiffSummary(incident.Diff);
  if(incident.Diff.Changes.Count>0)changes+=". "+Bi("Отмечено рядом по времени, но это не доказывает причину.","Observed around the disruption; this does not establish a cause.");
  panel.Children.Add(CompactNote(changes));
  panel.Children.Add(T(Bi("Что проверить","What to check"),13,sub,true));
  panel.Children.Add(CompactNote(DiagnosisAdvice(incident.Diagnosis)));
  if(!incident.Recovered&&!incident.Open)panel.Children.Add(CompactNote(Bi("Нет данных о восстановлении этой связи.","No recovery reading for this connection.")));
  var facts=IncidentFacts(incident);facts.Margin=M(8,6);
  var readout=T("",12,sub);
  var graph=new Plot(incident.Segment.Select(x=>x.Ping).ToArray(),incident.Segment.Select(x=>double.NaN).ToArray(),purple,blue,sub,edge){
   Height=174,Margin=M(8,6),Times=incident.Segment.Select(x=>x.At).ToArray(),PingMode=true,Readout=readout,
   HighlightedStart=incident.Start,HighlightedEnd=incident.LastBad
  };
  var oldPlot=incidentPlot;
  graph.RestoreMarker(oldPlot==null?incident.Marker:oldPlot.SelectedTime??incident.Marker);
  incidentPlot=graph;
  var detailContent=Stack(facts,Desc(IncidentContext(incident)),Desc(incident.Recovered?Bi("Первый нормальный ответ: ","First normal reply: ")+incident.End.ToString("HH:mm:ss"):Bi("Нормальный ответ после сбоя пока не зафиксирован.","No normal recovery reply was recorded.")),Between(T("До роутера · мс",12,sub),readout),graph,
   Desc(Bi("Цветом выделен сбой. Маркер можно двигать мышью или стрелками.","The disruption is highlighted. Move the marker with the mouse or arrow keys.")),
   NetworkDiffDetails(incident.Diff));
  var details=new Expander{Template=disclosure.Value,Header=Bi("График и детали","Chart and details"),Foreground=B(fg),IsExpanded=incidentDetailsExpanded,Content=detailContent};
  details.Expanded+=delegate{incidentDetailsExpanded=true;FadeIn(detailContent);};details.Collapsed+=delegate{incidentDetailsExpanded=false;};
  panel.Children.Add(details);
 }

}
}
