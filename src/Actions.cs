using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using Microsoft.Win32;

namespace Pulse {
internal partial class MainWindow {
 StackPanel rows;
 bool reverse;
 TextBox Field(string text){
  return new TextBox{Text=text,Padding=new Thickness(9,6,9,6),Background=B(bg),Foreground=B(fg),BorderBrush=B(edge),CaretBrush=B(fg),VerticalContentAlignment=VerticalAlignment.Center,MaxLength=64};
 }
 string Label(Device p){string str;return labels.TryGetValue(p.Mac,out str)?str:p.Name;}
 void Inventory(){
  rows=new StackPanel();
  var tools=Line();
  if(page==1){
   box=Field(search);box.Width=210;box.ToolTip="Имя, IP или MAC • Ctrl+F";
   box.TextChanged+=delegate{search=box.Text;UpdateRows();};
   tools.Children.Add(Btn("Карта",()=>Navigate(3)));tools.Children.Add(T("  Поиск   ",13,sub));tools.Children.Add(box);
   tools.Children.Add(Btn(reverse?"IP ↓":"IP ↑",()=>{reverse=!reverse;Draw();}));
  }else tools.Children.Add(Btn("Все устройства  →",()=>Navigate(1)));
  var title=Between(T("Устройства  ·  "+now.Devices.Count,17,fg,true),tools);
  title.Margin=M(0,10);
  var foot=T("Нажмите на строку для деталей. В кэше Windows могут оставаться отключённые устройства.",12,sub);foot.Margin=M(10,0);
  body.Children.Add(PanelBox(Stack(title,rows,foot)));
  UpdateRows();
 }
 void UpdateRows(){
  if(now==null||rows==null)return;
  rows.Children.Clear();
  double[] widths={2.2,1.5,2,1.2,-1};
  var hdr=Columns(widths,T("Название",12,sub),T("IP-адрес",12,sub),T("MAC-адрес",12,sub),T("Статус",12,sub),T("  "));
  hdr.Margin=new Thickness(8,3,8,7);rows.Children.Add(hdr);
  IEnumerable<Device> list=now.Devices;
  if(page==0)list=list.Take(2);
  else{
   list=list.Where(p=>(DeviceName(p)+" "+p.Identity.Make+" "+p.Ip+" "+p.Mac).IndexOf(search.Trim(),StringComparison.OrdinalIgnoreCase)>=0)
    .OrderBy(p=>string.Join(".",p.Ip.Split('.').Select(x=>x.PadLeft(3,'0'))));
   if(reverse)list=list.Reverse();
  }
  foreach(var p in list){
   var dev=p;var row=Columns(widths,T(DeviceName(p),14,fg,true),T(p.Ip,13),T(p.Mac,13,sub),T("●  "+p.Status,12,p.Cached?sub:green),T("›",18,sub));
   var item=new Border{Child=row,Padding=new Thickness(8,7,8,7),BorderThickness=new Thickness(0,1,0,0),BorderBrush=B(edge),Background=B(card),Cursor=Cursors.Hand,Focusable=true};
   item.MouseEnter+=delegate{item.Background=B(tint);};item.MouseLeave+=delegate{item.Background=B(card);};
   item.MouseLeftButtonUp+=delegate{DeviceInfo(dev);};item.KeyDown+=(o,e)=>{if(e.Key==Key.Enter)DeviceInfo(dev);};
   rows.Children.Add(item);
  }
  if(rows.Children.Count==1)rows.Children.Add(T("Совпадений нет",14,sub));
 }
 Window Popup(string title,out StackPanel p){
  p=Stack(T(title,21,fg,true));p.Margin=new Thickness(5);
  var surface=Lens(p);surface.Margin=new Thickness(8);
  var w=new Window{Title="Pinglo",Owner=this,Width=480,MaxHeight=SystemParameters.WorkArea.Height*.88,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Content=new ScrollViewer{Content=surface,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Background=ShellBackdrop(),FontFamily=FontFamily,ShowInTaskbar=false};
  w.KeyDown+=(o,e)=>{if(e.Key==Key.Escape)w.Close();};return w;
 }
 TextBlock Desc(string value){
  var el=T(value,13,sub);el.TextWrapping=TextWrapping.Wrap;el.Margin=M(15,15);return el;
 }
 void Copy(string value,Button b){
  try{Clipboard.SetText(value);b.Content="Скопировано";}catch{b.Content="Повторить";}
 }
 void DeviceInfo(Device d){
  StackPanel p;var w=Popup(DeviceName(d),out p);
  var extra=Stack();
  p.Children.Add(Pair("IP",d.Ip));p.Children.Add(Pair("MAC",d.Mac));p.Children.Add(Pair("Статус",DeviceState(d)));
  p.Children.Add(Pair(Bi("Тип","Type"),DeviceTypeName(d)));
  var observed=DiscoveryObservation(d);
  if(observed!=null){
   p.Children.Add(Pair(Bi("Проверка адреса","Address check"),observed.At.ToString("HH:mm:ss")));
   p.Children.Add(Desc(Bi("Ответ адреса измерен Pinglo; MAC взят из записей Windows. Отсутствие ответа не означает отключение.","Pinglo measured the address response; MAC is from Windows records. No reply does not mean offline.")));
  }
  if(firstSeen.ContainsKey(d.Mac))extra.Children.Add(Pair("Впервые в этом сеансе",firstSeen[d.Mac].ToString("HH:mm:ss")));
  extra.Children.Add(Btn("Проверить порты",()=>DevicePorts(d.Ip),false,"Пять TCP-портов своего устройства в текущей подсети."));
  extra.Children.Add(Pair("Источник",d.Ip==now.Ip?"Адаптер Windows":d.Ip==now.Gateway?"Шлюз адаптера":"Кэш ARP Windows"));
  if(d.Mac!="—"){
   var vendor=T(IdentityHint(d),13,sub);
   vendor.ToolTip=vendor.Text;p.Children.Add(vendor);
   if(d.Ip!=now.Ip&&d.Ip!=now.Gateway){
    var source=now.Ip;
    var wake=Btn("Разбудить · Wake-on-LAN",()=>{
     if(now==null||now.Ip!=source||!now.Devices.Any(x=>x.Mac==d.Mac)){MessageBox.Show(w,"Запись изменилась.");return;}
     try{LanScanner.Wake(d.Mac,source);MessageBox.Show(w,"Пакет отправлен. Пробуждение зависит от настроек устройства.");}catch{MessageBox.Show(w,"Не удалось отправить пакет.");}
    });
    extra.Children.Add(wake);
   }
  }
  p.Children.Add(Desc(Bi("Имя хранится на этом ПК. Очисти поле, чтобы забыть его.","Names stay on this PC. Clear the field to forget a name.")));
  var field=Field(labels.ContainsKey(d.Mac)?Label(d):"");field.MaxLength=48;field.IsEnabled=d.Mac!="—";
  if(d.Mac!="—"&&d.Ip!=now.Ip&&d.Ip!=now.Gateway){
   var names=new ContextMenu();
   var presets=Btn(Bi("Выбрать имя  ▾","Choose name  ▾"),()=>names.IsOpen=true);
   names.PlacementTarget=presets;
   foreach(string item in new[]{Bi("Телефон","Phone"),Bi("ТВ","TV"),Bi("Принтер","Printer"),Bi("Ноутбук","Laptop"),Bi("Камера","Camera")}){
    var name=item;var key=new MenuItem{Header=name};
    key.Click+=delegate{field.Text=name;field.Focus();field.SelectAll();};names.Items.Add(key);
   }
   p.Children.Add(Between(field,presets));
  }else p.Children.Add(field);
  p.Children.Add(new Expander{Template=disclosure.Value,Header=Bi("Дополнительно","More"),Content=extra,Foreground=B(sub),Margin=M(9,0)});
  Button copy=null;copy=Btn("Копировать IP",()=>Copy(d.Ip,copy));
  var buttons=Line(copy,Btn("Сохранить",()=>{
   if(d.Mac!="—"){if(field.Text.Trim().Length==0)labels.Remove(d.Mac);else labels[d.Mac]=field.Text.Trim();}
   Persist();w.Close();Draw();
  },true));buttons.Margin=M(15);p.Children.Add(buttons);w.ShowDialog();
 }
 void Info(){
  if(now==null)return;var s=now;StackPanel p;var w=Popup("Подключение",out p);
  p.Children.Add(Desc(s.Adapter));p.Children.Add(Pair("IPv4",s.Ip));p.Children.Add(Pair("Маска",s.Mask));p.Children.Add(Pair("Шлюз",s.Gateway));p.Children.Add(Pair("DNS",s.Dns));
  p.Children.Add(Pair("Принято",F(s.Rx/1e9)+" ГБ"));p.Children.Add(Pair("Отправлено",F(s.Tx/1e9)+" ГБ"));
  p.Children.Add(Desc("Показан трафик выбранного подключения, включая обмен внутри локальной сети. Скорость линии — связь с роутером, а не скорость интернета. Роутер может не отвечать на ping из-за своих настроек."));
  var options=new ComboBox{Margin=M(5,15),Padding=new Thickness(6)};
  var adapters=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up&&(n.NetworkInterfaceType==System.Net.NetworkInformation.NetworkInterfaceType.Ethernet||n.NetworkInterfaceType==System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211)).ToList();
  options.Items.Add("Автовыбор адаптера");foreach(var a in adapters)options.Items.Add(a.Description);
  options.SelectedIndex=adapters.FindIndex(n=>n.Id==preferred)+1;
  p.Children.Add(options);p.Children.Add(Btn("Применить",()=>{sampleRevision++;InvalidateExternal();preferred=options.SelectedIndex<=0?"":adapters[options.SelectedIndex-1].Id;w.Close();if(!paused)SampleNow();},true));w.ShowDialog();
 }
 string Summary(){
  if(history.Count==0)return "Пока нет замеров.";
  var samples=history.Where(x=>(history.Last().At-x.At).TotalSeconds<=minutes*60+2).ToList();
  var pings=samples.Where(x=>!double.IsNaN(x.Ping)).Select(x=>x.Ping).ToList();
  var traffic=samples.Select(x=>x.Down).Where(x=>!double.IsNaN(x)).ToList();
  var sb=new StringBuilder( "Pinglo "+ReleaseVersion+"  ·  "+(history.Last().Wifi?"Wi-Fi":"Ethernet"));
  sb.AppendLine().AppendLine("Замеров: "+samples.Count+" за "+Math.Round((samples.Last().At-samples[0].At).TotalSeconds)+" с");
  if(pings.Count>0)sb.AppendLine("До шлюза, среднее / максимум: "+F(Math.Round(pings.Average()))+" / "+F(pings.Max())+" мс");
  if(history.Last().Probe)sb.AppendLine("Без ответа: "+(samples.Count-pings.Count)+" из "+samples.Count);
  if(traffic.Count>0)sb.AppendLine("Средняя загрузка ПК: "+F(traffic.Average())+" Мбит/с");
  if(!double.IsNaN(samples.Last().Signal))sb.AppendLine("Сигнал: "+F(samples.Last().Signal)+"%");
  return sb.ToString();
 }
 static string Cell(string s){if(s.Length>0&&"=+-@\r\t".Contains(s[0]))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
 void Export(int kind){
  var dlg=new SaveFileDialog{FileName="Pinglo-"+new[]{"metrics","devices","events"}[kind]+".csv",Filter="CSV (*.csv)|*.csv"};
  if(dlg.ShowDialog()!=true)return;
  var table=new List<string[]>();
  if(kind==0){table.Add(new[]{"Время","Загрузка Мбит/с","Отдача Мбит/с","До шлюза мс","Сигнал %"});foreach(var r in history)table.Add(new[]{r.At.ToString("s"),F(r.Down),F(r.Up),F(r.Ping),F(r.Signal)});}
  if(kind==1&&now!=null){table.Add(new[]{"Имя","IP","MAC","Статус"});foreach(var d in now.Devices)table.Add(new[]{Label(d),d.Ip,d.Mac,d.Status});}
  if(kind==2){table.Add(new[]{"Время","Событие","Описание"});foreach(var e in log)table.Add(new[]{e.Item1.ToString("s"),e.Item2,e.Item3});}
  try{File.WriteAllLines(dlg.FileName,table.Select(r=>string.Join(";",r.Select(Cell))),new UTF8Encoding(true));}catch(Exception){MessageBox.Show("Не удалось сохранить CSV. Проверьте путь и доступ.");}
 }
 void Report(){
  StackPanel p;var w=Popup("Сводка для поддержки",out p);var txt=Summary();
  p.Children.Add(Desc(txt));Button copy=null;copy=Btn("Копировать без IP и MAC",()=>Copy(txt,copy),true);p.Children.Add(copy);
  p.Children.Add(Desc("Экспорт CSV за сеанс. Списки устройств и событий могут содержать адреса сети."));
  var buttons=Line(Btn("Замеры",()=>Export(0)),Btn("События",()=>Export(2)));if(now!=null)buttons.Children.Add(Btn("Устройства",()=>Export(1)));
  p.Children.Add(buttons);w.ShowDialog();
 }
}
}
