using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Pulse {
internal partial class MainWindow {
 void TrafficCapture(){
  StackPanel p;var w=Popup("Пакеты · локальный анализ",out p);
  w.Width=Math.Min(760,SystemParameters.WorkArea.Width*.94);
  p.Children.Add(Desc("ПК — 30 секунд IPv4 на выбранном адаптере. Роутер — открой его PCAP. Видимость сети зависит от точки захвата. Данные не отправляются."));
  var status=Desc("Сохраняется только сводка адресов, портов и байтов. Содержимое сообщений не отображается и не записывается.");
  p.Children.Add(status);
  var output=new TextBox{IsReadOnly=true,Height=Math.Max(120,Math.Min(290,SystemParameters.WorkArea.Height-330)),TextWrapping=TextWrapping.NoWrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,Background=B(bg),Foreground=B(fg),Padding=new Thickness(10)};
  p.Children.Add(output);
  CancellationTokenSource stop=null;bool busy=false;Button live=null,import=null,save=null,cancel=null;
  Action state=()=>{live.IsEnabled=import.IsEnabled=!busy;cancel.IsEnabled=busy&&stop!=null;save.IsEnabled=!busy&&output.Text.Length>0;};
  live=Btn("Захват ПК · 30 с",async ()=>{
   if(busy||NeedAdmin(w))return;
   var sample=now;IPAddress ip;
   if(sample==null||!IPAddress.TryParse(sample.Ip,out ip)){status.Text="Нет активного IPv4.";return;}
   if(MessageBox.Show(w,"Собрать сводку пакетов своего ПК на "+ip+" в течение 30 секунд? Захват работает, пока это окно открыто. Может не включать все пакеты и другие устройства Wi-Fi.","Локальный захват",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   if(now==null||now.Id!=sample.Id||now.Ip!=sample.Ip){status.Text="Сеть изменилась.";return;}
   busy=true;stop=new CancellationTokenSource();state();output.Clear();status.Text="ПК / "+ip+" · захват до 30 секунд. Можно остановить раньше.";
   try{
    var result=await Task.Run(()=>PacketSummary.Capture(ip,stop.Token));
    if(w.IsVisible){output.Text=result.Text();status.Text="ПК / "+ip+" · захват завершён. IPv6 и канальные пакеты не включены.";}
   }catch(Exception e){if(w.IsVisible)status.Text="Захват недоступен. Проверь права и поддержку адаптера. "+e.GetType().Name;}
   finally{busy=false;stop.Dispose();stop=null;if(w.IsVisible)state();}
  },true,"Нужен администратор. Без драйверов и автоматического запуска.");
  import=Btn("Открыть PCAP",async ()=>{
   if(busy)return;
   var file=new Microsoft.Win32.OpenFileDialog{Filter="Классический PCAP|*.pcap;*.cap|Все файлы|*.*"};
   if(file.ShowDialog(w)!=true)return;
   busy=true;state();output.Clear();status.Text="Читаю PCAP…";
   try{
    var result=await Task.Run(()=>PacketSummary.Read(file.FileName));
    if(w.IsVisible){output.Text=result.Text();status.Text="Файл / "+System.IO.Path.GetFileName(file.FileName)+" · сводка IPv4";}
   }catch(Exception e){if(w.IsVisible)status.Text=e is System.IO.InvalidDataException?e.Message:"Не удалось прочитать файл.";}
   finally{busy=false;if(w.IsVisible)state();}
  },false,"Захват роутера или своего ПК. PCAP до 64 МиБ, Ethernet/Raw/Linux cooked. PCAPNG нужно преобразовать в PCAP.");
  save=Btn("Сохранить сводку",()=>{
   var file=new Microsoft.Win32.SaveFileDialog{Filter="Текст|*.txt",FileName="Pinglo-traffic.txt"};
   if(file.ShowDialog(w)==true)try{System.IO.File.WriteAllText(file.FileName,status.Text+Environment.NewLine+output.Text);}catch{status.Text="Не удалось сохранить сводку.";}
  },false,"Отчёт содержит адреса. Содержимого пакетов в нём нет.");
  cancel=Btn("Стоп",()=>{if(stop!=null)stop.Cancel();});
  p.Children.Add(new WrapPanel{Children={live,import,cancel,save}});state();
  w.Closed+=delegate{if(stop!=null)stop.Cancel();};
  w.ShowDialog();
 }
}
}
