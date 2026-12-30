using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Automation;
using System.Windows.Threading;

namespace Pulse {
internal partial class MainWindow {
 void TrafficCapture(){
  var work=SystemParameters.WorkArea;
  var w=new Window{Title="Pinglo · Трафик",Owner=this,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Width=Math.Min(work.Width*.96,820),Height=Math.Min(work.Height*.94,585),MinWidth=Math.Min(425,work.Width*.94),MinHeight=Math.Min(360,work.Height*.9),Background=B(bg),FontFamily=FontFamily};
  w.Content=CapturePanel(w,null);w.ShowDialog();
 }
 internal static bool MatchesFlow(string entry,string query,string protocol){
  return (protocol=="Все"||entry.StartsWith(protocol+" ",StringComparison.OrdinalIgnoreCase))&&
   query.Trim().Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries).All(term=>entry.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0);
 }
 FrameworkElement CapturePanel(Window w,PacketSummary example){
  bool demo=example!=null,admin=!demo&&Elevated(),busy=false,closed=false;
  var layout=new DockPanel{Margin=new Thickness(18)};
  var top=Stack();DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
  var title=T("Трафик",25,fg,true);var badge=Mono("PINGLO  /  30 S",12,purple);
  top.Children.Add(Between(title,badge));
  var status=T("Готово",15,green,true);status.TextWrapping=TextWrapping.Wrap;
  AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
  var note=Desc(admin?"Захват на этом ПК до 30 секунд.":"При старте Windows попросит разрешение. Файл можно открыть сразу.");
  note.Margin=M(5,9);
  var progress=new ProgressBar{Minimum=0,Maximum=30,Height=4,Foreground=B(green),Background=B(edge),BorderThickness=new Thickness(0),Margin=M(5,3)};
  var actions=new WrapPanel();
  var head=Lens(Stack(status,note,actions,progress));head.Margin=M(12,13);top.Children.Add(head);
  var filter=Field("");filter.Margin=new Thickness(0,0,10,0);filter.MinWidth=84;filter.MaxLength=128;
  filter.ToolTip="Ctrl + F · IP, порт или несколько слов через пробел";
  AutomationProperties.SetName(filter,"Поиск по IP, порту и протоколу");
  var protocol="Все";var chips=new WrapPanel();
  var label=T("Поиск по адресу или порту",13,sub);label.Margin=M(0,5);top.Children.Add(label);
  var filters=Btn("Фильтр  ▾",()=>{chips.Visibility=chips.IsVisible?Visibility.Collapsed:Visibility.Visible;},false,"Выбери тип трафика — TCP, UDP или ICMP.");chips.Visibility=Visibility.Collapsed;
  var bar=Between(filter,filters);bar.Margin=M(0,9);top.Children.Add(bar);top.Children.Add(chips);
  var output=new TextBox{IsReadOnly=true,FontFamily=new FontFamily("Consolas"),FontSize=14,Padding=new Thickness(12),
    Background=B(card),Foreground=B(fg),BorderBrush=B(edge),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,TextWrapping=TextWrapping.NoWrap};
  AutomationProperties.SetName(output,"Сводка потоков IPv4");
  var count=T("",12,sub);var footer=new DockPanel{Margin=M(10,0)};DockPanel.SetDock(footer,Dock.Bottom);layout.Children.Add(footer);
  layout.Children.Add(output);
  string origin=demo?"Демо / router.pcap":"";
  PacketSummary summary=example;
  Button live=null,import=null,stop=null,save=null;
  var buttons=new System.Collections.Generic.List<Button>();
  Action refresh=()=>{
   foreach(var b in buttons){bool on=(string)b.Content==protocol;b.Background=B(on?tint:card);b.Foreground=B(on?purple:fg);}
   if(summary==null){
    output.Text=busy?"Ожидаю сводку…":"Начни замер, чтобы увидеть адреса и объём данных.\r\n\r\nИли открой файл PCAP с компьютера или роутера.";
    count.Text="Без записи содержимого";save.IsEnabled=false;return;
   }
   var rows=summary.Flows.Where(x=>MatchesFlow(x.Key,filter.Text,protocol)).OrderByDescending(x=>x.Value[1]).ToArray();
   output.Text=rows.Length==0?(summary.Packets==0?"Пакетов IPv4 не найдено.":"Совпадений нет. Измени поиск или выбери «Все»."):
    string.Join(Environment.NewLine,rows.Select(x=>string.Format("{0,-49} {1,6} пак.   {2,10:N0} Б",x.Key,x.Value[0],x.Value[1])));
   count.Text="Потоки  "+rows.Length+" / "+summary.Flows.Count+"     ·     Пропущено  "+summary.Skipped;
   save.IsEnabled=!busy&&rows.Length!=0;
  };
  foreach(string key in new[]{"Все","TCP","UDP","ICMP"}){
   string option=key;var b=Btn(option,()=>{protocol=option;filters.Content=option=="Все"?"Фильтр  ▾":option+"  ▾";chips.Visibility=Visibility.Collapsed;refresh();},false,"Показать "+option);
   b.Padding=new Thickness(8,7,8,7);
   b.MouseLeave+=delegate{b.Background=B(protocol==option?tint:card);b.Foreground=B(protocol==option?purple:fg);};
   buttons.Add(b);chips.Children.Add(b);
  }
  filter.TextChanged+=delegate{refresh();};
  var cts=(CancellationTokenSource)null;
  var watch=new System.Diagnostics.Stopwatch();
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
  timer.Tick+=delegate{progress.Value=Math.Min(30,watch.Elapsed.TotalSeconds);};
  Action state=()=>{
   live.IsEnabled=import.IsEnabled=!busy;
   stop.Visibility=busy?Visibility.Visible:Visibility.Collapsed;
   if(!busy){timer.Stop();watch.Reset();progress.IsIndeterminate=false;progress.Value=0;progress.Visibility=Visibility.Collapsed;}
   refresh();
  };
  Action cancel=()=>{
   if(cts==null||cts.IsCancellationRequested)return;
   stop.IsEnabled=false;status.Text="Останавливаю…";cts.Cancel();
  };
  Action<bool> start=async capture=>{
   if(busy||demo)return;
   IPAddress address=null;string path=null;var sample=now;
   if(capture){
    if(sample==null||!IPAddress.TryParse(sample.Ip,out address)){status.Foreground=B(amber);status.Text="Нет активного IPv4";note.Text="Проверь Wi-Fi или кабель и повтори попытку.";return;}
   }else{
    var file=new Microsoft.Win32.OpenFileDialog{Filter="Классический PCAP|*.pcap;*.cap|Все файлы|*.*"};
    if(file.ShowDialog(w)!=true)return;
    path=file.FileName;
   }
   var session=new CancellationTokenSource();cts=session;busy=true;stop.IsEnabled=true;state();
   progress.Visibility=Visibility.Visible;progress.IsIndeterminate=SystemParameters.ClientAreaAnimation;
   status.Foreground=B(purple);status.Text=capture?(admin?"Открываю адаптер…":"Ожидаю разрешения Windows…"):"Читаю PCAP…";
   note.Text=capture?"Адаптер "+address+"  ·  до 30 секунд. Предыдущая сводка сохранится до получения новой.":"Файл разбирается локально.";
   var owner=new WindowInteropHelper(w).Handle;
   Action<long,long> report=(n,bytes)=>w.Dispatcher.BeginInvoke(new Action(()=>{
    if(closed||cts!=session||session.IsCancellationRequested)return;
    if(!watch.IsRunning){watch.Restart();timer.Start();progress.IsIndeterminate=false;}
    if(now==null||now.Id!=sample.Id||now.Ip!=sample.Ip){cancel();return;}
    status.Text="Идёт захват   /   "+Math.Min(30,(int)watch.Elapsed.TotalSeconds)+" из 30 с";
    note.Text=address+"    ·    "+n+" пакетов    ·    "+(bytes/1024.0).ToString("N1")+" КиБ IPv4";
   }));
   try{
    PacketSummary result=await Task.Run(()=>capture?CaptureSession.Run(address,session.Token,report,admin,owner):PacketSummary.Load(path,session.Token));
    if(closed)return;
    origin=capture?"ПК / "+address:"PCAP / "+Path.GetFileName(path);
    summary=result;status.Foreground=B(green);
    status.Text=(session.IsCancellationRequested?"Остановлено":"Готово")+"    ·    "+result.Packets+" пак.    ·    "+(result.Bytes/1024.0).ToString("N1")+" КиБ";
    note.Text=origin+"   ·   IPv4, до 256 отдельных потоков. Остальные объединены.";
   }catch(Exception e){
    if(closed)return;
    status.Foreground=B(amber);status.Text=session.IsCancellationRequested?"Операция отменена":CaptureSession.Failure(e);
    note.Text=summary==null?"Попробуй ещё раз или открой классический PCAP до 64 МиБ.":"Показана предыдущая сводка · "+origin;
   }finally{
    cts=null;session.Dispose();busy=false;
    if(!closed)state();
   }
  };
  live=Btn("Начать · 30 с",()=>start(true),true,"Только выбранный адаптер. Права нужны отдельному процессу.");
  import=Btn("Открыть файл",()=>start(false),false,"Классический PCAP до 64 МиБ и 200 000 пакетов. Без PCAPNG.");
  stop=Btn("Стоп",cancel,false,"Остановить сбор и показать полученные данные.");
  foreach(var b in new[]{live,import,stop}){b.Margin=new Thickness(0,0,6,5);actions.Children.Add(b);}
  save=Btn("Сохранить",()=>{
   var file=new Microsoft.Win32.SaveFileDialog{Filter="Текст|*.txt",FileName="Pinglo-traffic.txt"};
   if(file.ShowDialog(w)==true)try{File.WriteAllText(file.FileName,origin+Environment.NewLine+count.Text+Environment.NewLine+output.Text);}
   catch{MessageBox.Show(w,"Не удалось сохранить сводку. Выбери другую папку.");}
  },false,"Сохранить видимые строки с адресами и портами в TXT.");
  DockPanel.SetDock(save,Dock.Right);footer.Children.Add(save);footer.Children.Add(count);
  if(demo){status.Text="Готово   ·   "+example.Packets+" пак.   ·   "+(example.Bytes/1024.0).ToString("N1")+" КиБ";note.Text=origin+"   ·   Пример данных";}
  else{
   w.PreviewKeyDown+=(sender,e)=>{
    if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){filter.Focus();filter.SelectAll();e.Handled=true;}
    if(e.Key==Key.Escape){if(busy)cancel();else if(filter.Text.Length>0)filter.Clear();else w.Close();e.Handled=true;}
   };
   w.Closed+=delegate{closed=true;timer.Stop();cancel();};
  }
  state();return layout;
 }
}
}
