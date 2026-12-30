using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

namespace Pulse {
internal partial class MainWindow {
 DateTime warningUntil=DateTime.MinValue;
 Window island;
 TextBlock islandText;
 bool docking,dragIsland,sticky,closingFold;
 readonly DispatcherTimer leaveDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(340)};
 readonly DispatcherTimer enterDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
 bool DockVisible {get{return island!=null&&island.IsVisible;}}
 void SetupDock(){
  leaveDelay.Tick+=delegate{
   leaveDelay.Stop();
   if(DockVisible&&!sticky&&!configuringMini&&!dragIsland&&!island.IsMouseOver&&!mini.IsMouseOver){if(mini.IsMouseCaptureWithin)leaveDelay.Start();else Collapse(false);}
  };
  enterDelay.Tick+=delegate{enterDelay.Stop();if(DockVisible&&island.IsMouseOver&&!dragIsland)ExpandDock();};
  Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplayChanged;
  Microsoft.Win32.SystemEvents.UserPreferenceChanged+=PreferenceChanged;
  var handle=new WindowInteropHelper(this).Handle;
  HwndSource.FromHwnd(handle).AddHook(HotkeyMessage);
  bool registered=WinApiHelper.RegisterHotKey(handle,918,0x4003,0x48);
  if(!registered)Note("Ctrl+Alt+H","Комбинация занята");
  if(widgetOptions.Docked)SetDock(true);
  Closed+=delegate{
   Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplayChanged;
   Microsoft.Win32.SystemEvents.UserPreferenceChanged-=PreferenceChanged;
   if(registered)WinApiHelper.UnregisterHotKey(handle,918);
   enterDelay.Stop();leaveDelay.Stop();if(island!=null)island.Close();
  };
 }
 void DisplayChanged(object sender,EventArgs args){Dispatcher.BeginInvoke(new Action(PlaceIsland));}
 void PreferenceChanged(object sender,Microsoft.Win32.UserPreferenceChangedEventArgs args){DisplayChanged(sender,args);}
 IntPtr HotkeyMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
  if(msg==0x312&&wp.ToInt32()==918&&IsEnabled&&tray!=null){
   handled=true;
   if(IsVisible||DockVisible||(mini!=null&&mini.IsVisible)){
    Hide();if(island!=null)island.Hide();if(mini!=null)mini.Hide();
   }else if(widgetOptions.Docked)SetDock(true);else Restore();
  }
  return IntPtr.Zero;
 }
 Border BuildIsland(){
  islandText=Mono("",13,light?"#075860":"#76f3cf");
  islandText.HorizontalAlignment=HorizontalAlignment.Center;
  var pill=PanelBox(islandText,0);
  pill.CornerRadius=new CornerRadius(18);
  pill.Background=B(light?"#F4FAFF":"#090F1D");pill.BorderBrush=B(light?"#76A2D8":"#436487");
  pill.Width=208;pill.Height=32;
  return pill;
 }
 void RefreshIsland(){
  if(islandText==null)return;
  var s=now;
  islandText.Text=paused?"Ⅱ  Pinglo · Пауза":s==null?"●  Нет сети":string.Format("● {0} мс  ↓{1}  ↑{2}",F(s.Ping),Speed(s.Down),Speed(s.Up));
  if(DateTime.Now<warningUntil)islandText.Text="! "+warningText;
  islandText.Foreground=B(DateTime.Now<warningUntil?"#FF595F":light?"#075860":"#76F3CF");
 }
 static string Speed(double x){return double.IsNaN(x)?"—":x>=10000?">9k":x.ToString(x<100?"0.#":"0");}
 void SetDock(bool enabled){
  if(docking)return;
  docking=true;
  try{
   sticky=false;enterDelay.Stop();leaveDelay.Stop();closingFold=false;
   widgetOptions.Docked=enabled;
   if(mini==null)CreateMini();
   ResetTransition();mini.Hide();mini.Topmost=enabled||widgetOptions.Pinned;
   if(!enabled){
    if(island!=null)island.Hide();
    mini.ShowActivated=true;RefreshMini();PositionMini();mini.Show();mini.Activate();return;
   }
   if(island==null){
    island=new Window{Title="Pinglo · Строка",ShowActivated=false,ShowInTaskbar=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,Topmost=true,SizeToContent=SizeToContent.WidthAndHeight,Content=BuildIsland(),Cursor=Cursors.Hand};
    island.MouseEnter+=delegate{leaveDelay.Stop();enterDelay.Start();};
    island.MouseLeave+=delegate{enterDelay.Stop();leaveDelay.Start();};
    island.MouseRightButtonUp+=delegate{SetDock(false);Persist();};
    island.MouseLeftButtonDown+=delegate{
     enterDelay.Stop();dragIsland=true;
     var start=island.PointToScreen(new Point());
     try{island.DragMove();}catch(InvalidOperationException){}finally{dragIsland=false;}
     var end=island.PointToScreen(new Point());
     if(Math.Abs(end.X-start.X)+Math.Abs(end.Y-start.Y)>3){
      widgetOptions.DockX=(int)Math.Round(end.X);PlaceIsland();Persist();
     }else{ExpandDock();sticky=!sticky;RefreshMini();}
    };
   }
   mini.ShowActivated=false;island.Content=BuildIsland();RefreshIsland();PlaceIsland();island.Show();PlaceIsland();
  }finally{docking=false;}
 }
 void DockCommand(){SetDock(!DockVisible);Persist();}
 void PlaceIsland(){
  if(!widgetOptions.Docked||island==null||exiting)return;
  var screen=Forms.Screen.PrimaryScreen;
  var bounds=screen.Bounds;var area=screen.WorkingArea;
  var h=new WindowInteropHelper(island).EnsureHandle();
  var target=HwndSource.FromHwnd(h).CompositionTarget;
  var size=target.TransformToDevice.Transform(new Vector(208,32));
  bool above=area.Top>bounds.Top;
  int height=above?area.Top-bounds.Top:bounds.Bottom-area.Bottom;
  double y=height>=size.Y?(above?bounds.Top:area.Bottom)+(height-size.Y)*.5:area.Bottom-size.Y-3;
  double x=widgetOptions.DockX??(int)(area.Right-size.X*2.35);
  var pt=target.TransformFromDevice.Transform(new Point(Math.Max(area.Left,Math.Min(area.Right-size.X,x)),y));
  island.Left=pt.X;island.Top=pt.Y-Math.Max(0,island.ActualHeight-32)*.5;
  if(mini.IsVisible)PositionDock();
 }
 void PositionDock(){
  var screen=Forms.Screen.PrimaryScreen;
  var area=screen.WorkingArea;
  var source=HwndSource.FromHwnd(new WindowInteropHelper(mini).EnsureHandle());
  var mat=source.CompositionTarget.TransformFromDevice;
  var left=mat.Transform(new Point(area.Left,area.Top));var right=mat.Transform(new Point(area.Right,area.Bottom));
  var panel=(FrameworkElement)mini.Content;
  panel.Measure(new Size(WidgetWidth,double.PositiveInfinity));
  var height=panel.DesiredSize.Height;
  mini.Left=Math.Max(left.X,Math.Min(right.X-WidgetWidth,island.Left+104-WidgetWidth*.5));
  mini.Top=area.Top>screen.Bounds.Top?Math.Max(left.Y,island.Top+island.ActualHeight):Math.Max(left.Y,Math.Min(right.Y,island.Top)-height);
 }
 void ResetTransition(){
  if(mini==null)return;
  mini.BeginAnimation(OpacityProperty,null);
  mini.Opacity=widgetOptions.OpacityPercent/100.0;
  ((FrameworkElement)mini.Content).RenderTransform=Transform.Identity;
 }
 void AnimateDock(bool open){
  var el=(FrameworkElement)mini.Content;
  var offset=Forms.Screen.PrimaryScreen.WorkingArea.Top>Forms.Screen.PrimaryScreen.Bounds.Top?-10:10;
  var move=new TranslateTransform();
  el.RenderTransformOrigin=new Point(.5,offset>0?1:0);
  var scale=new ScaleTransform();
  var group=new TransformGroup();group.Children.Add(scale);group.Children.Add(move);
  el.RenderTransform=group;
  var span=TimeSpan.FromMilliseconds(open?175:125);
  var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
  var alpha=new DoubleAnimation(open?0:mini.Opacity,open?1:0,span){EasingFunction=ease,FillBehavior=FillBehavior.Stop};
  if(!open)alpha.Completed+=delegate{if(closingFold){mini.Hide();closingFold=false;ResetTransition();}};
  mini.Opacity=1;
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(open?.73:1,open?1:.73,span){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
  scale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(open?.6:1,open?1:.6,span){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
  move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(open?offset:0,open?0:offset,span){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
  mini.BeginAnimation(OpacityProperty,alpha);
 }
 void ExpandDock(){
  if(!DockVisible||dragIsland)return;
  leaveDelay.Stop();
  if(mini.IsVisible&&!closingFold)return;
  closingFold=false;ResetTransition();
  RefreshMini();PositionDock();mini.Show();
  mini.Opacity=1;
  if(!island.IsMouseOver&&!mini.IsMouseOver)leaveDelay.Start();
  if(SystemParameters.ClientAreaAnimation)AnimateDock(true);
  if(CurrentMode==1&&!previewOnly)LoadFlows();
 }
 void Collapse(bool instant){
  enterDelay.Stop();leaveDelay.Stop();sticky=false;
  if(!mini.IsVisible)return;
  if(!instant&&SystemParameters.ClientAreaAnimation){closingFold=true;AnimateDock(false);}
  else{closingFold=false;mini.Hide();ResetTransition();}
 }
}
}
