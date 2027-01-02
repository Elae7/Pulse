using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Drawing=System.Drawing;
using Forms=System.Windows.Forms;

namespace Pulse {
internal sealed class WidgetOptions {
 const int MinThreshold=1, MaxThreshold=1000;
 internal bool ShowPing=true, Pinned, Lan, Compact;
 internal bool Docked=true;

 internal int View;
 internal int AlertThreshold=100,OpacityPercent=100;
 internal Drawing.Point? Position;

 internal static bool TryThreshold(string text,out int threshold){
  return int.TryParse(text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out threshold)&&
   threshold>=MinThreshold&&threshold<=MaxThreshold;
 }

 internal bool Read(string key,string value){
  switch(key){
   case "dock": Docked=value=="1";return true;
   case "dockX": return true;
   case "widgetView": int view;if(int.TryParse(value,out view)&&view>=0&&view<4)View=view;return true;
   case "widgetGraph": ShowPing=value=="ping";return true;
   case "widgetOpacity": int alpha;if(int.TryParse(value,out alpha)&&alpha>=35&&alpha<=100)OpacityPercent=alpha;return true;
   case "widgetMetric": Lan=value=="lan";ShowPing=value=="ping";return true;
   case "widgetCompact": Compact=value=="1";return true;
   case "widgetPinned": Pinned=value=="1";return true;
   case "widgetThreshold":
    int threshold;
    if(TryThreshold(value,out threshold))AlertThreshold=threshold;
    return true;
   case "widgetPosition":
    var xy=value.Split(',');int x,y;
    if(xy.Length==2&&int.TryParse(xy[0],NumberStyles.Integer,CultureInfo.InvariantCulture,out x)&&
     int.TryParse(xy[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out y)&&
     x>=-1000000&&x<=1000000&&y>=-1000000&&y<=1000000)Position=new Drawing.Point(x,y);
    return true;
   default: return false;
  }
 }

 internal IEnumerable<string> Save(){
  yield return "dock="+(Docked?"1":"0");

  yield return "widgetOpacity="+OpacityPercent;
  yield return "widgetMetric="+(Lan?"lan":ShowPing?"ping":"traffic");
  yield return "widgetView="+View;
  yield return "widgetGraph="+(ShowPing?"ping":"traffic");
  yield return "widgetCompact="+(Compact?"1":"0");
  yield return "widgetPinned="+(Pinned?"1":"0");
  yield return "widgetThreshold="+AlertThreshold.ToString(CultureInfo.InvariantCulture);
  if(Position.HasValue){
   var point=Position.Value;
   yield return "widgetPosition="+point.X.ToString(CultureInfo.InvariantCulture)+","+point.Y.ToString(CultureInfo.InvariantCulture);
  }
 }

 internal static Drawing.Point Fit(Drawing.Point point,Drawing.Rectangle area,Drawing.Size size){
  int maxX=Math.Max(area.Left,area.Right-size.Width),maxY=Math.Max(area.Top,area.Bottom-size.Height);
  return new Drawing.Point(Math.Max(area.Left,Math.Min(point.X,maxX)),Math.Max(area.Top,Math.Min(point.Y,maxY)));
 }
}

internal partial class MainWindow {
 const double WidgetWidth=304;
 readonly WidgetOptions widgetOptions=new WidgetOptions();
 Window mini;
 Button miniPinButton;
 TextBlock miniFirst,miniSecond;
 Plot miniPlot;
 bool movingMini,configuringMini;

 void ToggleMini(){
  muted=false;
  if(DockVisible){if(mini!=null&&mini.IsVisible)Collapse(true);else{ExpandDock();sticky=true;RefreshMini();mini.Activate();}return;}
  if(mini!=null&&mini.IsVisible){mini.Hide();return;}
  if(mini==null)CreateMini();
  RefreshMini();
  PositionMini();
  mini.Show();
  if(MotionEnabled)AnimateDock(true);
  mini.Activate();
  if(CurrentMode==1&&rateSession==null&&!previewOnly)LoadFlows();
 }

