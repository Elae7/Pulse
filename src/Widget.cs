using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
 internal bool ShowPing, Pinned, Lan, Compact;
 internal int AlertThreshold=100,OpacityPercent=100;
 internal Drawing.Point? Position;

 internal static bool TryThreshold(string text,out int threshold){
  return int.TryParse(text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out threshold)&&
   threshold>=MinThreshold&&threshold<=MaxThreshold;
 }

 internal bool Read(string key,string value){
  switch(key){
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
  yield return "widgetOpacity="+OpacityPercent;
  yield return "widgetMetric="+(Lan?"lan":ShowPing?"ping":"traffic");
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
 const double WidgetWidth=312;
 readonly WidgetOptions widgetOptions=new WidgetOptions();
 Window mini;
 Button miniPingButton,miniTrafficButton,miniPinButton;
 TextBlock miniFirst,miniSecond,miniUnit,miniStatus,miniThreshold;
 Plot miniPlot;
 bool movingMini,configuringMini;

 void ToggleMini(){
  if(mini!=null&&mini.IsVisible){mini.Hide();return;}
  if(mini==null)CreateMini();
  RefreshMini();
  PositionMini();
  mini.Show();
  mini.Activate();
 }

 void CreateMini(){
  mini=new Window{
   Title="Виджет Pinglo",WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
   ShowInTaskbar=false,Topmost=widgetOptions.Pinned,ResizeMode=ResizeMode.NoResize,Width=WidgetWidth,
   SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.Manual,FontFamily=FontFamily
  };
  mini.Opacity=widgetOptions.OpacityPercent/100.0;
  mini.MouseEnter+=delegate{mini.Opacity=1;};
  mini.MouseLeave+=delegate{mini.Opacity=widgetOptions.OpacityPercent/100.0;};
  mini.Content=MiniBody();
  mini.MouseLeftButtonDown+=(s,e)=>{
   if(e.LeftButton!=MouseButtonState.Pressed||e.ClickCount!=1)return;
   var before=mini.PointToScreen(new Point());
   movingMini=true;
   try{mini.DragMove();}
   catch(InvalidOperationException){return;}
   finally{movingMini=false;}
   var after=mini.PointToScreen(new Point());
   if(Math.Abs(after.X-before.X)<1&&Math.Abs(after.Y-before.Y)<1)return;
   widgetOptions.Position=new Drawing.Point((int)Math.Round(after.X),(int)Math.Round(after.Y));
   Persist();
  };
  mini.Deactivated+=delegate{
   if(!exiting&&!widgetOptions.Pinned&&!movingMini&&!configuringMini&&mini.IsVisible)mini.Hide();
  };
  mini.KeyDown+=(s,e)=>{if(e.Key==Key.Escape)mini.Hide();};
  mini.Closing+=(s,e)=>{if(!exiting){e.Cancel=true;mini.Hide();}};
 }

 void PositionMini(){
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
  var logical=target.TransformFromDevice.Transform(new Point(fitted.X,fitted.Y));
  mini.Left=logical.X;
  mini.Top=logical.Y;
 }

 Button MiniButton(string label,Action action,string name=null){
  var button=Btn(label,action,false,name);
  button.Padding=new Thickness(9,6,9,6);
  button.MouseLeave+=delegate{if(button.Tag is bool)UpdateMiniButton(button,(bool)button.Tag);};
  if(name!=null)System.Windows.Automation.AutomationProperties.SetName(button,name);
  return button;
 }

 Border MiniBody(){
  miniPinButton=MiniButton("",()=>{
   widgetOptions.Pinned=!widgetOptions.Pinned;
   if(mini!=null)mini.Topmost=widgetOptions.Pinned;
   RefreshMini();Persist();
  });
  var settings=MiniButton("⚙",()=>OpenWidgetSettings(mini),"Настройки виджета");
  var close=MiniButton("×",()=>mini.Hide(),"Закрыть виджет");
  var dragLabel=T("Pinglo",17,fg,true);dragLabel.ToolTip="Перетащи, чтобы переместить виджет";
  dragLabel.Cursor=Cursors.SizeAll;
  var symbol=new Viewbox{Width=22,Height=22,Child=Mark(),Margin=new Thickness(0,0,6,0)};
  var title=Between(Line(symbol,dragLabel),Line(miniPinButton,settings,close));

  miniPingButton=MiniButton("Пинг",()=>SelectWidgetMetric(true));
  miniTrafficButton=MiniButton("Трафик",()=>SelectWidgetMetric(false));
  miniPingButton.Margin=new Thickness(0);
  miniThreshold=T("",11,sub);
  lanTab=MiniButton("LAN",OpenLan,"Записи кэша Windows");
  miniPingButton.Padding=miniTrafficButton.Padding=lanTab.Padding=new Thickness(6,5,6,5);
  var selector=Between(Line(miniPingButton,miniTrafficButton,lanTab),miniThreshold);
  selector.Margin=M(9,7);
  miniSelector=selector;

  miniFirst=T("",23,purple,true);
  miniSecond=T("",21,blue,true);
  var values=Between(miniFirst,miniSecond);
  values.Margin=M(3,0);
  miniUnit=T("",11,sub);
  miniStatus=T("",12,sub);
  miniPlot=new Plot(new double[0],null,purple,blue,sub,edge){Height=32,Margin=M(5,8)};

  standardPanel=Stack(values,miniUnit,miniPlot,Between(miniStatus,MiniButton("Открыть",Restore)));
  lanPanel=LanBody();
  compactBar=MiniButton("",()=>FoldLan(false),"Развернуть LAN");
  compactBar.Margin=M(6);compactBar.Padding=new Thickness(4);
  RefreshMini();
  return Frost(PanelBox(Stack(title,selector,standardPanel,lanPanel,compactBar),12),purple);
 }

 void SelectWidgetMetric(bool ping){
  if(!widgetOptions.Lan&&widgetOptions.ShowPing==ping)return;
  widgetOptions.Lan=false;
  widgetOptions.ShowPing=ping;
  RefreshMini();if(mini!=null&&mini.IsVisible)PositionMini();Persist();
 }

 void UpdateMiniButton(Button button,bool selected){
  button.Tag=selected;
  button.Background=B(selected||button.IsMouseOver?tint:card);
  button.Foreground=B(selected||button.IsMouseOver?purple:fg);
  System.Windows.Automation.AutomationProperties.SetItemStatus(button,selected?"Выбрано":"");
 }

 void RefreshMini(){
  if(miniFirst==null)return;
  var lan=widgetOptions.Lan;
  standardPanel.Visibility=lan?Visibility.Collapsed:Visibility.Visible;
  bool folded=lan&&widgetOptions.Compact;
  miniSelector.Visibility=folded?Visibility.Collapsed:Visibility.Visible;
  lanPanel.Visibility=lan&&!folded?Visibility.Visible:Visibility.Collapsed;
  compactBar.Visibility=folded?Visibility.Visible:Visibility.Collapsed;
  UpdateMiniButton(lanTab,lan);
  var ping=widgetOptions.ShowPing;
  miniPinButton.Content=widgetOptions.Pinned?"Открепить":"Закрепить";
  miniPinButton.ToolTip=widgetOptions.Pinned?"Снять закрепление поверх окон":"Держать виджет поверх окон";
  UpdateMiniButton(miniPinButton,widgetOptions.Pinned);
  UpdateMiniButton(miniPingButton,!lan&&ping);
  UpdateMiniButton(miniTrafficButton,!lan&&!ping);
  if(lan){miniThreshold.Text="ARP / Windows";RefreshLan();return;}
  miniThreshold.Text="Порог: "+widgetOptions.AlertThreshold+" мс";
  miniFirst.Text=ping?(now==null?"—":F(now.Ping))+" мс":"↓  "+(now==null?"—":F(now.Down));
  miniFirst.Foreground=B(ping&&now!=null&&now.Ping>widgetOptions.AlertThreshold?amber:purple);
  miniSecond.Text=ping?"":"↑  "+(now==null?"—":F(now.Up));
  miniUnit.Text=ping?"Пинг до роутера":"Мбит/с  ·  график загрузки";
  string signal=now==null?"Нет сети":now.Wifi?"Wi-Fi  "+(double.IsNaN(now.Signal)?"—":F(now.Signal)+" %"):"Ethernet";
  miniStatus.Text=paused?"Пауза":now==null||ping?signal:(double.IsNaN(now.Ping)?"—":F(now.Ping)+" мс")+"   ·   "+signal;
  var recent=history.Skip(Math.Max(history.Count-24,0));
  miniPlot.SetSparklineValues(recent.Select(item=>ping?item.Ping:item.Down).ToArray());
 }

 void OpenWidgetSettings(Window owner){
  StackPanel panel;
  var dialog=Popup("Настройки виджета",out panel);
  if(owner!=null&&owner!=this){dialog.Owner=owner;dialog.Topmost=widgetOptions.Pinned;}
  var opacityLabel=T("Stealth  ·  "+widgetOptions.OpacityPercent+" %",15,purple,true);opacityLabel.Margin=M(16,6);
  var slider=new Slider{Minimum=35,Maximum=100,TickFrequency=5,IsSnapToTickEnabled=true,Value=widgetOptions.OpacityPercent};
  System.Windows.Automation.AutomationProperties.SetName(slider,"Непрозрачность виджета");
  slider.ValueChanged+=delegate{opacityLabel.Text="Stealth  ·  "+(int)slider.Value+" %";};
  panel.Children.Add(opacityLabel);panel.Children.Add(slider);
  panel.Children.Add(Desc("При наведении виджет становится непрозрачным. 100 % отключает эффект."));
  var checkbox=new CheckBox{Content="Показывать уведомления Windows",IsChecked=notify,Foreground=B(fg),Margin=M(14,3)};
  panel.Children.Add(checkbox);
  var label=T("Порог уведомлений о пинге",14,fg,true);
  label.Margin=M(13,5);panel.Children.Add(label);
  var threshold=Field(widgetOptions.AlertThreshold.ToString(CultureInfo.InvariantCulture));
  threshold.Width=90;threshold.MaxLength=4;
  System.Windows.Automation.AutomationProperties.SetLabeledBy(threshold,label);
  panel.Children.Add(Line(threshold,T("   мс",13,sub)));
  panel.Children.Add(Desc("Pinglo предупредит, если пинг до роутера выше порога три замера подряд. Порог действует и в режиме «Трафик»."));
  var error=T("Введи целое число от 1 до 1000 мс.",13,amber);
  error.Visibility=Visibility.Collapsed;
  panel.Children.Add(error);
  bool reveal=false;
  var save=Btn("Сохранить",()=>{
   int value;
   if(!WidgetOptions.TryThreshold(threshold.Text,out value)){
    error.Visibility=Visibility.Visible;threshold.Focus();threshold.SelectAll();return;
   }
   if(widgetOptions.AlertThreshold!=value){widgetOptions.AlertThreshold=value;slow=loss=0;}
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
  finally{configuringMini=false;}
  if(reveal&&(mini==null||!mini.IsVisible))ToggleMini();
 }
}
}
