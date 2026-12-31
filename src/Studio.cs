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
  var eyes=new System.Windows.Shapes.Path{Data=Geometry.Parse("M11 12V15 M23 12V15"),Stroke=Brushes.White,StrokeThickness=3.8,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
  var blink=new ScaleTransform(1,1,17,13.5);
  eyes.RenderTransform=blink;
  var face=new Grid{Width=34,Height=34};
  face.Children.Add(eyes);
  face.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M7 21 H11 L14 24 L18 18 L21 21 H27"),Stroke=Brushes.White,StrokeThickness=2.7,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
  var logo=new Border{Width=34,Height=34,CornerRadius=new CornerRadius(10),Background=new LinearGradientBrush(Color.FromRgb(32,153,255),Color.FromRgb(74,49,232),65),Child=face};
  logo.MouseEnter+=delegate{
   if(MotionEnabled)blink.BeginAnimation(ScaleTransform.ScaleYProperty,new System.Windows.Media.Animation.DoubleAnimation(1,.08,TimeSpan.FromMilliseconds(95)){AutoReverse=true});
  };
  return logo;
 }
 Button FrameKey(string glyph,string label,Action action,bool close=false){
  var key=Btn(glyph,action,false,label);
  key.FontFamily=new FontFamily("Segoe MDL2 Assets");key.FontSize=12;
  key.Width=32;key.Height=30;key.Padding=new Thickness(0);key.Margin=new Thickness(2,0,0,0);
  key.Background=B(card);key.Foreground=B(sub);
  key.MouseEnter+=delegate{key.Background=B(close?"#C33F50":tint);key.Foreground=B(close?"#FFFFFF":fg);};
  key.MouseLeave+=delegate{key.Background=Brushes.Transparent;key.Foreground=B(sub);};
  System.Windows.Automation.AutomationProperties.SetName(key,label);
  return key;
 }
 UIElement Header(){
  var logo=Mark();
  var name=T("Pinglo",22,fg,true);name.FontWeight=FontWeights.ExtraBold;name.Margin=new Thickness(9,0,16,0);
  logo.ToolTip=L("Быстрые действия · Ctrl + K");logo.Cursor=Cursors.Hand;logo.MouseLeftButtonUp+=delegate{Commands();};
  var left=Line(logo,name,Btn("Главная",()=>Navigate(0),page==0),Btn("История",()=>OpenHistory(0),page==4&&historyTab!=2||page==2));
  var appearance=Btn("Pro",()=>OpenHistory(2),page==4&&historyTab==2,"30 "+L("дней")+" · PDF");
  appearance.BorderThickness=new Thickness(1);
  var menu=Btn("•••",()=>{},false,L("Дополнительно"));
  menu.Click+=delegate{
   var items=new ContextMenu();
   Action<string,Action> add=(label,action)=>{var item=new MenuItem{Header=L(label)};item.Click+=delegate{action();};items.Items.Add(item);};
   add("Инструменты",()=>{labTab=4;Navigate(5);});
   add("Мини-виджет",ToggleMini);add("Настройки",More);add("Быстрые действия · Ctrl + K",Commands);
   items.PlacementTarget=menu;items.IsOpen=true;
  };
  bool max=WindowState==WindowState.Maximized;
  var controls=Line(appearance,menu,
   FrameKey("\uE921",Locale.English?"Minimize":"Свернуть",()=>WindowState=WindowState.Minimized),
   FrameKey(max?"\uE923":"\uE922",Locale.English?(max?"Restore":"Maximize"):(max?"Восстановить":"Развернуть"),()=>WindowState=max?WindowState.Normal:WindowState.Maximized),
   FrameKey("\uE8BB",Locale.English?"Exit Pinglo":"Закрыть Pinglo",Close,true));
  foreach(UIElement item in left.Children)if(item!=name)System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(item,true);
  System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(controls,true);
  var top=Between(left,controls);
  Action fit=()=>{
   name.Visibility=top.ActualWidth<540?Visibility.Collapsed:Visibility.Visible;
  };
  top.SizeChanged+=delegate{fit();};top.Margin=M(0,6);DockPanel.SetDock(top,Dock.Top);return top;
 }
 void TogglePause(){
  paused=!paused;Draw();
  if(paused){slow=loss=0;RefreshTray();}else SampleNow();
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
