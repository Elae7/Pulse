using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System;
namespace Pulse {
internal partial class MainWindow {
 Button IconBtn(string kind,string label,Action action){
  string data=kind=="play"?"M6 4 L17 10 L6 16 Z":kind=="pause"?"M7 4 V16 M13 4 V16":kind=="widget"?"M2 4 H18 V15 H2 Z M10 9 H16 V13 H10 Z":kind=="report"?"M5 2 H12 L16 6 V18 H5 Z M8 9 H13 M8 13 H13":"M3 5 H17 M3 10 H17 M3 15 H17 M7 3 V7 M13 8 V12 M9 13 V17";
  if(kind=="info")data="M10 1 A9 9 0 1 1 9.99 1 M10 9 V14 M10 6 V6.2";
  if(kind=="search")data="M15 9 A6 6 0 1 1 3 9 A6 6 0 1 1 15 9 M13.5 13.5 L19 19";
  if(kind=="theme")data="M10 2 A8 8 0 1 0 10 18 A8 8 0 1 0 10 2 M10 2 V18 M13 5 V15 M16 8 V12";
  var b=Btn("",action,false,label);
  b.Padding=new Thickness(9,7,9,7);
  var path=new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Stroke=B(kind=="search"?purple:kind=="theme"?blue:kind=="report"?green:fg),StrokeThickness=1.6,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=18,Height=18,Stretch=Stretch.Uniform};
  b.Content=path;
  System.Windows.Automation.AutomationProperties.SetName(b,L(label));
  return b;
 }
 void FadeIn(UIElement element){
  if(!MotionEnabled||element==null||(!IsVisible&&!element.IsVisible))return;
  var animation=new DoubleAnimation(.68,1,TimeSpan.FromMilliseconds(155)){
   EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
  };
  element.BeginAnimation(OpacityProperty,animation);
 }
 void AnimateButton(Button b){
  if(!MotionEnabled)return;
  b.MouseEnter+=ButtonMotion;b.MouseLeave+=ButtonMotion;
  b.IsKeyboardFocusedChanged+=ButtonFocus;
  b.PreviewMouseLeftButtonDown+=ButtonPress;b.PreviewMouseLeftButtonUp+=ButtonMotion;
  b.LostMouseCapture+=ButtonMotion;
 }
 void ButtonFocus(object sender,DependencyPropertyChangedEventArgs e){ButtonMotion(sender,null);}
 void ButtonPress(object sender,RoutedEventArgs e){MoveButton((Button)sender,.965);}
 void ButtonMotion(object sender,RoutedEventArgs e){
  var b=(Button)sender;
  MoveButton(b,b.IsMouseOver||b.IsKeyboardFocused?1.012:1);
 }
 void MoveButton(Button b,double target){
  if(!b.IsVisible||!MotionEnabled)return;
  var scale=b.RenderTransform as ScaleTransform;
  if(scale==null){
   if(target==1)return;
   b.RenderTransform=scale=new ScaleTransform();b.RenderTransformOrigin=new Point(.5,.5);
  }
  double from=scale.ScaleX;
  scale.ScaleX=scale.ScaleY=target;
  var motion=new DoubleAnimation(from,target,TimeSpan.FromMilliseconds(target<1?85:155)){
   EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,motion);
  scale.BeginAnimation(ScaleTransform.ScaleYProperty,motion);
 }
 void More(){
  StackPanel p;var w=Popup("Настройки",out p);
  AddLanguagePicker(w,p);
  p.Children.Add(Btn(light?"Тёмная тема":"Светлая тема",()=>{w.Close();SwitchTheme();}));
  p.Children.Add(Btn(graphite?"Оформление · включить Liquid Glass":"Оформление · включить Graphite",()=>{w.Close();graphite=!graphite;ApplyAppearance();}));
  p.Children.Add(Btn("Виджет и уведомления",()=>{w.Close();OpenWidgetSettings(this);}));
  p.Children.Add(Btn(paused?"Продолжить замеры":"Пауза замеров",()=>{w.Close();TogglePause();}));
  var extra=Stack();
  extra.Children.Add(Btn(reduceMotion?"Анимация · по настройкам Windows":"Анимация · уменьшить движение",()=>{w.Close();reduceMotion=!reduceMotion;ApplyAppearance();}));
  if(!graphite)extra.Children.Add(Btn(winter?"Выключить зимнее оформление":"Включить зимнее оформление",()=>{w.Close();winter=!winter;ApplyAppearance();}));
  extra.Children.Add(Btn(DockVisible?"Отделить от панели задач":"Встроить в трей",()=>{w.Close();DockCommand();}));
  extra.Children.Add(Btn("Карта",()=>{w.Close();Navigate(3);}));
  extra.Children.Add(Btn("Быстрые действия   ·   Ctrl + K",()=>{w.Close();Commands();}));
  extra.Children.Add(Btn("Контроль сети",()=>{w.Close();MonitorPage();}));
  extra.Children.Add(Btn("Проверить доступ к сайту",()=>{w.Close();Tools();}));
  if(now!=null)extra.Children.Add(Btn("Сохранить отчёт",()=>{w.Close();Report();}));
  if(now!=null)extra.Children.Add(Btn("Моё подключение",()=>{w.Close();Info();}));
  p.Children.Add(new Expander{Header=L("Дополнительно"),Foreground=B(fg),Content=extra,Margin=M(9,9)});
  p.Children.Add(Btn("О приложении",()=>{w.Close();Pro();}));
  w.ShowDialog();
 }
 void Pro(){
  StackPanel p;var w=Popup("О Pinglo",out p);
  p.Children.Add(Desc(L("Версия ")+ReleaseVersion+L("   ·   Портативное приложение")));
  p.Children.Add(Desc(Locale.English?"Created by Elae7":"Автор проекта · Elae7"));
  Plan(p,"Pinglo для Windows","Твоя сеть изнутри. Смотри события, расход трафика и изменения подключения.");
  p.Children.Add(Desc("История за 30 дней хранится на этом ПК. Проверки внешнего IP, DNS, HTTPS и обновлений запускаются по кнопке."));
  var status=Desc("Проверка версии на GitHub запускается вручную.");
  Button check=null;
  check=Btn("Проверить обновления",async ()=>{
   check.IsEnabled=false;status.Text=L("Проверяю GitHub…");
   status.Text=await System.Threading.Tasks.Task.Run(()=>WebCheck(true));check.IsEnabled=true;
  },true);
  p.Children.Add(Line(check,Btn("Релизы ↗",()=>{
   try{System.Diagnostics.Process.Start(Releases);}
   catch{status.Text=Releases;}
  })));
  p.Children.Add(status);w.ShowDialog();
 }
 void Plan(StackPanel list,string title,string text){
  list.Children.Add(T(title,15,fg,true));list.Children.Add(Desc(text));
 }
}
}
