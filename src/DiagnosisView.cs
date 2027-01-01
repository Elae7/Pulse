using System;
using System.Windows;
using System.Windows.Controls;
using System.Linq;

namespace Pulse {
internal partial class MainWindow {
 bool firstRun;
 readonly LiveConnection connectionStatus=new LiveConnection();
 bool notifiedConnectionIssue;
 int disconnectedSamples;
 DateTime lastConnectionNotice;
 int externalEpoch,externalCheckedEpoch=-1;
 bool externalRunning;
 DateTime externalAt;
 ExternalCheck externalCheck;

 Diagnosis CurrentDiagnosis(){
  return paused?Diagnosis.Paused:connectionStatus.Status;
 }
 void ObserveConnection(Sample sample, bool readFailed){
  if(now!=null&&sample!=null&&now.Id!=sample.Id)notifiedConnectionIssue=false;
  var before=connectionStatus.Status;
  connectionStatus.Observe(sample,readFailed,widgetOptions.AlertThreshold);
  var status=connectionStatus.Status;
  if(status==Diagnosis.NoAdapter){
   if(now!=null)disconnectedSamples=1;
   else if(disconnectedSamples>0)disconnectedSamples++;
   if(disconnectedSamples!=3)return;
   before=Diagnosis.Starting;
  }else{
   disconnectedSamples=0;
   if(before==status)return;
  }
  if(status==Diagnosis.Recovered){
   Note(DiagnosisTitle(status),"");
   if(notifiedConnectionIssue)Alert(DiagnosisTitle(status));
   notifiedConnectionIssue=false;
  }else if(LiveConnection.IsProblem(status)&&!LiveConnection.IsProblem(before)&&notify&&
   !notifiedConnectionIssue&&
   (DateTime.UtcNow-lastConnectionNotice).TotalMinutes>=5){
   Alert(DiagnosisTitle(status));
   notifiedConnectionIssue=true;
   lastConnectionNotice=DateTime.UtcNow;
  }
 }
 async void CheckExternal(){
  if(externalRunning||now==null||paused)return;
  int startedEpoch=externalEpoch;var beforeCheck=now;
  externalRunning=true;externalCheck=null;Draw();
  SampleNow();
  try{
   var result=await ExternalCheck.Run();
   while(running&&!exiting&&startedEpoch==externalEpoch)await System.Threading.Tasks.Task.Delay(50);
   if(!exiting&&now!=null&&startedEpoch==externalEpoch){
    if(now!=beforeCheck&&now.Probe&&!double.IsNaN(now.Ping))result.RouterMs=now.Ping;
    externalCheck=result;externalCheckedEpoch=startedEpoch;externalAt=DateTime.UtcNow;
   }
  }catch(Exception){
   if(!exiting&&now!=null&&startedEpoch==externalEpoch){
    externalCheck=new ExternalCheck{Result=ExternalResult.Unavailable};
    externalCheckedEpoch=startedEpoch;externalAt=DateTime.UtcNow;
   }
  }finally{
   externalRunning=false;
   if(!exiting&&IsVisible&&(page==0||page==8))Draw();
  }
 }

 static string DiagnosisTitle(Diagnosis diagnosis) {
  switch(diagnosis) {
   case Diagnosis.NoAdapter:return "Подключение не найдено";
   case Diagnosis.ReadUnavailable:return "Замеры недоступны";
   case Diagnosis.NoProbe:return Bi("Ответ роутера неизвестен","Router response unknown");
   case Diagnosis.WeakWifi:return "Слабый сигнал Wi-Fi";
   case Diagnosis.WifiAndDelay:return "Wi-Fi мог замедлить связь";
   case Diagnosis.RouterSilent:return Bi("Роутер не отвечает","Router is not replying");
   case Diagnosis.RouterSlow:return Bi("Роутер отвечает медленнее","Router is responding slowly");
   case Diagnosis.RouterSteady:return Bi("Роутер отвечает нормально","Router replies look normal");
   case Diagnosis.Recovered:return "Связь с роутером восстановилась";
   case Diagnosis.Paused:return "Замеры на паузе";
   default:return "Собираю замеры…";
  }
 }

 static string DiagnosisAdvice(Diagnosis diagnosis) {
  switch(diagnosis) {
   case Diagnosis.NoAdapter:return "Windows не нашла подходящее подключение. Проверь Wi-Fi или кабель.";
   case Diagnosis.ReadUnavailable:return Bi("Pinglo повторит проверку автоматически.","Pinglo will try again automatically.");
   case Diagnosis.NoProbe:return Bi("Попробуй открыть сайт или запусти проверку связи.","Try opening a website or run a connection check.");
   case Diagnosis.WeakWifi:return "Сигнал за последние замеры был слабым. Сравни его ближе к роутеру.";
   case Diagnosis.WifiAndDelay:return "Слабый сигнал совпал со скачком или пропуском ответа. Повтори замер ближе к роутеру.";
   case Diagnosis.RouterSilent:return Bi("Если сайты тоже не открываются, проверь Wi-Fi или кабель.","If websites also fail to load, check Wi-Fi or the cable.");
   case Diagnosis.RouterSlow:return Bi("Если это повторяется, сравни связь по Wi-Fi и по кабелю.","If it keeps happening, compare Wi-Fi and Ethernet.");
   case Diagnosis.RouterSteady:
   case Diagnosis.Recovered:return "";
   case Diagnosis.Paused:return Bi("Чтобы снова проверять связь, возобнови замеры.","Resume monitoring to check your connection again.");
   default:return "Для оценки нужны несколько замеров. Они появятся автоматически.";
  }
 }

 string ConnectionText {get{return L(DiagnosisTitle(CurrentDiagnosis()));}}
 string ConnectionColor {
  get{
   var status=CurrentDiagnosis();
   if(LiveConnection.IsProblem(status))return amber;
   return status==Diagnosis.RouterSteady||status==Diagnosis.Recovered?green:sub;
  }
 }

 FrameworkElement DiagnosisPanel() {
  var status=CurrentDiagnosis();
  var title=T("●  "+ConnectionText,15,ConnectionColor,true);
  title.TextWrapping=TextWrapping.Wrap;
  var check=Btn(paused?Bi("Возобновить","Resume"):externalRunning?Bi("Проверяю…","Checking…"):
   Bi("Проверить связь","Check connection"),()=>{
    if(paused){TogglePause();return;}
    Navigate(8);
    if(now!=null)CheckExternal();
   });
  check.Tag="check-internet";check.IsEnabled=!externalRunning||paused;
  check.Padding=new Thickness(9,4,9,4);externalButton=check;
  var content=Stack(Between(title,check));
  var advice=DiagnosisAdvice(status);
  if(advice.Length>0)content.Children.Add(Desc(advice));
  if(firstRun){
   var guide=Desc(Bi("Нажми на показатель, чтобы сменить график.","Select a reading to change the chart."));
   var close=Btn("Понятно",()=>{firstRun=false;Persist();Draw();});
   content.Children.Add(Between(guide,close));
  }
  content.Margin=M(0,4);
  return content;
 }

 FrameworkElement RecentIncidentLink(){
  var recent=ConnectionIncident.Find(incidentPoints).FirstOrDefault(i=>!i.Open);
  if(recent==null)return null;
  var link=Btn(Bi("Последний сбой · ","Last disruption · ")+recent.Start.ToString("HH:mm"),()=>{
   OpenHistory(0);
   OpenIncident(recent);
  });
  link.Margin=M(0,0);link.Padding=new Thickness(8,3,8,3);
  link.HorizontalAlignment=HorizontalAlignment.Left;
  return link;
 }
 Button externalButton;
}
}
