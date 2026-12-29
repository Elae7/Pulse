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
[assembly:AssemblyTitle("Pulse")]
[assembly:AssemblyDescription("Локальный монитор сети")]
[assembly:AssemblyVersion("2.0.0.0")]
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
  var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
  var window=new MainWindow();
  if(args.Length==1&&args[0]=="--self-test")return window.SelfTest();
  if(args.Length==2&&args[0]=="--preview")return window.Preview(args[1]);
  if(args.Length==2&&args[0]=="--check")return window.Check(args[1]);
  using(var gate=new System.Threading.Mutex(false,"Local\\PulseDesktop2")){
   bool acquired;try{acquired=gate.WaitOne(0);}catch(System.Threading.AbandonedMutexException){acquired=true;}
   if(!acquired){MessageBox.Show("Pulse уже запущен. Нажмите правой кнопкой на значок у часов и выберите «Открыть Pulse».","Pulse");return 0;}
   try{app.Run(window);}finally{gate.ReleaseMutex();}
  }return 0;
 }
 MainWindow(){
  Title="Pulse 2.0  ·  Монитор сети";FontFamily=new FontFamily("Segoe UI");FontSize=14;
  Width=Math.Min(1160,SystemParameters.WorkArea.Width*.94);Height=Math.Min(856,SystemParameters.WorkArea.Height*.94);MinWidth=860;MinHeight=570;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;UseLayoutRounding=true;
  TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
  try{foreach(string line in File.ReadAllLines(config)){int n=line.IndexOf('=');if(n<1)continue;if(line.StartsWith("light="))light=line=="light=1";else if(line.StartsWith("notify="))notify=line=="notify=1";else labels[line.Substring(0,n)]=line.Substring(n+1);}}catch{}
  timer.Tick+=delegate{SampleNow();};
  Loaded+=delegate{SetUp();timer.Start();SampleNow();};
  Closed+=delegate{timer.Stop();};
  PreviewKeyDown+=(o,e)=>{if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.F){page=1;Draw();if(box!=null){box.Focus();box.SelectAll();}e.Handled=true;}};
  Draw();
 }
 void Persist(){
  try{Directory.CreateDirectory(Path.GetDirectoryName(config));File.WriteAllLines(config,new[]{"light="+(light?"1":"0"),"notify="+(notify?"1":"0")}.Concat(labels.Select(x=>x.Key+"="+x.Value)),Encoding.UTF8);}
  catch{MessageBox.Show(this,"Изменения доступны только в текущем сеансе.");}
 }
 void Note(string label,string info){log.Insert(0,Tuple.Create(DateTime.Now,label,info));if(log.Count>250)log.RemoveAt(log.Count-1);}
 async void SampleNow(){
  if(running||paused)return;
  running=true;Sample s=null;
  try{s=await Task.Run(()=>Network.Read(preferred));message="Нет сети IPv4 со шлюзом. Проверьте подключение.";}
  catch(Exception){message="Windows не вернула данные адаптера. Повторю автоматически.";}
  running=false;if(paused)return;
  if(s==null){
   if(now!=null){Note("Связь потеряна","Нет данных сетевого адаптера");Alert("Нет активного сетевого подключения.");CountWeek(null,true);}
   now=null;missing=true;
  }else{
   if(now==null||s.Id!=now.Id){
    history.Clear();mapPage=0;slow=loss=0;dnsResult="Ещё не проверяли";firstSeen.Clear();if(missing)Alert("Сетевое подключение восстановлено.");if(now!=null)log.Clear();Note(missing?"Подключение восстановлено":"Сеть подключена",s.Wifi?"Wi-Fi":"Ethernet");missing=false;
   }else{
    if((s.At-now.At).TotalSeconds>15)history.Clear();else s.Rates(now);
    if(s.Ping>100&&!(now.Ping>100))Note("Высокая задержка",F(s.Ping)+" мс до шлюза");
    if(now.Ping>100&&s.Ping<=100)Note("Задержка снизилась",F(s.Ping)+" мс до шлюза");
    if(s.Probe&&double.IsNaN(s.Ping)!=double.IsNaN(now.Ping))Note(double.IsNaN(s.Ping)?"Нет ответа от шлюза":"Шлюз снова отвечает","ICMP");
    if(s.Signal<45&&now.Signal>=45)Note("Сигнал ослаб",F(s.Signal)+" %");
    foreach(var p in s.Devices.Where(p=>!now.Devices.Any(q=>q.Mac==p.Mac&&q.Ip==p.Ip)))Note("Новая запись",p.Ip+"   "+p.Mac);
   }
   foreach(var dev in s.Devices)if(!firstSeen.ContainsKey(dev.Mac))firstSeen[dev.Mac]=s.At;
   CountWeek(s,false);now=s;history.Add(s);if(history.Count>480)history.RemoveAt(0);
  }
  RefreshTray();if(!IsVisible)return;
  if(now==null||box==null||!box.IsKeyboardFocusWithin)Draw();
  else UpdateRows();
 }
 static Brush B(string code){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(code));b.Freeze();return b;}
 static string F(double v){return double.IsNaN(v)?"—":v.ToString("0.##");}
 static Thickness M(double top=0,double bottom=0){return new Thickness(0,top,0,bottom);}
 TextBlock T(string s,double size=14,string color=null,bool bold=false){
  return new TextBlock{Text=s,Foreground=B(color??fg),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 }
 StackPanel Stack(params UIElement[] elements){var p=new StackPanel();foreach(var el in elements)p.Children.Add(el);return p;}
 StackPanel Line(params UIElement[] elements){var p=Stack(elements);p.Orientation=Orientation.Horizontal;p.VerticalAlignment=VerticalAlignment.Center;return p;}
 Grid Columns(double[] widths,params UIElement[] elements){
  var g=new Grid();foreach(double w in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w<0?GridLength.Auto:new GridLength(w==0?1:w,GridUnitType.Star)});
  for(int j=0;j<elements.Length;j++){Grid.SetColumn(elements[j],j);g.Children.Add(elements[j]);}return g;
 }
 Grid Between(UIElement a,UIElement b){return Columns(new double[]{1,-1},a,b);}
 Border PanelBox(UIElement el,int pad=18){return new Border{Child=el,Padding=new Thickness(pad),BorderThickness=new Thickness(1),BorderBrush=B(edge),CornerRadius=new CornerRadius(14),Background=B(card)};}
 Button Btn(string label,Action act,bool active=false,string hint=null){
  var b=new Button{Content=label,Background=B(active?tint:card),Foreground=B(active?purple:fg),FontSize=13,FontWeight=FontWeights.SemiBold,Padding=new Thickness(13,9,13,9),Margin=new Thickness(5,0,0,0),Cursor=Cursors.Hand};
  var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(8));border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));border.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Button.PaddingProperty));
  var child=new FrameworkElementFactory(typeof(ContentPresenter));child.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);border.AppendChild(child);
  b.Template=new ControlTemplate(typeof(Button)){VisualTree=border};
  b.MouseEnter+=delegate{b.Background=B(tint);b.Foreground=B(purple);};b.MouseLeave+=delegate{b.Background=B(active?tint:card);b.Foreground=B(active?purple:fg);};
  if(hint!=null)b.ToolTip=hint;
  b.Click+=delegate{act();};return b;
 }
 void Navigate(int n){page=n;Draw();view.ScrollToTop();}
 void Draw(){
  bg=light?"#F3F5FA":"#0E1119";card=light?"#FFFFFF":"#161B25";edge=light?"#DFE4EE":"#293140";fg=light?"#162035":"#F3F5FC";sub=light?"#57657B":"#A7B2C7";purple=light?"#6C49DA":"#B297FF";blue=light?"#027DAB":"#55CEFA";green=light?"#068066":"#5CE1B7";amber=light?"#AD5602":"#FFBF69";tint=light?"#EBE7FF":"#302747";
  Background=B(bg);double scroll=view==null?0:view.VerticalOffset;
  var root=new DockPanel{Margin=new Thickness(26,18,26,16)};
  var logo=new Border{Background=new LinearGradientBrush(Color.FromRgb(93,187,255),Color.FromRgb(114,58,227),55),Width=35,Height=35,CornerRadius=new CornerRadius(10),Child=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 5,18 L 11,18 14,8 20,27 24,14 26,18 30,18"),Stroke=Brushes.White,StrokeThickness=2.7,StrokeLineJoin=PenLineJoin.Round}};
  var name=T("Pulse",23,fg,true);name.Margin=new Thickness(10,0,24,0);
  var top=Between(Line(logo,name,Btn("Обзор",()=>Navigate(0),page==0),Btn("Карта",()=>Navigate(3),page==3||page==1),Btn("История",()=>Navigate(4),page==4||page==2)),
   Line(Btn(light?"Тёмная":"Светлая",()=>{light=!light;Persist();Draw();},false,"Сменить тему"),Btn(paused?"Продолжить":"Пауза",()=>{paused=!paused;if(!paused&&now!=null&&(DateTime.Now-now.At).TotalSeconds>15){history.Clear();history.Add(now);Note("Замеры возобновлены","Новый интервал");}Draw();if(paused)RefreshTray();if(!paused)SampleNow();},paused,"Остановить или возобновить замеры"),Btn("Виджет",ToggleMini,false,"Также по клику на значок у часов"),Btn("Отчёт",Report,true)));
  top.Margin=M(0,18);DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
  body=new StackPanel{Margin=new Thickness(0,0,5,0)};box=null;
  view=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  root.Children.Add(view);Content=root;
  string status=paused?"Пауза":now==null?message:(now.Wifi?"Wi-Fi":"Ethernet")+"   /   "+now.Ip+"   /   "+now.Adapter;
  var heading=Between(T(status,13,now==null||paused?amber:sub),T(now==null?"":"●   "+(paused?"На паузе":"Замер в "+now.At.ToString("HH:mm:ss")),12,paused?amber:green));heading.Margin=M(0,16);body.Children.Add(heading);
  if(now!=null&&page==0)Overview();
  if(page==4)Week();else if(page==2)Journal();else if(now!=null&&page==3)Map();else if(now!=null)Inventory();
  view.ScrollToVerticalOffset(scroll);
 }
 Border Metric(string label,string value,string unit,string color,Func<Sample,double> get){
  var v=T(value,29,fg,true);var u=T("  "+unit,12,sub);u.Margin=M(9);
  var p=Stack(T(label,13,color,true),Line(v,u));p.Children[1].SetValue(MarginProperty,M(4,3));
  var spark=new Plot(history.Skip(Math.Max(0,history.Count-28)).Select(get).ToArray(),null,color,blue,sub,edge){Height=27};
  p.Children.Add(spark);return PanelBox(p,15);
 }
 void Overview(){
  var metrics=new UniformGrid{Columns=4,Margin=new Thickness(-6,0,-6,14)};
  foreach(var panel in new[]{Metric("↓   Загрузка",F(now.Down),"Мбит/с",purple,s=>s.Down),Metric("↑   Отдача",F(now.Up),"Мбит/с",blue,s=>s.Up),Metric("↔   До шлюза",F(now.Ping),"мс",now.Ping>100?amber:green,s=>s.Ping),Metric(now.Wifi?"◉   Сигнал Wi-Fi":"Линия Ethernet",now.Wifi?F(now.Signal):F(now.Link),now.Wifi?"%":"Мбит/с",now.Signal<45?amber:green,s=>s.Wifi?s.Signal:s.Link)}){
   panel.Margin=new Thickness(6,0,6,0);metrics.Children.Add(panel);
  }
  body.Children.Add(metrics);
  var range=Line();foreach(int n in new[]{1,5,15}){int k=n;range.Children.Add(Btn(k+" мин",()=>{minutes=k;Draw();},k==minutes));}
  var data=history.Where(x=>(now.At-x.At).TotalSeconds<=minutes*60+2).ToList();
  var legend=Line(T("●  Загрузка     ",12,purple),T("●  Отдача     ",12,blue),T("Мбит/с",12,sub));legend.Margin=M(8,10);
  var graph=new Plot(data.Select(z=>z.Down).ToArray(),data.Select(z=>z.Up).ToArray(),purple,blue,sub,edge){Height=165,Times=data.Select(z=>z.At).ToArray()};
  var chart=PanelBox(Stack(Between(T("Трафик компьютера",17,fg,true),range),legend,graph));chart.Margin=new Thickness(0,0,14,0);
  var replies=data.Where(z=>!double.IsNaN(z.Ping)).Select(z=>z.Ping).ToList();
  string hint=Hint(data);
  var label=T(hint,13,hint.StartsWith("Стабильно")?green:amber,true);label.TextWrapping=TextWrapping.Wrap;label.Margin=M(11,10);
  var diag=PanelBox(Stack(Between(T("Диагностика",17,fg,true),Btn("Детали",Info)),label,
   Pair("Шлюз",now.Gateway),Pair("Средняя задержка",replies.Count==0?"—":F(Math.Round(replies.Average()))+" мс"),
   Pair("Без ответа",!now.Probe?"—":(data.Count-replies.Count)+" из "+data.Count),Pair("Скорость линии",now.Link>0?now.Link+" Мбит/с":"—")));
  var g=Columns(new[]{1.85,1},chart,diag);g.Margin=M(0,14);body.Children.Add(g);
 }
 string Hint(List<Sample> data){
  if(!now.Probe)return "Шлюз вне частной сети";
  if(double.IsNaN(now.Ping))return "Шлюз не ответил на ping";
  if(now.Signal<45)return "Слабый сигнал Wi-Fi";
  if(data.Count<3)return "Собираю замеры…";
  if(data.Count(z=>double.IsNaN(z.Ping))>0)return "Были пропуски ответов";
  if(data.Any(z=>z.Ping>100))return "Скачки выше 100 мс";
  return "Стабильно за выбранное время";
 }
 Grid Pair(string name,string value){var g=Between(T(name,13,sub),T(value,13,fg,true));g.Margin=M(7,7);return g;}
 void Journal(){
  var p=Stack(Between(T("События сеанса",18,fg,true),Btn("За неделю",()=>Navigate(4))));
  foreach(var item in log){var g=Columns(new[]{1.0,2.4,2.8},T(item.Item1.ToString("HH:mm:ss"),13,sub),T(item.Item2,14,fg,true),T(item.Item3,13,sub));g.Margin=M(13,7);p.Children.Add(g);}
  if(log.Count==0)p.Children.Add(T("Событий пока нет.",14,sub));body.Children.Add(PanelBox(p));
 }
}
}