 void CreateMini(){
  mini=new Window{
   Title=L("Виджет Pinglo"),WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
   ShowInTaskbar=false,ShowActivated=!DockVisible,Topmost=DockVisible||widgetOptions.Pinned,ResizeMode=ResizeMode.NoResize,Width=WidgetWidth,
   SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.Manual,FontFamily=FontFamily
  };
  mini.Opacity=widgetOptions.OpacityPercent/100.0;
  mini.MouseEnter+=delegate{
   leaveDelay.Stop();
   if(closingFold){closingFold=false;if(MotionEnabled)AnimateDock(true);else ResetTransition();}
   MiniOpacity(1);
  };
  mini.MouseLeave+=delegate{if(DockVisible&&!sticky)leaveDelay.Start();MiniOpacity(widgetOptions.OpacityPercent/100.0);};
  mini.Content=MiniBody();
  mini.IsVisibleChanged+=delegate{ScheduleIdle();SyncRates();AdjustInterval();};
  mini.MouseLeftButtonDown+=(s,e)=>{
   if(DockVisible)return;
   if(e.LeftButton!=MouseButtonState.Pressed||e.ClickCount!=1)return;
   var before=mini.PointToScreen(new Point());
   movingMini=true;
   try{mini.DragMove();}
   catch(InvalidOperationException){return;}
   finally{movingMini=false;}
   var after=mini.PointToScreen(new Point());
   if(Math.Abs(after.X-before.X)<1&&Math.Abs(after.Y-before.Y)<1)return;
   widgetOptions.Position=new Drawing.Point((int)Math.Round(after.X),(int)Math.Round(after.Y));
   PositionMini();Persist();
  };
  mini.Deactivated+=delegate{
   if(!DockVisible&&!exiting&&!widgetOptions.Pinned&&!movingMini&&!configuringMini&&!(rateBusy&&!ratesReady)&&mini.IsVisible)mini.Hide();
  };
  mini.KeyDown+=(s,e)=>{if(e.Key==Key.Escape)Collapse(true);};
  mini.Closing+=(s,e)=>{if(!exiting){e.Cancel=true;mini.Hide();}};
 }

 void PositionMini(){
  if(DockVisible){PositionDock();return;}
  // Monitor work areas and saved origins are pixels. Convert only at the WPF window boundary.
  var handle=new WindowInteropHelper(mini).EnsureHandle();
  var target=HwndSource.FromHwnd(handle).CompositionTarget;
  var panel=(FrameworkElement)mini.Content;
  panel.Measure(new Size(WidgetWidth,double.PositiveInfinity));
  var device=target.TransformToDevice;
  var measured=device.Transform(new Vector(WidgetWidth,panel.DesiredSize.Height));
  var size=new Drawing.Size((int)Math.Ceiling(measured.X),(int)Math.Ceiling(measured.Y));
  var saved=widgetOptions.Position;
  var screen=saved.HasValue?Forms.Screen.FromPoint(saved.Value):Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle);
  var area=screen.WorkingArea;
  var inset=device.Transform(new Vector(12,12));
  var wanted=saved??new Drawing.Point(area.Right-size.Width-(int)inset.X,area.Bottom-size.Height-(int)inset.Y);
  var fitted=WidgetOptions.Fit(wanted,area,size);
  if(Math.Abs(fitted.X-area.Left)<inset.X)fitted.X=area.Left;
  if(Math.Abs(fitted.Y-area.Top)<inset.Y)fitted.Y=area.Top;
  if(Math.Abs(area.Right-fitted.X-size.Width)<inset.X)fitted.X=area.Right-size.Width;
  if(Math.Abs(area.Bottom-fitted.Y-size.Height)<inset.Y)fitted.Y=area.Bottom-size.Height;
  var logical=target.TransformFromDevice.Transform(new Point(fitted.X,fitted.Y));
  mini.Left=logical.X;
  mini.Top=logical.Y;
 }

