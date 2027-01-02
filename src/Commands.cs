using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Pulse {
internal partial class MainWindow {
 void SwitchTheme(){
  light=!light;ApplyAppearance();
 }
 void ApplyAppearance(){
  Persist();Draw();
  if(mini!=null)mini.Content=MiniBody();

  RefreshTray();
 }
 void OpenLab(int tab){selectedIncident=null;incidentPlot=null;labTab=tab;Navigate(5);}
 void Commands(){
  StackPanel panel;
  var dialog=Popup("Быстрые действия",out panel);
  var query=Field("");query.Margin=M(14,10);
  System.Windows.Automation.AutomationProperties.SetName(query,"Найти действие");
  var results=new StackPanel();
  var scroll=new ScrollViewer{Content=results,Height=260,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  var caption=T("↑ ↓   Выбрать     Enter   Открыть     Esc   Закрыть",12,sub);
  caption.Margin=M(10,0);
  panel.Children.Add(query);panel.Children.Add(scroll);panel.Children.Add(caption);
  var commands=new List<Tuple<string,string,Action>>();
  Action<string,string,Action> add=(key,title,callback)=>commands.Add(Tuple.Create(key,title,callback));
  add("deviceports","Порты своего устройства",()=>DevicePorts());
  add("packets","Посмотреть трафик · пакеты и PCAP",TrafficCapture);
  add("tools",Bi("Подключения и защита","Connections and protection"),()=>OpenLab(4));
  add("tcp","Соединения программ",Connections);
  add("audit","Процессы · TCP и UDP",AuditPage);
  add("monitor","Контроль сети · Wi-Fi и джиттер",MonitorPage);
  add("diagnostics",Bi("Диагностика","Diagnostics"),()=>Navigate(8));
  add("ping","Пинг до роутера",()=>{mode=1;Navigate(0);});
  add("traffic","Трафик компьютера",()=>{mode=0;Navigate(0);});
  add("events","Сбои и пропуски",()=>OpenLab(0));
  add("compare","До и после",()=>OpenLab(1));
  add("guard","Изменения подключения",()=>OpenLab(3));
  add("sha256","Сравнить файл по SHA-256",VerifyFile);
  add("ports","Порты этого компьютера",()=>OpenLab(2));
  add("test","Проверить доступ к сайту",Tools);
  add("report","Сводка и экспорт CSV",Report);
  add("map","Карта сети",()=>Navigate(3));
  add("week",Bi("Отчёты за 7 и 30 дней","7 and 30 day reports"),()=>OpenHistory(2));
  add("pdf",Bi("Сохранить PDF","Save PDF"),SavePdf);
  add("feed","Лента событий",()=>OpenConsole(2));
  add("flow","Трафик программ",()=>OpenConsole(6));
  add("privacy","Связь · DNS, роутер и VPN",()=>OpenConsole(7));
  add("stealth","Стекло · Прозрачность виджета",()=>OpenWidgetSettings(this));
  add("lan","Устройства в сети",OpenLan);
  add("dock","Виджет · Встроить в трей или отделить",DockCommand);
  add("mini","Мини-виджет",ToggleMini);
  add("widget","Виджет и уведомления",()=>OpenWidgetSettings(this));
  add("theme",light?"Тёмная тема":"Светлая тема",SwitchTheme);
  add("settings","Настройки",More);
  var matches=commands;
  int selected=0;
  Action<int> run=index=>{
   if(index<0||index>=matches.Count)return;
   var action=matches[index].Item3;
   dialog.Close();action();
  };
  Action update=()=>{
   results.Children.Clear();
   if(matches.Count==0){results.Children.Add(Desc("Ничего не найдено. Попробуй «пинг» или «отчёт»."));return;}
   for(int j=0;j<matches.Count;j++){
    int index=j;var cmd=matches[j];
    var row=Btn("",()=>run(index),j==selected);
    var key=T("> "+cmd.Item1,13,j==selected?purple:blue,true);key.Width=95;key.FontFamily=new FontFamily("Consolas");
    var name=T(cmd.Item2,14,fg);name.Width=245;
    row.Content=Line(key,name);
    System.Windows.Automation.AutomationProperties.SetName(row,cmd.Item2);
    row.Margin=M(1,1);results.Children.Add(row);
   }
   scroll.UpdateLayout();
   ((FrameworkElement)results.Children[selected]).BringIntoView();
  };
  query.TextChanged+=delegate{
   var needle=query.Text.Trim();
   if(needle.Equals("pro",StringComparison.OrdinalIgnoreCase))needle="week";
   matches=commands.Where(c=>(c.Item1+" "+c.Item2+" "+L(c.Item2)).IndexOf(needle,StringComparison.OrdinalIgnoreCase)>=0
    ||(c.Item1=="report"&&"отчёт отчет".Contains(needle.ToLowerInvariant()))
    ||(c.Item1=="test"&&"dns днс https интернет сайт".Contains(needle.ToLowerInvariant()))
    ||(c.Item1=="widget"&&"настройки виджета порог оповещения".Contains(needle.ToLowerInvariant()))
    ||(c.Item1=="guard"&&"контроль dns днс шлюз сеть".Contains(needle.ToLowerInvariant()))).ToList();
   selected=0;update();
  };
  query.PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Enter){e.Handled=true;run(selected);}
   else if((e.Key==Key.Down||e.Key==Key.Up)&&matches.Count>0){
    e.Handled=true;selected=(selected+matches.Count+(e.Key==Key.Down?1:-1))%matches.Count;update();
   }
  };
  dialog.Loaded+=delegate{update();query.Focus();};
  dialog.ShowDialog();
 }
}
}
