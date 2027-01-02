using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Pulse {
internal partial class MainWindow {
 int labTab;
 List<Sample> baseline;
 string[] sockets,priorSockets;
 string portMessage="Нажми «Снять список». Данные поступают только из Windows.";
 bool changedOnly;

 static List<Sample> WindowOf(List<Sample> source){
  if(source.Count==0)return new List<Sample>();
  DateTime end=source.Last().At;
  return source.Where(s=>s.At>=end.AddMinutes(-5)&&s.Probe).ToList();
 }
 static double Percentile95(List<Sample> values){
  var sorted=values.Select(x=>x.Ping).Where(v=>!double.IsNaN(v)).OrderBy(v=>v).ToArray();
  return sorted.Length==0?double.NaN:sorted[(int)Math.Ceiling(sorted.Length*.95)-1];
 }
 static string Result(List<Sample> values){
  if(values.Count==0)return "Нет проверок роутера";
  return values.Count+" зам.   /   P95 "+F(Percentile95(values))+" мс   /   без ответа "+values.Count(s=>double.IsNaN(s.Ping));
 }
 static string[] Changes(string[] before,string[] after){
  return after.Except(before).Select(x=>"+  "+x).Concat(before.Except(after).Select(x=>"−  "+x)).ToArray();
 }
 static string Port(string kind,IPEndPoint ep){
  var ip=ep.Address;
  string scope=IPAddress.IsLoopback(ip)?"Только ПК":ip.Equals(IPAddress.Any)||ip.Equals(IPAddress.IPv6Any)?"Все интерфейсы":"Один интерфейс";
  return kind+"   "+ep.Port.ToString().PadLeft(5)+"    "+scope.PadRight(19)+" "+ip;
 }
 void ReadPorts(){
  try{
   var os=IPGlobalProperties.GetIPGlobalProperties();
   var listeners=os.GetActiveTcpListeners();
   var data=listeners.Select(x=>Port("TCP",x))
    .Concat(os.GetActiveUdpListeners().Select(x=>Port("UDP",x))).Distinct().OrderBy(x=>x).ToArray();
   string common=string.Join(", ",listeners.Select(x=>x.Port).Where(n=>new[]{80,443,22,3389,445}.Contains(n)).Distinct().OrderBy(n=>n));
   priorSockets=sockets;sockets=data;
   changedOnly=priorSockets!=null;
   portMessage=DateTime.Now.ToString("HH:mm:ss")+"   /   "+data.Length+" привязок. Внешняя доступность не проверялась."+"\nTCP 22, 80, 443, 445, 3389  ·  слушают на ПК: "+(common.Length==0?"нет":common);
  }catch(NetworkInformationException){portMessage="Windows не вернула список. Предыдущий снимок сохранён.";}
  Draw();
 }
 static string Incident(Sample s){
  return s.At.ToString("HH:mm:ss")+"     "+(double.IsNaN(s.Ping)?"Нет ответа":F(s.Ping)+" мс")+
   (s.Wifi?"     Wi-Fi "+F(s.Signal)+" %":"     Ethernet")+"     ↓ "+F(s.Down)+" Мбит/с";
 }
 static string Detail(List<Sample> values){
  var answered=values.Where(x=>!double.IsNaN(x.Ping)).OrderByDescending(x=>x.Ping).FirstOrDefault();
  if(answered==null)return values.Count>0?"Роутер не ответил. Возможно, он блокирует ICMP.":"Дождись проверки частного шлюза.";
  return "Пик   "+Incident(answered);
 }
 void Lab(DateTime? incidentCardTime){
  var tabs=Line(
    Btn(Bi("Обзор","Overview"),()=>{labTab=4;Draw();},labTab==4,"Подключения и защита ПК"),
    Btn("Сбои",()=>{labTab=0;OpenIncident(null);},labTab==0),
    Btn("До и после",()=>{labTab=1;Draw();},labTab==1),
    Btn("Порты ПК",()=>{labTab=2;Draw();},labTab==2),
    Btn("Подключение",()=>{labTab=3;Draw();},labTab==3));
  foreach(Button tab in tabs.Children)tab.Padding=new Thickness(7,7,7,7);
  if(page!=4){var bar=Between(T("Инструменты",16,fg,true),tabs);bar.Margin=M(3,8);body.Children.Add(bar);}
  if(labTab==4){ProTools();return;}
  if(labTab==3){Guard();return;}
  var p=Stack();
  Button focusedCard=null;
  if(labTab==0&&selectedIncident!=null){
   RefreshSelectedIncident();
   IncidentGraph(selectedIncident,p);
   body.Children.Add(PanelBox(p,16));
   return;
  }
  if(labTab==2){
   var tools=Line(Btn("Снять список",ReadPorts,true));
   if(priorSockets!=null)tools.Children.Add(Btn(changedOnly?"Все привязки":"Только изменения",()=>{changedOnly=!changedOnly;Draw();}));
   p.Children.Add(Between(T("TCP / UDP    ·    Этот компьютер",15,green,true),tools));
   p.Children.Add(Desc(portMessage));
   if(sockets!=null){
    var lines=changedOnly?Changes(priorSockets,sockets):sockets;
    var list=new TextBox{Text=lines.Length==0?"Изменений нет":string.Join(Environment.NewLine,lines),IsReadOnly=true,
     Background=B(bg),Foreground=B(fg),BorderThickness=new Thickness(0),Padding=new Thickness(12),
     FontSize=13,FontFamily=new FontFamily("Consolas"),Height=190,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
     HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
    p.Children.Add(list);
   }
   p.Children.Add(Desc("Сделай второй снимок после запуска программы. Плюс — новая привязка, минус — исчезнувшая. Адреса остаются на ПК."));
  }else{
   var values=now==null?new List<Sample>():WindowOf(history);
   string report="Pinglo / Последние 5 минут или меньше"+Environment.NewLine+Result(values)+Environment.NewLine+Detail(values);
   if(labTab==0){
    var incidents=ConnectionIncident.Find(incidentPoints);
    p.Children.Add(Between(T("Сбои за последние 5 минут",18,fg,true),T(L("Сбоев: ")+incidents.Count,13,sub)));
    bool hasRecentProbes=incidentPoints.Count>0&&incidentPoints.Any(point=>point.Probe&&point.At>=incidentPoints.Last().At.AddMinutes(-5));
    if(incidents.Count==0)p.Children.Add(Desc(hasRecentProbes?
     "Сбоев не было. Здесь появятся скачки пинга и пропуски ответов роутера.":"Жду замеров. Сбои появятся здесь."));
    else p.Children.Add(Desc("Нажми на карточку, чтобы узнать, что произошло."));
    foreach(var item in incidents){
     var button=IncidentCard(item);p.Children.Add(button);
     if(item.Start==incidentCardTime)focusedCard=button;
    }
    if(incidents.Count>0)p.Children.Add(Desc("Длительность зависит от интервала замеров."));
    report+=Environment.NewLine+string.Join(Environment.NewLine,incidents.Select(IncidentSummary));
   }else{
    var snap=Btn(baseline==null?"Зафиксировать «до»":"Обновить «до»",()=>{baseline=values.Select(s=>new Sample{At=s.At,Ping=s.Ping,Probe=true}).ToList();Draw();},true);
    snap.IsEnabled=values.Count>=2;
    p.Children.Add(Between(T("Сравни связь в двух местах",16,fg,true),snap));
    p.Children.Add(Desc("Зафиксируй первый замер, перейди ближе к роутеру и подожди. Для сравнения лучше собрать по 5 минут с каждой стороны."));
    p.Children.Add(Pair("До",baseline==null?(values.Count<2?"Нужно два замера":"Можно зафиксировать"):Result(baseline)));
    var after=baseline==null?values:values.Where(x=>x.At>baseline.Last().At).ToList();
    p.Children.Add(Pair(baseline==null?"Сейчас":"После",Result(after)));
    if(baseline!=null){
     var delta=Percentile95(after)-Percentile95(baseline);
     p.Children.Add(Desc(double.IsNaN(Percentile95(baseline))?"В первом периоде нет ответов. Повтори замер.":double.IsNaN(delta)?(paused?"Замеры на паузе":"Жду ответа роутера"):delta==0?"P95 без изменений":"P95 "+(delta>0?"вырос":"снизился")+" на "+F(Math.Abs(delta))+" мс"));
     report="Pinglo / До: "+Result(baseline)+Environment.NewLine+"После: "+Result(after);
    }
   }
   if(labTab==1){
    var meaning=Desc("P95 — задержка, в которую уложились 95% ответов роутера. Пропуски считаются отдельно.");meaning.Margin=M(9,9);p.Children.Add(meaning);
   }
   Button copy=null;copy=Btn("Копировать отчёт без IP и MAC",()=>Copy(report,copy));p.Children.Add(copy);
  }
  body.Children.Add(PanelBox(p,16));
  body.Children.Add(Desc(labTab==0?"Карточки хранятся на время работы Pinglo.":"Снимки хранятся в памяти до выхода."));
  if(focusedCard!=null)focusedCard.Focus();
 }
}
}