 void MiniOpacity(double target){
  // Let the dock transition own opacity until its transform settles.
  var content=mini.Content as UIElement;
  if(closingFold||content==null||!content.RenderTransform.Value.IsIdentity)mini.Opacity=target;
  else FadeTo(mini,target,165);
 }
 Button MiniButton(string label,Action action,string name=null){
  var button=Btn(label,action,false,name);
  button.Background=Refract(false);
  button.Padding=new Thickness(9,6,9,6);
  if(name!=null)System.Windows.Automation.AutomationProperties.SetName(button,L(name));
  return button;
 }

 TextBlock miniStatus;
 string MiniConnectionText(){
  switch(CurrentDiagnosis()){
   case Diagnosis.RouterSteady:return Bi("Роутер в норме","Router OK");
   case Diagnosis.RouterSlow:return Bi("Медленный ответ","Slow reply");
   case Diagnosis.RouterSilent:return Bi("Нет ответа","No reply");
   case Diagnosis.WeakWifi:
   case Diagnosis.WifiAndDelay:return Bi("Слабый Wi-Fi","Weak Wi-Fi");
   case Diagnosis.NoAdapter:return Bi("Нет подключения","Disconnected");
   case Diagnosis.NoProbe:
   case Diagnosis.ReadUnavailable:return Bi("Нет замеров","No readings");
   case Diagnosis.Recovered:return Bi("Снова в норме","Router recovered");
   case Diagnosis.Paused:return Bi("На паузе","Paused");
   default:return Bi("Проверяю…","Checking…");
  }
 }
 Border MiniBody(){
  miniPinButton=MiniButton("",()=>{
   if(DockVisible){sticky=!sticky;if(!sticky)leaveDelay.Start();RefreshMini();return;}
   widgetOptions.Pinned=!widgetOptions.Pinned;
   if(mini!=null)mini.Topmost=widgetOptions.Pinned;
   RefreshMini();Persist();
  });
  miniPinButton.Content=new System.Windows.Shapes.Path{
   Data=Geometry.Parse("M6 2 H14 L13 4 V9 L16 12 H4 L7 9 V4 Z M10 12 V18"),
   Width=20,Height=20,StrokeThickness=1.5,StrokeLineJoin=PenLineJoin.Round,StrokeEndLineCap=PenLineCap.Round};
  var settings=MiniButton("•••",()=>OpenWidgetSettings(mini),"Прозрачность, положение и уведомления");
  var close=FrameKey("\uE8BB",L("Закрыть виджет"),()=>Collapse(true),true);
  var dragLabel=T(MiniConnectionText(),12,ConnectionColor,true);miniStatus=dragLabel;dragLabel.ToolTip=L(DockVisible?"Открепи виджет в меню •••, чтобы переместить":"Перетащи, чтобы переместить виджет");
  dragLabel.Cursor=DockVisible?Cursors.Arrow:Cursors.SizeAll;
  var symbol=new Viewbox{Width=22,Height=22,Child=Mark(),Margin=new Thickness(0,0,6,0)};
  var title=Between(Columns(new[]{-1.0,1},symbol,dragLabel),Line(miniPinButton,settings,close));

  foreach(var b in new[]{settings,miniPinButton}){b.Width=b.Height=28;b.Padding=new Thickness(0);b.Cursor=Cursors.Arrow;ToolTipService.SetInitialShowDelay(b,250);}
  title.Margin=new Thickness(0,-2,0,-2);
  var content=ConsoleBody();
  RefreshMini();
  return Lens(Stack(title,content));
 }

