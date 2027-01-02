using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using System.Reflection;
[assembly:AssemblyTitle("Pinglo")]
[assembly:AssemblyDescription("Локальный монитор сети")]
[assembly:AssemblyVersion("2.25.0.0")]
namespace Pulse {
internal partial class MainWindow:Window {
 readonly List<Sample> history=new List<Sample>();
 readonly List<Tuple<DateTime,string,string>> log=new List<Tuple<DateTime,string,string>>();
 readonly Dictionary<string,string> labels=new Dictionary<string,string>();
 readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
 Sample now;
 string preferred="",search="",message="Читаю данные Windows…";
 int page,minutes=1;
 bool running,paused,light,missing;
 StackPanel body;
 ScrollViewer view;
 TextBox box;
 string bg,card,fg,sub,edge,tint,purple,blue,green,amber;
 readonly string config;
 [STAThread] public static int Main(string[] args){
  if(args.Length>0&&(args[0]=="--capture-worker"||args[0]=="--rates-worker"))return CaptureSession.Worker(args);
  // Keep the compact dashboard off persistent GPU surfaces.
  RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
  if(args.Length==1&&args[0]=="--flow-check"){try{return FlowRow.Read().Count>0?0:8;}catch{return 9;}}
  var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
  bool offlineTest=args.Length==1&&args[0]=="--self-test"||args.Length==2&&(args[0]=="--preview"||args[0]=="--preview-en");
  // Synthetic checks must neither read nor write the user's live settings.
  var window=offlineTest?new MainWindow(Path.Combine(Path.GetTempPath(),"Pinglo-offline-test-"+Guid.NewGuid().ToString("N"),"options.txt")):new MainWindow();
  if(offlineTest)window.previewOnly=true;
  if(args.Length==1&&args[0]=="--self-test")return window.SelfTest();
  if(args.Length==2&&(args[0]=="--preview"||args[0]=="--preview-en")){
   Locale.Choice=args[0]=="--preview-en"?"en":"ru";
   return window.Preview(args[1]);
  }
  if(args.Length==2&&args[0]=="--check")return window.Check(args[1]);
  using(var gate=new System.Threading.Mutex(false,"Local\\PulseDesktop2")){
   bool acquired;try{acquired=gate.WaitOne(0);}catch(System.Threading.AbandonedMutexException){acquired=true;}
   if(!acquired){MessageBox.Show(L("Pinglo уже запущен. Нажмите правой кнопкой на значок у часов и выберите «Открыть Pinglo»."),"Pinglo");return 0;}
   try{app.Run(window);}finally{gate.ReleaseMutex();}
  }return 0;
 }
 MainWindow():this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PulseDesktop","options.txt")){}
 MainWindow(string settingsPath){
  config=settingsPath;
  SetupSignal();
  UseLayoutRounding=true;System.Windows.Documents.Typography.SetNumeralAlignment(this,FontNumeralAlignment.Tabular);
  Title="Pinglo";FontFamily=new FontFamily("Segoe UI");FontSize=14;
  Width=Math.Min(614,SystemParameters.WorkArea.Width*.94);Height=Math.Min(392,SystemParameters.WorkArea.Height*.94);MinWidth=600;MinHeight=355;
  System.Windows.Shell.WindowChrome.SetWindowChrome(this,new System.Windows.Shell.WindowChrome{
   CaptionHeight=39,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),
   CornerRadius=new CornerRadius(12),UseAeroCaptionButtons=false});
  StateChanged+=delegate{SyncRates();if(WindowState==WindowState.Minimized)CancelAssistant();else Draw();};
  WindowStartupLocation=WindowStartupLocation.CenterScreen;UseLayoutRounding=true;
  TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
  try{firstRun=!File.Exists(config);}catch{}
  try{
   foreach(string line in File.ReadAllLines(config)){
    int n=line.IndexOf('=');if(n<1)continue;
    string key=line.Substring(0,n),value=line.Substring(n+1);
    if(key=="sonar")sonar=value=="1";
    else if(key=="csv")exportAnomalies=value=="1";
    else if(key=="language")Locale.Choice=value;
    else if(key=="light")light=value=="1";
    else if(key=="appearance")graphite=value=="graphite";
    else if(key=="reduceMotion")reduceMotion=value=="1";
    else if(key=="winter")winter=value=="1";
    else if(key=="notify")notify=value=="1";
    else if(!widgetOptions.Read(key,value))labels[key]=value;
   }
  }catch{}
  timer.Tick+=delegate{SampleNow();};
  IsVisibleChanged+=delegate{if(!IsVisible)CancelAssistant();AdjustInterval();SyncRates();};
  Closed+=delegate{StopRates();CancelAssistant();};
  Loaded+=delegate{SetUp();timer.Start();SampleNow();};
  Closed+=delegate{timer.Stop();EndCanary("Выход");NetworkChangeCleanup();};
  PreviewKeyDown+=(o,e)=>{if(e.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control&&!e.IsRepeat){e.Handled=true;Commands();return;}if(e.Key==Key.Space&&!e.IsRepeat&&!(e.OriginalSource is TextBox)&&!(e.OriginalSource is ButtonBase)&&!(e.OriginalSource is Plot)){TogglePause();e.Handled=true;return;}if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.F){page=1;Draw();if(box!=null){box.Focus();box.SelectAll();}e.Handled=true;}};
  Draw();
 }
 bool previewOnly;
 void Persist(){
  if(previewOnly)return;
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(config));
   var options=new[]{"sonar="+(sonar?"1":"0"),"csv="+(exportAnomalies?"1":"0"),"winter="+(winter?"1":"0"),"light="+(light?"1":"0"),"notify="+(notify?"1":"0"),"appearance="+(graphite?"graphite":"glass"),"reduceMotion="+(reduceMotion?"1":"0"),"language="+Locale.Choice};
   File.WriteAllLines(config,options.Concat(widgetOptions.Save()).Concat(labels.Select(x=>x.Key+"="+x.Value)),Encoding.UTF8);
  }
  catch{MessageBox.Show(this,"Изменения доступны только в текущем сеансе.");}
 }
 void Note(string label,string info){log.Insert(0,Tuple.Create(DateTime.Now,label,info));if(log.Count>250)log.RemoveAt(log.Count-1);}
 void AdjustInterval(){
  var interval=TimeSpan.FromSeconds(IsVisible&&WindowState!=WindowState.Minimized?(page==0?1:page==9?2:4):4);
  if(timer.Interval!=interval)timer.Interval=interval;
 }
 async void SampleNow(){
  if(running||paused)return;
  running=true;Sample s=null;
  bool failed=false;
  try{s=await Task.Run(()=>Network.Read(preferred));message="Windows не нашла подходящее подключение. Проверь Wi-Fi или кабель.";}
  catch(Exception){failed=true;message="Windows не вернула данные адаптера. Повторю автоматически.";}
  running=false;if(paused||exiting)return;
  if(now!=null&&(s==null||s.Id!=now.Id)){externalEpoch++;routerRows=null;routerError=false;profileMessage=null;lastLeader=null;}
  ObserveConnection(s,failed);
  SecurityMonitor(s);WatchPrivacy(s);
  RememberIncidentPoint(s);
  if(s==null){
   if(now!=null&&!failed){Note("Связь потеряна","Нет данных сетевого адаптера");CountWeek(null,true);}
   now=null;missing=!failed;
  }else{
   if(now==null||s.Id!=now.Id){
    baseline=null;history.Clear();mapPage=0;olderExpanded=false;dnsResult="Ещё не проверяли";firstSeen.Clear();initialCache=null;Note(missing?"Подключение восстановлено":"Сеть подключена",s.Wifi?"Wi-Fi":"Ethernet");missing=false;
   }else{
    if((s.At-now.At).TotalSeconds>15){history.Clear();}else s.Rates(now);
    if(s.Ping>=100&&!(now.Ping>=100))Note("Высокая задержка",F(s.Ping)+" "+Locale.Ms+" "+L("до роутера"));
    if(now.Ping>=100&&s.Ping<100)Note("Задержка снизилась",F(s.Ping)+" "+Locale.Ms+" "+L("до роутера"));
    if(s.Probe&&double.IsNaN(s.Ping)!=double.IsNaN(now.Ping))Note(double.IsNaN(s.Ping)?"Нет ответа от шлюза":"Шлюз снова отвечает","ICMP");
    if(s.Signal<45&&now.Signal>=45)Note("Сигнал ослаб",F(s.Signal)+" %");
    var previous=now.Devices.ToLookup(d=>d.Ip,d=>d.Mac);
    foreach(var p in s.Devices)if(!previous[p.Ip].Contains(p.Mac))Note("Новая запись",p.Ip+"   "+p.Mac);
   }
   TrackCache(s);
   now=s;
   if(Neighbours(s).Any(d=>IsFresh(d)&&firstSeen[d.Mac]==s.At)){if(string.IsNullOrEmpty(s.Tunnel))Chirp();Anomaly("Новая запись LAN","Кэш Windows обновлён",false);}
   CountWeek(s,false);history.Add(s.Measurement());if(history.Count>960)history.RemoveAt(0);
  }
  TrackSelectedDevice();
  RefreshTray();if(!IsVisible||WindowState==WindowState.Minimized)return;
  if(page==6&&rateSession!=null)return;
  if(page==5&&(labTab==2||labTab==3)&&lastDrawnNetwork==(now==null?null:now.Id))return;

  if(page==4&&historyTab==2&&DateTime.UtcNow<nextReportRefresh)return;
  if(Mouse.LeftButton==MouseButtonState.Pressed&&IsMouseOver||Mouse.Captured is ContextMenu)return;
  if(now==null||box==null||!box.IsKeyboardFocusWithin){
   DrawView(true);
   if(currentPlot!=null&&IsActive&&!paused&&MotionEnabled)currentPlot.NewReading=true;
  }
  else UpdateRows();
 }
 static readonly Dictionary<string,Brush> paletteCache=new Dictionary<string,Brush>();
 static Brush B(string code){
  Brush found;if(paletteCache.TryGetValue(code,out found))return found;
  var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(code));b.Freeze();
  if(paletteCache.Count<128)paletteCache[code]=b;
  return b;
 }
 static string F(double v){return double.IsNaN(v)?"—":v.ToString("0.##",Locale.NumberCulture);}
 static Thickness M(double top=0,double bottom=0){return new Thickness(0,top,0,bottom);}
 TextBlock T(string s,double size=14,string color=null,bool bold=false){
  return new TextBlock{Text=L(s),Foreground=B(color??fg),FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 }
 StackPanel Stack(params UIElement[] elements){var p=new StackPanel();foreach(var el in elements)p.Children.Add(el);return p;}
 StackPanel Line(params UIElement[] elements){var p=Stack(elements);p.Orientation=Orientation.Horizontal;p.VerticalAlignment=VerticalAlignment.Center;return p;}
 Grid Columns(double[] widths,params UIElement[] elements){
  var g=new Grid();foreach(double w in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w<0?GridLength.Auto:new GridLength(w==0?1:w,GridUnitType.Star)});
  for(int j=0;j<elements.Length;j++){Grid.SetColumn(elements[j],j);g.Children.Add(elements[j]);}return g;
 }
 Grid Between(UIElement a,UIElement b){return Columns(new double[]{1,-1},a,b);}
 Border PanelBox(UIElement el,int pad=13){return new Border{Child=el,Padding=new Thickness(pad),BorderThickness=new Thickness(1),BorderBrush=B(edge),CornerRadius=new CornerRadius(19),Background=B(card)};}
 // Templates contain only bindings. Share them across dashboard refreshes.
 static readonly ControlTemplate[] buttonTemplates=new ControlTemplate[2];
 static ControlTemplate ButtonTemplate(bool stretch){
  int slot=stretch?1:0;
  if(buttonTemplates[slot]!=null)return buttonTemplates[slot];
  var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(11));border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));border.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Button.BorderBrushProperty));border.SetValue(Border.BorderThicknessProperty,new TemplateBindingExtension(Button.BorderThicknessProperty));border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Button.PaddingProperty));
  var child=new FrameworkElementFactory(typeof(ContentPresenter));child.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);child.SetValue(HorizontalAlignmentProperty,stretch?HorizontalAlignment.Stretch:HorizontalAlignment.Center);border.AppendChild(child);
  var layers=new FrameworkElementFactory(typeof(Grid));
  var wash=new FrameworkElementFactory(typeof(Border),"HoverWash");
  wash.SetValue(Border.CornerRadiusProperty,new CornerRadius(11));
  wash.SetValue(IsHitTestVisibleProperty,false);wash.SetValue(OpacityProperty,0d);
  layers.AppendChild(border);layers.AppendChild(wash);
  return buttonTemplates[slot]=new ControlTemplate(typeof(Button)){VisualTree=layers};
 }
 Button Btn(string label,Action act,bool active=false,string hint=null,bool stretch=false){
  var b=new Button{Content=L(label),Background=B(active?tint:card),Foreground=B(active?purple:fg),FontSize=13,FontWeight=FontWeights.SemiBold,Padding=new Thickness(11,8,11,8),Margin=new Thickness(5,0,0,0),Cursor=Cursors.Hand};
  b.Template=ButtonTemplate(stretch);
  b.BorderBrush=B(active?purple:edge);b.BorderThickness=new Thickness(0);
  b.MouseEnter+=delegate{HoverWash(b,true);};b.MouseLeave+=delegate{HoverWash(b,false);};
  if(hint!=null){b.ToolTip=L(hint);ToolTipService.SetInitialShowDelay(b,300);}
  AnimateButton(b);b.Click+=delegate{act();};return b;
 }
 void Navigate(int n){
  if(n==3){networkView=1;n=9;}
  bool changed=page!=n;revealNetwork=false;page=n;Draw();view.ScrollToTop();
  if(changed){
   FadeIn(body);
   if(n==0)TracePlot(currentPlot);
   if(n==9&&!previewOnly&&IsVisible&&now!=null&&(DateTime.Now-now.At).TotalSeconds>=2)SampleNow();
  }
 }
 void TracePlot(Plot graph){
  if(graph!=null&&MotionEnabled&&(graph.IsVisible||IsVisible&&WindowState!=WindowState.Minimized))graph.Trace();
 }
 Plot currentPlot;
 string lastDrawnNetwork;
 void Draw(){DrawView(false);}
 void DrawView(bool sample){
  TrackDiscovery();
  if(page!=8){CancelAssistant();assistantAnswer=null;}
  AdjustInterval();SyncRates();
  var focusedPlot=Keyboard.FocusedElement as Plot;
  var focusedCard=Keyboard.FocusedElement as Button;
  var tile=focusedCard==null?null:focusedCard.Tag as string;
  DateTime? incidentCardTime=focusedCard==null?null:focusedCard.Tag as DateTime?;
  bool restoreMarker=focusedPlot!=null&&focusedPlot==currentPlot&&now!=null&&lastDrawnNetwork==now.Id;
  bool restoreIncidentFocus=focusedPlot!=null&&focusedPlot==incidentPlot;
  if(!(page==5&&labTab==0||page==4&&historyTab==0)){selectedIncident=null;incidentPlot=null;incidentDetailsExpanded=false;selectedIncidentFrozen=false;}
  lastDrawnNetwork=now==null?null:now.Id;
  Palette();
  Background=UseGlass?new LinearGradientBrush(((SolidColorBrush)B(light?"#E8F1FF":winter?"#112645":"#1A2140")).Color,((SolidColorBrush)B(bg)).Color,65):B(bg);double scroll=view==null?0:view.VerticalOffset;
  // Keep the frame and scroll host alive across readings, including active pointer capture.
  var root=Content as DockPanel;
  body=new StackPanel();box=null;
  if(sample&&root!=null&&view!=null&&root.Children.Contains(view)){
   view.Content=body;
  }else{
   root=new DockPanel{Margin=WindowState==WindowState.Maximized?new Thickness(17,15,17,15):new Thickness(10,7,10,6)};
   root.Children.Add(Header());
   view=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   root.Children.Add(view);Content=root;
  }
  if(page==0||page==6||page==8||page==9||page==5&&labTab==4){signal=null;SyncSignal();}else if(page!=4||historyTab!=2)body.Children.Add(Heading());
  if(page!=0||now==null){tiles.Clear();currentPlot=null;liveDown=liveUp=null;}
  externalButton=null;
  if(page==0){if(now!=null)Overview();else body.Children.Add(Lens(DiagnosisPanel()));}
  if(page==8)HealthView();else if(page==9)MyNetwork();else if(page==5)Lab(incidentCardTime);else if(page==4)HistoryView(incidentCardTime);else if(page==2||page==6||page==7)ConsoleView();else if(now!=null&&page==3){networkView=1;MyNetwork();}else if(now!=null&&page==1)Inventory();
  else if(page==0&&now==null)body.Children.Add(Line(Btn("Контроль",MonitorPage),Btn("Виджет",ToggleMini)));

  if(page==0&&now!=null&&tile!=null&&tile.StartsWith("metric-"))foreach(var item in tiles)if(tile.Equals(item.Tag))item.Focus();
  if(restoreMarker&&page==0&&currentPlot!=null){
   currentPlot.RestoreMarker(focusedPlot.SelectedTime);
   currentPlot.Focus();
  }
  if(externalButton!=null&&tile=="check-internet"&&externalButton.IsEnabled)externalButton.Focus();
  if(page==8&&tile=="health-details"&&healthDetailsToggle!=null)healthDetailsToggle.Focus();
  if(page==8&&tile=="health-helper"&&healthHelperToggle!=null)healthHelperToggle.Focus();
  if(page==8&&tile=="health-copy"&&healthCopy!=null&&healthCopy.IsEnabled)healthCopy.Focus();
  if(page==8&&tile=="assistant-ai"&&assistantAction!=null&&assistantAction.IsEnabled)assistantAction.Focus();
  if(page==8&&tile=="assistant-cancel"&&assistantCancel!=null&&assistantCancel.IsEnabled)assistantCancel.Focus();
  if(restoreIncidentFocus&&incidentPlot!=null)incidentPlot.Focus();
  view.ScrollToVerticalOffset(scroll);
 }

 readonly List<Button> tiles=new List<Button>();
 void ChooseMetric(int index){
  SelectPlot(index+1);tiles[index].Focus();
 }
 void Overview(){
  var data=history.Where(x=>x.Id==now.Id&&(now.At-x.At).TotalSeconds<=minutes*60+2).ToList();
  string[] names={Bi("Пинг до роутера","Router ping"),"Загрузка","Отдача",now.Wifi?"Сигнал Wi-Fi":"Линия Ethernet"};
  string[] units={Locale.Ms,Locale.Mbps,Locale.Mbps,now.Wifi?"%":Locale.Mbps};
  string[] colors={now.Ping>=100?amber:purple,light?"#006DA4":"#58DDFD",blue,now.Wifi&&now.Signal<45?amber:green};
  Func<Sample,double>[] values={x=>x.Ping,x=>x.Down,x=>x.Up,x=>now.Wifi?x.Signal:(x.Link>0?x.Link:double.NaN)};
  tiles.Clear();
  var metrics=new UniformGrid{Columns=4,Margin=new Thickness(0)};
  for(int j=0;j<4;j++){
   int i=j;bool active=mode==i+1;
   var accent=colors[i];
   var value=F(values[i](now));
   var title=T((i==1?"↓  ":i==2?"↑  ":"")+L(names[i]),11,active?accent:sub,true);
   var liveCounter=T(value,16,fg,true);liveCounter.FontFamily=new FontFamily("Consolas");if(i==1)liveDown=liveCounter;if(i==2)liveUp=liveCounter;
   var number=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left,Height=23,Child=Line(liveCounter,T("  "+units[i],12,sub))};
   number.Margin=M(1,0);
   var shell=PanelBox(Stack(title,number),4);
   shell.CornerRadius=new CornerRadius(10);
   var button=Btn("",()=>ChooseMetric(i),false,L("Открыть график · ")+L(names[i]),true);
   button.Tag="metric-"+i;button.Content=shell;button.Padding=new Thickness(0);button.Margin=new Thickness(1,0,1,0);
   button.FocusVisualStyle=null;
   System.Windows.Automation.AutomationProperties.SetName(button,L(names[i])+" "+value+" "+units[i]+(active?", "+L("Выбрано"):""));
   Action paint=()=>{
    bool hot=button.IsKeyboardFocused;
    shell.BorderBrush=B(hot?fg:active?accent:bg);
    shell.Background=active||hot?(UseGlass?Refract(true):B(tint)):B(bg);
    button.Background=Brushes.Transparent;button.BorderBrush=Brushes.Transparent;
   };
   paint();
   button.IsKeyboardFocusedChanged+=delegate{paint();};
   button.PreviewKeyDown+=(sender,e)=>{
    if(e.Key!=Key.Left&&e.Key!=Key.Right)return;
    e.Handled=true;ChooseMetric((i+(e.Key==Key.Right?1:3))%4);
   };
   tiles.Add(button);metrics.Children.Add(button);
  }
  int index=mode==0?1:mode-1;
  var get=values[index];var unit=units[index];var color=colors[index];
  var readout=T("",12,purple,true);readout.FontFamily=new FontFamily("Consolas");
  var graph=new Plot(data.Select(get).ToArray(),data.Select(z=>mode==0?z.Up:double.NaN).ToArray(),color,blue,sub,edge){
   Height=126,Times=data.Select(z=>z.At).ToArray(),UseSpectrum=UseGlass&&!light&&mode==1,PingMode=mode==1,Readout=readout,Unit=mode==0?null:unit};
  currentPlot=graph;
  var valid=data.Where(x=>!double.IsNaN(get(x))).OrderBy(get).ToList();
  bool low=mode==4&&now.Wifi;
  var peak=low?valid.FirstOrDefault():valid.LastOrDefault();
  var find=Btn(low?"К минимуму":"К пику",()=>{
   if(peak==null)return;
   currentPlot.RestoreMarker(peak.At);currentPlot.Focus();currentPlot.InvalidateVisual();
  },true,"Показать на графике");find.IsEnabled=peak!=null;
  string[] tips={"Чем меньше задержка, тем быстрее отвечает роутер.","Сколько данных получает ПК.","Сколько данных отправляет ПК.",now.Wifi?"Чем выше процент, тем сильнее сигнал.":"Скорость соединения по кабелю."};

  var quality=LinkQuality.Measure(data);
  var summary=T(mode==1?L("Джиттер")+" "+F(quality.Jitter)+(double.IsNaN(quality.Jitter)?"":" "+Locale.Ms)
   +"  ·  "+Bi("Потери","Loss")+" "+F(quality.MissedPercent)+(quality.Attempts==0?"":"%"):
   L(low?"Минимум":"Максимум")+" "+(peak==null?"—":F(get(peak))+" "+unit)
   +"  ·  "+L("В среднем")+" "+(peak==null?"—":F(valid.Average(get))+" "+unit),12,sub);
  summary.ToolTip=mode==1?L("Джиттер — средняя разница между соседними ответами роутера.")+"\n"+
   L("Без ответа")+": "+(quality.Attempts==0?"—":quality.Missed+" "+L("из")+" "+quality.Attempts)+". "+
   L("Роутер может фильтровать пинг."):
   L("Замеров")+": "+valid.Count;
  var chosen=T(F(get(now)),32,fg,true);
  chosen.FontFamily=new FontFamily("Consolas");
  var primary=Line(chosen,T(" "+unit,14,sub));
  graph.MarkerChanged=i=>{
   chosen.Text=F(get(data[i]));
   var point=data[i];
   if(!graph.IsMouseOver&&!graph.SelectedTime.HasValue&&mode!=0){
    readout.Text=Bi("Замер в ","Measured at ")+point.At.ToString("HH:mm:ss");
    return;
   }
   readout.Text=point.At.ToString("HH:mm:ss")+"   "+F(point.Ping)+" "+Locale.Ms+
    "   ↓ "+F(point.Down)+"   ↑ "+F(point.Up)+" "+Locale.Mbps+
    (point.Wifi&&!double.IsNaN(point.Signal)?"   Wi-Fi "+F(point.Signal)+"%":"");
  };
  var primaryName=T(mode==0?L("↓ Загрузка   "):mode==1?L("До роутера"):L(names[index]),13,sub,true);
  var more=Btn(minutes+" "+L("мин")+"  ▾",()=>{},false,L("Дополнительно"));
  more.Click+=delegate{
   var menu=new ContextMenu();
   Action<string,Action> add=(label,action)=>{var item=new MenuItem{Header=label};item.Click+=delegate{action();};menu.Items.Add(item);};
   foreach(int length in new[]{1,5,15}){int span=length;add(span+" "+L("мин"),()=>{minutes=span;Draw();TracePlot(currentPlot);});}
   add(L("Загрузка и отдача на одном графике"),()=>SelectPlot(0));
   add(L("Детали сети"),Info);
   menu.PlacementTarget=more;menu.IsOpen=true;
  };
  var options=Line(Btn("История",()=>OpenHistory(0)),find,more);
  foreach(Button b in options.Children)b.Padding=new Thickness(10,4,10,4);
  primaryName.ToolTip=L(tips[index])+"\n"+summary.Text+"\n"+summary.ToolTip;
  var strip=new Border{Background=B(bg),Padding=new Thickness(3),CornerRadius=new CornerRadius(12),Child=metrics};
  var caption=Between(primaryName,options);caption.Margin=M(5,0);
  var details=new Viewbox{StretchDirection=StretchDirection.DownOnly,Stretch=Stretch.Uniform,Child=readout,HorizontalAlignment=HorizontalAlignment.Right};
  var valueLine=Columns(new[]{-1.0,1},primary,details);
  var layout=Stack(DiagnosisPanel(),strip,caption,valueLine,graph);
  var past=RecentIncidentLink();
  if(past!=null)layout.Children.Add(past);
  var surface=Lens(layout);
  body.Children.Add(surface);
 }
 Grid Pair(string name,string value){var g=Between(T(name,13,sub),T(value,13,fg,true));g.Margin=M(7,7);return g;}
 void Journal(){
  var p=Stack(T("События сеанса",18,fg,true));
  foreach(var item in log){var g=Columns(new[]{1.0,2.4,2.8},T(item.Item1.ToString("HH:mm:ss"),13,sub),T(item.Item2,14,fg,true),T(item.Item3,13,sub));g.Margin=M(13,7);p.Children.Add(g);}
  if(log.Count==0)p.Children.Add(T("Событий пока нет.",14,sub));body.Children.Add(PanelBox(p));
 }
}
}
