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
 StackPanel healthSummaryBody;string healthSummaryNetwork;
 TextBlock healthTitle,healthSource,healthSite,healthUncertainty,healthNext;Border healthDot;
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
 static string HealthSiteBrief(AssistantReading reading){
  switch(reading.SiteStatus){
   case SiteEvidence.Running:return Bi("Проверяем два сайта…","Checking two websites…");
   case SiteEvidence.Expired:return Bi("Проверка сайтов устарела","Website test is stale");
   case SiteEvidence.Fresh:
    if(reading.SiteCount==0||reading.SiteUnknown==reading.SiteCount)return Bi("Проверка сайтов недоступна","Website test unavailable");
    return Bi("Сайты ответили: ","Websites replied: ")+reading.ReachedCount+"/"+reading.SiteCount;
   default:return Bi("Сайты ещё не проверены","Websites not checked yet");
  }
 }
 void UpdateHealthHeadline(AssistantReading reading){
  SetText(healthTitle,reading.Title(Locale.English));
  SetText(healthSource,Bi("Связь до роутера","Connection to router")+(reading.HasFreshReadings&&now!=null?" · "+now.At.ToString("HH:mm:ss"):""));
  SetText(healthSite,HealthSiteBrief(reading));
  if(!Equals(healthSite.ToolTip,reading.Website(Locale.English)))healthSite.ToolTip=reading.Website(Locale.English);
  SetText(healthUncertainty,reading.Uncertainty(Locale.English));SetText(healthNext,reading.Rule(Locale.English));
  var dot=B(reading.NeedsAttention?amber:reading.Steady?green:sub);if(!ReferenceEquals(healthDot.Background,dot))healthDot.Background=dot;
  SetLabel(externalButton,paused?Bi("Возобновить","Resume"):externalRunning?Bi("Проверяю…","Checking…"):Bi("Проверить интернет","Check internet"));
  SetEnabled(externalButton,paused||!externalRunning&&HasFreshSample&&!previewOnly);
 }
 bool RefreshHealthSummary(){
  if(page!=8||healthExpanded||assistantExpanded||healthSummaryBody==null||body!=healthSummaryBody||healthSummaryNetwork!=(now==null?null:now.Id))return false;
  PrepareAssistantContext();UpdateHealthHeadline(CurrentAssistantReading());return true;
 }
 void HealthView(){
  PrepareAssistantContext();healthMoreChecks=null;healthCopy=null;assistantAction=null;assistantCancel=null;
  healthSummaryBody=body;healthSummaryNetwork=now==null?null:now.Id;
  var reading=CurrentAssistantReading();
  var quality=new LinkQuality{Attempts=reading.Attempts,Missed=reading.Missed,Jitter=reading.Jitter??double.NaN};
  var peak=reading.Peak??double.NaN;int threshold=reading.Threshold;
  var site=reading.SiteStatus==SiteEvidence.Fresh?FreshExternalCheck():null;
  string headline=reading.Title(Locale.English),observation=reading.Observation(Locale.English),uncertainty=reading.Uncertainty(Locale.English),next=reading.Rule(Locale.English);
  string siteSummary=reading.Website(Locale.English)+(site==null?"":" · "+externalAt.ToLocalTime().ToString("HH:mm"));
  var run=PrimaryBtn("",()=>{if(paused)TogglePause();else CheckExternal();});
  run.Tag="check-internet";run.ToolTip=Bi("DNS и HTTPS: example.org и www.microsoft.com. Используется системный маршрут.","DNS and HTTPS: example.org and www.microsoft.com. Uses the system route.");run.Padding=new Thickness(13,7,13,7);externalButton=run;
  healthTitle=HealthText("",22,fg,true);healthSource=HealthText("",12,sub);healthSource.Margin=M(0,3);
  healthDot=new Border{Width=7,Height=7,CornerRadius=new CornerRadius(4),Margin=new Thickness(0,0,7,0),VerticalAlignment=VerticalAlignment.Center};
  var headlineRow=Columns(new[]{-1.0,1.0},healthDot,healthTitle);
  healthSite=HealthText("",12,sub);healthSite.Margin=M(6,2);
  var header=Stack(Between(Stack(healthSource,headlineRow),run),healthSite);
  healthUncertainty=HealthText("",13,sub);healthUncertainty.Margin=M(5,7);
  var second=HealthText(Bi("Что делать дальше","What to do next"),12,sub,true);second.Margin=M(0,4);
  healthNext=HealthText("",15,fg,true);healthNext.Margin=M(0,0);
  UpdateHealthHeadline(reading);
  healthDetailsToggle=QuietBtn(healthExpanded?Bi("− Подробности","− Details"):Bi("+ Подробности","+ Details"),SetHealthDetails);
  healthDetailsToggle.Tag="health-details";healthDetailsToggle.Margin=new Thickness(0);healthDetailsToggle.Padding=new Thickness(10,6,10,6);
  healthHelperToggle=QuietBtn(assistantExpanded?Bi("− Помощник","− Helper"):Bi("+ Помощник","+ Helper"),SetHealthHelper);
  healthHelperToggle.Tag="health-helper";healthHelperToggle.Padding=new Thickness(10,6,10,6);
  var actions=Line(healthDetailsToggle,healthHelperToggle);actions.Margin=M(5,0);
  var suggestion=new Border{Child=Stack(second,healthNext),Padding=new Thickness(10,6,8,6),BorderThickness=new Thickness(2,0,0,0),
   BorderBrush=B(purple),Background=UseGlass?B(light?"#3FE4EEFA":"#28394E66"):B(this.card),CornerRadius=new CornerRadius(8)};
  var card=Stack(header,healthUncertainty,Rule(3,8),suggestion,actions);
  if(healthExpanded){
   string ms=" "+Locale.Ms;
   string gateway=quality.Attempts==0?"—":Bi("пик ","peak ")+F(peak)+(double.IsNaN(peak)?"":ms);
   string loss=quality.Attempts==0?"—":F(quality.MissedPercent)+"% ("+quality.Missed+"/"+quality.Attempts+")";
   var facts=(reading.HasFreshReadings?Bi("Роутер · до 60 с","Router · up to 60 s"):Bi("Роутер · нет свежих данных","Router · no fresh data"))+"   "+gateway+"    ·    "+Bi("Потери","Loss")+" "+loss+"    ·    "+L("Джиттер")+" "+F(quality.Jitter)+(double.IsNaN(quality.Jitter)?"":ms)+
    " · "+Bi("Текущий порог ","Current threshold ")+threshold+ms;
   var remote=site==null?reading.Website(Locale.English):site.SiteCount==0?WebsiteSummary(site):string.Join("\n",site.Sites.Select(WebsiteDetail))+"\n"+externalAt.ToLocalTime().ToString("HH:mm:ss");
   string note=Bi("Тест проверяет example.org и www.microsoft.com по системному маршруту, не обязательно через выбранный адаптер. DNS может использовать кэш Windows; HTTPS включает обработку запроса сайтом. Потери — доля действительных запросов до роутера без ответа. Это не пинг игрового сервера.","Tests example.org and www.microsoft.com over the system route, not necessarily the selected adapter. DNS may use the Windows cache; HTTPS includes website processing. Loss counts valid router probes without a reply. This is not game ping.");
   double leaderAge=(DateTime.UtcNow-leaderAt).TotalSeconds;
   var leader=reading.HasFreshReadings&&leaderAge>=0&&leaderAge<60?lastLeader:null;
   int fresh=now==null||!reading.HasFreshReadings?0:Neighbours(now).Count(d=>IsFresh(d)&&!labels.ContainsKey(d.Mac));
   var hints=new System.Collections.Generic.List<string>();
   if(fresh>0)hints.Add(Bi("Новых устройств в списке · ","New devices listed · ")+fresh);
   if(leader!=null)hints.Add(Bi("В последнем замере больше всего трафика у ","Most traffic at last check · ")+leader.App);
   var detail=Stack(CompactNote(observation),CompactNote(facts),CompactNote(remote),CompactNote(note));detail.Margin=M(9,0);
   if(hints.Count>0)detail.Children.Add(CompactNote(string.Join(" · ",hints)));
   var copiedSample=now;long copiedExternalTick=externalTick;
   Func<bool> copyStillCurrent=()=>ReferenceEquals(now,copiedSample)&&CurrentAssistantReading().HasFreshReadings&&
     CurrentAssistantReading().SiteStatus==reading.SiteStatus&&externalTick==copiedExternalTick;
   healthCopy=Btn(Bi("Скопировать отчёт","Copy report"),()=>{if(!copyStillCurrent()){Draw();return;}try{Clipboard.SetText("Pinglo · "+DateTime.Now.ToString("g")+"\n"+headline+"\n"+siteSummary+"\n"+observation+"\n"+uncertainty+"\n"+next+"\n"+facts+"\n"+remote+"\n"+note+(hints.Count>0?"\n"+string.Join(" · ",hints):""));healthCopy.Content=Bi("Скопировано","Copied");}catch(System.Runtime.InteropServices.COMException){healthCopy.Content=Bi("Повторить","Retry");}},false);
   healthCopy.Tag="health-copy";healthCopy.Margin=new Thickness(0);healthCopy.IsEnabled=!externalRunning&&!paused&&reading.HasFreshReadings;
   var json=MetricsJson(quality,peak,reading.Wifi??double.NaN,fresh,leader);
   Button export=null;export=Btn(Bi("Копировать JSON","Copy JSON"),()=>{if(!copyStillCurrent()){Draw();return;}try{Clipboard.SetText(json);export.Content=Bi("Скопировано","Copied");}catch(System.Runtime.InteropServices.COMException){export.Content=Bi("Повторить","Retry");}},false,Bi("Только числа. Без имён, адресов и отправки в интернет.","Numbers only. No names, addresses or upload."));
   export.IsEnabled=reading.HasFreshReadings;detail.Children.Insert(0,Line(healthCopy,export));
   healthMoreChecks=new Expander{Template=disclosure.Value,Header=Bi("Другие проверки","More checks"),Foreground=B(fg),Margin=M(5,0),IsExpanded=moreChecksExpanded,Content=Line(Btn("Инструменты",()=>OpenLab(4)),Btn(Bi("Проверка сайта","Website tests"),Tools),Btn("Контроль сети",MonitorPage))};
   healthMoreChecks.Expanded+=delegate{moreChecksExpanded=true;FadeIn((UIElement)healthMoreChecks.Content);};healthMoreChecks.Collapsed+=delegate{moreChecksExpanded=false;};
   detail.Children.Add(healthMoreChecks);card.Children.Add(detail);
  }
  if(assistantExpanded)card.Children.Add(AssistantBox());
  body.Children.Add(Lens(card));
 }
}
}
