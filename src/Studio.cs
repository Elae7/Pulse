using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace Pulse {
internal partial class MainWindow {
 bool winter=false;
 int mode=1;
 bool graphite,reduceMotion;
 bool UseGlass {get{return !graphite&&!SystemParameters.HighContrast;}}
 bool MotionEnabled {get{return !reduceMotion&&!SystemParameters.HighContrast&&SystemParameters.ClientAreaAnimation;}}
 void Palette(){
  bg=light?"#F4F5F7":winter?"#090E19":"#090C13";
  card=light?"#FFFFFF":winter?"#111B2B":"#121824";
  edge=light?"#E2E5EA":winter?"#29394E":"#2B3145";
  fg=light?"#142034":"#F3F6FC";sub=light?"#52617A":"#A2ADBF";
  purple=light?"#036B9C":winter?"#72D9FF":"#8DC7FF";
  blue=light?"#7135BE":"#C3A6FF";green=light?"#007958":"#68F2C4";
  amber=light?"#A94A15":"#FFAE78";tint=light?"#DEF0FF":winter?"#203953":"#213358";
  if(graphite){
   bg=light?"#EEF0F3":"#15181D";
   card=light?"#FFFFFF":"#20252D";
   edge=light?"#C9D0DA":"#3B4654";
   fg=light?"#20262E":"#F5F7FA";
   sub=light?"#4E5967":"#B4BFCE";
   purple=light?"#135FA6":"#8EC7FF";
   blue=light?"#185180":"#B5DBFF";
   tint=light?"#DCEBFC":"#2D4056";
  }
 }
 Brush Glass(string accent){
  if(!UseGlass)return B(card);
  var g=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.8)};
  var col=(Color)ColorConverter.ConvertFromString(accent);
  g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(light?10:17),col.R,col.G,col.B),0));
  g.GradientStops.Add(new GradientStop(Colors.Transparent,1));
  return g;
 }
 Border Frost(Border box,string accent){
  if(!UseGlass)return box;
  var el=box.Child;box.Child=null;
  var layer=new Grid{Margin=new Thickness(-box.Padding.Left)};
  layer.Children.Add(new Border{CornerRadius=new CornerRadius(12),Background=Glass(accent)});
  layer.Children.Add(new Border{Child=el,Padding=box.Padding});
  box.Child=layer;box.BorderBrush=LensEdge();return box;
 }

 Border Mark(){
  var gradient=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=new Point(23,5),EndPoint=new Point(50,91)};
  gradient.GradientStops.Add(new GradientStop(light?Color.FromRgb(54,157,255):Color.FromRgb(149,221,255),0));
  gradient.GradientStops.Add(new GradientStop(light?Color.FromRgb(40,112,255):Color.FromRgb(57,149,255),.5));
  gradient.GradientStops.Add(new GradientStop(light?Color.FromRgb(48,71,238):Color.FromRgb(65,98,255),1));
  var symbol=new Canvas{Width=100,Height=100};
  symbol.Children.Add(new System.Windows.Shapes.Path{
   Data=Geometry.Parse("M 1 25 L 19 5 H 66 C 85 5 96 16 96 33 C 96 54 78 72 56 72 H 38 L 32 95 H 6 L 17.5 52 H 56 C 65 52 72 44 72 35 C 72 29 68 25 61 25 Z"),
   Fill=SystemParameters.HighContrast?SystemColors.WindowTextBrush:(Brush)gradient
  });
  var travel=new TranslateTransform();
  symbol.Children.Add(new System.Windows.Shapes.Path{
   Data=Geometry.Parse("M46 30 L54.5 38.5 L46 47 L37.5 38.5 Z"),
   Fill=SystemParameters.HighContrast?SystemColors.WindowTextBrush:B(light?"#4162FF":"#95DDFF"),
   RenderTransform=travel
  });
  var logo=new Border{Width=34,Height=34,Background=Brushes.Transparent,Child=new Viewbox{Child=symbol}};
  logo.MouseEnter+=delegate{
   if(MotionEnabled)travel.BeginAnimation(TranslateTransform.XProperty,new System.Windows.Media.Animation.DoubleAnimation(0,-16,TimeSpan.FromMilliseconds(175)){AutoReverse=true});
  };
  return logo;
 }
 Button FrameKey(string glyph,string label,Action action,bool close=false){
  var key=Btn("",action,false,label);
  key.Cursor=Cursors.Arrow;key.Tag=close?"close":"frame";
  key.Width=key.Height=28;key.Padding=new Thickness(0);key.Margin=new Thickness(3,0,0,0);
  key.Background=Brushes.Transparent;
  string data=close?"M3 3 L13 13 M13 3 L3 13":glyph=="\uE921"?"M3 8 H13":
   glyph=="\uE923"?"M3 6 H10 V13 H3 Z M6 4 V3 H13 V10 H12":"M3 3 H13 V13 H3 Z";
  var geometry=Geometry.Parse(data);geometry.Freeze();
  var icon=new Grid{Width=16,Height=16};
  foreach(string color in new[]{sub,light?"#BA2420":"#FF857D"}){
   icon.Children.Add(new System.Windows.Shapes.Path{Data=geometry,Stroke=B(color),StrokeThickness=1.5,
    StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,Opacity=icon.Children.Count==0?1:0});
   if(!close)break;
  }
  key.Content=icon;
  System.Windows.Automation.AutomationProperties.SetName(key,label);
  return key;
 }
 UIElement Header(){
  var logo=Mark();
  logo.ToolTip=L("Быстрые действия · Ctrl + K");logo.Cursor=Cursors.Hand;logo.MouseLeftButtonUp+=delegate{Commands();};
  var left=Line(logo,Btn(Bi("Монитор","Monitor"),()=>Navigate(0),page==0||page==4||page==2||page==6),
   Btn(Bi("Диагностика","Diagnostics"),()=>Navigate(8),page==8||page==5),
   Btn(Bi("Моя сеть","My Network"),()=>Navigate(9),page==9||page==1||page==3));
  var menu=Btn("•••",()=>{},false,L("Дополнительно"));
  menu.Click+=delegate{
   var items=new ContextMenu();
   Action<string,Action> add=(label,action)=>{var item=new MenuItem{Header=L(label)};item.Click+=delegate{action();};items.Items.Add(item);};
   add(Bi("Трафик программ","App traffic"),()=>OpenConsole(6));
   add(Bi("Отчёты","Reports"),()=>OpenHistory(2));add("Инструменты",()=>{labTab=4;Navigate(5);});
   add("Мини-виджет",ToggleMini);add("Настройки",More);add("Быстрые действия · Ctrl + K",Commands);
   items.PlacementTarget=menu;items.IsOpen=true;
  };
  bool max=WindowState==WindowState.Maximized;
  var controls=Line(menu,
   FrameKey("\uE921",Locale.English?"Minimize":"Свернуть",()=>WindowState=WindowState.Minimized),
   FrameKey(max?"\uE923":"\uE922",Locale.English?(max?"Restore":"Maximize"):(max?"Восстановить":"Развернуть"),()=>WindowState=max?WindowState.Normal:WindowState.Maximized),
   FrameKey("\uE8BB",Locale.English?"Exit Pinglo":"Закрыть Pinglo",Close,true));
  foreach(UIElement item in left.Children)System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(item,true);
  System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(controls,true);
  var top=Between(left,controls);
  top.Margin=M(0,6);DockPanel.SetDock(top,Dock.Top);return top;
 }
 void TogglePause(){
  paused=!paused;
  if(paused)CancelDiscovery();
  connectionStatus.Reset();notifiedConnectionIssue=false;
  Draw();RefreshTray();
  if(!paused)SampleNow();
 }
 UIElement Heading(){
  string status=now==null?message:(now.Wifi?"Wi-Fi":"Ethernet")+(page==0||page==5?"":"   /   "+now.Ip)+"   /   "+now.Adapter;
  var clock=T(page==5&&(labTab==2||labTab==3)?L("СНИМОК"):now==null?"":(paused?"Ⅱ   "+L("ПАУЗА")+"    ":"●   "+L("СЕЙЧАС")+"    ")+now.At.ToString("HH:mm:ss"),12,paused?amber:green,true);
  clock.FontFamily=new FontFamily("Consolas");
  signal=null;
  Grid row;
  if(UseGlass&&(page==0||page==2||page==6||page==7)&&now!=null){
   signal=new Signal(now.Probe?now.Ping:double.NaN,light,phase);
   signal.IsVisibleChanged+=delegate{SyncSignal();};
   signal.ToolTip=L("ПК ↔ роутер. Чем выше пинг, тем шире волна и медленнее импульс.");
   var left=Line(T(now.Wifi?"Wi-Fi":"Ethernet",14,purple,true),T("   ПК",12,sub));
   var right=Line(T("Роутер     ",12,sub),clock);
   signal.Margin=new Thickness(16,3,16,3);
   row=Columns(new[]{-1.0,1,-1},left,signal,right);
   left.ToolTip=status;
  }else{row=Between(T(status,13,now==null?amber:sub),clock);SyncSignal();}
  var outer=new Grid{Height=signal==null?34:39,Margin=M(0,9),ClipToBounds=true};
  outer.Children.Add(new Border{CornerRadius=new CornerRadius(20),Background=!UseGlass?B(card):light?Ramp("#FFFFFFFF","#DAE5F5FF","#F9F4F3FF",35):Ramp("#EA243854","#DD132136","#ED282648",45),BorderThickness=new Thickness(1),BorderBrush=LensEdge()});
  if(UseGlass&&winter)outer.Children.Add(new Aurora{Stars=true,Opacity=light?.16:.23});
  row.Margin=new Thickness(15,0,15,0);outer.Children.Add(row);
  return outer;
 }
 void SelectPlot(int k){bool changed=mode!=k;mode=k;Draw();if(changed)TracePlot(currentPlot);}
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
