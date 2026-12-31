using System;
using System.Windows;
using System.Windows.Controls;

namespace Pulse {
internal partial class MainWindow {
 bool firstRun,readUnavailable;
 Button diagnosisHistory;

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
   case Diagnosis.RouterSteady:return "Недавние ответы роутера в норме. Если тормозит конкретный сайт или игра, задержка может быть дальше.";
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
  var title=T(paused?"Замеры на паузе":DiagnosisTitle(diagnosis),19,diagnosis==Diagnosis.RouterSteady&&!paused?green:fg,true);
  title.TextWrapping=TextWrapping.Wrap;
  var action=Btn("Сбои",()=>OpenLab(0),false,"Открыть карточки сбоев");
  action.Padding=new Thickness(9,4,9,4);
  action.Tag="diagnosis-history";diagnosisHistory=action;
  var label=T("Диагностика сети",12,purple,true);
  var advice=Desc(paused?"Возобнови замеры через настройки, чтобы увидеть текущее состояние.":DiagnosisAdvice(diagnosis));
  advice.Margin=M(2,1);
  var content=Stack(Between(label,action),title,advice);
  if(firstRun) {
   var guide=Desc("Нажми на показатель, чтобы открыть его график. Значок у часов показывает пинг, даже когда окно свёрнуто.");
   var close=Btn("Понятно",()=>{firstRun=false;Persist();Draw();});
   content.Children.Add(PanelBox(Between(guide,close),8));
  }
  var panel=Lens(content);
  panel.Margin=M(1,10);
  return panel;
 }
}
}
