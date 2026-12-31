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
   Btn("События",()=>OpenHistory(1),historyTab==1),Btn("Pro · PDF",()=>OpenHistory(2),historyTab==2)));
  tabs.Margin=M(5,14);body.Children.Add(tabs);
  if(historyTab==0){labTab=0;Lab(incidentCardTime);}
  else if(historyTab==1)Journal();else Week();
 }
 void AddLanguagePicker(Window settings,StackPanel content){
  var label=T("Язык",14,fg,true);
  label.Margin=M(10,4);
  var selector=new ComboBox{ItemsSource=new[]{L("Системный"),"Русский","English"},
   SelectedIndex=Locale.Choice=="ru"?1:Locale.Choice=="en"?2:0,
   Margin=M(0,8),Padding=new Thickness(9,4,9,4)};
  AutomationProperties.SetLabeledBy(selector,label);
  selector.SelectionChanged+=delegate{
   if(selector.SelectedIndex<0)return;
   Locale.Choice=new[]{"system","ru","en"}[selector.SelectedIndex];
   settings.Close();
   ApplyAppearance();
   Dispatcher.BeginInvoke(new Action(More));
  };
  content.Children.Add(label);
  content.Children.Add(selector);
 }
}
}
