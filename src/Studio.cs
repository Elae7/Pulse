using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace Pulse {
internal partial class MainWindow {
 bool winter=true;
 int mode=0;
 void Palette(){
  bg=light?"#F1F4F9":winter?"#090E19":"#0C0D10";
  card=light?"#FFFFFF":winter?"#111B2B":"#17191E";
  edge=light?"#D6DEE9":winter?"#29394E":"#30343B";
  fg=light?"#142034":"#F3F6FC";sub=light?"#52617A":"#A2B0C7";
  purple=light?"#036B9C":winter?"#72D9FF":"#80ACFF";
  blue=light?"#7135BE":"#BB9BFF";green=light?"#007958":"#69E6BE";
  amber=light?"#A94A15":"#FFAE78";tint=light?"#DEF0FF":winter?"#203953":"#203149";
 }
 Brush Glass(string accent){
  var g=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.8)};
  var col=(Color)ColorConverter.ConvertFromString(accent);
  g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(light?22:34),col.R,col.G,col.B),0));
  g.GradientStops.Add(new GradientStop(Colors.Transparent,1));
  return g;
 }
 Border Frost(Border box,string accent){
  var el=box.Child;box.Child=null;
  var layer=new Grid{Margin=new Thickness(-box.Padding.Left)};
  layer.Children.Add(new Border{CornerRadius=new CornerRadius(12),Background=Glass(accent)});
  layer.Children.Add(new Border{Child=el,Padding=box.Padding});
  box.Child=layer;return box;
 }
 Border Mark(){
  return new Border{Width=34,Height=34,CornerRadius=new CornerRadius(9),Background=new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#93EDFF"),(Color)ColorConverter.ConvertFromString("#9079FF"),55),
   Child=new System.Windows.Shapes.Path{Data=Geometry.Parse("M4,22 H9 L14,11 M13,23 L19,11 M18,23 L24,11 H30"),Stroke=B("#101622"),StrokeThickness=3.2}};
 }
 UIElement Header(){
  var logo=Mark();
  var name=T("HOP/01",21,fg,true);name.Margin=new Thickness(9,0,20,0);
  var left=Line(logo,name,Btn("Обзор",()=>Navigate(0),page==0),Btn("Карта",()=>Navigate(3),page==3||page==1),Btn("История",()=>Navigate(4),page==4||page==2));
  var controls=Line(Btn(winter?"❄  Зима":"❄",()=>{winter=!winter;Persist();Draw();},winter,"Зимняя палитра"),
    Btn(light?"☾":"☼",()=>{light=!light;Persist();Draw();},false,"Светлая или тёмная тема"),
    Btn(paused?"▶  Пуск":"Ⅱ  Пауза",TogglePause,paused,"Пробел — остановить или продолжить замеры"),
    Btn("Виджет",ToggleMini,false,"Закрепить мини-панель"),Btn("Отчёт  ↗",Report,true));
  var top=Between(left,controls);top.Margin=M(0,15);DockPanel.SetDock(top,Dock.Top);return top;
 }
 void TogglePause(){
  paused=!paused;Draw();
  if(paused)RefreshTray();else SampleNow();
 }
 UIElement Heading(){
  string status=now==null?message:(now.Wifi?"Wi-Fi":"Ethernet")+"   /   "+now.Ip+"   /   "+now.Adapter;
  var clock=T(now==null?"":(paused?"Ⅱ   ПАУЗА    ":"●   LIVE    ")+now.At.ToString("HH:mm:ss"),12,paused?amber:green,true);
  clock.FontFamily=new FontFamily("Consolas");
  var row=Between(T(status,13,now==null?amber:sub),clock);
  var outer=new Grid{Height=46,Margin=M(0,12),ClipToBounds=true};
  outer.Children.Add(new Border{CornerRadius=new CornerRadius(9),Background=B(card)});
  if(winter)outer.Children.Add(new Aurora{Opacity=light?.42:1});
  row.Margin=new Thickness(15,0,15,0);outer.Children.Add(row);
  return outer;
 }
 void SelectPlot(int k){mode=k;Draw();}
}
internal class Aurora:FrameworkElement {
 protected override void OnRender(DrawingContext dc){
  double w=ActualWidth,h=ActualHeight;
  var random=new Random(781);
  for(int j=0;j<68;j++){
   var path=new StreamGeometry();
   using(var c=path.Open()){
    double z=j/67.0;
    c.BeginFigure(new Point(.24*w,h),false,false);
    c.BezierTo(new Point(.43*w,h*(1-z)),new Point(.51*w,h*(z*2-.55)),new Point(.65*w,h*(.18+z*.67)),true,false);
    c.BezierTo(new Point(.77*w,h*(1.38-z)),new Point(.77*w,h*(-.7+z*.95)),new Point(.96*w,0),true,false);
   }
   var brush=new LinearGradientBrush();
   brush.StartPoint=new Point(0,0);brush.EndPoint=new Point(1,0);
   brush.GradientStops.Add(new GradientStop(Colors.Transparent,0));
   brush.GradientStops.Add(new GradientStop(Color.FromArgb(36,89,145,255),.34));
   brush.GradientStops.Add(new GradientStop(Color.FromArgb(50,90,248,225),.59));
   brush.GradientStops.Add(new GradientStop(Color.FromArgb(37,161,121,255),.75));
   brush.GradientStops.Add(new GradientStop(Colors.Transparent,1));
   dc.DrawGeometry(null,new Pen(brush,1),path);
  }
  for(int j=0;j<41;j++){double r=random.NextDouble()*.96+.35;
   dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)random.Next(50,170),235,251,255)),null,new Point(w*(.42+.44*random.NextDouble()),h*random.NextDouble()),r,r);}
 }
}
}