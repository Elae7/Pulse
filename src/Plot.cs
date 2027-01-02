using System;
using System.Windows.Media.Animation;
using System.Windows;
using System.Windows.Media;
using System.Globalization;
using System.Windows.Input;
namespace Pulse {
internal class Plot:FrameworkElement {
 double[] a,b;Brush first,second,muted,grid;
 bool reveal;
 internal bool NewReading;
 internal void Trace(){reveal=true;InvalidateVisual();}
 static double Maximum(double[] values,double result){
  if(values!=null)foreach(double v in values)if(v>result)result=v;
  return result;
 }
 public DateTime[] Times;
 double Fraction(int i){
  if(Times!=null&&Times.Length==a.Length&&Times.Length>1&&Times[Times.Length-1]>Times[0])
   return Math.Max(0,Math.Min(1,(Times[i]-Times[0]).TotalSeconds/(Times[Times.Length-1]-Times[0]).TotalSeconds));
  return i/(double)Math.Max(1,a.Length-1);
 }
 int Nearest(double fraction){
  // Live series are ordered; irregular sample intervals must remain visible after a timeout.
  if(StickyMarker&&Times!=null&&Times.Length==a.Length&&a.Length>1){
   int lo=0,hi=a.Length-1;
   while(lo<hi){
    int mid=(lo+hi)/2;
    if(Fraction(mid)<fraction)lo=mid+1;else hi=mid;
   }
   return lo>0&&fraction-Fraction(lo-1)<=Fraction(lo)-fraction?lo-1:lo;
  }
  int best=0;double distance=double.MaxValue;
  for(int j=0;j<a.Length;j++){
   double delta=Math.Abs(Fraction(j)-fraction);
   if(delta<distance){best=j;distance=delta;}
  }
  return best;
 }
 internal int PointAt(double x){return a.Length==0?-1:Nearest((x-43)/Math.Max(1,ActualWidth-54));}
 internal double PositionOf(int i){return 43+Math.Max(1,ActualWidth-54)*Fraction(i);}
 public DateTime? HighlightedStart,HighlightedEnd;
 public bool PingMode,UseSpectrum,StickyMarker;
 public string HistoryInk;
 public string Unit;
 public Action<int> MarkerChanged;
 public System.Windows.Controls.TextBlock Readout;
 int cursor=-1;
 public DateTime? SelectedTime {
  get {return cursor<0||Times==null||cursor>=Times.Length ? (DateTime?)null : Times[cursor];}
 }
 public void RestoreMarker(DateTime? time){
  cursor=time.HasValue&&Times!=null?Array.IndexOf(Times,time.Value):-1;
  if(StickyMarker&&MarkerChanged!=null)MarkerChanged(cursor<0?a.Length-1:cursor);
  InvalidateVisual();
 }
 static Brush BrushOf(string s){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));}
 public Plot(double[] a,double[] b,string one,string two,string sub,string edge){
  this.a=a;this.b=b;first=BrushOf(one);second=BrushOf(two);muted=BrushOf(sub);grid=BrushOf(edge);
  if(b!=null){
   Focusable=true;
   System.Windows.Automation.AutomationProperties.SetName(this,Locale.Get("График. Стрелки перемещают маркер, Escape сбрасывает."));
   MouseLeftButtonDown+=(o,e)=>{Focus();if(StickyMarker)SelectAtFraction((e.GetPosition(this).X-43)/Math.Max(1,ActualWidth-54));e.Handled=true;};
   KeyDown+=(o,e)=>{if(MoveMarker(e.Key))e.Handled=true;};
  }
  if(b!=null){Cursor=System.Windows.Input.Cursors.Cross;MouseEnter+=delegate{if(!StickyMarker)InvalidateVisual();};MouseLeave+=delegate{if(!StickyMarker&&!IsKeyboardFocused){cursor=-1;InvalidateVisual();}};}
  if(b!=null)MouseMove+=(o,e)=>{
   if(StickyMarker||this.a.Length==0)return;
   int i=Nearest((e.GetPosition(this).X-43)/Math.Max(1,ActualWidth-54));
   if(cursor!=i){cursor=i;InvalidateVisual();}
  };
 }
 internal void SelectAtFraction(double fraction){
  if(a.Length==0)return;int index=Nearest(fraction);cursor=StickyMarker&&index==a.Length-1?-1:index;
  if(StickyMarker&&MarkerChanged!=null)MarkerChanged(index);InvalidateVisual();
 }
 internal bool MoveMarker(Key key){
  if(a.Length==0)return false;
  if(key==Key.Escape){cursor=-1;if(!StickyMarker)Keyboard.ClearFocus();}
  else if(key==Key.Home)cursor=0;
  else if(key==Key.End)cursor=StickyMarker?-1:a.Length-1;
  else if(key==Key.Left||key==Key.Right)cursor=Math.Max(0,Math.Min(a.Length-1,(cursor<0?a.Length-1:cursor)+(key==Key.Left?-1:1)));
  else return false;
  if(StickyMarker){if(cursor==a.Length-1)cursor=-1;if(MarkerChanged!=null)MarkerChanged(cursor<0?a.Length-1:cursor);}
  InvalidateVisual();return true;
 }
 static string F(double x){return double.IsNaN(x)?"—":x.ToString("0.##",Locale.NumberCulture);}
 internal void SetSparklineValues(double[] values){a=values;InvalidateVisual();}
 internal void ReplaceSeries(double[] values,double[] secondary,DateTime[] timestamps,string color){
  var selected=SelectedTime;
  Color next=(Color)ColorConverter.ConvertFromString(color);
  bool same=SameSeries(a,values)&&SameSeries(b,secondary)&&SameTimes(Times,timestamps)&&((SolidColorBrush)first).Color==next;
  if(same)return;
  a=values;b=secondary;Times=timestamps;
  cursor=selected.HasValue?Array.IndexOf(Times,selected.Value):-1;
  if(((SolidColorBrush)first).Color!=next)first=BrushOf(color);
  InvalidateVisual();
 }
 static bool SameSeries(double[] left,double[] right){if(ReferenceEquals(left,right))return true;if(left==null||right==null||left.Length!=right.Length)return false;for(int i=0;i<left.Length;i++)if(!left[i].Equals(right[i]))return false;return true;}
 static bool SameTimes(DateTime[] left,DateTime[] right){if(ReferenceEquals(left,right))return true;if(left==null||right==null||left.Length!=right.Length)return false;for(int i=0;i<left.Length;i++)if(left[i]!=right[i])return false;return true;}
 void Text(DrawingContext dc,string label,double x,double y){
  dc.DrawText(new FormattedText(label,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,muted,VisualTreeHelper.GetDpi(this).PixelsPerDip),new Point(x,y));
 }
 protected override void OnRender(DrawingContext dc){
  if(ActualWidth<55||ActualHeight<(b==null?12:38))return;
  bool full=b!=null;double left=full?43:2,top=full?10:3,h=ActualHeight-top-(full?26:3),width=ActualWidth-left-(full?11:3);
  dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
  double highest=Maximum(b,Maximum(a,double.NegativeInfinity));
  bool empty=double.IsNegativeInfinity(highest);
  double max=empty?1:Math.Max(.05,highest),step=Math.Pow(10,Math.Floor(Math.Log10(max)));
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
   for(int j=0;j<=4;j++){double y=top+h*(1-j/4.0);dc.DrawLine(new Pen(grid,.7){DashStyle=DashStyles.Dot},new Point(left,y),new Point(left+width,y));Text(dc,F(max*j/4),0,y-7);}
   int count=Math.Min(a.Length-1,4);
   for(int j=0;j<=count&&count>0;j++){double part=j/(double)count;var stamp=Times[0].AddTicks((long)((Times[a.Length-1]-Times[0]).Ticks*part));Text(dc,stamp.ToString("HH:mm:ss"),left-36+width*part,top+h+9);}
   if(count==0&&Times.Length>0)Text(dc,Times[0].ToString("HH:mm:ss"),left-36,top+h+9);
   if(empty)Text(dc,Locale.Get("Пока нет данных"),left+12,top+h*.35);
  }
  // Clip the retained drawing only on a user-initiated switch. Leave the axes
  // and hit testing intact. Scrubbing or a new reading shows the full trace.
  bool trace=reveal&&!empty&&a.Length>1&&IsVisible;
  reveal=false;
  if(trace){
   var mask=new RectangleGeometry(new Rect(RenderSize));
   mask.BeginAnimation(RectangleGeometry.RectProperty,new RectAnimation(
    new Rect(0,0,left,ActualHeight),mask.Rect,TimeSpan.FromMilliseconds(full?320:210)){
    EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
   dc.PushClip(mask);
  }
  for(int channel=0;channel<(full?2:1);channel++){
   var series=channel==0?a:b;
   if(series.Length==0)continue;
   var ink=(SolidColorBrush)(series==a?first:second);
   Color c=ink.Color;
   var fill=new LinearGradientBrush(Color.FromArgb(59,c.R,c.G,c.B),Color.FromArgb(2,c.R,c.G,c.B),90);
   Brush stroke=UseSpectrum?(Brush)new LinearGradientBrush(Color.FromRgb(188,146,255),Color.FromRgb(57,213,234),90):ink;
   var pen=new Pen(stroke,full?2.1:1.6);
   int pos=0;
   while(pos<series.Length){
    if(double.IsNaN(series[pos])){pos++;continue;}
    int start=pos;
    Point last=new Point(),origin=new Point();
    var path=new StreamGeometry();
    using(var line=path.Open()){
     while(pos<series.Length&&!double.IsNaN(series[pos])){
      var q=new Point(left+width*Fraction(pos),top+h*(1-series[pos]/max));
      if(pos==start){origin=q;line.BeginFigure(q,true,false);}
      else if(MarkerChanged!=null)line.LineTo(q,true,false);
      else{
       double mid=(last.X+q.X)/2;
       line.BezierTo(new Point(mid,last.Y),new Point(mid,q.Y),q,true,false);
      }
      last=q;pos++;
     }
     // Close the fill to the baseline without stroking its sides.
     line.LineTo(new Point(last.X,top+h),false,false);
     line.LineTo(new Point(origin.X,top+h),false,false);
    }
    path.Freeze();
    dc.DrawGeometry(fill,pen,path);
    if(pos==start+1)dc.DrawEllipse(ink,null,last,2,2);
    if(pos==series.Length)dc.DrawEllipse(ink,null,last,full?3:2,full?3:2);
   }
  }
  if(full&&a.Length>0){
   int i=!StickyMarker&&IsMouseOver&&!IsKeyboardFocused?Nearest((Mouse.GetPosition(this).X-left)/width):cursor<0?a.Length-1:cursor;
   double x=left+width*Fraction(i);
   bool historical=StickyMarker&&cursor>=0&&i<a.Length-1;
   Brush markerInk=historical&&!string.IsNullOrEmpty(HistoryInk)?BrushOf(HistoryInk):first;
   dc.DrawLine(new Pen(markerInk,historical?1.5:1){DashStyle=StickyMarker&&!historical?DashStyles.Dot:DashStyles.Dash},new Point(x,0),new Point(x,top+h));
   if(MarkerChanged==null)dc.DrawRectangle(first,null,new Rect(x-3,0,6,6));
   if(!double.IsNaN(a[i])){
    var marker=new Point(x,top+h*(1-a[i]/max));
    if(trace||NewReading&&i==a.Length-1&&!IsMouseOver&&cursor<0){
     var halo=new SolidColorBrush(((SolidColorBrush)first).Color){Opacity=0};
     halo.BeginAnimation(Brush.OpacityProperty,new DoubleAnimation(trace?.38:.22,0,TimeSpan.FromMilliseconds(340)){
      BeginTime=TimeSpan.FromMilliseconds(trace?300:0),FillBehavior=FillBehavior.Stop});
     dc.DrawEllipse(halo,null,marker,8,8);
    }
    dc.DrawEllipse(markerInk,new Pen(Brushes.White,1),marker,historical?4.6:3.6,historical?4.6:3.6);
   }
   if(MarkerChanged!=null){if(!StickyMarker)MarkerChanged(i);}
   else if(Readout!=null)Readout.Text=Times[i].ToString("HH:mm:ss")+"   "+(Unit!=null&&!PingMode?(double.IsNaN(a[i])?"—":F(a[i])+" "+Unit):PingMode?(double.IsNaN(a[i])?Locale.Get("нет ответа"):F(a[i])+" "+Locale.Ms):"↓"+F(a[i])+"  ↑"+F(b[i]));
  }
  NewReading=false;
  if(trace)dc.Pop();
 }
}
}
