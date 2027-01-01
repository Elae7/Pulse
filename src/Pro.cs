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
 Border ProTool(string title,string note,string glyph,Action run,string tip,bool on=false){
  var key=Btn(title,run,false,tip,true);key.Margin=M();key.Padding=new Thickness(6,3,6,3);
  var icon=T(glyph,22,on?green:purple,true);icon.FontFamily=new FontFamily("Segoe MDL2 Assets");icon.Width=43;
  var caption=T(note,13,sub);caption.Margin=M(3);
  key.Content=Columns(new[]{-1.0,1,-1},icon,Stack(T(title,17,fg,true),caption),T("›",24,purple));
  System.Windows.Automation.AutomationProperties.SetName(key,L(title));
  var box=Lens(key);box.Margin=M(0,6);
  ToolTipService.SetInitialShowDelay(key,270);
  key.Background=Brushes.Transparent;
  key.MouseEnter+=delegate{key.Background=Refract(true);};
  key.MouseLeave+=delegate{key.Background=Brushes.Transparent;};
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
  var radar=new Canvas{Width=174,Height=174,HorizontalAlignment=HorizontalAlignment.Center,Margin=M(5,5)};
  foreach(int r in new[]{26,52,78}){
   var ring=new Ellipse{Width=r*2,Height=r*2,Stroke=B(blue),Opacity=.24,Fill=B(tint)};
   Canvas.SetLeft(ring,87-r);Canvas.SetTop(ring,87-r);radar.Children.Add(ring);
  }
  var center=Mono("ПК",13,green);Canvas.SetLeft(center,79);Canvas.SetTop(center,78);radar.Children.Add(center);
  for(int j=0;j<Math.Min(24,devices.Length);j++){
   var d=devices[j];double a=j*2.39996,r=36+j%3*18;
   var dot=Btn("●",()=>DeviceInfo(d),false,Label(d)+" · "+d.Ip+" · "+d.Mac);
   dot.Padding=new Thickness(0);dot.Margin=M();dot.Width=22;dot.Height=22;dot.FontSize=16;
   dot.Foreground=B(IsFresh(d)?green:blue);dot.MouseLeave+=delegate{dot.Foreground=B(IsFresh(d)?green:blue);};
   Canvas.SetLeft(dot,76+r*Math.Cos(a));Canvas.SetTop(dot,76+r*Math.Sin(a));radar.Children.Add(dot);
  }
  var left=Stack(Between(T(Bi("Радар · ","Radar · ")+devices.Length,15,fg,true),Btn(Bi("Все","All"),()=>Navigate(1),false,"Показывает устройства из кэша Windows.")),radar,
   T(Bi("До 24 из кэша Windows","Up to 24 cached devices"),12,sub),T(Bi("Зелёные — новые за 10 мин","Green · new in last 10 min"),12,green));
  left.ToolTip=Bi("Нажми точку для деталей. Положение условное. Устройство может быть офлайн.","Select a dot for details. Positions are illustrative. Devices may be offline.");
  var right=Stack(
   ProTool("Проверить устройство",Bi("Устройства и программы","Devices and apps"),"\uE968",()=>ProMenu(0),"Проверка выбранного устройства и локальных подключений."),
   ProTool("Посмотреть трафик",Bi("Запись 30 секунд или файл","Record 30 seconds or open a file"),"\uE9D2",TrafficCapture,"Локальный анализ адресов, портов и байтов."),
   ProTool("Защита",Bi("Доступ программ и VPN","App access and VPN"),"\uEA18",()=>ProMenu(2),"Включай только нужные инструменты."),
   Mono(Bi("Ловушка ","Canary ")+(canary==null?Bi("выкл","off"):canaryNote)+"   /   VPN "+(armedTunnel==null?Bi("выкл","off"):Bi("вкл","on")),12,sub));
  var cardLeft=PanelBox(left,8);cardLeft.Margin=new Thickness(0,0,10,0);
  body.Children.Add(Columns(new double[]{.39,.61},cardLeft,right));
 }
 void VpnOptions(){
    if(armedTunnel!=null){armedTunnel=null;RefreshPro();return;}
    StackPanel content;var w=Popup("Стоп VPN",out content);
    content.Children.Add(Desc("При потере VPN Pinglo попробует закрыть исходящий трафик основного адаптера. Возможна задержка. Правило останется после выхода."));
    content.Children.Add(Btn("Выбрать активный VPN",()=>ArmVpn(w),true,"Проверь адаптеры перед подтверждением."));
    w.ShowDialog();RefreshPro();

 }
 void ProMenu(int section){
  StackPanel p;var w=Popup(section==0?"Проверить устройство":section==1?"Разобрать трафик":"Защита",out p);
  Action<string,string,Action> add=(title,note,run)=>{
   var b=Btn(title,()=>{w.Close();run();},false,note);
   b.HorizontalAlignment=HorizontalAlignment.Stretch;b.Margin=M(5,5);
   p.Children.Add(b);p.Children.Add(Desc(note));
  };
  if(section==0){
   add("Порты своего устройства","Проверь, какие службы отвечают на твоём устройстве.",()=>DevicePorts());
   add("Соединения этого ПК","Программы, IP и порты. Без чтения сообщений.",Connections);
   add("Порты этого ПК","Посмотри, какие порты использует Windows.",()=>{labTab=2;ReadPorts();});
   add("Процессы","Локальные подписи и подключения программ.",AuditPage);


   add("Трафик по программам",Bi("Скорость сейчас и расход за сутки.","Live speed and daily usage."),()=>OpenConsole(6));
  }else{
   add("Замок программы","Запрет исходящих. Нужен администратор. Правило сохранится.",ChooseProgram);
   add(canary==null?"Ловушка · запустить":"Ловушка · остановить","Один контакт на случайном порту до 15 минут.",ToggleCanary);
   add(armedTunnel==null?"Стоп VPN · настроить":"Стоп VPN · снять слежение","Реакция на потерю адаптера. Возможны задержка и утечка.",VpnOptions);
   add("Правила Pinglo","Снять созданные Pinglo запреты.",()=>RulesDialog(this));
  }
  w.ShowDialog();
 }

}
}
