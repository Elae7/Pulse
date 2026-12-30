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
[assembly:AssemblyVersion("2.12.0.0")]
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
 readonly string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PulseDesktop","options.txt");
 [STAThread] public static int Main(string[] args){
  if(args.Length>0&&args[0]=="--capture-worker")return CaptureSession.Worker(args);
  // This small dashboard only animates one marker. Avoid a persistent GPU surface.
  RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
  if(args.Length==1&&args[0]=="--flow-check"){try{return FlowRow.Read().Count>0?0:8;}catch{return 9;}}
  var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
  var window=new MainWindow();
  if(args.Length==1&&args[0]=="--self-test")return window.SelfTest();
  if(args.Length==2&&args[0]=="--preview")return window.Preview(args[1]);
  if(args.Length==2&&args[0]=="--check")return window.Check(args[1]);
  using(var gate=new System.Threading.Mutex(false,"Local\\PulseDesktop2")){
   bool acquired;try{acquired=gate.WaitOne(0);}catch(System.Threading.AbandonedMutexException){acquired=true;}
   if(!acquired){MessageBox.Show("Pinglo уже запущен. Нажмите правой кнопкой на значок у часов и выберите «Открыть Pinglo».","Pinglo");return 0;}
   try{app.Run(window);}finally{gate.ReleaseMutex();}
  }return 0;
 }
 MainWindow(){
  SetupSignal();
  Title="Pinglo   ·   Монитор сети";FontFamily=new FontFamily("Segoe UI");FontSize=14;
  Width=Math.Min(960,SystemParameters.WorkArea.Width*.94);Height=Math.Min(594,SystemParameters.WorkArea.Height*.94);MinWidth=720;MinHeight=510;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;UseLayoutRounding=true;
  TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
  try{
   foreach(string line in File.ReadAllLines(config)){
    int n=line.IndexOf('=');if(n<1)continue;
    string key=line.Substring(0,n),value=line.Substring(n+1);
    if(key=="sonar")sonar=value=="1";
    else if(key=="csv")exportAnomalies=value=="1";
    else if(key=="light")light=value=="1";
    else if(key=="winter")winter=value=="1";
    else if(key=="notify")notify=value=="1";
    else if(!widgetOptions.Read(key,value))labels[key]=value;
   }
  }catch{}
  timer.Tick+=delegate{SampleNow();};
  Loaded+=delegate{SetUp();timer.Start();SampleNow();};
  Closed+=delegate{timer.Stop();EndCanary("Выход");NetworkChangeCleanup();};
  PreviewKeyDown+=(o,e)=>{if(e.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control&&!e.IsRepeat){e.Handled=true;Commands();return;}if(e.Key==Key.Space&&!e.IsRepeat&&!(e.OriginalSource is TextBox)&&!(e.OriginalSource is Button)&&!(e.OriginalSource is Plot)){TogglePause();e.Handled=true;return;}if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.F){page=1;Draw();if(box!=null){box.Focus();box.SelectAll();}e.Handled=true;}};
  Draw();
 }
 bool previewOnly;
 void Persist(){
  if(previewOnly)return;
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(config));
   var options=new[]{"sonar="+(sonar?"1":"0"),"csv="+(exportAnomalies?"1":"0"),"winter="+(winter?"1":"0"),"light="+(light?"1":"0"),"notify="+(notify?"1":"0")};
   File.WriteAllLines(config,options.Concat(widgetOptions.Save()).Concat(labels.Select(x=>x.Key+"="+x.Value)),Encoding.UTF8);
  }
  catch{MessageBox.Show(this,"Изменения доступны только в текущем сеансе.");}
 }
 void Note(string label,string info){log.Insert(0,Tuple.Create(DateTime.Now,label,info));if(log.Count>250)log.RemoveAt(log.Count-1);}
 async void SampleNow(){
  if(running||paused)return;
  running=true;Sample s=null;
  try{s=await Task.Run(()=>Network.Read(preferred));message="Windows не нашла подходящее подключение. Проверь Wi-Fi или кабель.";}
  catch(Exception){message="Windows не вернула данные адаптера. Повторю автоматически.";}
  running=false;if(paused)return;
  SecurityMonitor(s);WatchPrivacy(s);
  RememberIncidentPoint(s);
  if(s==null){
   if(now!=null){Note("Связь потеряна","Нет данных сетевого адаптера");Alert("Нет активного сетевого подключения.");CountWeek(null,true);}
   now=null;missing=true;
  }else{
   if(now==null||s.Id!=now.Id){
    baseline=null;history.Clear();mapPage=0;slow=loss=0;dnsResult="Ещё не проверяли";firstSeen.Clear();initialCache=null;if(missing)Alert("Сетевое подключение восстановлено.");Note(missing?"Подключение восстановлено":"Сеть подключена",s.Wifi?"Wi-Fi":"Ethernet");missing=false;
   }else{
    if((s.At-now.At).TotalSeconds>15){history.Clear();slow=loss=0;}else s.Rates(now);
    if(s.Ping>100&&!(now.Ping>100))Note("Высокая задержка",F(s.Ping)+" мс до шлюза");
    if(now.Ping>100&&s.Ping<=100)Note("Задержка снизилась",F(s.Ping)+" мс до шлюза");
    if(s.Probe&&double.IsNaN(s.Ping)!=double.IsNaN(now.Ping))Note(double.IsNaN(s.Ping)?"Нет ответа от шлюза":"Шлюз снова отвечает","ICMP");
    if(s.Signal<45&&now.Signal>=45)Note("Сигнал ослаб",F(s.Signal)+" %");
    foreach(var p in s.Devices.Where(p=>!now.Devices.Any(q=>q.Mac==p.Mac&&q.Ip==p.Ip)))Note("Новая запись",p.Ip+"   "+p.Mac);
   }
   TrackCache(s);
   if(Neighbours(s).Any(d=>IsFresh(d)&&firstSeen[d.Mac]==s.At)){Chirp();Anomaly("Новая запись LAN","Кэш Windows обновлён",false);}
   CountWeek(s,false);now=s;history.Add(s.Measurement());if(history.Count>480)history.RemoveAt(0);
  }
  if(notify&&tray!=null){var warning=SampleWarning(s,DateTime.Now);if(warning!=null)Alert(warning);}
  RefreshTray();if(!IsVisible)return;
  if(page==5&&(labTab==2||labTab==3)&&lastDrawnNetwork==(now==null?null:now.Id))return;

  if(now==null||box==null||!box.IsKeyboardFocusWithin)Draw();
  else UpdateRows();
 }
 static readonly Dictionary<string,Brush> paletteCache=new Dictionary<string,Brush>();
 static Brush B(string code){
  Brush found;if(paletteCache.TryGetValue(code,out found))return found;
  var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(code));b.Freeze();
  if(paletteCache.Count<128)paletteCache[code]=b;
  return b;
 }
 static string F(double v){return double.IsNaN(v)?"—":v.ToString("0.##");}
 static Thickness M(double top=0,double bottom=0){return new Thickness(0,top,0,bottom);}
 TextBlock T(string s,double size=14,string color=null,bool bold=false){
  return new TextBlock{Text=s,Foreground=B(color??fg),FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 }
 StackPanel Stack(params UIElement[] elements){var p=new StackPanel();foreach(var el in elements)p.Children.Add(el);return p;}
 StackPanel Line(params UIElement[] elements){var p=Stack(elements);p.Orientation=Orientation.Horizontal;p.VerticalAlignment=VerticalAlignment.Center;return p;}
 Grid Columns(double[] widths,params UIElement[] elements){
  var g=new Grid();foreach(double w in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w<0?GridLength.Auto:new GridLength(w==0?1:w,GridUnitType.Star)});
  for(int j=0;j<elements.Length;j++){Grid.SetColumn(elements[j],j);g.Children.Add(elements[j]);}return g;
 }
 Grid Between(UIElement a,UIElement b){return Columns(new double[]{1,-1},a,b);}
 Border PanelBox(UIElement el,int pad=13){return new Border{Child=el,Padding=new Thickness(pad),BorderThickness=new Thickness(1),BorderBrush=B(edge),CornerRadius=new CornerRadius(19),Background=B(card)};}
 Button Btn(string label,Action act,bool active=false,string hint=null,bool stretch=false){
  var b=new Button{Content=label,Background=B(active?tint:card),Foreground=B(active?purple:fg),FontSize=13,FontWeight=FontWeights.SemiBold,Padding=new Thickness(11,8,11,8),Margin=new Thickness(5,0,0,0),Cursor=Cursors.Hand};
  var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(16));border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Button.PaddingProperty));
  var child=new FrameworkElementFactory(typeof(ContentPresenter));child.SetValue(HorizontalAlignmentProperty,stretch?HorizontalAlignment.Stretch:HorizontalAlignment.Center);border.AppendChild(child);
  b.Template=new ControlTemplate(typeof(Button)){VisualTree=border};
  b.MouseEnter+=delegate{b.Background=B(tint);b.Foreground=B(purple);};b.MouseLeave+=delegate{b.Background=B(active?tint:card);b.Foreground=B(active?purple:fg);};
  if(hint!=null){b.ToolTip=hint;ToolTipService.SetInitialShowDelay(b,300);}
  AnimateButton(b);b.Click+=delegate{act();};return b;
 }
 void Navigate(int n){revealNetwork=false;page=n;Draw();view.ScrollToTop();}
 Plot currentPlot;
 string lastDrawnNetwork;
 void Draw(){
  var focusedPlot=Keyboard.FocusedElement as Plot;
  var focusedCard=Keyboard.FocusedElement as Button;
  var tile=focusedCard==null?null:focusedCard.Tag as string;
  DateTime? incidentCardTime=focusedCard==null?null:focusedCard.Tag as DateTime?;
  bool restoreMarker=focusedPlot!=null&&focusedPlot==currentPlot&&now!=null&&lastDrawnNetwork==now.Id;
  bool restoreIncidentFocus=focusedPlot!=null&&focusedPlot==incidentPlot;
  if(page!=5||labTab!=0){selectedIncident=null;incidentPlot=null;}
  lastDrawnNetwork=now==null?null:now.Id;
  Palette();
  Background=new LinearGradientBrush(((SolidColorBrush)B(light?"#E8F1FF":winter?"#112645":"#1A2140")).Color,((SolidColorBrush)B(bg)).Color,65);double scroll=view==null?0:view.VerticalOffset;
  var root=new DockPanel{Margin=new Thickness(17,12,17,12)};
  root.Children.Add(Header());
  body=new StackPanel{Margin=new Thickness(0,0,5,0)};box=null;
  view=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  root.Children.Add(view);Content=root;
  body.Children.Add(Heading());
  if(page==0){var bar=ModeBar(false);bar.Margin=M(0,6);body.Children.Add(bar);}
  if(now!=null&&page==0)Overview();
  if(page==5)Lab(incidentCardTime);else if(page==4)Week();else if(page==2||page==6||page==7)ConsoleView();else if(now!=null&&page==3)Map();else if(now!=null&&page==1)Inventory();
  else if(page==0&&now==null)body.Children.Add(Line(Btn("Контроль",MonitorPage),Btn("Виджет",ToggleMini)));
  else if(page==0&&now!=null)body.Children.Add(Between(Line(Btn("Устройства",()=>Navigate(1)),Btn("Контроль",MonitorPage)),Line(Btn("Виджет",ToggleMini),Btn("Проверить связь",Tools))));
  if(page==0&&now!=null&&tile!=null&&tile.StartsWith("metric-"))foreach(var item in tiles)if(tile.Equals(item.Tag))item.Focus();
  if(restoreMarker&&page==0&&currentPlot!=null){
   currentPlot.RestoreMarker(focusedPlot.SelectedTime);
   currentPlot.Focus();
  }
  if(restoreIncidentFocus&&incidentPlot!=null)incidentPlot.Focus();
  view.ScrollToVerticalOffset(scroll);
 }

 readonly List<Button> tiles=new List<Button>();
 void ChooseMetric(int index){
  mode=index+1;Draw();tiles[index].Focus();
  if(SystemParameters.ClientAreaAnimation)
   currentPlot.BeginAnimation(OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(.35,1,TimeSpan.FromMilliseconds(190)));
 }
 void Overview(){
  var data=history.Where(x=>x.Id==now.Id&&(now.At-x.At).TotalSeconds<=minutes*60+2).ToList();
  string[] names={"Пинг","Загрузка","Отдача",now.Wifi?"Сигнал Wi-Fi":"Линия Ethernet"};
  string[] units={"мс","Мбит/с","Мбит/с",now.Wifi?"%":"Мбит/с"};
  string[] colors={now.Ping>=100?amber:purple,light?"#006DA4":"#58DDFD",blue,now.Wifi&&now.Signal<45?amber:green};
  Func<Sample,double>[] values={x=>x.Ping,x=>x.Down,x=>x.Up,x=>now.Wifi?x.Signal:(x.Link>0?x.Link:double.NaN)};
  tiles.Clear();
  var metrics=new UniformGrid{Columns=4,Margin=new Thickness(-5,2,-5,8)};
  for(int j=0;j<4;j++){
   int i=j;bool active=mode==i+1;
   var accent=colors[i];
   var value=F(values[i](now));
   var title=Between(T(names[i],14,active?fg:sub,true),T(active?"●":"↗",14,accent,true));
   var liveCounter=T(value,29,fg,true);if(i==1)liveDown=liveCounter;if(i==2)liveUp=liveCounter;
   var number=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left,Height=38,Child=Line(liveCounter,T("  "+units[i],12,sub))};
   number.Margin=M(1,5);
   var spark=new Plot(data.Skip(Math.Max(0,data.Count-32)).Select(values[i]).ToArray(),null,accent,blue,sub,edge){Height=22};
   var shell=Frost(PanelBox(Stack(title,number,spark),11),accent);

   var glow=new RadialGradientBrush(Color.FromArgb((byte)(light?36:48),135,193,255),Colors.Transparent){RadiusX=.72,RadiusY=1.1};
   var highlight=new Border{Background=glow,CornerRadius=new CornerRadius(18),IsHitTestVisible=false,Opacity=0};
   ((Grid)shell.Child).Children.Insert(1,highlight);
   var button=Btn("",()=>ChooseMetric(i),false,"Открыть график · "+names[i],true);
   button.Tag="metric-"+i;button.Content=shell;button.Padding=new Thickness(0);button.Margin=new Thickness(5,0,5,0);
   button.FocusVisualStyle=null;
   System.Windows.Automation.AutomationProperties.SetName(button,names[i]+" "+value+" "+units[i]+(active?", выбрано":""));
   Action paint=()=>{
    bool hot=button.IsKeyboardFocused||button.IsMouseOver;
    shell.BorderBrush=B(hot?fg:active?accent:edge);
    shell.Background=B(hot||active?tint:card);
    button.Background=Brushes.Transparent;
   };
   if(SystemParameters.ClientAreaAnimation){
    button.MouseMove+=(sender,e)=>{
     var point=e.GetPosition(button);
     glow.Center=glow.GradientOrigin=new Point(point.X/Math.Max(1,button.ActualWidth),point.Y/Math.Max(1,button.ActualHeight));
     highlight.Opacity=1;
    };
    button.MouseLeave+=delegate{highlight.Opacity=0;};
   }
   paint();button.MouseEnter+=delegate{paint();};button.MouseLeave+=delegate{paint();};
   button.IsKeyboardFocusedChanged+=delegate{paint();};
   button.PreviewKeyDown+=(sender,e)=>{
    if(e.Key!=Key.Left&&e.Key!=Key.Right)return;
    e.Handled=true;ChooseMetric((i+(e.Key==Key.Right?1:3))%4);
   };
   tiles.Add(button);metrics.Children.Add(button);
  }
  body.Children.Add(metrics);
  int index=mode==0?1:mode-1;
  var get=values[index];var unit=units[index];var color=colors[index];
  var range=Line();foreach(int n in new[]{1,5,15}){int k=n;range.Children.Add(Btn(k+" мин",()=>{minutes=k;Draw();},k==minutes));}
  var readout=T("",12,sub);
  var graph=new Plot(data.Select(get).ToArray(),data.Select(z=>mode==0?z.Up:double.NaN).ToArray(),color,blue,sub,edge){
   Height=111,Times=data.Select(z=>z.At).ToArray(),PingMode=mode==1,Readout=readout,Unit=mode==0?null:unit};
  currentPlot=graph;
  var legend=mode==0?Line(T("↓ Загрузка   ",12,color),T("↑ Отдача · Мбит/с",12,blue)):Line(T("●  "+names[index],13,color,true));
  var info=Between(legend,readout);info.Margin=M(8,10);
  var tabs=Line(Btn("Трафик ↕",()=>SelectPlot(0),mode==0,"Загрузка и отдача вместе"));

  var chart=PanelBox(Stack(Between(tabs,range),info,graph));chart.Margin=new Thickness(0,0,14,0);
  var valid=data.Where(x=>!double.IsNaN(get(x))).OrderBy(get).ToList();
  bool low=mode==4&&now.Wifi;
  var peak=low?valid.FirstOrDefault():valid.LastOrDefault();
  var find=Btn(low?"К минимуму":"К пику",()=>{
   if(peak==null)return;
   currentPlot.RestoreMarker(peak.At);currentPlot.Focus();currentPlot.InvalidateVisual();
  },true,"Показать на графике");find.IsEnabled=peak!=null;
  var hint=Hint(data);
  var label=T(hint,18,hint=="Связь стабильна"?green:fg,true);
  label.TextWrapping=TextWrapping.Wrap;label.Margin=M(0,3);
  string[] tips={"Чем меньше задержка, тем быстрее отвечает роутер.","Сколько данных получает ПК.","Сколько данных отправляет ПК.",now.Wifi?"Чем выше процент, тем сильнее сигнал.":"Скорость соединения по кабелю."};
  legend.ToolTip=tips[index];
  var controls=Between(find,Btn("Детали",Info));controls.Margin=M(5);
  var diag=PanelBox(Stack(label,T((mode==0?"Загрузка":names[index])+"   ·   "+minutes+" мин",13,color,true),
   Pair(low?"Минимум":"Максимум",peak==null?"—":F(get(peak))+" "+unit),
   Pair("В среднем",peak==null?"—":F(valid.Average(get))+" "+unit),
   mode==1?Pair("Без ответа",!now.Probe?"—":(data.Count-valid.Count)+" из "+data.Count):Pair("Замеров",valid.Count.ToString()),
   controls));
  Frost(diag,color);var g=Columns(new[]{1.85,1},chart,diag);g.Margin=M(0,6);body.Children.Add(g);
 }
 string Hint(List<Sample> data){
  if(!now.Probe)return "Шлюз вне частной сети";
  if(double.IsNaN(now.Ping))return "Шлюз не ответил на ping";
  if(now.Wifi&&now.Signal<45)return "Слабый сигнал Wi-Fi";
  if(data.Count<3)return "Собираю замеры…";
  if(data.Count(z=>double.IsNaN(z.Ping))>0)return "Были пропуски ответов";
  if(data.Any(z=>z.Ping>=100))return "Был скачок пинга";
  return "Связь стабильна";
 }
 Grid Pair(string name,string value){var g=Between(T(name,13,sub),T(value,13,fg,true));g.Margin=M(7,7);return g;}
 void Journal(){
  var p=Stack(Between(T("События сеанса",18,fg,true),Btn("За неделю",()=>Navigate(4))));
  foreach(var item in log){var g=Columns(new[]{1.0,2.4,2.8},T(item.Item1.ToString("HH:mm:ss"),13,sub),T(item.Item2,14,fg,true),T(item.Item3,13,sub));g.Margin=M(13,7);p.Children.Add(g);}
  if(log.Count==0)p.Children.Add(T("Событий пока нет.",14,sub));body.Children.Add(PanelBox(p));
 }
}
}
