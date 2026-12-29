using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Pulse {
internal partial class MainWindow {
 readonly DispatcherTimer pulseTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(40)};
 readonly System.Diagnostics.Stopwatch pulseClock=new System.Diagnostics.Stopwatch();
 Signal signal;
 double phase=.12;

 void SetupSignal(){
  pulseTimer.Tick+=delegate{
   var seconds=Math.Min(.12,pulseClock.Elapsed.TotalSeconds);
   pulseClock.Restart();
   if(signal==null||!signal.IsVisible||!SystemParameters.ClientAreaAnimation){SyncSignal();return;}
   phase=(phase+seconds/signal.Period)%1;
   signal.Move(phase);
  };
  Activated+=delegate{SyncSignal();};
  Deactivated+=delegate{SyncSignal();};
  IsVisibleChanged+=delegate{SyncSignal();};
  StateChanged+=delegate{SyncSignal();};
  Closed+=delegate{pulseTimer.Stop();pulseClock.Stop();};
 }
 void SyncSignal(){
  bool run=signal!=null&&signal.IsVisible&&IsActive&&IsVisible&&WindowState!=WindowState.Minimized
    &&!paused&&signal.Connected&&SystemParameters.ClientAreaAnimation;
  if(run==pulseTimer.IsEnabled)return;
  if(run){pulseClock.Restart();pulseTimer.Start();}
  else{pulseTimer.Stop();pulseClock.Stop();}
 }
}

// Layout draws the curves once. Only the small highlight moves between samples.
internal sealed class Signal:Grid {
 readonly TranslateTransform position=new TranslateTransform();
 readonly double strength;
 readonly bool light;
 readonly LinearGradientBrush ink;
 internal readonly bool Connected;
 internal readonly double Period;
 double phase;

 internal Signal(double ping,bool pale,double start){
  light=pale;phase=start;ClipToBounds=true;
  Connected=!double.IsNaN(ping);
  strength=Connected?Math.Min(1,Math.Max(0,ping/245)):0;
  Period=1.55+2.7*strength;
  ink=new LinearGradientBrush(light?Color.FromRgb(0,127,99):Color.FromRgb(106,211,255),
    light?Color.FromRgb(91,58,192):Color.FromRgb(205,165,255),0);
  ink.GradientStops.Add(new GradientStop(light?Colors.SteelBlue:Color.FromRgb(122,154,255),.5));
  ink.Freeze();
  if(!Connected)return;
  var glow=new RadialGradientBrush(light?Colors.Navy:Colors.White,Colors.Transparent);
  glow.GradientStops.Add(new GradientStop(light?Colors.RoyalBlue:Color.FromRgb(122,154,255),.23));
  glow.Freeze();
  Children.Add(new Ellipse{Width=17,Height=17,Fill=glow,HorizontalAlignment=HorizontalAlignment.Left,
   VerticalAlignment=VerticalAlignment.Top,RenderTransform=position});
  SizeChanged+=delegate{Move(phase);};
 }
 double Y(double t,double offset){
  double envelope=Math.Sin(Math.PI*t);
  return ActualHeight*(.5+(.21+.25*strength)*envelope*Math.Sin(4*Math.PI*t+offset));
 }
 internal void Move(double value){
  phase=value;
  double t=1-Math.Abs(2*phase-1);
  position.X=ActualWidth*t-8.5;position.Y=Y(t,0)-8.5;
 }
 protected override void OnRender(DrawingContext dc){
  var tick=new Pen(light?Brushes.SlateGray:Brushes.LightGray,1);
  tick.Freeze();dc.PushOpacity(.18);
  for(double x=12;x<ActualWidth-4;x+=24)for(double y=10;y<ActualHeight-2;y+=24){
   dc.DrawLine(tick,new Point(x-2,y),new Point(x+2,y));
   dc.DrawLine(tick,new Point(x,y-2),new Point(x,y+2));
  }
  dc.Pop();
  if(!Connected){
   dc.DrawLine(new Pen(Brushes.SlateGray,1),new Point(0,ActualHeight/2),new Point(ActualWidth,ActualHeight/2));
   return;
  }
  for(int j=-4;j<=4;j++){
   var path=new StreamGeometry();
   using(var c=path.Open()){
    c.BeginFigure(new Point(0,ActualHeight/2),false,false);
    for(int i=1;i<=88;i++){
     double t=i/88.0;
     c.LineTo(new Point(t*ActualWidth,Y(t,j*.28)),true,true);
    }
   }
   path.Freeze();
   if(j==0){
    dc.PushOpacity(.08);dc.DrawGeometry(null,new Pen(ink,7),path);dc.Pop();
   }
   dc.PushOpacity(j==0?1:.22);
   dc.DrawGeometry(null,new Pen(ink,j==0?1.5:.85),path);dc.Pop();
  }
 }
}
}