using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System.Diagnostics;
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
[assembly:AssemblyVersion("2.27.2.0")]
namespace Pulse {
internal partial class MainWindow:Window {
 readonly List<Sample> history=new List<Sample>();
 readonly List<Tuple<DateTime,string,string>> log=new List<Tuple<DateTime,string,string>>();
 readonly Dictionary<string,string> labels=new Dictionary<string,string>();
 readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
 Sample now;
 string preferred="",search="",message="Читаю данные Windows…";
 int page,minutes=1;
 bool running,paused,light,missing; int sampleRevision;
 int networkEventRevision,sampleNetworkRevision,handledNetworkRevision;
 bool sampleInvalidated,refreshRequested;long sampleStartedTick;
 int NetworkRevision {get{return Volatile.Read(ref networkEventRevision);}}
 bool HasFreshSample {get{return now!=null&&!paused&&!sampleInvalidated&&sampleNetworkRevision==NetworkRevision&&
  (previewOnly||MeasurementTiming.Fresh(now.CounterTick,now.At,Stopwatch.GetTimestamp(),DateTime.Now,MeasurementTiming.LiveAgeSeconds));}}
 void SignalNetworkMeasurementChange(){Interlocked.Increment(ref networkEventRevision);}
 void HandleNetworkMeasurementChange(){
  int revision=NetworkRevision;if(handledNetworkRevision==revision)return;handledNetworkRevision=revision;InvalidateLiveReading();
 }
 void InvalidateLiveReading(){
  sampleRevision++;sampleInvalidated=true;refreshRequested=!paused;quick=null;
  InvalidateExternal();CancelAssistant();assistantAnswer=null;
  CancelDiscovery();lanObservations.Clear();if(discoveryScope!=null||discoveryPhase.Length>0){discoveryScope=null;discoveryPhase="changed";discoveryEnd=DateTime.MinValue;}
  watchRevision++;watchDelay=null;watchMeasured=false;watchAt=watchNext=DateTime.MinValue;misses=0;wasResponding=false;
  profileMessage=null;pendingProfile=null;profileSamples=0;lastLeader=null;routerRows=null;routerError=false;
  connectionStatus.Reset();notifiedConnectionIssue=false;disconnectedSamples=0;warningUntil=DateTime.MinValue;
  RefreshTray();if(IsVisible&&WindowState!=WindowState.Minimized)DrawView(true);
 }
 void FreshnessWatchdog(){
  if(previewOnly||exiting)return;
  HandleNetworkMeasurementChange();
  if(!paused&&!sampleInvalidated&&((now!=null&&!HasFreshSample)||(now==null&&running&&sampleStartedTick>0&&Stopwatch.GetTimestamp()-sampleStartedTick>MeasurementTiming.LiveAgeSeconds*Stopwatch.Frequency)))InvalidateLiveReading();
  if(refreshRequested&&!paused&&!running&&MeasurementTiming.CanStart(sampleStartedTick,Stopwatch.GetTimestamp()))SampleNow();
 }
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
  Closed+=delegate{StopRates();CancelAssistant();InvalidateExternal();};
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
  if(previewOnly||paused||exiting)return;
  if(running){return;}
  long start=Stopwatch.GetTimestamp();DateTime requestedAt=DateTime.Now;if(!MeasurementTiming.CanStart(sampleStartedTick,start)){refreshRequested=true;return;}
  refreshRequested=false;sampleStartedTick=start;running=true;Sample s=null;string requestedAdapter=preferred;int revision=sampleRevision,networkRevision=NetworkRevision;
  bool failed=false;
  try{s=await Task.Run(()=>Network.Read(requestedAdapter));message="Windows не нашла подходящее подключение. Проверь Wi-Fi или кабель.";}
  catch(Exception){failed=true;message="Windows не вернула данные адаптера. Повторю автоматически.";}
  running=false;if(!MeasurementTiming.AcceptEpoch(revision,sampleRevision,networkRevision,NetworkRevision,paused,exiting,requestedAdapter,preferred)){if(!paused&&!exiting)refreshRequested=true;return;}
  if(!MeasurementTiming.Fresh(start,requestedAt,Stopwatch.GetTimestamp(),DateTime.Now,MeasurementTiming.LiveAgeSeconds)||s!=null&&!MeasurementTiming.Fresh(s.CounterTick,s.At,Stopwatch.GetTimestamp(),DateTime.Now,MeasurementTiming.LiveAgeSeconds)){if(!sampleInvalidated)InvalidateLiveReading();else refreshRequested=true;return;}
  bool resumed=sampleInvalidated;sampleInvalidated=false;sampleNetworkRevision=networkRevision;
  if(resumed){history.Clear();connectionStatus.Reset();quick=null;
   // An observed break is unknown data, not a made-up timeout or outage. Avoid merging two incident runs.
   if(s!=null&&incidentPoints.Count>0&&incidentPoints.Last().At<s.At.AddTicks(-1)){incidentPoints.Add(new IncidentPoint(null,s.At.AddTicks(-1)));if(incidentPoints.Count>480)incidentPoints.RemoveAt(0);}
  }
  if(now!=null&&(s==null||s.Id!=now.Id||s.Dns!=now.Dns||s.PrivacyDns!=now.PrivacyDns||s.Tunnel!=now.Tunnel||s.Gateway!=now.Gateway||!MeasurementTiming.WallContinuous(now.CounterTick,now.At,s.CounterTick,s.At))){InvalidateExternal();routerRows=null;routerError=false;profileMessage=null;lastLeader=null;}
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
    bool continuous=!resumed&&MeasurementTiming.WallContinuous(now.CounterTick,now.At,s.CounterTick,s.At);
    if(!continuous){history.Clear();quick=null;}if(continuous)s.Rates(now);
    if(continuous&&now.AlertThreshold==s.AlertThreshold&&now.Probe&&s.Probe&&MeasurementTiming.IsSlow(s.Ping,s.AlertThreshold)&&!MeasurementTiming.IsSlow(now.Ping,now.AlertThreshold))Note("Высокая задержка",F(s.Ping)+" "+Locale.Ms+" "+L("до роутера"));
    if(continuous&&now.AlertThreshold==s.AlertThreshold&&now.Probe&&s.Probe&&MeasurementTiming.IsSlow(now.Ping,now.AlertThreshold)&&!double.IsNaN(s.Ping)&&!MeasurementTiming.IsSlow(s.Ping,s.AlertThreshold))Note("Задержка снизилась",F(s.Ping)+" "+Locale.Ms+" "+L("до роутера"));
    if(continuous&&now.Probe&&s.Probe&&double.IsNaN(s.Ping)!=double.IsNaN(now.Ping))Note(double.IsNaN(s.Ping)?"Нет ответа от шлюза":"Шлюз снова отвечает","ICMP");
    if(continuous&&s.Signal<45&&now.Signal>=45)Note("Сигнал ослаб",F(s.Signal)+" %");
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
  return new TextBlock{Text=L(s),Foreground=B(color??fg),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 }
 StackPanel Stack(params UIElement[] elements){var p=new StackPanel();foreach(var el in elements)p.Children.Add(el);return p;}
 StackPanel Line(params UIElement[] elements){var p=Stack(elements);p.Orientation=Orientation.Horizontal;p.VerticalAlignment=VerticalAlignment.Center;return p;}
 Grid Columns(double[] widths,params UIElement[] elements){
  var g=new Grid();foreach(double w in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w<0?GridLength.Auto:new GridLength(w==0?1:w,GridUnitType.Star)});
  for(int j=0;j<elements.Length;j++){Grid.SetColumn(elements[j],j);g.Children.Add(elements[j]);}return g;
 }
 Grid Between(UIElement a,UIElement b){return Columns(new double[]{1,-1},a,b);}
 Border PanelBox(UIElement el,int pad=13){return new Border{Child=el,Padding=new Thickness(pad),BorderThickness=new Thickness(1),BorderBrush=B(edge),CornerRadius=new CornerRadius(13),Background=B(card)};}
 // Templates contain only bindings. Share them across dashboard refreshes.
 static readonly ControlTemplate[] buttonTemplates=new ControlTemplate[2];
 static ControlTemplate ButtonTemplate(bool stretch){
  int slot=stretch?1:0;
  if(buttonTemplates[slot]!=null)return buttonTemplates[slot];
  var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));border.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Button.BorderBrushProperty));border.SetValue(Border.BorderThicknessProperty,new TemplateBindingExtension(Button.BorderThicknessProperty));border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Button.PaddingProperty));
  var child=new FrameworkElementFactory(typeof(ContentPresenter));child.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);child.SetValue(HorizontalAlignmentProperty,stretch?HorizontalAlignment.Stretch:HorizontalAlignment.Center);border.AppendChild(child);
  var layers=new FrameworkElementFactory(typeof(Grid),"ButtonSurface");
  var wash=new FrameworkElementFactory(typeof(Border),"HoverWash");
  wash.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
  wash.SetValue(IsHitTestVisibleProperty,false);wash.SetValue(OpacityProperty,0d);
  var focus=new FrameworkElementFactory(typeof(Border),"FocusRing");
  focus.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
  focus.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Button.ForegroundProperty));
  focus.SetValue(Border.BorderThicknessProperty,new Thickness(1.5));
  focus.SetValue(IsHitTestVisibleProperty,false);focus.SetValue(VisibilityProperty,Visibility.Collapsed);
  layers.AppendChild(border);layers.AppendChild(wash);layers.AppendChild(focus);
  var result=new ControlTemplate(typeof(Button)){VisualTree=layers};
  var disabled=new Trigger{Property=IsEnabledProperty,Value=false};disabled.Setters.Add(new Setter(OpacityProperty,.6,"ButtonSurface"));result.Triggers.Add(disabled);
  var focused=new Trigger{Property=IsKeyboardFocusedProperty,Value=true};focused.Setters.Add(new Setter(VisibilityProperty,Visibility.Visible,"FocusRing"));result.Triggers.Add(focused);
  return buttonTemplates[slot]=result;
 }
 Button Btn(string label,Action act,bool active=false,string hint=null,bool stretch=false){
  var b=new Button{Content=L(label),Background=B(active?tint:card),Foreground=B(active?purple:fg),FontSize=13,FontWeight=FontWeights.SemiBold,Padding=new Thickness(11,8,11,8),Margin=new Thickness(5,0,0,0),Cursor=Cursors.Hand};
  b.Template=ButtonTemplate(stretch);b.FocusVisualStyle=null;
  b.BorderBrush=B(active?purple:edge);b.BorderThickness=new Thickness(0);
  b.MouseEnter+=delegate{HoverWash(b,true);};b.MouseLeave+=delegate{HoverWash(b,false);};
  if(hint!=null){b.ToolTip=L(hint);ToolTipService.SetInitialShowDelay(b,300);}
  AnimateButton(b);b.Click+=delegate{act();};return b;
 }
 Button QuietBtn(string text,Action action,string hint=null,bool stretch=false){
  var button=Btn(text,action,false,hint,stretch);
  button.Background=Brushes.Transparent;button.Foreground=B(sub);button.Padding=new Thickness(9,5,9,5);
  return button;
 }
 Button PrimaryBtn(string text,Action action,string hint=null){
  var button=Btn(text,action,true,hint);
  button.Background=UseGlass?Refract(true):B(tint);button.Foreground=B(purple);button.BorderBrush=B(purple);
  button.BorderThickness=new Thickness(1);button.Padding=new Thickness(12,6,12,6);
  return button;
 }
 Border Rule(double top=0,double bottom=0){return new Border{Height=1,Background=B(edge),Opacity=.65,Margin=M(top,bottom)};}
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
  if(sample&&(RefreshOverview()||RefreshNetworkList()||RefreshHealthSummary()))return;
  networkListBody=null;healthSummaryBody=null;
  monitorNetwork=null;
  var focusedPlot=Keyboard.FocusedElement as Plot;
  var focusedCard=Keyboard.FocusedElement as Button;
  var tile=focusedCard==null?null:focusedCard.Tag as string;
  DateTime? incidentCardTime=focusedCard==null?null:focusedCard.Tag as DateTime?;
  bool restoreMarker=page==0&&currentPlot!=null&&now!=null&&lastDrawnNetwork==now.Id;
  DateTime? previousMarker=restoreMarker?currentPlot.SelectedTime:null;
  bool restoreGraphFocus=restoreMarker&&focusedPlot==currentPlot;
  bool restoreIncidentFocus=focusedPlot!=null&&focusedPlot==incidentPlot;
  if(!(page==5&&labTab==0||page==4&&historyTab==0)){selectedIncident=null;incidentPlot=null;incidentDetailsExpanded=false;selectedIncidentFrozen=false;}
  lastDrawnNetwork=now==null?null:now.Id;
  Palette();
  Background=ShellBackdrop();double scroll=view==null?0:view.VerticalOffset;
  // Keep the frame and scroll host alive across readings, including active pointer capture.
  var root=Content as DockPanel;
  body=new StackPanel();box=null;
  if(sample&&root!=null&&view!=null&&root.Children.Contains(view)){
   view.Content=body;
  }else{
   root=new DockPanel{Margin=WindowState==WindowState.Maximized?new Thickness(17,15,17,15):new Thickness(12,7,12,8)};
   root.Children.Add(Header());
   view=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   view.SizeChanged+=(sender,e)=>AdaptOverviewHeight(e.NewSize.Height);root.Children.Add(view);Content=root;
  }
  if(page==0||page==6||page==8||page==9||page==5&&labTab==4){signal=null;SyncSignal();}else if(page!=4||historyTab!=2)body.Children.Add(Heading());
  if(page!=0||now==null){tiles.Clear();currentPlot=null;liveDown=liveUp=null;}
  externalButton=null;
  if(page==0){if(now!=null)Overview();else body.Children.Add(Lens(DiagnosisPanel()));}
  if(page==8)HealthView();else if(page==9)MyNetwork();else if(page==5)Lab(incidentCardTime);else if(page==4)HistoryView(incidentCardTime);else if(page==2||page==6||page==7)ConsoleView();else if(now!=null&&page==3){networkView=1;MyNetwork();}else if(now!=null&&page==1)Inventory();
  else if(page==0&&now==null)body.Children.Add(Line(Btn("Контроль",MonitorPage),Btn("Виджет",ToggleMini)));

  if(page==0&&now!=null&&tile!=null&&tile.StartsWith("metric-"))foreach(var item in tiles)if(tile.Equals(item.Tag))item.Focus();
  if(restoreMarker&&page==0&&currentPlot!=null){
   currentPlot.RestoreMarker(previousMarker);
   if(restoreGraphFocus)currentPlot.Focus();
  }
  if(externalButton!=null&&tile=="check-internet"&&externalButton.IsEnabled)externalButton.Focus();
  if(page==8&&tile=="health-details"&&healthDetailsToggle!=null)healthDetailsToggle.Focus();
  if(page==8&&tile=="health-helper"&&healthHelperToggle!=null)healthHelperToggle.Focus();
  if(page==8&&tile=="health-copy"&&healthCopy!=null&&healthCopy.IsEnabled)healthCopy.Focus();
  if(page==8&&tile=="assistant-ai"&&assistantAction!=null&&assistantAction.IsEnabled)assistantAction.Focus();
  if(page==8&&tile=="assistant-cancel"&&assistantCancel!=null&&assistantCancel.IsEnabled)assistantCancel.Focus();
  if(tile!=null&&(tile.StartsWith("nav-")||tile.StartsWith("overview-")||tile=="health-back")){var target=FindTaggedButton(root,tile);if(target!=null&&target.IsEnabled)target.Focus();}
  if(page==9&&tile!=null&&tile.StartsWith("network-")){
   var target=FindTaggedButton(body,tile);if(target!=null&&target.IsEnabled)target.Focus();
  }
  if(restoreIncidentFocus&&incidentPlot!=null)incidentPlot.Focus();
  view.ScrollToVerticalOffset(scroll);
 }

 static Button FindTaggedButton(DependencyObject root,string tag){
  var b=root as Button;if(b!=null&&Equals(b.Tag,tag))return b;
  foreach(object child in LogicalTreeHelper.GetChildren(root)){
   var element=child as DependencyObject;if(element==null)continue;
   var found=FindTaggedButton(element,tag);if(found!=null)return found;
  }
  return null;
 }
 readonly List<Button> tiles=new List<Button>();
 readonly TextBlock[] monitorNumbers=new TextBlock[4],monitorNames=new TextBlock[4],monitorUnits=new TextBlock[4];
 readonly Border[] monitorCells=new Border[4];
 string monitorNetwork;
 bool monitorWifi;
 int monitorMode,monitorMinutes;
 TextBlock monitorPrimary,monitorReadout,monitorSummary,monitorCaption,monitorUnit;
 Button monitorReturn;
 static void SetText(TextBlock block,string text){if(block.Text!=text)block.Text=text;}
 static void SetLabel(ContentControl control,string text){if(!Equals(control.Content,text))control.Content=text;}
 static void SetVisible(UIElement element,bool visible){var state=visible?Visibility.Visible:Visibility.Collapsed;if(element.Visibility!=state)element.Visibility=state;}
 static void SetEnabled(UIElement element,bool enabled){if(element.IsEnabled!=enabled)element.IsEnabled=enabled;}
 static void SetColor(TextBlock block,Brush color){if(!ReferenceEquals(block.Foreground,color))block.Foreground=color;}
 MenuItem monitorFind;
 Button monitorIncident;
 List<Sample> monitorData;
 Sample monitorPeak;
 string[] MonitorNames(){return new[]{Bi("До роутера","Router"),"Загрузка","Отдача",now.Wifi?"Сигнал Wi-Fi":"Линия Ethernet"};}
 string[] MonitorUnits(){return new[]{Locale.Ms,Locale.Mbps,Locale.Mbps,now.Wifi?"%":Locale.Mbps};}
 double MonitorValue(Sample x,int i){
  return i==0?(x.Probe?x.Ping:double.NaN):i==1?x.Down:i==2?x.Up:now.Wifi?x.Signal:(x.Link>0?x.Link:double.NaN);
 }
 string MonitorAccent(int i){
  return HasFreshSample&&(i==0&&now.Probe&&MeasurementTiming.IsSlow(now.Ping,widgetOptions.AlertThreshold)||i==3&&now.Wifi&&now.Signal<45)?amber:purple;
 }
 void ChooseMetric(int index){
  SelectPlot(index+1);tiles[index].Focus();
 }
 bool RefreshOverview(){
  if(page!=0||now==null||monitorNetwork!=now.Id||monitorWifi!=now.Wifi||monitorMode!=mode||monitorMinutes!=minutes||
   body==null||currentPlot==null||view==null||view.Content!=body||tiles.Count!=4)return false;
  UpdateMonitorDiagnosis();
  UpdateOverviewData();
  return true;
 }
 void UpdateOverviewData(){
  var names=MonitorNames();var units=MonitorUnits();
  monitorData=history.Where(x=>x.Id==now.Id&&(now.At-x.At).TotalSeconds>=0&&(now.At-x.At).TotalSeconds<=minutes*60+2).ToList();
  for(int j=0;j<4;j++){
   bool fresh=HasFreshSample;var value=fresh?F(MonitorValue(now,j)):"—";
   if(fresh&&j==0&&double.IsNaN(MonitorValue(now,j)))value=now.Probe?Bi("Нет ответа","Timeout"):Bi("Нет данных","No data");
   SetText(monitorNumbers[j],value);SetVisible(monitorUnits[j],fresh&&!double.IsNaN(MonitorValue(now,j)));
   bool selected=mode==j+1;
   SetColor(monitorNames[j],B(selected?MonitorAccent(j):sub));
   var borderColor=B(tiles[j].IsKeyboardFocused?fg:selected?MonitorAccent(j):edge);if(!ReferenceEquals(monitorCells[j].BorderBrush,borderColor))monitorCells[j].BorderBrush=borderColor;
   var thickness=tiles[j].IsKeyboardFocused?new Thickness(1):selected?new Thickness(0,0,0,2):new Thickness(0);if(monitorCells[j].BorderThickness!=thickness)monitorCells[j].BorderThickness=thickness;
   var accessible=L(names[j])+" "+value+" "+units[j]+(selected?", "+L("Выбрано"):"");
   if(System.Windows.Automation.AutomationProperties.GetName(tiles[j])!=accessible)System.Windows.Automation.AutomationProperties.SetName(tiles[j],accessible);
  }
  int index=mode==0?1:mode-1;
  Func<Sample,double> get=x=>MonitorValue(x,index);
  bool low=mode==4&&now.Wifi;
  var valid=monitorData.Where(x=>!double.IsNaN(get(x))).ToList();
  monitorPeak=null;double sum=0;
  foreach(var point in valid){sum+=get(point);if(monitorPeak==null||(low?get(point)<get(monitorPeak):get(point)>get(monitorPeak)))monitorPeak=point;}
  SetEnabled(monitorFind,monitorPeak!=null);
  var quality=LinkQuality.Measure(monitorData);
  SetText(monitorSummary,!HasFreshSample?Bi("Нет свежих замеров","No recent readings"):mode==1?L("Джиттер")+" "+F(quality.Jitter)+(double.IsNaN(quality.Jitter)?"":" "+Locale.Ms)+
   "  ·  "+Bi("Потери","Loss")+" "+F(quality.MissedPercent)+(quality.Attempts==0?"":"%"):
   L(low?"Минимум":"Максимум")+" "+(monitorPeak==null?"—":F(get(monitorPeak))+" "+units[index])+
   "  ·  "+L("В среднем")+" "+(monitorPeak==null?"—":F(sum/valid.Count)+" "+units[index]));
  monitorSummary.ToolTip=mode==1?Bi("Без ответа: ","Unanswered: ")+(quality.Attempts==0?"—":quality.Missed+"/"+quality.Attempts)+". "+L("Роутер может фильтровать пинг."):L("Замеров")+": "+valid.Count;
  currentPlot.ReplaceSeries(monitorData.Select(get).ToArray(),monitorData.Select(z=>mode==0?z.Up:double.NaN).ToArray(),
    monitorData.Select(z=>z.At).ToArray(),MonitorAccent(index));
  var incident=ConnectionIncident.Find(incidentPoints).FirstOrDefault();
  SetLabel(monitorIncident,incident==null?Bi("История ›","History ›"):Bi("Последний сбой · ","Last disruption · ")+incident.Start.ToString("HH:mm"));
  UpdateMonitorPoint();
 }
 void UpdateMonitorPoint(){
  if(now==null||currentPlot==null)return;
  var selected=currentPlot.SelectedTime;
  var point=selected.HasValue&&monitorData!=null?monitorData.FirstOrDefault(x=>x.At==selected.Value):null;
  if(point==null)point=now;
  int index=mode==0?1:mode-1;double value=MonitorValue(point,index);
  bool historical=selected.HasValue&&(point.At!=now.At||!HasFreshSample);bool usable=historical||HasFreshSample;
  SetText(monitorPrimary,!usable?"—":index==0&&double.IsNaN(value)?(point.Probe?Bi("Нет ответа","Timeout"):Bi("Нет данных","No data")):F(value));
  SetVisible(monitorUnit,usable&&!double.IsNaN(value));
  var stamp=point.At.ToString(point.At.Date==now.At.Date?"HH:mm:ss":"dd.MM HH:mm:ss");
  SetText(monitorCaption,(historical?Bi("История · ","History · "):usable?Bi("Сейчас · ","Live · "):paused?Bi("Пауза · ","Paused · "):Bi("Последний замер · ","Last reading · "))+stamp);
  SetColor(monitorCaption,B(historical?amber:sub));SetVisible(monitorReturn,historical);
  SetText(monitorReadout,mode==0&&usable?"↑ "+F(point.Up)+" "+Locale.Mbps:"");SetVisible(monitorReadout,mode==0&&usable);
 }
 void AdaptOverviewHeight(double available){
  if(page!=0||currentPlot==null||available<=0)return;
  double hero=available>=380?44:36;
  if(monitorPrimary!=null&&monitorPrimary.FontSize!=hero)monitorPrimary.FontSize=hero;
  double h=Math.Max(96,Math.Min(260,available-(hero>36?218:205)));
  if(Math.Abs(currentPlot.Height-h)>1)currentPlot.Height=h;
 }
 void Overview(){
  monitorNetwork=now.Id;monitorWifi=now.Wifi;monitorMode=mode;monitorMinutes=minutes;
  var names=MonitorNames();var units=MonitorUnits();
  tiles.Clear();
  var metrics=new UniformGrid{Columns=4,Margin=M(5,0)};
  for(int j=0;j<4;j++){
   int i=j;bool active=mode==i+1;
   var title=T((i==1?"↓  ":i==2?"↑  ":"")+L(names[i]),12,active?MonitorAccent(i):sub,true);
   monitorNames[i]=title;
   var liveCounter=T("",15,fg,true);monitorNumbers[i]=liveCounter;
   if(i==1)liveDown=liveCounter;if(i==2)liveUp=liveCounter;
   monitorUnits[i]=T(" "+units[i],11,sub);
   var number=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left,Height=20,Child=Line(liveCounter,monitorUnits[i])};
   // The active number is shown in the hero only. Retain the data-binding
   // element so all four metrics are still up to date and accessible.
   number.Visibility=active?Visibility.Hidden:Visibility.Visible;
   var shell=new Border{Child=active?(UIElement)title:Stack(title,number),Padding=new Thickness(8,3,7,3),BorderThickness=active?new Thickness(0,0,0,2):new Thickness(0),
    Background=active?(UseGlass?Refract(true):B(tint)):Brushes.Transparent,CornerRadius=new CornerRadius(9)};
   monitorCells[i]=shell;
   var button=QuietBtn("",()=>ChooseMetric(i),L("Открыть график · ")+L(names[i]),true);
   button.Tag="metric-"+i;button.Content=shell;button.Padding=new Thickness(0);button.Margin=new Thickness(1,0,1,0);button.FocusVisualStyle=null;
   button.IsKeyboardFocusedChanged+=delegate{shell.BorderBrush=B(button.IsKeyboardFocused?fg:mode==i+1?MonitorAccent(i):edge);shell.BorderThickness=button.IsKeyboardFocused?new Thickness(1):mode==i+1?new Thickness(0,0,0,2):new Thickness(0);};
   button.PreviewKeyDown+=(sender,e)=>{
    if(e.Key!=Key.Left&&e.Key!=Key.Right)return;
    e.Handled=true;ChooseMetric((i+(e.Key==Key.Right?1:3))%4);
   };
   tiles.Add(button);metrics.Children.Add(button);
  }
  int index=mode==0?1:mode-1;
  var unit=units[index];
  monitorReadout=T("",12,sub);monitorReadout.FontFamily=FontFamily;
  monitorPrimary=T("",36,fg,true);
  monitorUnit=T(" "+unit,14,sub);var primary=Line(monitorPrimary,monitorUnit);
  var graph=new Plot(new double[0],new double[0],MonitorAccent(index),blue,sub,edge){
   Height=120,Times=new DateTime[0],UseSpectrum=false,PingMode=mode==1,StickyMarker=true,HistoryInk=amber,Unit=mode==0?null:unit};
  currentPlot=graph;if(view!=null)AdaptOverviewHeight(view.ActualHeight);
  graph.MarkerChanged=i=>{if(ReferenceEquals(graph,currentPlot))UpdateMonitorPoint();};
  graph.ToolTip=Bi("Нажми на график, чтобы выбрать прошлый замер. Escape вернёт текущий.","Click the chart to select a past reading. Escape returns to live.");
  bool low=mode==4&&now.Wifi;
  monitorFind=new MenuItem{Header=L(low?"К минимуму":"К пику")};
  monitorFind.Click+=delegate{
   if(monitorPeak==null)return;
   currentPlot.RestoreMarker(monitorPeak.At);currentPlot.Focus();currentPlot.InvalidateVisual();
  };
  var period=QuietBtn(minutes+" "+L("мин")+"  ▾",()=>{},Bi("Период графика","Chart period"));period.Tag="overview-period";System.Windows.Automation.AutomationProperties.SetName(period,Bi("Период графика · ","Chart period · ")+minutes+" "+L("мин"));
  period.Click+=delegate{
   var menu=new ContextMenu();
   foreach(int length in new[]{1,5,15}){int span=length;var item=new MenuItem{Header=span+" "+L("мин"),IsCheckable=true,IsChecked=minutes==span};
    item.Click+=delegate{minutes=span;Draw();TracePlot(currentPlot);};menu.Items.Add(item);}
   menu.PlacementTarget=period;menu.IsOpen=true;
  };
  var options=QuietBtn("•••",()=>{},Bi("Действия графика","Chart actions"));options.Tag="overview-chart-actions";
  System.Windows.Automation.AutomationProperties.SetName(options,Bi("Действия графика","Chart actions"));
  var chartMenu=new ContextMenu();
  Action<string,Action> add=(label,action)=>{var item=new MenuItem{Header=label};item.Click+=delegate{action();};chartMenu.Items.Add(item);};
  chartMenu.Items.Add(monitorFind);add(L("История"),()=>OpenHistory(0));
  add(L("Загрузка и отдача на одном графике"),()=>SelectPlot(0));add(L("Детали сети"),Info);
  options.Click+=delegate{chartMenu.PlacementTarget=options;chartMenu.IsOpen=true;};
  monitorReturn=QuietBtn(Bi("Вернуться к текущему","Return to live"),()=>{currentPlot.RestoreMarker(null);currentPlot.Focus();},Bi("Сбросить выбранный замер","Clear selected reading"));
  monitorReturn.Tag="overview-return-live";monitorReturn.Padding=new Thickness(5,4,5,4);monitorReturn.Visibility=Visibility.Collapsed;
  var chartActions=Line(monitorReturn,period,options);
  monitorCaption=T("",12,sub);monitorCaption.Margin=M(2,0);
  monitorSummary=T("",12,sub);monitorSummary.Margin=M(2,0);
  var primaryName=T(mode==0?Bi("Трафик","Traffic"):L(names[index]),13,sub,true);
  primaryName.Margin=M(0,0);
  var details=new Viewbox{StretchDirection=StretchDirection.DownOnly,Stretch=Stretch.Uniform,Child=Stack(monitorCaption,monitorReadout),HorizontalAlignment=HorizontalAlignment.Right};
  var valueLine=Between(Stack(primaryName,primary),Stack(chartActions,details));valueLine.Margin=M(3,0);
  monitorIncident=QuietBtn("",()=>{
   var incident=ConnectionIncident.Find(incidentPoints).FirstOrDefault();
   OpenHistory(0);if(incident!=null)OpenIncident(incident);
  },Bi("История измерений","Measurement history"));monitorIncident.Tag="overview-history";
  monitorIncident.Margin=new Thickness(0);monitorIncident.Padding=new Thickness(7,3,7,3);
  var footer=Between(monitorSummary,monitorIncident);footer.Margin=M(3,0);
  var layout=Stack(DiagnosisPanel(),valueLine,graph,Rule(0,1),metrics,footer);
  var surface=Lens(layout);
  body.Children.Add(surface);
  UpdateOverviewData();
 }
 Grid Pair(string name,string value){var g=Between(T(name,13,sub),T(value,13,fg,true));g.Margin=M(7,7);return g;}
 void Journal(){
  var p=Stack(T("События сеанса",18,fg,true));
  foreach(var item in log){var g=Columns(new[]{1.0,2.4,2.8},T(item.Item1.ToString("HH:mm:ss"),13,sub),T(item.Item2,14,fg,true),T(item.Item3,13,sub));g.Margin=M(13,7);p.Children.Add(g);}
  if(log.Count==0)p.Children.Add(T("Событий пока нет.",14,sub));body.Children.Add(PanelBox(p));
 }
}
}
