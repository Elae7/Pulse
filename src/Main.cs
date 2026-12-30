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
[assembly:AssemblyVersion("2.6.3.0")]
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
  // This small dashboard only animates one marker. Avoid a persistent GPU surface.
  RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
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
    if(key=="light")light=value=="1";
    else if(key=="winter")winter=value=="1";
    else if(key=="notify")notify=value=="1";
    else if(!widgetOptions.Read(key,value))labels[key]=value;
   }
  }catch{}
  timer.Tick+=delegate{SampleNow();};
  Loaded+=delegate{SetUp();timer.Start();SampleNow();};
  Closed+=delegate{timer.Stop();};
  PreviewKeyDown+=(o,e)=>{if(e.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control&&!e.IsRepeat){e.Handled=true;Commands();return;}if(e.Key==Key.Space&&!e.IsRepeat&&!(e.OriginalSource is TextBox)&&!(e.OriginalSource is Button)&&!(e.OriginalSource is Plot)){TogglePause();e.Handled=true;return;}if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.F){page=1;Draw();if(box!=null){box.Focus();box.SelectAll();}e.Handled=true;}};
  Draw();
 }
 void Persist(){
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(config));
   var options=new[]{"winter="+(winter?"1":"0"),"light="+(light?"1":"0"),"notify="+(notify?"1":"0")};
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
  RememberIncidentPoint(s);
  if(s==null){
   if(now!=null){Note("Связь потеряна","Нет данных сетевого адаптера");Alert("Нет активного сетевого подключения.");CountWeek(null,true);}
   now=null;missing=true;
  }else{
   if(now==null||s.Id!=now.Id){
    baseline=null;history.Clear();mapPage=0;slow=loss=0;dnsResult="Ещё не проверяли";firstSeen.Clear();if(missing)Alert("Сетевое подключение восстановлено.");if(now!=null)log.Clear();Note(missing?"Подключение восстановлено":"Сеть подключена",s.Wifi?"Wi-Fi":"Ethernet");missing=false;
   }else{
    if((s.At-now.At).TotalSeconds>15){history.Clear();slow=loss=0;}else s.Rates(now);
    if(s.Ping>100&&!(now.Ping>100))Note("Высокая задержка",F(s.Ping)+" мс до шлюза");
    if(now.Ping>100&&s.Ping<=100)Note("Задержка снизилась",F(s.Ping)+" мс до шлюза");
    if(s.Probe&&double.IsNaN(s.Ping)!=double.IsNaN(now.Ping))Note(double.IsNaN(s.Ping)?"Нет ответа от шлюза":"Шлюз снова отвечает","ICMP");
    if(s.Signal<45&&now.Signal>=45)Note("Сигнал ослаб",F(s.Signal)+" %");
    foreach(var p in s.Devices.Where(p=>!now.Devices.Any(q=>q.Mac==p.Mac&&q.Ip==p.Ip)))Note("Новая запись",p.Ip+"   "+p.Mac);
   }
   foreach(var dev in s.Devices)if(!firstSeen.ContainsKey(dev.Mac))firstSeen[dev.Mac]=s.At;
   CountWeek(s,false);now=s;history.Add(s);if(history.Count>480)history.RemoveAt(0);
  }
  if(notify&&tray!=null){var warning=SampleWarning(s,DateTime.Now);if(warning!=null)Alert(warning);}
  RefreshTray();if(!IsVisible)return;
  if(page==5&&labTab>=2&&lastDrawnNetwork==(now==null?null:now.Id))return;

  if(now==null||box==null||!box.IsKeyboardFocusWithin)Draw();
  else UpdateRows();
 }
 static Brush B(string code){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(code));b.Freeze();return b;}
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
 Border PanelBox(UIElement el,int pad=13){return new Border{Child=el,Padding=new Thickness(pad),BorderThickness=new Thickness(1),BorderBrush=B(edge),CornerRadius=new CornerRadius(14),Background=B(card)};}
 Button Btn(string label,Action act,bool active=false,string hint=null,bool stretch=false){
  var b=new Button{Content=label,Background=B(active?tint:card),Foreground=B(active?purple:fg),FontSize=13,FontWeight=FontWeights.SemiBold,Padding=new Thickness(11,8,11,8),Margin=new Thickness(5,0,0,0),Cursor=Cursors.Hand};
  var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Button.PaddingProperty));
  var child=new FrameworkElementFactory(typeof(ContentPresenter));child.SetValue(HorizontalAlignmentProperty,stretch?HorizontalAlignment.Stretch:HorizontalAlignment.Center);border.AppendChild(child);
  b.Template=new ControlTemplate(typeof(Button)){VisualTree=border};
  b.MouseEnter+=delegate{b.Background=B(tint);b.Foreground=B(purple);};b.MouseLeave+=delegate{b.Background=B(active?tint:card);b.Foreground=B(active?purple:fg);};
  if(hint!=null)b.ToolTip=hint;
  AnimateButton(b);b.Click+=delegate{act();};return b;
 }
 void Navigate(int n){revealNetwork=false;page=n;Draw();view.ScrollToTop();}
 Plot currentPlot;
 string lastDrawnNetwork;
 void Draw(){
  var focusedPlot=Keyboard.FocusedElement as Plot;
  var focusedCard=Keyboard.FocusedElement as Button;
  DateTime? incidentCardTime=focusedCard==null?null:focusedCard.Tag as DateTime?;
  bool restoreMarker=focusedPlot!=null&&focusedPlot==currentPlot&&now!=null&&lastDrawnNetwork==now.Id;
  bool restoreIncidentFocus=focusedPlot!=null&&focusedPlot==incidentPlot;
  if(page!=5||labTab!=0){selectedIncident=null;incidentPlot=null;}
  lastDrawnNetwork=now==null?null:now.Id;
  Palette();
  Background=B(bg);double scroll=view==null?0:view.VerticalOffset;
  var root=new DockPanel{Margin=new Thickness(17,12,17,12)};
  root.Children.Add(Header());
  body=new StackPanel{Margin=new Thickness(0,0,5,0)};box=null;
  view=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  root.Children.Add(view);Content=root;
  body.Children.Add(Heading());
  if(now!=null&&page==0)Overview();
  if(page==5)Lab(incidentCardTime);else if(page==4)Week();else if(page==2)Journal();else if(now!=null&&page==3)Map();else if(now!=null&&page==1)Inventory();
  else if(now!=null){
   var devices=Btn("Устройства   ·   "+now.Devices.Count+"   →",()=>Navigate(1),false,"Список из кэша Windows");
   body.Children.Add(Between(devices,Line(Btn("Проверить связь",Tools,true),Btn("Сохранить отчёт",Report))));
  }
  if(restoreMarker&&page==0&&currentPlot!=null){
   currentPlot.RestoreMarker(focusedPlot.SelectedTime);
   currentPlot.Focus();
  }
  if(restoreIncidentFocus&&incidentPlot!=null)incidentPlot.Focus();
  view.ScrollToVerticalOffset(scroll);
 }
 Border Metric(string label,string value,string unit,string color,Func<Sample,double> get){
  var v=T(value,26,fg,true);var u=T("  "+unit,12,sub);u.Margin=M(9);
  var p=Stack(T(label,13,color,true),Line(v,u));p.Children[1].SetValue(MarginProperty,M(4,3));
  var spark=new Plot(history.Skip(Math.Max(0,history.Count-28)).Select(get).ToArray(),null,color,blue,sub,edge){Height=20};
  p.Children.Add(spark);return Frost(PanelBox(p,11),color);
 }
 void Overview(){
  var metrics=new UniformGrid{Columns=4,Margin=new Thickness(-6,0,-6,14)};
  foreach(var panel in new[]{Metric("↓   Загрузка",F(now.Down),"Мбит/с",light?"#075B90":"#7FD8FF",s=>s.Down),Metric("↑   Отдача",F(now.Up),"Мбит/с",blue,s=>s.Up),Metric("↔   До роутера",F(now.Ping),"мс",now.Ping>100?amber:purple,s=>s.Ping),Metric(now.Wifi?"◉   Сигнал Wi-Fi":"Линия Ethernet",now.Wifi?F(now.Signal):F(now.Link),now.Wifi?"%":"Мбит/с",now.Signal<45?amber:green,s=>s.Wifi?s.Signal:s.Link)}){
   panel.Margin=new Thickness(6,0,6,0);metrics.Children.Add(panel);
  }

  var range=Line();foreach(int n in new[]{1,5,15}){int k=n;range.Children.Add(Btn(k+" мин",()=>{minutes=k;Draw();},k==minutes));}
  var data=history.Where(x=>(now.At-x.At).TotalSeconds<=minutes*60+2).ToList();
  var legend=Line(T(mode==0?"●  Загрузка     ":"●  До роутера    ",12,purple),T(mode==0?"●  Отдача     ":"",12,blue),T(mode==0?"Мбит/с":"мс",12,sub));legend.Margin=M(8,10);
  var readout=T(data.Last().At.ToString("HH:mm:ss"),12,sub);readout.FontFamily=new FontFamily("Consolas");
  var graph=new Plot(data.Select(z=>mode==0?z.Down:z.Ping).ToArray(),data.Select(z=>mode==0?z.Up:double.NaN).ToArray(),purple,blue,sub,edge){Height=140,Times=data.Select(z=>z.At).ToArray(),PingMode=mode==1,Readout=readout};
  currentPlot=graph;
  var tabs=Line(Btn("Пинг",()=>SelectPlot(1),mode==1),Btn("Трафик",()=>SelectPlot(0),mode==0));
  var chart=PanelBox(Stack(Between(tabs,range),Between(legend,readout),graph));chart.Margin=new Thickness(0,0,14,0);
  var replies=data.Where(z=>!double.IsNaN(z.Ping)).Select(z=>z.Ping).ToList();
  string hint=Hint(data);
  var label=T(hint,13,hint=="Связь стабильна"?green:amber,true);label.TextWrapping=TextWrapping.Wrap;label.Margin=M(4,8);
  var peak=data.Where(s=>!double.IsNaN(s.Ping)).OrderByDescending(s=>s.Ping).FirstOrDefault();
  var find=Btn("К пику",()=>{
   if(peak==null)return;
   SelectPlot(1);currentPlot.RestoreMarker(peak.At);currentPlot.Focus();currentPlot.InvalidateVisual();
  },true,"Показать самый долгий ответ роутера");find.IsEnabled=peak!=null;
  var live=T(F(now.Ping)+" мс",29,purple,true);live.ToolTip="Текущий пинг до роутера";
  var diag=PanelBox(Stack(Between(live,Btn("Детали",Info)),label,
   Between(T(peak==null?"Нет ответов":"Пик  "+F(peak.Ping)+" мс",16,fg,true),find),Pair("Средний пинг",replies.Count==0?"—":F(Math.Round(replies.Average()))+" мс"),
   Pair("Без ответа",!now.Probe?"—":(data.Count-replies.Count)+" из "+data.Count),Pair("Линия",now.Link>0?now.Link+" Мбит/с":"—")));
  Frost(diag,green);var g=Columns(new[]{1.85,1},chart,diag);g.Margin=M(0,14);body.Children.Add(g);body.Children.Add(metrics);
 }
 string Hint(List<Sample> data){
  if(!now.Probe)return "Шлюз вне частной сети";
  if(double.IsNaN(now.Ping))return "Шлюз не ответил на ping";
  if(now.Signal<45)return "Слабый сигнал Wi-Fi";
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
