using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Pulse {
internal partial class MainWindow {
 static string Bi(string ru,string en){return Locale.English?en:ru;}
 bool healthExpanded,moreChecksExpanded;
 static string HealthConclusion(ExternalCheck site,Diagnosis local,LinkQuality quality,double peak){
  if(site!=null){
   if(site.Result==ExternalResult.DnsUnavailable)return Bi("Не удалось получить адрес сайта","Could not resolve the website address");
   if(site.Result==ExternalResult.SiteUnavailable)return Bi("Адрес найден, но сайт не ответил","Address resolved, but the website did not respond");
   if(site.Result==ExternalResult.Unavailable)return Bi("Проверка сайта недоступна","Website check unavailable");
  }
  if(quality.Missed>0||peak>=100||local==Diagnosis.WeakWifi||local==Diagnosis.WifiAndDelay)
   return Bi("Возможна проблема с домашней сетью","Possible local network issue");
  if(site==null)return L(DiagnosisTitle(local));
  if(site.DnsMilliseconds>=500)return Bi("Сайт доступен, поиск адреса занял от 0,5 с","Website reached, but name lookup was slow");
  if(local!=Diagnosis.RouterSteady)return Bi("Сайт доступен","Website reachable");
  return Bi("Соединение стабильно","Connection looks stable");
 }
 void HealthView(){
  var local=CurrentDiagnosis();
  var recent=history.Where(s=>now!=null&&s.Id==now.Id&&(now.At-s.At).TotalSeconds<=60).ToList();
  var quality=LinkQuality.Measure(recent);
  var peak=recent.Where(s=>s.Probe&&!double.IsNaN(s.Ping)).Select(s=>s.Ping).DefaultIfEmpty(double.NaN).Max();
  var site=now!=null&&externalCheckedEpoch==externalEpoch&&DateTime.UtcNow-externalAt<TimeSpan.FromMinutes(2)?externalCheck:null;
  bool reached=site!=null&&site.Result==ExternalResult.SiteReached;
  bool resolved=site!=null&&(reached||site.Result==ExternalResult.SiteUnavailable);
  var headline=now==null?L(DiagnosisTitle(local)):paused?L("Замеры на паузе"):externalRunning?Bi("Проверяю связь…","Checking connection…"):HealthConclusion(site,local,quality,peak);
  string next=L(DiagnosisAdvice(local));
  if(quality.Missed>0||peak>=100)next=L(DiagnosisAdvice(local==Diagnosis.WifiAndDelay?local:quality.Missed>0?Diagnosis.RouterSilent:Diagnosis.RouterSlow));
  if(reached&&local==Diagnosis.RouterSteady&&quality.Missed==0&&peak<100)
   next=site.DnsMilliseconds>=500?Bi("Повтори проверку. Один долгий запрос ещё не означает сбой DNS.","Repeat the check. A single slow lookup may be temporary."):Bi("Роутер и example.org ответили. Если тормозит одна игра, проверь её сервер.","The router and example.org replied. If just one game lags, check its server.");
  if(site!=null&&!reached)next=site.Result==ExternalResult.DnsUnavailable?Bi("Проверь другой сайт. Возможен сбой DNS или подключения.","Try another site. DNS or the connection may be unavailable."):Bi("Открой другой сайт. Одной проверки мало, чтобы подтвердить сбой интернета.","Try another site. One check cannot confirm an internet outage.");
  if(externalRunning)next="";
  if(paused)next=L("Возобнови замеры через настройки, чтобы увидеть текущее состояние.");
  var run=Btn(Bi("Проверить связь","Check connection"),CheckExternal,true,Bi("DNS и HTTPS для example.org","DNS and HTTPS for example.org"));
  run.IsEnabled=!externalRunning&&!paused&&now!=null;
  bool healthy=reached&&local==Diagnosis.RouterSteady&&quality.Missed==0&&peak<100&&site.DnsMilliseconds<500&&!paused;
  var title=T(headline,19,healthy?green:fg,true);title.TextWrapping=TextWrapping.Wrap;title.Margin=M(9,4);
  var card=Stack(Between(T("Smart Diagnostics",14,purple,true),run),title);
  title.ToolTip=Bi("Оценка связи по замерам роутера и проверке сайта","Network health from router readings and the website check");
  if(!externalRunning)card.Children.Add(Desc(next));
  string ms=" "+Locale.Ms;
  string gateway=quality.Attempts==0?"—":Bi("пик ","peak ")+F(peak)+(double.IsNaN(peak)?"":ms);
  string dns=resolved?site.DnsMilliseconds+ms:site!=null&&site.Result==ExternalResult.DnsUnavailable?Bi("нет адреса","failed"):"—";
  string web=reached?site.Milliseconds+ms:resolved?Bi("нет ответа","no reply"):"—";
  string loss=quality.Attempts==0?"—":F(quality.MissedPercent)+"% ("+quality.Missed+"/"+quality.Attempts+")";
  var facts=Bi("Роутер · до 60 с","Router · up to 60 s")+"   "+gateway+"    ·    "+Bi("Потери","Loss")+" "+loss+"    ·    "+L("Джиттер")+" "+F(quality.Jitter)+(double.IsNaN(quality.Jitter)?"":ms);
  var remote="DNS  "+dns+"     HTTPS  "+web+"    ·    example.org"+(site==null?"":"   "+externalAt.ToLocalTime().ToString("HH:mm:ss"));
  string note=Bi("Потери — доля запросов к роутеру без ответа. Поиск адреса может использовать кэш Windows.","Loss counts unanswered router probes. Name lookup may use the Windows cache.");
  var status=T(site==null?Bi("Пока проверена связь с роутером","Router readings only"):Bi("Последняя проверка · ","Last check · ")+externalAt.ToLocalTime().ToString("HH:mm:ss"),12,sub);status.Margin=M(10,9);card.Children.Add(status);
  var copy=Btn(Bi("Скопировать","Copy"),()=>{});
  copy.Click+=delegate{
   try{Clipboard.SetText("Pinglo · "+DateTime.Now.ToString("g")+"\n"+headline+"\n"+next+(healthExpanded?"\n"+facts+"\n"+remote+"\n"+note:""));copy.Content=Bi("Скопировано","Copied");}
   catch(System.Runtime.InteropServices.COMException){copy.Content=Bi("Повторить","Retry");}
  };
  copy.IsEnabled=!externalRunning&&!paused;
  var details=new Expander{Header=Bi("Подробности","Details"),Foreground=B(fg),IsExpanded=healthExpanded,Content=Stack(Desc(facts),Desc(remote),Desc(note))};
  details.Expanded+=delegate{healthExpanded=true;};details.Collapsed+=delegate{healthExpanded=false;};
  card.Children.Add(Between(details,copy));
  body.Children.Add(Lens(card));
  var more=new Expander{Header=Bi("Другие проверки","More checks"),Foreground=B(fg),Margin=M(9,0),IsExpanded=moreChecksExpanded,
   Content=Line(Btn("Инструменты",()=>OpenLab(4)),Btn(Bi("Проверка сайта","Website tests"),Tools),Btn("Контроль сети",MonitorPage))};
  more.Expanded+=delegate{moreChecksExpanded=true;};more.Collapsed+=delegate{moreChecksExpanded=false;};
  body.Children.Add(more);
 }
}
}