 void RefreshPin(){
  bool pinned=DockVisible?sticky:widgetOptions.Pinned;
  if(Equals(miniPinButton.Tag,pinned)&&miniPinDocked==DockVisible)return;
  miniPinDocked=DockVisible;
  miniPinButton.Tag=pinned;
  var pin=(System.Windows.Shapes.Path)miniPinButton.Content;
  pin.Stroke=B(pinned?purple:fg);pin.Fill=pinned?pin.Stroke:Brushes.Transparent;
  miniPinButton.Background=Refract(pinned);
  miniPinButton.Foreground=pin.Stroke;
  System.Windows.Automation.AutomationProperties.SetItemStatus(miniPinButton,pinned?L("Выбрано"):"");
  System.Windows.Automation.AutomationProperties.SetName(miniPinButton,L(pinned?"Открепить":"Закрепить"));
  miniPinButton.ToolTip=L(DockVisible?(sticky?"Сворачивать после ухода мыши":"Оставить окно раскрытым"):widgetOptions.Pinned?"Снять закрепление поверх окон":"Держать виджет поверх окон");
 }
 bool miniPinDocked;
 void RefreshPulseName(){
  System.Windows.Automation.AutomationProperties.SetName(pulseKey,miniFirst.Text+" "+miniSecond.Text+L(". Переключить график"));
 }

 void RefreshRate(){
  if(miniFirst==null)return;var rate=WidgetRateSample();
  SetText(miniFirst,paused?L("Пауза"):rate==null?Bi("Нет замеров","No readings"):"↓ "+(double.IsNaN(rate.Down)?"—":F(rate.Down)+" "+Locale.Mbps));
  SetText(miniSecond,rate==null?"—":"↑ "+(double.IsNaN(rate.Up)?"—":F(rate.Up)+" "+Locale.Mbps));
  miniFirst.ToolTip=miniSecond.ToolTip=rate==null?Bi("Нет свежего замера","No recent reading"):Bi("Замер трафика · ","Traffic reading · ")+rate.At.ToString("HH:mm:ss");
  RefreshPulseName();
 }
 void RefreshMini(){
  if(miniFirst==null)return;
  if(miniStatus!=null){miniStatus.Text=MiniConnectionText();miniStatus.Foreground=B(ConnectionColor);
   miniStatus.ToolTip=ConnectionText+" · "+L(DockVisible?"Открепи виджет в меню •••, чтобы переместить":"Перетащи, чтобы переместить виджет");
   System.Windows.Automation.AutomationProperties.SetName(miniStatus,ConnectionText);}
  var ping=widgetOptions.ShowPing;
  RefreshPin();
  miniFirst.FontSize=ping?17:13;
  bool fresh=HasFreshSample;
  if(ping){
   SetText(miniFirst,paused?L("Пауза"):!fresh?Bi("Нет замеров","No readings"):!now.Probe?Bi("Нет данных","No data"):double.IsNaN(now.Ping)?Bi("Нет ответа","No reply"):F(now.Ping)+" "+Locale.Ms);
   SetText(miniSecond,!fresh?"—":now.Wifi?"Wi-Fi "+(double.IsNaN(now.Signal)?"—":F(now.Signal)+"%"):"Ethernet");
   miniFirst.ToolTip=miniSecond.ToolTip=fresh?Bi("Замер · ","Reading · ")+now.At.ToString("HH:mm:ss"):Bi("Нет свежего замера","No recent reading");
   RefreshPulseName();
  }
  else RefreshRate();
  SetColor(miniFirst,B(ConnectionColor));
  pulseKey.ToolTip=(widgetOptions.ShowPing?L("Пинг до роутера")+" · ":"")+ConnectionText+" · "+L("Переключить пинг и трафик");
  RenderConsole();
  RefreshMiniPlot(ping,fresh);
 }
 void RefreshMiniPlot(bool ping,bool fresh){
  // Only the last 24 points are visible. Do not enumerate the whole session on each refresh.
  int count=fresh?Math.Min(history.Count,24):0;
  var last=count==0?null:history[history.Count-1];
  if(ReferenceEquals(last,miniPlot.Tag)&&miniPlot.PingMode==ping&&miniPlot.Times!=null&&miniPlot.Times.Length==count)return;
  miniPlot.Tag=last;miniPlot.PingMode=ping;
  var times=new DateTime[count];var values=new double[count];
  for(int j=0;j<count;j++){
   var item=history[history.Count-count+j];
   times[j]=item.At;values[j]=ping?item.Ping:item.Down;
  }
  miniPlot.Times=times;miniPlot.SetSparklineValues(values);
 }

