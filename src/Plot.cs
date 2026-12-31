using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Globalization;
using System.Windows.Input;
namespace Pulse {
internal class Plot:FrameworkElement {
 double[] a,b;Brush first,second,muted,grid;
 public DateTime[] Times;
 double Fraction(int i){
  if(Times!=null&&Times.Length>1&&Times[Times.Length-1]>Times[0])
   return Math.Max(0,Math.Min(1,(Times[i]-Times[0]).TotalSeconds/(Times[Times.Length-1]-Times[0]).TotalSeconds));
  return i/(double)Math.Max(1,a.Length-1);
 }
 int Nearest(double fraction){
  int best=0;double distance=double.MaxValue;
  for(int j=0;j<a.Length;j++){
   double delta=Math.Abs(Fraction(j)-fraction);
   if(delta<distance){best=j;distance=delta;}
  }
  return best;
 }
 public DateTime? HighlightedStart,HighlightedEnd;
 public bool PingMode,UseSpectrum;
 public string Unit;
 public Action<int> MarkerChanged;
 public System.Windows.Controls.TextBlock Readout;
 int cursor=-1;
 public DateTime? SelectedTime {
  get {return cursor<0 ? (DateTime?)null : Times[cursor];}
 }
 public void RestoreMarker(DateTime? time){
  if(time.HasValue)cursor=Array.IndexOf(Times,time.Value);
 }
 static Brush BrushOf(string s){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));}
 public Plot(double[] a,double[] b,string one,string two,string sub,string edge){
  this.a=a;this.b=b;first=BrushOf(one);second=BrushOf(two);muted=BrushOf(sub);grid=BrushOf(edge);
  if(b!=null){
   Focusable=true;
   System.Windows.Automation.AutomationProperties.SetName(this,Locale.Get("График. Стрелки перемещают маркер, Escape сбрасывает."));
   MouseLeftButtonDown+=(o,e)=>{Focus();e.Handled=true;};
   KeyDown+=(o,e)=>{
    if(a.Length==0)return;
    if(e.Key==Key.Escape){cursor=-1;Keyboard.ClearFocus();}
    else if(e.Key==Key.Left||e.Key==Key.Right)
     cursor=Math.Max(0,Math.Min(a.Length-1,(cursor<0?a.Length-1:cursor)+(e.Key==Key.Left?-1:1)));
    else return;
    InvalidateVisual();e.Handled=true;
   };
  }
  if(b!=null){Cursor=System.Windows.Input.Cursors.Cross;MouseEnter+=delegate{InvalidateVisual();};MouseLeave+=delegate{if(!IsKeyboardFocused){cursor=-1;InvalidateVisual();}};}
  if(b!=null)MouseMove+=(o,e)=>{
   if(a.Length==0)return;
   int i=Nearest((e.GetPosition(this).X-43)/Math.Max(1,ActualWidth-54));
   if(cursor!=i){cursor=i;InvalidateVisual();}
  };
 }
 static string F(double x){return double.IsNaN(x)?"—":x.ToString("0.##");}
 internal void SetSparklineValues(double[] values){a=values;InvalidateVisual();}
 void Text(DrawingContext dc,string label,double x,double y){
  dc.DrawText(new FormattedText(label,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,muted,VisualTreeHelper.GetDpi(this).PixelsPerDip),new Point(x,y));
 }
 protected override void OnRender(DrawingContext dc){
  if(ActualWidth<55||ActualHeight<12)return;
  bool full=b!=null;double left=full?43:2,top=full?10:3,h=ActualHeight-top-(full?26:3),width=ActualWidth-left-(full?11:3);
  dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
  var vals=a.Concat(b??new double[0]).Where(x=>!double.IsNaN(x)).ToList();
  double max=vals.Count==0?1:Math.Max(.05,vals.Max()),step=Math.Pow(10,Math.Floor(Math.Log10(max)));
  max=Math.Ceiling(max/step*2)*step/2;
  if(full){
   if(HighlightedStart.HasValue&&HighlightedEnd.HasValue){
    int start=Array.IndexOf(Times,HighlightedStart.Value),end=Array.IndexOf(Times,HighlightedEnd.Value);
    if(start>=0&&end>=start){
     double x1=left+width*Fraction(start),x2=left+width*Fraction(end);
     if(x2-x1<8){x1=Math.Max(left,x1-4);x2=Math.Min(left+width,x2+8);}
     var ink=((SolidColorBrush)first).Color;
     dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(32,ink.R,ink.G,ink.B)),null,new Rect(x1,top,x2-x1,h));
    }
   }
   for(int j=0;j<=4;j++){double y=top+h*(1-j/4.0);dc.DrawLine(new Pen(grid,1){DashStyle=DashStyles.Dash},new Point(left,y),new Point(left+width,y));Text(dc,F(max*j/4),0,y-7);}
   int count=Math.Min(a.Length-1,4);
   for(int j=0;j<=count&&count>0;j++){double part=j/(double)count;var stamp=Times[0].AddTicks((long)((Times[a.Length-1]-Times[0]).Ticks*part));Text(dc,stamp.ToString("HH:mm:ss"),left-36+width*part,top+h+9);}
   if(count==0)Text(dc,Times[0].ToString("HH:mm:ss"),left-36,top+h+9);
   if(vals.Count==0)Text(dc,Locale.Get(PingMode?"Роутер не ответил":"Пока нет данных"),left+12,top+h*.35);
  }
  foreach(var series in full?new[]{a,b}:new[]{a}){
   var ink=(SolidColorBrush)(series==a?first:second);
   Color c=ink.Color;
   var fill=new LinearGradientBrush(Color.FromArgb(102,c.R,c.G,c.B),Color.FromArgb(2,c.R,c.G,c.B),90);
   int pos=0;
   while(pos<series.Length){
    if(double.IsNaN(series[pos])){pos++;continue;}
    var pts=new System.Collections.Generic.List<Point>();
    while(pos<series.Length&&!double.IsNaN(series[pos])){
     pts.Add(new Point(left+width*(full?Fraction(pos):pos/(double)Math.Max(1,series.Length-1)),top+h*(1-series[pos]/max)));pos++;
    }
    var line=new PathFigure{StartPoint=pts[0],IsClosed=false};
    for(int k=1;k<pts.Count;k++){
     var p=pts[k-1];var q=pts[k];double mid=(p.X+q.X)/2;
     if(MarkerChanged!=null)line.Segments.Add(new LineSegment(q,true));else line.Segments.Add(new BezierSegment(new Point(mid,p.Y),new Point(mid,q.Y),q,true));
    }
    var area=line.Clone();area.Segments.Add(new LineSegment(new Point(pts.Last().X,top+h),false));area.Segments.Add(new LineSegment(new Point(pts[0].X,top+h),false));area.IsClosed=true;
    dc.DrawGeometry(fill,null,new PathGeometry(new[]{area}));
    Brush stroke=ink;
    if(UseSpectrum)
     stroke=new LinearGradientBrush(Color.FromRgb(188,146,255),Color.FromRgb(57,213,234),90);
    dc.DrawGeometry(null,new Pen(stroke,full?2.3:1.6),new PathGeometry(new[]{line}));
    if(pts.Count==1)dc.DrawEllipse(ink,null,pts[0],2,2);
    if(pos==series.Length)dc.DrawEllipse(ink,null,pts.Last(),full?3:2,full?3:2);
   }
  }
  if(full&&a.Length>0){
   int i=IsMouseOver&&!IsKeyboardFocused?Nearest((Mouse.GetPosition(this).X-left)/width):cursor<0?a.Length-1:cursor;
   double x=left+width*Fraction(i);
   dc.DrawLine(new Pen(first,1){DashStyle=DashStyles.Dash},new Point(x,0),new Point(x,top+h));
   if(MarkerChanged==null)dc.DrawRectangle(first,null,new Rect(x-3,0,6,6));
   if(!double.IsNaN(a[i]))dc.DrawEllipse(first,new Pen(Brushes.White,1),new Point(x,top+h*(1-a[i]/max)),3.6,3.6);
   if(MarkerChanged!=null)MarkerChanged(i);
   else if(Readout!=null)Readout.Text=Times[i].ToString("HH:mm:ss")+"   "+(Unit!=null&&!PingMode?(double.IsNaN(a[i])?"—":F(a[i])+" "+Unit):PingMode?(double.IsNaN(a[i])?Locale.Get("нет ответа"):F(a[i])+" "+Locale.Ms):"↓"+F(a[i])+"  ↑"+F(b[i]));
  }
 }
}
}
