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
 int externalEpoch,externalCheckedEpoch=-1,externalNetworkRevision;
 bool externalRunning;
 DateTime externalAt;
 long externalTick;
 ExternalCheck FreshExternalCheck(){
  return HasFreshSample&&!externalRunning&&externalCheckedEpoch==externalEpoch&&externalNetworkRevision==NetworkRevision&&externalTick>0&&
   MeasurementTiming.Fresh(externalTick,externalAt,System.Diagnostics.Stopwatch.GetTimestamp(),DateTime.UtcNow,120)?externalCheck:null;
 }
 ExternalCheck externalCheck;
 System.Threading.CancellationTokenSource externalCancel;
 void InvalidateExternal(){
  externalEpoch++;externalCheck=null;externalCheckedEpoch=-1;
  if(externalCancel!=null)externalCancel.Cancel();
 }

 Diagnosis CurrentDiagnosis(){
  if(paused)return Diagnosis.Paused;
  if(sampleInvalidated||now!=null&&!HasFreshSample)return Diagnosis.ReadUnavailable;
  if(now!=null){if(!now.Probe)return Diagnosis.NoProbe;if(double.IsNaN(now.Ping))return Diagnosis.RouterSilent;if(connectionStatus.Status==Diagnosis.RouterSilent)return Diagnosis.Starting;}
  return connectionStatus.Status;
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
  if(previewOnly||externalRunning||!HasFreshSample)return;
  int startedEpoch=externalEpoch,networkRevision=NetworkRevision;var beforeCheck=now;
  var cancel=new System.Threading.CancellationTokenSource();externalCancel=cancel;
  externalRunning=true;externalCheck=null;Draw();
  SampleNow();
  try{
   var result=await ExternalCheck.Run(cancel.Token);
   var wait=System.Diagnostics.Stopwatch.StartNew();
   while(running&&!exiting&&!cancel.IsCancellationRequested&&startedEpoch==externalEpoch&&wait.ElapsedMilliseconds<1500)await System.Threading.Tasks.Task.Delay(50);
   if(!exiting&&HasFreshSample&&!cancel.IsCancellationRequested&&startedEpoch==externalEpoch&&networkRevision==NetworkRevision){
    if(now!=beforeCheck&&now.Probe&&!double.IsNaN(now.Ping))result.RouterMs=now.Ping;
    externalCheck=result;externalCheckedEpoch=startedEpoch;externalNetworkRevision=networkRevision;externalAt=DateTime.UtcNow;externalTick=System.Diagnostics.Stopwatch.GetTimestamp();
   }
  }catch(OperationCanceledException){}catch(Exception){
   if(!exiting&&HasFreshSample&&!cancel.IsCancellationRequested&&startedEpoch==externalEpoch&&networkRevision==NetworkRevision){
    externalCheck=new ExternalCheck{Result=ExternalResult.Unavailable};
    externalCheckedEpoch=startedEpoch;externalNetworkRevision=networkRevision;externalAt=DateTime.UtcNow;externalTick=System.Diagnostics.Stopwatch.GetTimestamp();
   }
  }finally{
   externalCancel=null;cancel.Dispose();externalRunning=false;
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

 TextBlock monitorStatus,monitorAdvice;
 Button monitorAction;
 void UpdateMonitorDiagnosis(){
  if(monitorStatus==null||monitorAction==null)return;
  SetText(monitorStatus,"●  "+L(HealthHeadline(CurrentDiagnosis())));
  SetColor(monitorStatus,B(ConnectionColor));
  var advice=DiagnosisAdvice(CurrentDiagnosis());
  SetText(monitorAdvice,L(advice));SetVisible(monitorAdvice,now==null&&advice.Length>0);var tip=advice.Length>0?L(advice):null;if(!Equals(monitorStatus.ToolTip,tip))monitorStatus.ToolTip=tip;
  SetLabel(monitorAction,Bi("Найти проблему ›","Find a problem ›"));
 }
 FrameworkElement DiagnosisPanel() {
  monitorStatus=T("",13,ConnectionColor,true);monitorStatus.TextWrapping=TextWrapping.Wrap;
  monitorAction=PrimaryBtn("",()=>Navigate(8));monitorAction.Tag="overview-diagnostics";
  monitorAction.Padding=new Thickness(11,5,11,5);
  monitorAdvice=Desc("");monitorAdvice.Margin=M(1,2);
  var content=Stack(Between(monitorStatus,monitorAction),monitorAdvice);
  if(firstRun&&now==null){
   var guide=Desc(Bi("Нажми на показатель, чтобы сменить график.","Select a reading to change the chart."));
   var close=Btn("Понятно",()=>{firstRun=false;Persist();Draw();});
   content.Children.Add(Between(guide,close));
  }
  content.Margin=M(0,3);UpdateMonitorDiagnosis();return content;
 }
 Button externalButton;
}
}
