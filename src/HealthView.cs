using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Pulse {
internal partial class MainWindow {
 static string Bi(string ru,string en){return Locale.English?en:ru;}
 static string MetricsJson(LinkQuality quality,double peak,double wifi,int fresh,FlowRow leader){
  Func<double,string> number=x=>double.IsNaN(x)||double.IsInfinity(x)?"null":Math.Round(x,1).ToString(System.Globalization.CultureInfo.InvariantCulture);
  return "{\"schema\":1,\"router_peak_ms\":"+number(peak)+",\"jitter_ms\":"+number(quality.Jitter)+
   ",\"attempts\":"+quality.Attempts+",\"missed\":"+quality.Missed+",\"wifi_pct\":"+number(wifi)+
   ",\"new_records\":"+fresh+",\"top_app_mbps\":"+number(leader==null?double.NaN:(leader.Down+leader.Up)*8e-6)+"}";
 }
 bool healthExpanded,moreChecksExpanded;
 static string WebsiteSummary(ExternalCheck site){
  if(site.SiteCount==0)return Bi("Проверка сайтов недоступна","Website check unavailable");
  if(site.Sites.All(x=>x.Result==ExternalResult.Unavailable))return Bi("Проверка сайтов недоступна","Website check unavailable");
  return Bi("Ответили тестовые сайты: ","Test websites replied: ")+site.ReachedCount+"/"+site.SiteCount;
 }
 static string WebsiteDetail(SiteCheck site){
  string ms=" "+Locale.Ms;
  string dns=site.Result==ExternalResult.DnsUnavailable?Bi("нет адреса","failed"):
   site.Result==ExternalResult.Unavailable?"—":site.DnsMilliseconds+ms;
  string https=site.Result==ExternalResult.SiteReached?site.Milliseconds+ms:
   site.Result==ExternalResult.SiteUnavailable?Bi("нет ответа","no reply"):"—";
  return site.Host+" · DNS "+dns+" · HTTPS "+https;
 }
 Button healthDetailsToggle,healthHelperToggle,healthCopy;
 Expander healthMoreChecks;
 static string HealthHeadline(Diagnosis state){
  switch(state){
   case Diagnosis.RouterSteady:return Bi("Роутер отвечает","Router responding");
   case Diagnosis.Recovered:return Bi("Роутер снова отвечает","Router responding again");
   case Diagnosis.RouterSilent:return Bi("Нет ответа от роутера","No reply from router");
   case Diagnosis.WifiAndDelay:return Bi("Слабый Wi-Fi и задержка","Weak Wi-Fi and delay");
   default:return L(DiagnosisTitle(state));
  }
 }
 static string HealthObservation(Diagnosis state,LinkQuality quality,double peak,bool lower,int threshold=100){
  if(state==Diagnosis.Paused)return Bi("Замеры остановлены.","Monitoring is paused.");
  if(state==Diagnosis.NoAdapter||state==Diagnosis.ReadUnavailable||state==Diagnosis.NoProbe||quality.Attempts==0)
   return Bi("Нет данных для оценки задержки до роутера.","No router latency readings available.");
  if(quality.Missed>0&&(state==Diagnosis.RouterSilent||double.IsNaN(peak)))return Bi("За последнюю минуту роутер не ответил на ","In the last minute the router missed ")+quality.Missed+Bi(" из "," of ")+quality.Attempts+Bi(" проверок."," checks.");
  if(MeasurementTiming.IsSlow(peak,threshold))return (lower?Bi("За последнюю минуту был скачок до ","A spike reached "):Bi("За последнюю минуту задержка достигала ","Latency reached "))+F(peak)+" "+Locale.Ms+(Locale.English?" in the last minute.":".");
  if(quality.Missed>0)return Bi("Некоторые запросы к роутеру остались без ответа.","Some router checks went unanswered.");
  if(state==Diagnosis.WeakWifi)return Bi("Сигнал Wi-Fi был слабым.","The Wi-Fi signal was weak.");
  if(quality.Attempts<3||state==Diagnosis.Starting)return Bi("Пока мало замеров. Собираю данные.","Not enough readings yet. Collecting data.");
  return Bi("Недавние ответы не превышали заданный порог.","Recent replies did not exceed the configured threshold.");
 }
 static string HealthNext(Diagnosis state,LinkQuality quality,double peak,ExternalCheck site,int threshold=100){
  if(state==Diagnosis.Paused)return Bi("Возобнови замеры.","Resume monitoring.");
  if(state==Diagnosis.NoAdapter)return Bi("Проверь Wi-Fi или сетевой кабель.","Check your Wi-Fi or network cable.");
  if(state==Diagnosis.ReadUnavailable||state==Diagnosis.Starting&&quality.Attempts<3)return Bi("Дождись нескольких замеров.","Wait for a few readings.");
  if(state==Diagnosis.RouterSilent&&site!=null&&site.SiteCount>0&&site.ReachedCount==site.SiteCount)return Bi("Если сайты открываются, ничего менять не нужно.","If websites load, there is no need to change anything.");
  if(state==Diagnosis.NoProbe)return Bi("Проверь доступ к тестовому сайту.","Check access to the test website.");
  if(state==Diagnosis.WeakWifi||state==Diagnosis.WifiAndDelay||state==Diagnosis.RouterSlow)return Bi("Повтори замер ближе к роутеру или по кабелю.","Repeat the check near the router or over Ethernet.");
  if(MeasurementTiming.IsSlow(peak,threshold))return Bi("При повторении сравни связь ближе к роутеру или по кабелю.","If it happens again, compare near the router or over Ethernet.");
  if(state==Diagnosis.RouterSilent||quality.Missed>0)return Bi("Попробуй открыть привычный сайт и сравни связь по кабелю.","Try a familiar website and compare over Ethernet.");
  if(site!=null&&site.SiteCount>0&&site.ReachedCount<site.SiteCount)return Bi("Открой другой привычный сайт и повтори проверку.","Try another familiar website and repeat the check.");
  return site==null?Bi("Если сайт или игра тормозит, проверь интернет.","If a site or game is slow, check internet access."):Bi("Если медлит только одно приложение, сравни с другим.","If only one app is slow, compare with another.");
 }
 TextBlock HealthText(string text,double size,string color,bool bold=false){
  var block=T(text,size,color,bold);block.TextWrapping=TextWrapping.Wrap;return block;
 }
 void SetHealthDetails(){
  healthExpanded=!healthExpanded;
  if(healthExpanded){assistantExpanded=false;CancelAssistant();}
  else moreChecksExpanded=false;
  Draw();
 }
 void SetHealthHelper(){
  assistantExpanded=!assistantExpanded;
  if(assistantExpanded){healthExpanded=false;moreChecksExpanded=false;}
  else CancelAssistant();
  Draw();
 }
 void HealthView(){
  PrepareAssistantContext();healthMoreChecks=null;healthCopy=null;assistantAction=null;assistantCancel=null;
  var recent=history.Where(s=>now!=null&&s.Id==now.Id&&(now.At-s.At).TotalSeconds>=0&&(now.At-s.At).TotalSeconds<=60).ToList();
  var quality=LinkQuality.Measure(recent);
  var replies=recent.Where(s=>s.Probe&&!double.IsNaN(s.Ping)).Select(s=>s.Ping).ToArray();
  var peak=replies.DefaultIfEmpty(double.NaN).Max();
  int threshold=widgetOptions.AlertThreshold;
  bool lower=replies.Any(v=>v<=threshold);
  var site=FreshExternalCheck();
  var state=CurrentDiagnosis();
  string headline=HealthHeadline(state),observation=HealthObservation(state,quality,peak,lower,threshold),next=HealthNext(state,quality,peak,site,threshold);
  string siteSummary=externalRunning?Bi("Проверяю доступ к двум сайтам…","Checking two websites…"):
   site==null?Bi("Два тестовых сайта: ещё нет свежего результата","Two test sites: no recent result"):
   WebsiteSummary(site)+" · "+externalAt.ToLocalTime().ToString("HH:mm:ss");
  var run=Btn(paused?Bi("Возобновить","Resume"):externalRunning?Bi("Проверяю…","Checking…"):
   Bi("Проверить интернет","Check internet"),()=>{if(paused)TogglePause();else CheckExternal();},true);
  run.IsEnabled=paused||!externalRunning&&now!=null;run.Tag="check-internet";run.ToolTip=Bi("DNS и HTTPS: example.org и www.microsoft.com. Используется системный маршрут.","DNS and HTTPS: example.org and www.microsoft.com. Uses the system route.");run.Padding=new Thickness(13,9,13,9);externalButton=run;
  var title=HealthText(headline,20,fg,true);
  var source=HealthText(Bi("Замеры до роутера","Router measurements")+(now==null?"":" · "+now.At.ToString("HH:mm:ss")),12,sub);source.Margin=M(2,3);
  var stateDot=new Border{Width=7,Height=7,CornerRadius=new CornerRadius(4),Background=B(ConnectionColor),Margin=new Thickness(0,0,7,0),VerticalAlignment=VerticalAlignment.Center};
  var headlineRow=Columns(new[]{-1.0,1.0},stateDot,title);
  var siteLine=HealthText(siteSummary,12,sub);siteLine.Margin=M(6,2);
  var header=Stack(Between(Stack(headlineRow,source),run),siteLine);
  var first=HealthText(Bi("Наблюдение","Observation"),12,sub,true);first.Margin=M(0,3);
  var noticed=HealthText(observation,14,fg);noticed.ToolTip=Bi("Оценка по текущему порогу: ","Using the current threshold: ")+threshold+" "+Locale.Ms;noticed.Margin=M(0,10);
  var second=HealthText(Bi("Что попробовать","Suggested action"),12,sub,true);second.Margin=M(0,3);
  var advice=HealthText(next,14,fg);advice.Margin=M(0,7);
  healthDetailsToggle=Btn(healthExpanded?Bi("Скрыть детали","Hide details"):Bi("Подробности","Details"),SetHealthDetails,healthExpanded);
  healthDetailsToggle.Tag="health-details";healthDetailsToggle.Margin=new Thickness(0);healthDetailsToggle.Padding=new Thickness(10,6,10,6);
  healthHelperToggle=Btn(assistantExpanded?Bi("Скрыть помощник","Hide helper"):Bi("Помощник","Helper"),SetHealthHelper,assistantExpanded);
  healthHelperToggle.Tag="health-helper";healthHelperToggle.Padding=new Thickness(10,6,10,6);
  var actions=Line(healthDetailsToggle,healthHelperToggle);actions.Margin=M(1,0);
  var divider=new Border{Height=1,Background=B(edge),Margin=M(9,10)};
  var card=Stack(header,divider,first,noticed,second,advice,actions);
  if(healthExpanded){
   string ms=" "+Locale.Ms;
   string gateway=quality.Attempts==0?"—":Bi("пик ","peak ")+F(peak)+(double.IsNaN(peak)?"":ms);
   string loss=quality.Attempts==0?"—":F(quality.MissedPercent)+"% ("+quality.Missed+"/"+quality.Attempts+")";
   var facts=Bi("Роутер · до 60 с","Router · up to 60 s")+"   "+gateway+"    ·    "+Bi("Потери","Loss")+" "+loss+"    ·    "+L("Джиттер")+" "+F(quality.Jitter)+(double.IsNaN(quality.Jitter)?"":ms)+
    " · "+Bi("Текущий порог ","Current threshold ")+threshold+ms;
   var remote=site==null?Bi("Нет свежей проверки сайтов","No recent website test"):site.SiteCount==0?WebsiteSummary(site):string.Join("\n",site.Sites.Select(WebsiteDetail))+"\n"+externalAt.ToLocalTime().ToString("HH:mm:ss");
   string note=Bi("Тест проверяет example.org и www.microsoft.com по системному маршруту, не обязательно через выбранный адаптер. DNS может использовать кэш Windows; HTTPS включает обработку запроса сайтом. Потери — доля действительных запросов до роутера без ответа. Это не пинг игрового сервера.","Tests example.org and www.microsoft.com over the system route, not necessarily the selected adapter. DNS may use the Windows cache; HTTPS includes website processing. Loss counts valid router probes without a reply. This is not game ping.");
   var leader=DateTime.UtcNow-leaderAt<TimeSpan.FromSeconds(60)?lastLeader:null;
   int fresh=now==null?0:Neighbours(now).Count(d=>IsFresh(d)&&!labels.ContainsKey(d.Mac));
   var hints=new System.Collections.Generic.List<string>();
   if(fresh>0)hints.Add(Bi("Новых устройств в списке · ","New devices listed · ")+fresh);
   if(leader!=null)hints.Add(Bi("В последнем замере больше всего трафика у ","Most traffic at last check · ")+leader.App);
   var detail=Stack(CompactNote(facts),CompactNote(remote),CompactNote(note));detail.Margin=M(9,0);
   if(hints.Count>0)detail.Children.Add(CompactNote(string.Join(" · ",hints)));
   healthCopy=Btn(Bi("Скопировать отчёт","Copy report"),()=>{try{Clipboard.SetText("Pinglo · "+DateTime.Now.ToString("g")+"\n"+headline+"\n"+siteSummary+"\n"+observation+"\n"+next+"\n"+facts+"\n"+remote+"\n"+note+(hints.Count>0?"\n"+string.Join(" · ",hints):""));healthCopy.Content=Bi("Скопировано","Copied");}catch(System.Runtime.InteropServices.COMException){healthCopy.Content=Bi("Повторить","Retry");}},false);
   healthCopy.Tag="health-copy";healthCopy.Margin=new Thickness(0);healthCopy.IsEnabled=!externalRunning&&!paused;
   var json=MetricsJson(quality,peak,now!=null&&now.Wifi&&now.Signal>0?now.Signal:double.NaN,fresh,leader);
   Button export=null;export=Btn(Bi("Копировать JSON","Copy JSON"),()=>{try{Clipboard.SetText(json);export.Content=Bi("Скопировано","Copied");}catch(System.Runtime.InteropServices.COMException){export.Content=Bi("Повторить","Retry");}},false,Bi("Только числа. Без имён, адресов и отправки в интернет.","Numbers only. No names, addresses or upload."));
   detail.Children.Insert(0,Line(healthCopy,export));
   healthMoreChecks=new Expander{Template=disclosure.Value,Header=Bi("Другие проверки","More checks"),Foreground=B(fg),Margin=M(5,0),IsExpanded=moreChecksExpanded,Content=Line(Btn("Инструменты",()=>OpenLab(4)),Btn(Bi("Проверка сайта","Website tests"),Tools),Btn("Контроль сети",MonitorPage))};
   healthMoreChecks.Expanded+=delegate{moreChecksExpanded=true;FadeIn((UIElement)healthMoreChecks.Content);};healthMoreChecks.Collapsed+=delegate{moreChecksExpanded=false;};
   detail.Children.Add(healthMoreChecks);card.Children.Add(detail);
  }
  if(assistantExpanded)card.Children.Add(AssistantBox());
  body.Children.Add(Lens(card));
 }
}
}