 void OpenWidgetSettings(Window owner){
  StackPanel panel;
  var dialog=Popup("Настройки виджета",out panel);
  if(owner!=null&&owner!=this){dialog.Owner=owner;dialog.Topmost=widgetOptions.Pinned;}
  var opacityLabel=T(L("Видимость  ·  ") +widgetOptions.OpacityPercent+" %",15,purple,true);opacityLabel.Margin=M(16,6);
  var slider=new Slider{Minimum=35,Maximum=100,TickFrequency=5,IsSnapToTickEnabled=true,Value=widgetOptions.OpacityPercent};
  StyleSlider(slider);
  System.Windows.Automation.AutomationProperties.SetName(slider,L("Непрозрачность виджета"));
  slider.ValueChanged+=delegate{opacityLabel.Text=L("Видимость  ·  ") +(int)slider.Value+" %";};
  panel.Children.Add(Btn(DockVisible?"Отделить виджет":"Вернуть к часам",()=>{dialog.Close();DockCommand();},false,"Переключить между панелью задач и свободным положением"));
  panel.Children.Add(opacityLabel);panel.Children.Add(slider);
  slider.ToolTip=Bi("При наведении виджет непрозрачный","Fully visible on hover");
  var checkbox=new CheckBox{Content=L("Показывать уведомления Windows"),IsChecked=notify,Foreground=B(fg),Margin=M(14,3)};
  panel.Children.Add(checkbox);
  var label=T(Bi("Пинг до роутера выше","Router ping above"),14,fg,true);
  label.Margin=M(5);
  var threshold=Field(widgetOptions.AlertThreshold.ToString(CultureInfo.InvariantCulture));
  threshold.Width=90;threshold.MaxLength=4;
  System.Windows.Automation.AutomationProperties.SetLabeledBy(threshold,label);
  panel.Children.Add(Between(label,Line(threshold,T("  "+Locale.Ms,13,sub))));
  panel.Children.Add(Desc(Bi("Уведомим после трёх замеров подряд выше порога.","Alerts after three readings in a row above the limit.")));
  var error=T("Введи целое число от 1 до 1000 мс.",13,amber);
  error.Visibility=Visibility.Collapsed;
  panel.Children.Add(error);
  bool reveal=false;
  var save=Btn("Сохранить",()=>{
   int value;
   if(!WidgetOptions.TryThreshold(threshold.Text,out value)){
    error.Visibility=Visibility.Visible;threshold.Focus();threshold.SelectAll();return;
   }
   if(widgetOptions.AlertThreshold!=value){widgetOptions.AlertThreshold=value;connectionStatus.Reset();notifiedConnectionIssue=false;}
   reveal=widgetOptions.OpacityPercent!=(int)slider.Value;
   widgetOptions.OpacityPercent=(int)slider.Value;
   if(mini!=null&&!mini.IsMouseOver)mini.Opacity=slider.Value/100.0;
   SetNotifications(checkbox.IsChecked==true);
   RefreshMini();Persist();dialog.Close();
  },true);
  save.IsDefault=true;
  panel.Children.Add(Line(save,Btn("Отмена",()=>dialog.Close())));
  dialog.Loaded+=delegate{threshold.Focus();threshold.SelectAll();};
  configuringMini=true;
  try{dialog.ShowDialog();}
  finally{configuringMini=false;if(DockVisible)leaveDelay.Start();}
  if(reveal&&(mini==null||!mini.IsVisible))ToggleMini();
 }
}
}
