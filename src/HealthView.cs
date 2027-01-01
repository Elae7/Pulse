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
  switch(site.Result){
   case ExternalResult.DnsUnavailable:return Bi("Не удалось найти адрес тестового сайта","Could not find the test site's address");
   case ExternalResult.SiteUnavailable:return Bi("Адрес найден, сайт не ответил","Address found, but the site did not reply");
   case ExternalResult.SiteReached:return site.DnsMilliseconds>=500?
    Bi("Сайт ответил, поиск адреса занял больше времени","Site replied, address lookup was slow"):Bi("Тестовый сайт ответил","Test site replied");
   default:return Bi("Проверка сайта недоступна","Website check unavailable");
  }
 }
 void HealthView(){
  var recent=history.Where(s=>now!=null&&s.Id==now.Id&&(now.At-s.At).TotalSeconds<=60).ToList();
  var quality=LinkQuality.Measure(recent);
  var peak=recent.Where(s=>s.Probe&&!double.IsNaN(s.Ping)).Select(s=>s.Ping).DefaultIfEmpty(double.NaN).Max();
  var site=now!=null&&externalCheckedEpoch==externalEpoch&&DateTime.UtcNow-externalAt<TimeSpan.FromMinutes(2)?externalCheck:null;
  bool reached=site!=null&&site.Result==ExternalResult.SiteReached;
  bool resolved=site!=null&&(reached||site.Result==ExternalResult.SiteUnavailable);
  var headline=ConnectionText;
  var next=L(DiagnosisAdvice(CurrentDiagnosis()));
  var run=Btn(paused?Bi("Возобновить","Resume"):externalRunning?Bi("Проверяю…","Checking…"):
   Bi("Проверить связь","Check connection"),()=>{
    if(paused){TogglePause();return;}
    CheckExternal();
   },true);
  run.IsEnabled=paused||!externalRunning&&now!=null;
  var title=T(headline,19,ConnectionColor,true);title.TextWrapping=TextWrapping.Wrap;title.Margin=M(9,4);
  var card=Stack(Between(T("Smart Diagnostics",14,purple,true),run),title);
  if(next.Length>0)card.Children.Add(Desc(next));
  string ms=" "+Locale.Ms;
  string gateway=quality.Attempts==0?"—":Bi("пик ","peak ")+F(peak)+(double.IsNaN(peak)?"":ms);
  string dns=resolved?site.DnsMilliseconds+ms:site!=null&&site.Result==ExternalResult.DnsUnavailable?Bi("нет адреса","failed"):"—";
  string web=reached?site.Milliseconds+ms:resolved?Bi("нет ответа","no reply"):"—";
  string loss=quality.Attempts==0?"—":F(quality.MissedPercent)+"% ("+quality.Missed+"/"+quality.Attempts+")";
  var facts=Bi("Роутер · до 60 с","Router · up to 60 s")+"   "+gateway+"    ·    "+Bi("Потери","Loss")+" "+loss+"    ·    "+L("Джиттер")+" "+F(quality.Jitter)+(double.IsNaN(quality.Jitter)?"":ms);
  var remote="DNS  "+dns+"     HTTPS  "+web+"    ·    example.org"+(site==null?"":"   "+externalAt.ToLocalTime().ToString("HH:mm:ss"));
  string note=Bi("Потери — доля запросов к роутеру без ответа. Поиск адреса может использовать кэш Windows.","Loss counts unanswered router probes. Name lookup may use the Windows cache.");
  var siteSummary=externalRunning?Bi("Проверяю тестовый сайт…","Checking the test site…"):
   site==null?Bi("По кнопке проверим доступ к example.org","Run the check to test access to example.org"):
   WebsiteSummary(site)+" · "+externalAt.ToLocalTime().ToString("HH:mm");
  if(reached&&!externalRunning)siteSummary+=" · HTTPS "+web;
  if(site!=null&&!externalRunning)siteSummary=Bi("Роутер ","Router ")+(site.RouterMs.HasValue?F(site.RouterMs.Value)+ms:"—")+"   /   "+siteSummary;
  var status=Desc(siteSummary);status.Margin=M(8,6);card.Children.Add(status);
  var leader=DateTime.UtcNow-leaderAt<TimeSpan.FromSeconds(60)?lastLeader:null;
  int fresh=now==null?0:Neighbours(now).Count(d=>IsFresh(d)&&!labels.ContainsKey(d.Mac));
  var hints=new System.Collections.Generic.List<string>();
  if(quality.Attempts>=5&&quality.Attempts-quality.Missed>=4&&quality.Jitter>=20)hints.Add(Bi("За минуту — скачки до ","Last minute · spikes up to ")+F(peak)+ms);
  if(fresh>0)hints.Add(Bi("Новых устройств в списке · ","New devices listed · ")+fresh);
  if(leader!=null)hints.Add(Bi("В последнем замере больше всего трафика у ","Most traffic at last check · ")+leader.App);
  if(hints.Count>0){var tip=Desc(string.Join("   /   ",hints));tip.Margin=M(1,6);card.Children.Add(tip);}
  note+=" "+Bi("HTTPS включает обработку запроса сайтом. Это не пинг игрового сервера.","HTTPS includes server processing. This is not game ping.");
  var copy=Btn(Bi("Скопировать","Copy"),()=>{});
  copy.Click+=delegate{
   try{Clipboard.SetText("Pinglo · "+DateTime.Now.ToString("g")+"\n"+headline+(next.Length==0?"":"\n"+next)+"\n"+siteSummary+(hints.Count>0?"\n"+string.Join(" · ",hints):"")+(healthExpanded?"\n"+facts+"\n"+remote+"\n"+note:""));copy.Content=Bi("Скопировано","Copied");}
   catch(System.Runtime.InteropServices.COMException){copy.Content=Bi("Повторить","Retry");}
  };
  copy.IsEnabled=!externalRunning&&!paused;
  var json=MetricsJson(quality,peak,now!=null&&now.Wifi&&now.Signal>0?now.Signal:double.NaN,fresh,leader);
  var export=Btn(Bi("Копировать JSON","Copy JSON"),()=>{},false,Bi("Только числа. Без имён, адресов и отправки в интернет.","Numbers only. No names, addresses or upload."));
  export.Click+=delegate{
   try{Clipboard.SetText(json);export.Content=Bi("Скопировано","Copied");}
   catch(System.Runtime.InteropServices.COMException){export.Content=Bi("Повторить","Retry");}
  };
  var details=new Expander{Template=disclosure.Value,Header=Bi("Подробности","Details"),Foreground=B(fg),IsExpanded=healthExpanded,Content=Stack(Desc(facts),Desc(remote),Desc(note),export)};
  details.Expanded+=delegate{healthExpanded=true;FadeIn((UIElement)details.Content);};details.Collapsed+=delegate{healthExpanded=false;};
  card.Children.Add(Between(details,copy));
  body.Children.Add(Lens(card));
  var more=new Expander{Template=disclosure.Value,Header=Bi("Другие проверки","More checks"),Foreground=B(fg),Margin=M(9,0),IsExpanded=moreChecksExpanded,
   Content=Line(Btn("Инструменты",()=>OpenLab(4)),Btn(Bi("Проверка сайта","Website tests"),Tools),Btn("Контроль сети",MonitorPage))};
  more.Expanded+=delegate{moreChecksExpanded=true;FadeIn((UIElement)more.Content);};more.Collapsed+=delegate{moreChecksExpanded=false;};
  body.Children.Add(more);
 }
}
}
