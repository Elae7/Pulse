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
 bool sticky,closingFold,muted,opensDown;
 readonly DispatcherTimer leaveDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(380)};
 readonly DispatcherTimer enterDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
 bool DockVisible {get{return widgetOptions.Docked&&tray!=null&&tray.Ready;}}
 bool OverMeter(){return DockVisible&&tray.Area().Contains(Forms.Cursor.Position);}
 void CollapseIfHover(){if(mini!=null&&DockVisible&&!sticky)Collapse(true);}
 void SetupDock(){
  leaveDelay.Tick+=delegate{
   if(!DockVisible||sticky||mini==null||!mini.IsVisible){leaveDelay.Stop();return;}
   if(!configuringMini&&!(rateBusy&&!ratesReady)&&!mini.IsMouseOver&&!mini.IsMouseCaptureWithin&&!OverMeter())Collapse(false);
  };
  enterDelay.Tick+=delegate{
   enterDelay.Stop();
   if(!muted&&OverMeter()&&!tray.Menu.Visible)ExpandDock();
  };
  tray.Hover=delegate{
   if(!DockVisible||muted||tray.Menu.Visible)return;
   if(mini==null||!mini.IsVisible||closingFold)enterDelay.Start();
  };
  tray.Leave=delegate{enterDelay.Stop();if(!sticky)leaveDelay.Start();};
  tray.Select=delegate{
   muted=false;
   if(!DockVisible){ToggleMini();return;}
   if(sticky){Collapse(true);return;}
   ExpandDock();sticky=true;RefreshMini();mini.Activate();
  };
  Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplayChanged;
  Microsoft.Win32.SystemEvents.UserPreferenceChanged+=PreferenceChanged;
  var handle=new WindowInteropHelper(this).Handle;
  HwndSource.FromHwnd(handle).AddHook(HotkeyMessage);
  bool registered=WinApiHelper.RegisterHotKey(handle,918,0x4003,0x48);
  if(!registered)Note("Ctrl+Alt+H","Комбинация занята");
  RefreshMeter();
  Closed+=delegate{
   Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplayChanged;
   Microsoft.Win32.SystemEvents.UserPreferenceChanged-=PreferenceChanged;
   if(registered)WinApiHelper.UnregisterHotKey(handle,918);
   enterDelay.Stop();leaveDelay.Stop();
  };
 }
 void DisplayChanged(object sender,EventArgs args){Dispatcher.BeginInvoke(new Action(PlacePopup));}
 void PreferenceChanged(object sender,Microsoft.Win32.UserPreferenceChangedEventArgs args){DisplayChanged(sender,args);}
 IntPtr HotkeyMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
  if(msg==0x312&&wp.ToInt32()==918&&IsEnabled&&tray!=null){
   handled=true;
   if(IsVisible||(mini!=null&&mini.IsVisible)){
    muted=true;Hide();if(mini!=null)Collapse(true);
   }else{muted=false;Restore();}
  }
  return IntPtr.Zero;
 }
 void RefreshMeter(){
  if(tray==null||exiting)return;
  var s=now;
  var warn=HasFreshSample&&DateTime.Now<warningUntil;
  var unavailable=!HasFreshSample||s==null||!s.Probe||double.IsNaN(s.Ping);
  var label=paused?"Ⅱ":warn?"!":unavailable?"–":s.Ping>=100?"99+":s.Ping.ToString("0");
  var tip=warn?ConnectionText+" · "+L(warningText):ConnectionText;
  tray.Update(label,warn||LiveConnection.IsProblem(CurrentDiagnosis()),"Pinglo · "+tip);
 }
 void DockCommand(){
  if(tray==null||!tray.Ready){MessageBox.Show(this,"Значок Windows недоступен. Попробуй перезапустить Pinglo.");return;}
  muted=false;
  bool dock=!DockVisible;
  widgetOptions.Docked=dock;sticky=false;
  if(mini!=null){Collapse(true);mini.Topmost=dock||widgetOptions.Pinned;mini.ShowActivated=!dock;}
  if(!dock)ToggleMini();else Alert("Наведи на число у часов. Если значок скрыт, перетащи его из меню ↑.");
  Persist();
 }
 void PlacePopup(){
  if(exiting||mini==null||!mini.IsVisible)return;
  PositionMini();
 }
 static Drawing.Point Anchor(Drawing.Rectangle work,Drawing.Rectangle icon,Drawing.Rectangle overflow,Drawing.Size size){
  int x=icon.Left+(icon.Width-size.Width)/2;
  int y=icon.Top-size.Height-5;
  if(!overflow.IsEmpty){
   x=overflow.Left-size.Width-5>=work.Left?overflow.Left-size.Width-5:overflow.Right+5;
   y=overflow.Bottom-size.Height;
   if(x+size.Width>work.Right){x=overflow.Left;y=overflow.Top-size.Height-5;}
  }else if(icon.Bottom<=work.Top+3)y=work.Top+5;
  else if(icon.Right<=work.Left+3)x=work.Left+5;
  else if(icon.Left>=work.Right-3)x=work.Right-size.Width-5;
  return WidgetOptions.Fit(new Drawing.Point(x,y),work,size);
 }
 void PositionDock(){
  var icon=tray.Area();
  var screen=icon.IsEmpty?Forms.Screen.PrimaryScreen:Forms.Screen.FromRectangle(icon);
  var work=screen.WorkingArea;
  var overflow=icon.IsEmpty?Drawing.Rectangle.Empty:tray.Overflow(icon);
  if(icon.IsEmpty)icon=new Drawing.Rectangle(work.Right-32,work.Bottom,24,24);
  var source=HwndSource.FromHwnd(new WindowInteropHelper(mini).EnsureHandle());
  var panel=(FrameworkElement)mini.Content;
  panel.Measure(new Size(WidgetWidth,double.PositiveInfinity));
  var vec=source.CompositionTarget.TransformToDevice.Transform(new Vector(WidgetWidth,panel.DesiredSize.Height));
  var at=Anchor(work,icon,overflow,new Drawing.Size((int)Math.Ceiling(vec.X),(int)Math.Ceiling(vec.Y)));
  opensDown=at.Y>=icon.Bottom;
  var logical=source.CompositionTarget.TransformFromDevice.Transform(new Point(at.X,at.Y));
  mini.Left=logical.X;mini.Top=logical.Y;
 }
 void ResetTransition(){
  if(mini==null)return;
  mini.BeginAnimation(OpacityProperty,null);
  mini.Opacity=widgetOptions.OpacityPercent/100.0;
  ((FrameworkElement)mini.Content).RenderTransform=Transform.Identity;
 }
 void AnimateDock(bool open){
  var el=(FrameworkElement)mini.Content;
  var offset=DockVisible&&opensDown?-9:9;
  // Reverse in place when the pointer comes back during a collapse.
  var previous=el.RenderTransform as TransformGroup;
  var matrix=el.RenderTransform.Value;
  bool resume=previous!=null&&previous.Children.Count==2&&previous.Children[0].HasAnimatedProperties;
  double from=resume||!open?mini.Opacity:0;
  double target=DockVisible||mini.IsMouseOver?1:widgetOptions.OpacityPercent/100.0;
  var move=new TranslateTransform();
  el.RenderTransformOrigin=new Point(.5,offset>0?1:0);
  var scale=new ScaleTransform();
  var group=new TransformGroup();group.Children.Add(scale);group.Children.Add(move);
  el.RenderTransform=group;
  var span=TimeSpan.FromMilliseconds(open?225:155);
  var ease=new CubicEase{EasingMode=open?EasingMode.EaseOut:EasingMode.EaseInOut};
  var alpha=new DoubleAnimation(from,open?target:0,span){EasingFunction=ease,FillBehavior=FillBehavior.Stop};
  alpha.Completed+=delegate{
   if(mini==null||mini.Content!=el||el.RenderTransform!=group)return;
   if(!open&&closingFold){mini.Hide();closingFold=false;}
   el.RenderTransform=Transform.Identity;
   mini.BeginAnimation(OpacityProperty,null);
   if(!open)ResetTransition();
  };
  if(open)mini.Opacity=target;
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(resume?matrix.M11:open?.92:1,open?1:.92,span){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
  scale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(resume?matrix.M22:open?.84:1,open?1:.84,span){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
  move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(resume?matrix.OffsetY:open?offset:0,open?0:offset,span){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
  mini.BeginAnimation(OpacityProperty,alpha);
 }
 void ExpandDock(){
  if(!DockVisible)return;
  if(mini==null)CreateMini();
  leaveDelay.Stop();
  if(mini.IsVisible&&!closingFold)return;
  bool resume=closingFold;closingFold=false;
  if(!resume||!MotionEnabled)ResetTransition();
  RefreshMini();PositionDock();mini.Show();
  if(!resume||!MotionEnabled)mini.Opacity=1;
  if(!sticky)leaveDelay.Start();
  if(MotionEnabled)AnimateDock(true);
  if(CurrentMode==1&&rateSession==null&&!previewOnly)LoadFlows();
 }
 void Collapse(bool instant){
  enterDelay.Stop();leaveDelay.Stop();sticky=false;
  if(mini==null||!mini.IsVisible)return;
  if(!instant&&MotionEnabled){closingFold=true;AnimateDock(false);}
  else{closingFold=false;mini.Hide();ResetTransition();}
 }
}
}
