using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace Pulse {
internal partial class MainWindow {
 bool firstRun,readUnavailable;
 Button diagnosisHistory;
 int externalEpoch,externalCheckedEpoch=-1,goodReplies;
 bool lostRouter,externalRunning;
 DateTime recoveredAt,externalAt;
 ExternalCheck externalCheck;

 void RecordRecovery(Sample sample){
  if(sample==null||!sample.Probe||(now!=null&&sample.Id!=now.Id)){
   lostRouter=false;goodReplies=0;recoveredAt=DateTime.MinValue;
   if(sample==null&&!readUnavailable)lostRouter=true;
   return;
  }
  if(now!=null&&(sample.At-now.At).TotalSeconds>15){
   lostRouter=false;goodReplies=0;recoveredAt=DateTime.MinValue;
  }
  if(double.IsNaN(sample.Ping)||sample.Ping>=100){
   lostRouter=true;goodReplies=0;recoveredAt=DateTime.MinValue;
  }else if(lostRouter&&++goodReplies>=3){
   lostRouter=false;recoveredAt=sample.At;
   Note("Связь с роутером восстановилась","");
  }
 }

 async void CheckExternal(){
  if(externalRunning||now==null||paused)return;
  int startedEpoch=externalEpoch;
  externalRunning=true;externalCheck=null;Draw();
  SampleNow();
  try{
   var result=await ExternalCheck.Run();
   while(running&&!exiting&&startedEpoch==externalEpoch)await System.Threading.Tasks.Task.Delay(50);
   if(!exiting&&now!=null&&startedEpoch==externalEpoch){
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
   case Diagnosis.NoProbe:return "Пинг до роутера недоступен";
   case Diagnosis.WeakWifi:return "Слабый сигнал Wi-Fi";
   case Diagnosis.WifiAndDelay:return "Wi-Fi мог замедлить связь";
   case Diagnosis.RouterSilent:return "Роутер пропускал ответы";
   case Diagnosis.RouterSlow:return "Роутер отвечал медленно";
   case Diagnosis.RouterSteady:return "До роутера без сбоев";
   default:return "Собираю замеры…";
  }
 }

 static string DiagnosisAdvice(Diagnosis diagnosis) {
  switch(diagnosis) {
   case Diagnosis.NoAdapter:return "Windows не нашла подходящее подключение. Проверь Wi-Fi или кабель.";
   case Diagnosis.ReadUnavailable:return "Windows не вернула данные адаптера. Pinglo повторит замер.";
   case Diagnosis.NoProbe:return "Pinglo проверяет ответ частного IPv4-шлюза. Можно отдельно проверить ответ сайта.";
   case Diagnosis.WeakWifi:return "Сигнал за последние замеры был слабым. Сравни его ближе к роутеру.";
   case Diagnosis.WifiAndDelay:return "Слабый сигнал совпал со скачком или пропуском ответа. Повтори замер ближе к роутеру.";
   case Diagnosis.RouterSilent:return "Роутер мог пропустить или фильтровать пинг. Если сайты тоже не открываются, проверь Wi-Fi или кабель.";
   case Diagnosis.RouterSlow:return "Задержка выросла уже на пути до роутера. При повторении сравни с подключением по кабелю.";
   case Diagnosis.RouterSteady:return "Если тормозит игра, задержка может быть дальше.";
   default:return "Для оценки нужны несколько замеров. Они появятся автоматически.";
  }
 }

 Diagnosis CurrentDiagnosis() {
  if(now==null)return readUnavailable?Diagnosis.ReadUnavailable:missing?Diagnosis.NoAdapter:Diagnosis.Starting;
  int last=incidentPoints.Count-1;
  return Diagnostics.Assess(incidentPoints,Math.Max(0,last-4),last);
 }

 FrameworkElement DiagnosisPanel() {
  var diagnosis=CurrentDiagnosis();
  bool recovered=!paused&&now!=null&&now.At-recoveredAt<TimeSpan.FromSeconds(45);
  var title=T(paused?"Замеры на паузе":recovered?"Связь с роутером восстановилась":DiagnosisTitle(diagnosis),14,(diagnosis==Diagnosis.RouterSteady||recovered)&&!paused?green:fg,true);
  title.TextWrapping=TextWrapping.Wrap;
  var action=Btn("Сбои",()=>OpenHistory(0),false,"Открыть карточки сбоев");
  action.Padding=new Thickness(9,4,9,4);
  action.Tag="diagnosis-history";diagnosisHistory=action;
  var actions=Line();
  action.HorizontalAlignment=HorizontalAlignment.Left;action.Content=title;action.Padding=new Thickness(0);action.Margin=new Thickness(0);action.Background=System.Windows.Media.Brushes.Transparent;
  var advice=Desc(paused?"Возобнови замеры через настройки, чтобы увидеть текущее состояние.":
   recovered?"Роутер трижды ответил в пределах обычного порога. Сбой можно открыть на графике.":DiagnosisAdvice(diagnosis));
  advice.Margin=M(2,1);
  advice.FontSize=12;
  var content=Stack(Between(action,actions),advice);
  if(now!=null&&!paused){
   var check=Btn(externalRunning?"Проверяю сайт…":Bi("Проверить","Run check"),()=>{Navigate(8);CheckExternal();},false,"Запрашивает адрес и HTTPS-ответ example.org");
   check.Tag="check-internet";check.IsEnabled=!externalRunning;
   externalButton=check;
   check.Padding=new Thickness(9,4,9,4);
   actions.Children.Insert(0,check);
  }
  bool hasExternal=!paused&&externalCheck!=null&&externalCheckedEpoch==externalEpoch&&DateTime.UtcNow-externalAt<TimeSpan.FromMinutes(2);
  if(hasExternal){
   string text=externalCheck.Result==ExternalResult.DnsUnavailable
    ?L("DNS не вернул адрес example.org. Возможна проблема с DNS или доступом к нему.")
    :externalCheck.Result==ExternalResult.SiteUnavailable
    ?L("DNS нашёл адрес, но HTTPS не ответил. Возможна проблема на пути к сайту.")
    :externalCheck.Result==ExternalResult.SiteReached
    ?L("Сайт example.org ответил по HTTPS за ")+externalCheck.Milliseconds+" "+Locale.Ms+"."
    :L("Проверка сайта недоступна. Попробуй ещё раз.");
   var external=Desc(text);AutomationProperties.SetLiveSetting(external,AutomationLiveSetting.Polite);
   content.Children.Add(external);
  }
  if(firstRun) {
   var guide=Desc("Нажми на показатель, чтобы открыть его график. Значок у часов показывает пинг, даже когда окно свёрнуто.");
   var close=Btn("Понятно",()=>{firstRun=false;Persist();Draw();});
   content.Children.Add(PanelBox(Between(guide,close),8));
  }
  content.Margin=M(5,1);
  return content;
 }
 Button externalButton;
}
}
