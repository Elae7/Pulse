using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace Pulse {
internal partial class MainWindow {
 bool winter=false;
 int mode=1;
 void Palette(){
  bg=light?"#F4F5F7":winter?"#090E19":"#0D1117";
  card=light?"#FFFFFF":winter?"#111B2B":"#161B22";
  edge=light?"#E2E5EA":winter?"#29394E":"#30363D";
  fg=light?"#142034":"#F3F6FC";sub=light?"#52617A":"#A2B0C7";
  purple=light?"#036B9C":winter?"#72D9FF":"#73E5B4";
  blue=light?"#7135BE":"#B1A1FC";green=light?"#007958":"#5AD6BA";
  amber=light?"#A94A15":"#FFAE78";tint=light?"#DEF0FF":winter?"#203953":"#17372F";
 }
 Brush Glass(string accent){
  var g=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.8)};
  var col=(Color)ColorConverter.ConvertFromString(accent);
  g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(light?10:17),col.R,col.G,col.B),0));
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
  return new Border{Width=34,Height=34,CornerRadius=new CornerRadius(9),Background=new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#8DFBD2"),(Color)ColorConverter.ConvertFromString("#209A64"),55),
   Child=new System.Windows.Shapes.Path{Data=Geometry.Parse("M6,21 C12,21 10,10 16,10 M11,24 C18,24 16,10 23,10 M18,24 C24,24 22,13 28,13"),Stroke=B("#0D251C"),StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeThickness=2.8}};
 }
 UIElement Header(){
  var logo=Mark();
  var name=T("RILO",20,fg,true);name.Margin=new Thickness(9,0,20,0);
  var lux=T("LUX",11,blue,true);lux.Margin=new Thickness(-12,0,14,0);
  var left=Line(logo,name,lux,Btn("Обзор",()=>Navigate(0),page==0),Btn("Карта",()=>Navigate(3),page==3||page==1),Btn("История",()=>Navigate(4),page==4||page==2));
  var controls=Line(IconBtn(paused?"play":"pause",paused?"Продолжить":"Пауза",TogglePause),
   IconBtn("widget","Мини-виджет",ToggleMini),
   Btn("Pro β",()=>Navigate(5),true,"Лаборатория · бесплатно"),IconBtn("settings","Оформление и действия",More));
  var top=Between(left,controls);top.Margin=M(0,10);DockPanel.SetDock(top,Dock.Top);return top;
 }
 void TogglePause(){
  paused=!paused;Draw();
  if(paused){RefreshTray();}else SampleNow();
 }
 UIElement Heading(){
  string status=now==null?message:(now.Wifi?"Wi-Fi":"Ethernet")+(page==0||page==5?"":"   /   "+now.Ip)+"   /   "+now.Adapter;
  var clock=T(page==5&&labTab==2?"СНИМОК":now==null?"":(paused?"Ⅱ   ПАУЗА    ":"●   LIVE    ")+now.At.ToString("HH:mm:ss"),12,paused?amber:green,true);
  clock.FontFamily=new FontFamily("Consolas");
  signal=null;
  Grid row;
  if(page==0&&now!=null){
   signal=new Signal(now.Probe?now.Ping:double.NaN,light,phase);
   signal.IsVisibleChanged+=delegate{SyncSignal();};
   signal.ToolTip="ПК ↔ роутер. Чем выше пинг, тем шире волна и медленнее импульс.";
   var left=Line(T(now.Wifi?"Wi-Fi":"Ethernet",14,fg,true),T("   /   ПК",12,sub));
   var right=Line(T("Роутер     ",12,sub),clock);
   signal.Margin=new Thickness(16,3,16,3);
   row=Columns(new[]{-1.0,1,-1},left,signal,right);
   left.ToolTip=status;
  }else{row=Between(T(status,13,now==null?amber:sub),clock);SyncSignal();}
  var outer=new Grid{Height=signal==null?34:52,Margin=M(0,9),ClipToBounds=true};
  outer.Children.Add(new Border{CornerRadius=new CornerRadius(9),Background=B(card)});
  if(winter)outer.Children.Add(new Aurora{Stars=true,Opacity=light?.22:.36});
  row.Margin=new Thickness(15,0,15,0);outer.Children.Add(row);
  return outer;
 }
 void SelectPlot(int k){mode=k;Draw();}
}
internal class Aurora:FrameworkElement {
 internal bool Stars;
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
  if(!Stars)return;
  for(int j=0;j<41;j++){double r=random.NextDouble()*.96+.35;
   dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)random.Next(50,170),235,251,255)),null,new Point(w*(.42+.44*random.NextDouble()),h*random.NextDouble()),r,r);}
 }
}
}