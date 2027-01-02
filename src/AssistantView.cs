using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace Pulse {
internal partial class MainWindow {
 bool assistantExpanded;
 CancellationTokenSource assistantRequest;
 bool assistantCancelled,assistantGenerated;
 string assistantNetwork,assistantAnswer;
 int assistantEpoch,assistantNetworkRevision;
 bool assistantEnglish;
 DateTime assistantAt;
 long assistantTick;
 TextBlock assistantStats;string displayedAssistantAnswer;
 Button assistantAction,assistantCancel;

 bool AssistantContextMatches(){
  return HasFreshSample&&assistantNetworkRevision==NetworkRevision&&assistantEpoch==externalEpoch&&assistantNetwork==(now==null?null:now.Id)&&assistantEnglish==Locale.English;
 }
 void CancelAssistant(){
  if(assistantRequest!=null&&!assistantCancelled){assistantCancelled=true;assistantRequest.Cancel();}
 }
 void PrepareAssistantContext(){
  if(assistantRequest!=null||assistantAnswer!=null){
   if(!AssistantContextMatches()){
    CancelAssistant();assistantAnswer=null;
   }else if(assistantRequest==null&&(!MeasurementTiming.Fresh(assistantTick,assistantAt,System.Diagnostics.Stopwatch.GetTimestamp(),DateTime.UtcNow,120)||
     assistantGenerated&&!IsCurrentAdvice(assistantAnswer,CurrentAssistantReading(),assistantEnglish)))assistantAnswer=null;
  }
 }
 async void AskAssistant(){
  if(assistantRequest!=null||paused||now==null||previewOnly||exiting||!assistantExpanded||!IsVisible||WindowState==WindowState.Minimized)return;
  if(!CurrentAssistantReading().CanAsk)return;
  int requestedEpoch=externalEpoch,requestedRevision=NetworkRevision;
  // A fresh user decision is required for every model request; no discovery on launch.
  var permission=MessageBox.Show(this,Bi("Используй ИИ только после отключения облачных функций в Ollama (локальный режим). Pinglo отправит только числа замеров и статусы на 127.0.0.1:11434, без имён, адресов и данных приложений. Pinglo не может проверить, куда передаёт данные сам сервер Ollama. Модели не загружаются. ИИ выбирает один из допустимых следующих замеров, не ставит диагноз.\n\nПодтверждаешь, что локальный режим Ollama уже включён, и разрешаешь этот запрос?","Use AI only after disabling cloud features in Ollama (local-only mode). Pinglo sends only measurement numbers and fixed statuses to 127.0.0.1:11434, never names, addresses or app data. Pinglo cannot verify the Ollama server's own routing. No models are downloaded. AI chooses one allowed next check, not a diagnosis.\n\nDo you confirm that Ollama is already in local-only mode and allow this request?"),Bi("Локальный ИИ","Local AI"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No);
  if(permission!=MessageBoxResult.Yes||page!=8||requestedEpoch!=externalEpoch||requestedRevision!=NetworkRevision||exiting||paused||now==null||!assistantExpanded||!IsVisible||WindowState==WindowState.Minimized)return;
  // Rebuild after the confirmation: the dialog allows readings to refresh.
  var reading=CurrentAssistantReading();
  if(!reading.CanAsk)return;
  assistantEpoch=externalEpoch;assistantNetworkRevision=NetworkRevision;assistantNetwork=now.Id;assistantEnglish=Locale.English;assistantAt=DateTime.UtcNow;assistantTick=System.Diagnostics.Stopwatch.GetTimestamp();
  assistantCancelled=false;assistantGenerated=false;assistantAnswer=null;
  var source=new CancellationTokenSource(LocalOllama.DeadlineMilliseconds);
  assistantRequest=source;Draw();
  string answer=null;
  try{
   bool english=assistantEnglish;
   var result=await Task.Run(()=>LocalOllama.Ask(reading,english,source.Token),source.Token);
   source.Token.ThrowIfCancellationRequested();
   switch(result.State){
    case LocalAdviceStatus.Success:
     if(AssistantContextMatches()&&IsCurrentAdvice(result.Text,CurrentAssistantReading(),assistantEnglish)){answer=result.Text;assistantGenerated=true;}
     else answer=Bi("Замеры изменились. Используй свежий совет Pinglo выше.","The readings changed. Use the updated Pinglo advice above.");
     break;
    case LocalAdviceStatus.NoModel:answer=Bi("Подходящая небольшая локальная модель Ollama не найдена. Совет Pinglo доступен выше.","No suitable small installed local Ollama model was found. Pinglo's rule-based advice is above.");break;
    case LocalAdviceStatus.Incomplete:answer=Bi("ИИ не выбрал допустимую проверку. Используй совет Pinglo выше.","AI did not select an allowed check. Use Pinglo's rule-based advice above.");break;
    default:answer=Bi("Локальный Ollama недоступен. Совет Pinglo доступен выше.","Local Ollama is unavailable. Pinglo's rule-based advice is above.");break;
   }
  }catch(OperationCanceledException){
   answer=assistantCancelled?Bi("Запрос отменён.","Request cancelled."):Bi("Локальный ИИ не успел ответить. Используй совет Pinglo выше.","Local AI did not reply in time. Use Pinglo's rule-based advice above.");
  }catch(Exception){answer=Bi("Локальный ИИ недоступен.","Local AI unavailable.");}
  finally{
   if(assistantRequest==source){
    assistantRequest=null;assistantAnswer=!exiting&&page==8&&assistantExpanded&&AssistantContextMatches()?answer:null;
    source.Dispose();if(!exiting&&page==8&&IsVisible)Draw();
   }else source.Dispose();
  }
 }
 static bool IsCurrentAdvice(string text,AssistantReading reading,bool english){
  return reading.CanAsk&&Array.Exists(reading.Checks,c=>AssistantReading.CheckText(c,english)==text);
 }
 AssistantReading CurrentAssistantReading(){
  long clock=System.Diagnostics.Stopwatch.GetTimestamp();
  var site=FreshExternalCheck();
  var status=externalRunning?SiteEvidence.Running:site!=null?SiteEvidence.Fresh:
   externalCheck!=null&&externalCheckedEpoch==externalEpoch?SiteEvidence.Expired:SiteEvidence.NotChecked;
  double siteAge=site==null?double.NaN:(clock-externalTick)/(double)System.Diagnostics.Stopwatch.Frequency;
  // PreviewOnly uses synthetic readings, never contacts real services.
  return new AssistantReading(CurrentDiagnosis(),now,history,widgetOptions.AlertThreshold,
   previewOnly&&now!=null?now.At:DateTime.Now,previewOnly&&now!=null?now.CounterTick:clock,site,status,siteAge);
 }
 void UpdateAssistantBox(AssistantReading reading){
  SetText(assistantStats,reading.Statistics(Locale.English));
  SetEnabled(assistantAction,assistantRequest==null&&!paused&&!previewOnly&&reading.CanAsk);
  if(assistantCancel!=null&&assistantCancelled){
   SetEnabled(assistantCancel,false);SetLabel(assistantCancel,Bi("Отмена…","Cancelling…"));
  }
 }
 FrameworkElement AssistantBox(AssistantReading reading){
  // Metrics and uncertainty are always computed offline, even if Ollama is absent.
  displayedAssistantAnswer=assistantAnswer;assistantStats=CompactNote("");
  var panel=Stack(assistantStats,
   CompactNote(Bi("Совет — по правилам. ИИ может выбрать другой шаг.","Rule-based advice. AI may choose another check.")));
  bool busy=assistantRequest!=null;
  assistantAction=Btn(busy?Bi("Запрос к ИИ…","Asking AI…"):Bi("Выбрать шаг с ИИ","Choose a check with AI"),AskAssistant,true);
  assistantAction.Tag="assistant-ai";assistantAction.Margin=new Thickness(0);assistantAction.HorizontalAlignment=HorizontalAlignment.Left;
  UpdateAssistantBox(reading);
  if(busy){
   assistantCancel=Btn(assistantCancelled?Bi("Отмена…","Cancelling…"):Bi("Отмена","Cancel"),()=>{CancelAssistant();Draw();});
   assistantCancel.Tag="assistant-cancel";assistantCancel.IsEnabled=!assistantCancelled;
   panel.Children.Add(Line(assistantAction,assistantCancel));
  }else{assistantCancel=null;panel.Children.Add(assistantAction);}
  if(busy){var pending=Desc(Bi("Ждём ответ локальной модели. Можно отменить.","Waiting for the local model. You can cancel."));pending.Margin=M(6,0);panel.Children.Add(pending);}
  if(!busy&&assistantAnswer!=null){
   var name=T((assistantGenerated?Bi("Выбор локального ИИ · по замерам","Local AI selection · from readings"):Bi("Локальный ИИ","Local AI"))+" · "+assistantAt.ToLocalTime().ToString("HH:mm"),12,purple,true);name.Margin=M(9,0);panel.Children.Add(name);
   // A TextBlock is deliberately used: no markup, hyperlinks, commands, or action dispatch.
   var output=new TextBlock{Text=assistantAnswer,Foreground=B(sub),FontSize=13,TextWrapping=TextWrapping.Wrap,Margin=M(4,0)};panel.Children.Add(output);
  }
  panel.Margin=M(5,0);
  return panel;
 }
}
}
