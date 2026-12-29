using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System;
namespace Pulse {
internal partial class MainWindow {
 Button IconBtn(string kind,string label,Action action){
  string data=kind=="play"?"M6 4 L17 10 L6 16 Z":kind=="pause"?"M7 4 V16 M13 4 V16":kind=="widget"?"M2 4 H18 V15 H2 Z M10 9 H16 V13 H10 Z":kind=="report"?"M5 2 H12 L16 6 V18 H5 Z M8 9 H13 M8 13 H13":"M3 5 H17 M3 10 H17 M3 15 H17 M7 3 V7 M13 8 V12 M9 13 V17";
  var b=Btn("",action,false,label);
  b.Padding=new Thickness(9,7,9,7);
  var path=new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Stroke=B(fg),StrokeThickness=1.6,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=18,Height=18,Stretch=Stretch.Uniform};
  b.Content=path;
  System.Windows.Automation.AutomationProperties.SetName(b,label);
  return b;
 }
 void AnimateButton(Button b){
  if(SystemParameters.ClientAreaAnimation){
   var scale=new ScaleTransform(1,1);b.RenderTransform=scale;b.RenderTransformOrigin=new Point(.5,.5);
   Action<double> animate=v=>{
    var a=new DoubleAnimation(v,TimeSpan.FromMilliseconds(v<1?90:260)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
    scale.BeginAnimation(ScaleTransform.ScaleXProperty,a);scale.BeginAnimation(ScaleTransform.ScaleYProperty,a);
   };
   b.MouseEnter+=(s,e)=>animate(1.025);b.MouseLeave+=(s,e)=>animate(1);
   b.PreviewMouseDown+=(s,e)=>animate(.965);b.PreviewMouseUp+=(s,e)=>animate(1.025);
  }
 }
 void More(){
  StackPanel p;var w=Popup("Настройки",out p);
  p.Children.Add(Btn(light?"Тёмная тема":"Светлая тема",()=>{light=!light;Persist();w.Close();Draw();}));
  p.Children.Add(Btn(winter?"Выключить зимнее оформление":"Включить зимнее оформление",()=>{winter=!winter;Persist();w.Close();Draw();}));
  p.Children.Add(Btn("Брандмауэр, DNS и уведомления",()=>{w.Close();Tools();}));
  if(now!=null)p.Children.Add(Btn("Сведения об адаптере",()=>{w.Close();Info();}));
  p.Children.Add(Btn("Тарифы и обновления",()=>{w.Close();Pro();}));
  w.ShowDialog();
 }
 void Pro(){
  StackPanel p;var w=Popup("RILO   /   Тарифы",out p);
  p.Children.Add(Desc("Версия 2.4.0   ·   Без регистрации и списаний"));
  Plan(p,"Free    /    0 ₽    ·    Текущий тариф","Все функции версии 2.4. Графики, карта, виджет, история за неделю и отчёты.");
  Plan(p,"Pro    /    490 ₽ навсегда    ·    В планах","Одна покупка. Планируем историю за 90 дней, сравнение периодов и свои правила оповещений. Продажи ещё не открыты.");
  var status=Desc("Проверка версии на GitHub запускается вручную.");
  Button check=null;
  check=Btn("Проверить обновления",async ()=>{
   check.IsEnabled=false;status.Text="Проверяю GitHub…";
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