using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows.Threading;
namespace Pulse {
internal partial class MainWindow{
 bool sonar,exportAnomalies;
 string profileMessage;
 string pendingProfile,warningText="";
 int profileSamples;
 readonly HashSet<string> reportedProfiles=new HashSet<string>();
 DateTime lastSound;
 bool measuring;
 Sample quick;
 readonly DispatcherTimer fast=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
 static string Stats(IEnumerable<Sample> samples){
  var list=samples.Where(a=>a.Probe).TakeLastCompat(60).ToList();
  if(list.Count==0)return "Нет замеров";
  int pairs=0;double diff=0;
  for(int i=1;i<list.Count;i++){
   double delta=Math.Abs(list[i].Ping-list[i-1].Ping);
   if(!double.IsNaN(delta)){pairs++;diff+=delta;}
  }
  return (pairs==0?"—":F(diff/pairs)+" мс")+"  /  "+F(100.0*list.Count(a=>double.IsNaN(a.Ping))/list.Count)+" %";
 }
 void StartMeters(){
  System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged+=AddressChanged;
  fast.Tick+=delegate{FastMeter();};fast.Start();Closed+=delegate{fast.Stop();};
 }
 async void FastMeter(){
  CanaryTick();CheckTunnel();
  var captured=now;
  if(measuring||paused||captured==null||captured.Nic==null){quick=null;return;}
  measuring=true;
  try{
   var sample=await Task.Run(()=>{var st=captured.Nic.GetIPStatistics();return new Sample{Id=captured.Id,Rx=st.BytesReceived,Tx=st.BytesSent};});
   if(now==null||now.Id!=sample.Id||paused)return;
   sample.Rates(quick);
   if(quick!=null&&sample.Up>=10&&sample.Up>3*Math.Max(1,quick.Up)&&quick.Id==sample.Id){Chirp();Anomaly("Скачок отдачи",F(sample.Up)+" Мбит/с",false);}
   quick=sample;
   if(IsVisible&&page==0)return;
   if(!double.IsNaN(sample.Down)&&!double.IsNaN(sample.Up)){
    now.Down=sample.Down;now.Up=sample.Up;
    RefreshMeter();
    if(mini!=null&&mini.IsVisible&&!widgetOptions.ShowPing)RefreshRate();
    if(IsVisible&&page==0&&liveDown!=null){liveDown.Text=F(sample.Down);liveUp.Text=F(sample.Up);}
   }
  }catch(NetworkInformationException){}catch(InvalidOperationException){}finally{measuring=false;}
 }
 TextBlock liveDown,liveUp;
 void Chirp(){
  if(!sonar||previewOnly||(DateTime.Now-lastSound).TotalSeconds<10)return;
  lastSound=DateTime.Now;System.Media.SystemSounds.Asterisk.Play();
 }
 void Anomaly(string title,string text,bool warn){
  Note(title,text);
  if(previewOnly)return;
  if(warn){
   warningText=title;warningUntil=DateTime.Now.AddSeconds(18);
   Alert(title+". "+text);
   foreach(var panel in new[]{mini==null?null:mini.Content as Border}){
    if(panel==null)continue;
    var brush=new SolidColorBrush(((SolidColorBrush)B(edge)).Color);
    panel.BorderBrush=brush;
    var a=new ColorAnimation(Colors.Red,TimeSpan.FromMilliseconds(450)){AutoReverse=true,RepeatBehavior=new RepeatBehavior(4)};
    if(MotionEnabled)brush.BeginAnimation(SolidColorBrush.ColorProperty,a);
   }
  }
  if(!exportAnomalies)return;
  try{
   var file=Path.Combine(Path.GetDirectoryName(config),"anomalies.csv");
   Directory.CreateDirectory(Path.GetDirectoryName(config));
   if(File.Exists(file)&&new FileInfo(file).Length>524288)File.WriteAllText(file,"");
   File.AppendAllText(file,DateTime.Now.ToString("s")+","+Cell(title)+","+Cell(text)+Environment.NewLine,Encoding.UTF8);
  }catch{exportAnomalies=false;Note("Журнал","Ошибка записи CSV");}
 }
 static string WifiKey(Sample s){
  return "wifi-"+BitConverter.ToString(Encoding.UTF8.GetBytes(s.Ssid));
 }
 void SecurityMonitor(Sample s){
  if(s==null||!s.Wifi||string.IsNullOrEmpty(s.Ssid)||!string.IsNullOrEmpty(s.Tunnel)){
   profileMessage=null;pendingProfile=null;return;
  }
  var router=s.Devices.FirstOrDefault(d=>d.Ip==s.Gateway&&d.Mac!="—");
  if(router==null||string.IsNullOrWhiteSpace(s.PrivacyDns)){profileMessage=null;pendingProfile=null;return;}
  string key=WifiKey(s);
  string dns=string.Join(",",s.PrivacyDns.Split(',').Select(v=>v.Trim()).OrderBy(v=>v));
  string profile=s.Auth+"/"+s.Cipher+"|"+s.Gateway+"|"+router.Mac+"|"+dns;
  string candidate=key+"|"+profile;
  if(pendingProfile!=candidate){profileMessage=null;pendingProfile=candidate;profileSamples=1;return;}
  if(++profileSamples!=3)return;
  string known;
  // Older releases stored only the radio address and security mode.
  if(!labels.TryGetValue(key,out known)||known.Split('|').Length!=4){
   labels[key]=profile;Persist();return;
  }
  if(known==profile)return;
  var before=known.Split('|');
  var after=profile.Split('|');
  var parts=new List<string>();
  if(before[0]!=after[0])parts.Add(Bi("защита Wi-Fi","Wi-Fi security"));
  if(before[1]!=after[1]||before[2]!=after[2])parts.Add(Bi("роутер","router"));
  if(before[3]!=after[3])parts.Add(Bi("поиск адресов сайтов","website address lookup"));
  string change=Bi("Изменения · ","Changed · ")+string.Join(", ",parts);
  profileMessage=change;
  if(!reportedProfiles.Add(candidate))return;
  Anomaly(change,Bi("Если ты ничего не менял, проверь эту сеть.","Check this network if the change was unexpected."),true);
 }
 static string AuthName(int a){
  switch(a){case 1:return "Open";case 2:return "Shared";case 3:return "WPA";case 4:return "WPA-PSK";case 6:return "WPA2";case 7:return "WPA2-PSK";case 8:case 11:return "WPA3 Enterprise";case 9:return "WPA3 SAE";case 10:return "OWE";default:return "Auth "+a;}
 }
 static string CipherName(int c){
  switch(c){case 0:return "Без шифрования";case 1:case 5:case 257:return "WEP";case 2:return "TKIP";case 4:return "CCMP";case 8:return "GCMP";case 9:return "GCMP-256";case 10:return "CCMP-256";default:return "Cipher "+c;}
 }
 void MonitorPage(){
  StackPanel p;var dialog=Popup("Контроль сети",out p);var s=now;
  p.Children.Add(Pair("Джиттер / потери",Stats(history)));
  if(s!=null&&s.Wifi){
   p.Children.Add(Pair("Wi-Fi",string.IsNullOrEmpty(s.Ssid)?"Нет доступа":s.Ssid));
   p.Children.Add(Pair("BSSID",s.Bssid??"—"));
   p.Children.Add(Pair("Канал / частота",(s.Channel>0?s.Channel.ToString():"—")+" / "+(s.MHz>0?s.MHz+" МГц":"—")));
   p.Children.Add(Pair("Защита",s.Auth==0?"—":AuthName(s.Auth)+" · "+CipherName(s.Cipher)));
  }
  p.Children.Add(Desc(Bi("Запоминаю настройки Wi-Fi на этом ПК. Предупрежу, если они изменятся и изменение подтвердится.","Wi-Fi settings stay on this PC. Pinglo alerts you after a change persists.")));
  var sound=new CheckBox{Content="Звук при новом устройстве или скачке отдачи",IsChecked=sonar,Foreground=B(fg)};
  var csv=new CheckBox{Content="Запись аномалий в локальный CSV",IsChecked=exportAnomalies,Foreground=B(fg),Margin=M(10,12)};
  p.Children.Add(sound);p.Children.Add(csv);
  p.Children.Add(Line(Btn("Сохранить",()=>{sonar=sound.IsChecked==true;exportAnomalies=csv.IsChecked==true;Persist();dialog.Close();},true),Btn("Забыть точки Wi-Fi",()=>{foreach(var k in labels.Keys.Where(k=>k.StartsWith("wifi-")).ToArray())labels.Remove(k);pendingProfile=null;reportedProfiles.Clear();Persist();dialog.Close();})));
  p.Children.Add(Line(Btn("Процессы",()=>{dialog.Close();AuditPage();}),Btn("IP и DNS",()=>ConnectionTests(dialog)),Btn("Правила Pinglo",()=>RulesDialog(dialog))));
  p.Children.Add(Btn(armedTunnel==null?"VPN · Настроить блокировку…":"VPN · Отключить наблюдение",()=>ArmVpn(dialog)));
  dialog.MaxHeight=SystemParameters.WorkArea.Height*.94;
  dialog.Content=null;dialog.Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  dialog.ShowDialog();
 }
}
internal static class SampleRange{
 internal static IEnumerable<Sample> TakeLastCompat(this IEnumerable<Sample> items,int count){return items.Reverse().Take(count).Reverse();}
}
}
