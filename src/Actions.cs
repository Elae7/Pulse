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
 TextBlock searchCount,searchEmpty;
 readonly Dictionary<string,Button> searchRows=new Dictionary<string,Button>();
 void Inventory(){
  searchRows.Clear();rows=Stack();
  box=Field(search);box.Width=202;
  box.ToolTip=Bi("Имя, IP или MAC · Esc — очистить","Name, IP or MAC · Esc to clear");
  System.Windows.Automation.AutomationProperties.SetName(box,Bi("Поиск по имени, IP или MAC","Search by name, IP or MAC"));
  box.TextChanged+=delegate{search=box.Text;UpdateRows();};
  var back=QuietBtn(Bi("‹ Моя сеть","‹ My Network"),()=>NetworkTab(0),"Esc");
  back.Margin=new Thickness(0);
  var sort=QuietBtn(reverse?"IP ↓":"IP ↑",()=>{},Bi("Сортировка по IP","Sort by IP"));
  sort.Click+=delegate{reverse=!reverse;sort.Content=reverse?"IP ↓":"IP ↑";UpdateRows();};
  var title=Between(back,Line(QuietBtn("Карта",()=>Navigate(3)),T(Bi("   Поиск   ","   Search   "),13,sub),box,sort));
  title.Margin=M(1,8);
  body.Children.Add(title);
  searchCount=T("",12,sub);searchCount.Margin=M(0,8);
  searchEmpty=T(Bi("Совпадений нет","No matches"),14,sub);searchEmpty.Margin=M(10,8);
  var header=Columns(SearchWidths,T(Bi("Имя","Name"),12,sub),T("IP",12,sub),T("MAC",12,sub),T(Bi("Статус","Status"),12,sub));
  header.Margin=new Thickness(8,0,8,6);
  body.Children.Add(Lens(Stack(searchCount,header,rows,searchEmpty)));
  UpdateRows();
 }
 static readonly double[] SearchWidths={1.8,1.5,1.88,1.5};
 void UpdateRows(){
  if(now==null||rows==null||page!=1)return;
  string filter=search.Trim();
  var list=now.Devices.Where(d=>filter.Length==0||(DeviceName(d)+" "+d.Identity.Make+" "+d.Ip+" "+d.Mac).IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0)
   .OrderBy(d=>string.Join(".",d.Ip.Split('.').Select(x=>x.PadLeft(3,'0')))).ToList();
  if(reverse)list.Reverse();
  bool fresh=HasFreshSample;
  var wanted=new List<Button>();var retained=new HashSet<string>();
  foreach(var d in list){
   string key=NetworkRowKey(d);if(!retained.Add(key))continue;
   Button row;
   if(!searchRows.TryGetValue(key,out row)){
    row=QuietBtn("",()=>{var current=NetworkDevice(key);if(current!=null)DeviceInfo(current);},null,true);
    row.Tag="search-"+key;row.Margin=new Thickness(0);row.Padding=new Thickness(8,8,8,8);
    row.BorderBrush=B(edge);row.BorderThickness=new Thickness(0,1,0,0);
    row.Content=Columns(SearchWidths,T("",13,fg,true),T(d.Ip,12),T(d.Mac,12,sub),T("",12,sub));
    searchRows.Add(key,row);
   }
   var cells=((Grid)row.Content).Children;
   var name=DeviceName(d);bool reply=fresh&&(d.Ip==now.Gateway?now.Probe&&!double.IsNaN(now.Ping):RecentlyReplied(d));
   string state=!fresh?Bi("Нет замера","No reading"):d.Ip==now.Ip?Bi("Этот ПК","This PC"):
    reply?Bi("Ответил","Replied"):d.Ip==now.Gateway&&now.Probe?Bi("Нет ответа","No reply"):Bi("Не проверено","Not checked");
   SetText((TextBlock)cells[0],name);SetText((TextBlock)cells[3],state);SetColor((TextBlock)cells[3],B(reply?green:sub));
   var hint=name+" · "+d.Ip+" · "+d.Mac+" · "+state;
   if(!Equals(row.ToolTip,hint)){row.ToolTip=hint;System.Windows.Automation.AutomationProperties.SetName(row,hint);}
   wanted.Add(row);
  }
  RemoveMissingNetworkRows(rows,new HashSet<Button>(wanted));PositionNetworkRows(rows,wanted);
  foreach(var key in searchRows.Keys.Where(k=>!retained.Contains(k)).ToArray())searchRows.Remove(key);
  SetVisible(searchEmpty,wanted.Count==0);
  SetText(searchCount,Bi("Записи Windows · ","Windows records · ")+wanted.Count+" / "+now.Devices.Count+
   (fresh?"    ·    "+now.At.ToString("HH:mm:ss"):Bi("    ·    Последний список","    ·    Last list")));
 }
 Window Popup(string title,out StackPanel p){
  p=Stack(T(title,21,fg,true));p.Margin=new Thickness(5);
  var surface=Lens(p);surface.Margin=new Thickness(8);
  var w=new Window{Title="Pinglo",Owner=this,Width=480,MaxHeight=SystemParameters.WorkArea.Height*.88,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Content=new ScrollViewer{Content=surface,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Background=ShellBackdrop(),FontFamily=FontFamily,ShowInTaskbar=false};
  StyleScroll((ScrollViewer)w.Content);
  w.KeyDown+=(o,e)=>{if(e.Key==Key.Escape)w.Close();};return w;
 }
 TextBlock Desc(string value){
  var el=T(value,13,sub);el.TextWrapping=TextWrapping.Wrap;el.Margin=M(15,15);return el;
 }
 void Copy(string value,Button b){
  try{Clipboard.SetText(value);b.Content=L("Скопировано");}catch{b.Content=L("Повторить");}
 }
 void DeviceInfo(Device d){
  StackPanel p;var w=Popup(DeviceName(d),out p);
  FillDeviceInfo(d,w,p);w.ShowDialog();
 }
 void FillDeviceInfo(Device d,Window w,StackPanel p,bool revealTechnical=false){
  var extra=Stack();
  var state=DeviceState(d);
  var status=T(state,17,RecentlyReplied(d)?green:fg,true);status.Margin=M(8,3);
  p.Children.Add(status);p.Children.Add(T(DeviceTypeName(d),13,sub));
  bool tested=d.Ip==now.Gateway&&now.Probe||DiscoveryObservation(d)!=null||d.Ip==watchIp&&d.Mac==watchMac&&watchAt!=DateTime.MinValue;
  var explanation=T(d.Ip==now.Ip?Bi("Это компьютер, на котором запущен Pinglo.","This is the computer running Pinglo."):
   tested?Bi("Время рядом со статусом — когда проверили связь. Нет ответа не означает, что устройство отключено.","The time by the status is when its connection was checked. No reply does not mean the device is offline."):
    Bi("Windows видела устройство в сети, но Pinglo ещё не проверял его ответ.","Windows has seen this device, but Pinglo has not checked its reply yet."),13,sub);
  explanation.TextWrapping=TextWrapping.Wrap;explanation.Margin=M(4,8);p.Children.Add(explanation);
  Button copyIp=null,copyMac=null;
  copyIp=QuietBtn(Bi("Копировать IP","Copy IP"),()=>Copy(d.Ip,copyIp));
  copyMac=QuietBtn(Bi("Копировать MAC","Copy MAC"),()=>Copy(d.Mac,copyMac));copyMac.IsEnabled=d.Mac!="—";
  extra.Children.Add(Pair(Bi("IP-адрес","IP address"),d.Ip));extra.Children.Add(Pair(Bi("MAC-адрес","MAC address"),d.Mac));
  extra.Children.Add(Line(copyIp,copyMac));
  if(firstSeen.ContainsKey(d.Mac))extra.Children.Add(Pair(Bi("Первая запись в сеансе","First record this session"),firstSeen[d.Mac].ToString("HH:mm:ss")));
  extra.Children.Add(Btn(Bi("Проверить порты","Check ports"),()=>DevicePorts(d.Ip),false,Bi("Пять TCP-портов своего устройства в текущей подсети.","Five TCP ports on your own device in the current subnet.")));
  extra.Children.Add(Pair(Bi("Источник","Source"),d.Ip==now.Ip?Bi("Адаптер Windows","Windows adapter"):d.Ip==now.Gateway?Bi("Шлюз адаптера","Adapter gateway"):Bi("Записи ARP Windows","Windows ARP records")));
  if(d.Mac!="—"){
   var vendor=T(IdentityHint(d),13,sub);vendor.TextWrapping=TextWrapping.Wrap;vendor.ToolTip=vendor.Text;extra.Children.Add(vendor);
   if(d.Ip!=now.Ip&&d.Ip!=now.Gateway){
    var source=now.Ip;
    var wake=Btn("Разбудить · Wake-on-LAN",()=>{
     if(now==null||now.Ip!=source||!now.Devices.Any(x=>x.Mac==d.Mac)){MessageBox.Show(w,"Запись изменилась.");return;}
     try{LanScanner.Wake(d.Mac,source);MessageBox.Show(w,"Пакет отправлен. Пробуждение зависит от настроек устройства.");}catch{MessageBox.Show(w,"Не удалось отправить пакет.");}
    });extra.Children.Add(wake);
   }
  }
  var rename=T(Bi("Имя устройства","Device name"),13,fg,true);rename.Margin=M(8,4);p.Children.Add(rename);
  var field=Field(labels.ContainsKey(d.Mac)?Label(d):"");field.MaxLength=48;field.IsEnabled=d.Mac!="—";
  field.Tag="device-name";System.Windows.Automation.AutomationProperties.SetName(field,Bi("Имя устройства","Device name"));
  var save=PrimaryBtn(Bi("Сохранить имя","Save name"),()=>{
   if(d.Mac!="—"){if(field.Text.Trim().Length==0)labels.Remove(d.Mac);else labels[d.Mac]=field.Text.Trim();}
   Persist();w.Close();Draw();
  });save.IsEnabled=field.IsEnabled;save.Tag="device-save";p.Children.Add(Between(field,save));
  if(d.Mac!="—"&&d.Ip!=now.Ip&&d.Ip!=now.Gateway){
   var names=PanelMenu();var presets=QuietBtn(Bi("Выбрать имя ▾","Choose name ▾"),()=>names.IsOpen=true);
   names.PlacementTarget=presets;
   foreach(string item in new[]{Bi("Телефон","Phone"),Bi("ТВ","TV"),Bi("Принтер","Printer"),Bi("Ноутбук","Laptop"),Bi("Камера","Camera")}){
    var name=item;var key=new MenuItem{Header=name};key.Click+=delegate{field.Text=name;field.Focus();field.SelectAll();};names.Items.Add(key);
   }p.Children.Add(presets);
  }
  var note=T(d.Mac!="—"?Bi("Например, «Телефон мамы». Имя хранится только здесь; пустое поле сбрасывает его.","For example, ‘Mum’s phone’. Names stay on this PC; an empty field resets the name."):
   Bi("Имя нельзя сохранить: у Windows нет постоянного адреса устройства.","Name cannot be saved: Windows has no hardware address for this device."),12,sub);note.TextWrapping=TextWrapping.Wrap;note.Margin=M(3,8);p.Children.Add(note);
  var disclosurePanel=new Expander{Template=disclosure.Value,Header=Bi("Технические детали","Technical details"),Content=extra,Foreground=B(sub),Margin=M(5,0),IsExpanded=revealTechnical};disclosurePanel.Tag="device-technical";p.Children.Add(disclosurePanel);
  var close=QuietBtn(Bi("Закрыть","Close"),()=>w.Close());close.IsCancel=true;close.HorizontalAlignment=HorizontalAlignment.Right;p.Children.Add(close);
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
  p.Children.Add(options);p.Children.Add(Btn("Применить",()=>{preferred=options.SelectedIndex<=0?"":adapters[options.SelectedIndex-1].Id;InvalidateLiveReading();w.Close();if(!paused)SampleNow();},true));w.ShowDialog();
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
