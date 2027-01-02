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
 int assistantEpoch;
 bool assistantEnglish;
 DateTime assistantAt;
 Button assistantAction,assistantCancel;

 bool AssistantContextMatches(){
  return !paused&&assistantEpoch==externalEpoch&&assistantNetwork==(now==null?null:now.Id)&&assistantEnglish==Locale.English;
 }
 void CancelAssistant(){
  if(assistantRequest!=null&&!assistantCancelled){assistantCancelled=true;assistantRequest.Cancel();}
 }
 void PrepareAssistantContext(){
  if(assistantRequest!=null||assistantAnswer!=null){
   if(!AssistantContextMatches()){
    CancelAssistant();assistantAnswer=null;
   }else if(assistantRequest==null&&DateTime.UtcNow-assistantAt>TimeSpan.FromMinutes(2))assistantAnswer=null;
  }
 }
 async void AskAssistant(){
  if(assistantRequest!=null||paused||now==null||previewOnly||exiting||!assistantExpanded||!IsVisible||WindowState==WindowState.Minimized)return;
  // A fresh user decision is required for every model request; no discovery on launch.
  var permission=MessageBox.Show(this,Bi("Используй ИИ только после отключения облачных функций в Ollama (локальный режим). Pinglo отправит только числа замеров и статусы на 127.0.0.1:11434, без имён, адресов и данных приложений. Pinglo не может проверить, куда передаёт данные сам сервер Ollama. Модели не загружаются. Ответ — подсказка, не диагноз.\n\nПодтверждаешь, что локальный режим Ollama уже включён, и разрешаешь этот запрос?","Use AI only after disabling cloud features in Ollama (local-only mode). Pinglo sends only measurement numbers and fixed statuses to 127.0.0.1:11434, never names, addresses or app data. Pinglo cannot verify the Ollama server's own routing. No models are downloaded. The reply is a suggestion, not a diagnosis.\n\nDo you confirm that Ollama is already in local-only mode and allow this request?"),Bi("Локальный ИИ","Local AI"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No);
  if(permission!=MessageBoxResult.Yes||exiting||paused||now==null||!assistantExpanded||!IsVisible||WindowState==WindowState.Minimized)return;
  assistantEpoch=externalEpoch;assistantNetwork=now.Id;assistantEnglish=Locale.English;assistantAt=DateTime.UtcNow;
  // Rebuild the reading after the confirmation: the modal dialog allows the network sample to refresh.
  var reading=CurrentAssistantReading();
  assistantCancelled=false;assistantGenerated=false;assistantAnswer=null;
  var source=new CancellationTokenSource(LocalOllama.DeadlineMilliseconds);
  assistantRequest=source;Draw();
  string answer=null;
  try{
   bool english=assistantEnglish;
   var result=await Task.Run(()=>LocalOllama.Ask(reading,english,source.Token),source.Token);
   source.Token.ThrowIfCancellationRequested();
   switch(result.State){
    case LocalAdviceStatus.Success:answer=result.Text;assistantGenerated=true;break;
    case LocalAdviceStatus.NoModel:answer=Bi("Подходящая небольшая локальная модель Ollama не найдена. Совет Pinglo доступен выше.","No suitable small installed local Ollama model was found. Pinglo's rule-based advice is above.");break;
    case LocalAdviceStatus.Incomplete:answer=Bi("ИИ не вернул подходящий короткий ответ. Используй совет Pinglo выше.","AI did not return a suitable short answer. Use Pinglo's rule-based advice above.");break;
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
 AssistantReading CurrentAssistantReading(){
  var recent=history.FindAll(s=>now!=null&&s.Id==now.Id&&(now.At-s.At).TotalSeconds>=0&&(now.At-s.At).TotalSeconds<=60);
  var quality=LinkQuality.Measure(recent);
  double peak=double.NaN;
  foreach(var sample in recent)if(sample.Probe&&!double.IsNaN(sample.Ping)&&(double.IsNaN(peak)||sample.Ping>peak))peak=sample.Ping;
  var site=now!=null&&!externalRunning&&externalCheckedEpoch==externalEpoch&&DateTime.UtcNow-externalAt<TimeSpan.FromMinutes(2)?externalCheck:null;
  return new AssistantReading(CurrentDiagnosis(),quality,peak,now!=null&&now.Wifi?now.Signal:double.NaN,site);
 }
 FrameworkElement AssistantBox(){
  PrepareAssistantContext();
  // The immediate rule-based next step is already visible in Diagnostics.
  var panel=Stack(CompactNote(Bi("При желании уточни совет с помощью ИИ.","Ask AI for more detail if you want.")));
  bool busy=assistantRequest!=null;
  assistantAction=Btn(busy?Bi("Запрос к ИИ…","Asking AI…"):Bi("Уточнить с ИИ","Ask AI"),AskAssistant,true);
  assistantAction.Tag="assistant-ai";assistantAction.Margin=new Thickness(0);assistantAction.HorizontalAlignment=HorizontalAlignment.Left;assistantAction.IsEnabled=!busy&&!paused&&now!=null&&!previewOnly;
  if(busy){
   assistantCancel=Btn(assistantCancelled?Bi("Отмена…","Cancelling…"):Bi("Отмена","Cancel"),()=>{CancelAssistant();Draw();});
   assistantCancel.Tag="assistant-cancel";assistantCancel.IsEnabled=!assistantCancelled;
   panel.Children.Add(Line(assistantAction,assistantCancel));
  }else{assistantCancel=null;panel.Children.Add(assistantAction);}
  if(busy){var pending=Desc(Bi("Ждём ответ локальной модели. Можно отменить.","Waiting for the local model. You can cancel."));pending.Margin=M(6,0);panel.Children.Add(pending);}
  if(!busy&&assistantAnswer!=null){
   var name=T((assistantGenerated?Bi("Локальный ИИ · совет, не диагноз","Local AI · suggestion, not a diagnosis"):Bi("Локальный ИИ","Local AI"))+" · "+assistantAt.ToLocalTime().ToString("HH:mm"),12,purple,true);name.Margin=M(9,0);panel.Children.Add(name);
   // A TextBlock is deliberately used: no markup, hyperlinks, commands, or action dispatch.
   var output=new TextBlock{Text=assistantAnswer,Foreground=B(sub),FontSize=13,TextWrapping=TextWrapping.Wrap,Margin=M(4,0)};panel.Children.Add(output);
  }
  panel.Margin=M(9,0);
  return panel;
 }
}
}
