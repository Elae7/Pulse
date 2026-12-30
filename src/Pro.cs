using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Media;

namespace Pulse {
internal partial class MainWindow {
 void RefreshPro(){
  if(page==5&&labTab==4&&IsVisible&&WindowState!=WindowState.Minimized)Draw();
 }
 Border ProTool(string title,string note,string label,Action run,string tip,bool on=false){
  var line=Between(Stack(T(title,15,on?green:fg,true),T(note,12,sub)),Btn(label,run,on,tip));
  var box=PanelBox(line,9);box.Margin=M(0,5);box.ToolTip=tip;
  return box;
 }
 void ChooseProgram(){
  var picker=new Microsoft.Win32.OpenFileDialog{Title="Выбери программу",Filter="Приложение Windows|*.exe",CheckFileExists=true};
  if(picker.ShowDialog(this)!=true)return;
  if(!CanBlock(picker.FileName)){MessageBox.Show(this,"Выбери локальную программу вне папки Windows.");return;}
  BlockProgram(this,picker.FileName);
 }
 void ProTools(){
  var devices=now==null?new Device[0]:Neighbours(now).OrderByDescending(IsFresh).ThenBy(x=>x.Ip).ToArray();
  var radar=new Canvas{Width=194,Height=194,HorizontalAlignment=HorizontalAlignment.Center,Margin=M(5,5)};
  foreach(int r in new[]{30,60,90}){
   var ring=new Ellipse{Width=r*2,Height=r*2,Stroke=B(blue),Opacity=.24,Fill=B(tint)};
   Canvas.SetLeft(ring,97-r);Canvas.SetTop(ring,97-r);radar.Children.Add(ring);
  }
  var center=Mono("ПК",13,green);Canvas.SetLeft(center,89);Canvas.SetTop(center,88);radar.Children.Add(center);
  for(int j=0;j<Math.Min(24,devices.Length);j++){
   var d=devices[j];double a=j*2.39996,r=42+j%3*20;
   var dot=Btn("●",()=>DeviceInfo(d),false,Label(d)+" · "+d.Ip+" · "+d.Mac);
   dot.Padding=new Thickness(0);dot.Margin=M();dot.Width=22;dot.Height=22;dot.FontSize=16;
   dot.Foreground=B(IsFresh(d)?green:blue);dot.MouseLeave+=delegate{dot.Foreground=B(IsFresh(d)?green:blue);};
   Canvas.SetLeft(dot,86+r*Math.Cos(a));Canvas.SetTop(dot,86+r*Math.Sin(a));radar.Children.Add(dot);
  }
  var left=Stack(Between(T("Радар  /  "+devices.Length,17,fg,true),Btn("Все",()=>Navigate(1),false,"Показывает устройства из кэша Windows.")),radar,
   T("Кэш Windows · до 24 точек",13,sub),T("Зелёные — новые в сеансе",13,green),T("Нажми точку для MAC и бренда",12,sub));
  left.ToolTip="Расположение условное. Кэш не подтверждает, что устройство сейчас онлайн.";
  var right=Stack(
   ProTool("Соединения","Адреса программ · каждые 2 с","Смотреть",Connections,"Показывает адреса TCP без чтения сообщений."),
   ProTool("Порты этого ПК","TCP / UDP · 22, 80, 443, 445, 3389","Проверить",()=>{labTab=2;ReadPorts();},"Какие порты использует твой ПК. Другие устройства не опрашиваются."),
   ProTool("Замок программ","Запрет исходящих подключений","Выбрать EXE",ChooseProgram,"Выбери файл и подтверди запрет. Он останется после выхода."),
   ProTool("Canary",canaryNote,canary==null?"Запустить":"Остановить",ToggleCanary,"Ждёт одно подключение до 15 минут в частной сети.",canary!=null),
   ProTool("Стоп VPN",armedTunnel==null?"Реакция на отключение адаптера":"Включён · до первого обрыва",armedTunnel==null?"Настроить":"Снять",()=>{
    if(armedTunnel!=null){armedTunnel=null;RefreshPro();return;}
    StackPanel content;var w=Popup("Стоп VPN",out content);
    content.Children.Add(Desc("При потере VPN Pinglo попробует закрыть исходящий трафик основного адаптера. Возможна задержка. Правило останется после выхода."));
    content.Children.Add(Btn("Выбрать активный VPN",()=>ArmVpn(w),true,"Проверь адаптеры перед подтверждением."));
    w.ShowDialog();RefreshPro();
   },"Работает только при запущенном Pinglo. Не гарантирует мгновенную блокировку.",armedTunnel!=null),
   Line(Btn("Процессы",AuditPage,false,"Проверить подписи программ и их локальные подключения."),Btn("Правила Pinglo",()=>RulesDialog(this),false,"Здесь можно снять ранее созданные запреты.")));
  var cardLeft=PanelBox(left);cardLeft.Margin=new Thickness(0,0,10,0);
  body.Children.Add(Columns(new double[]{.39,.61},cardLeft,right));
 }
}
}
