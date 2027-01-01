using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace Pulse {
internal partial class MainWindow {
 static string L(string value){return Locale.Get(value);}
 int historyTab;
 void OpenHistory(int tab){
  historyTab=tab;
  selectedIncident=null;
  Navigate(4);
 }
 void HistoryView(DateTime? incidentCardTime){

  var tabs=Between(Btn(Bi("‹ График","‹ Chart"),()=>Navigate(0)),Line(
   Btn("Сбои",()=>OpenHistory(0),historyTab==0),
   Btn("События",()=>OpenHistory(1),historyTab==1),Btn(Bi("Отчёты","Reports"),()=>OpenHistory(2),historyTab==2)));
  tabs.Margin=M(5,14);body.Children.Add(tabs);
  if(historyTab==0){labTab=0;Lab(incidentCardTime);}
  else if(historyTab==1)Journal();else Week();
 }
 void AddLanguagePicker(Action refresh,StackPanel content){
  var choices=Line();
  foreach(var option in new[]{"system","ru","en"}){
   string id=option;
   var key=Btn(id=="system"?"Системный":id=="ru"?"Русский":"English",()=>{
    if(Locale.Choice==id)return;
    Locale.Choice=id;refresh();
   },Locale.Choice==id);
   key.Padding=new Thickness(9,8,9,8);
   AutomationProperties.SetName(key,L("Язык")+" · "+key.Content+(Locale.Choice==id?" · "+L("Выбрано"):""));
   choices.Children.Add(key);
  }
  var row=Between(T("Язык",13,sub,true),choices);row.Margin=M(9,2);
  content.Children.Add(row);
 }
}
}
