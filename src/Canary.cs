using System;
using System.Net;
using System.Management;
using System.Threading.Tasks;
using System.Net.Sockets;
using System.Windows;

namespace Pulse {
internal partial class MainWindow {
 TcpListener canary;
 string canaryNetwork,canaryAddress,canaryNote="Одно входящее подключение";
 DateTime expires;
 static bool HomeAddress(IPAddress ip){
  if(ip==null||ip.AddressFamily!=AddressFamily.InterNetwork)return false;
  byte[] a=ip.GetAddressBytes();
  return a[0]==10||(a[0]==172&&a[1]>=16&&a[1]<=31)||(a[0]==192&&a[1]==168);
 }
 static int ProfileCategory(int index){
  try{
   using(var query=new ManagementObjectSearcher(@"root\StandardCimv2","SELECT NetworkCategory FROM MSFT_NetConnectionProfile WHERE InterfaceIndex = "+index))
   using(var rows=query.Get()){
    int category=-1;
    foreach(ManagementObject row in rows)using(row){
     if(category!=-1||row["NetworkCategory"]==null)return -1;
     category=Convert.ToInt32(row["NetworkCategory"]);
    }
    return category;
   }
  }catch{return -1;}
 }
 static bool PrivateProfile(Sample s){
  try{return ProfileCategory(s.Nic.GetIPProperties().GetIPv4Properties().Index)==1;}
  catch{return false;}
 }
 DateTime profileDue;
 async void RecheckCanary(){
  var active=canary;var sample=now;profileDue=DateTime.UtcNow.AddSeconds(10);
  if(!await Task.Run(()=>PrivateProfile(sample))&&active==canary){
   EndCanary("Частный профиль не подтверждён");RefreshPro();
  }
 }
 void EndCanary(string note){
  var old=canary;canary=null;
  if(old!=null)old.Stop();
  canaryNote=note;
 }
 void CanaryTick(){
  if(canary==null)return;
  string why=null;
  try{
   if(DateTime.UtcNow>=expires)why="15 минут истекли";
   else if(paused||now==null||now.Id!=canaryNetwork||now.Ip!=canaryAddress)why="Замеры остановлены или сеть сменилась";
   else if(canary.Pending()){
    string peer;
    using(var client=canary.AcceptTcpClient())peer=((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString();
    why="Подключение с "+peer;
   }
  }catch{why="Ошибка приёма";}
  if(why==null){if(DateTime.UtcNow>=profileDue)RecheckCanary();return;}
  EndCanary(why);
  Anomaly("Canary завершён",why,why.StartsWith("Подключение"));
  RefreshPro();
 }
 async void ToggleCanary(){
  if(canary!=null){EndCanary("Выключено вручную");RefreshPro();return;}
  var sample=now;IPAddress ip;
  if(previewOnly||paused||sample==null||!IPAddress.TryParse(sample.Ip,out ip)||!HomeAddress(ip)||!await Task.Run(()=>PrivateProfile(sample))){
   if(exiting)return;
   MessageBox.Show(this,"Нужно активное подключение с частным профилем Windows и локальным IPv4. Проверь, что замеры не на паузе.");return;
  }
  if(exiting||canary!=null||now==null||sample.Id!=now.Id)return;
  if(MessageBox.Show(this,"На "+ip+" откроется один случайный TCP-порт на 15 минут или до первого соединения. Содержимое не читается. Pinglo не меняет правила доступа. Брандмауэр может задержать или отклонить соединение. Контакт не доказывает взлом."+(notify?"":" Уведомления отключены, смотри ленту.")+"\n\nЗапустить в доверенной сети?","Canary",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  bool confirmed=await Task.Run(()=>PrivateProfile(sample));
  if(exiting||canary!=null)return;
  if(!confirmed||now==null||now.Id!=sample.Id||now.Ip!=sample.Ip||now.AdapterId!=sample.AdapterId||paused){
   MessageBox.Show(this,"Не удалось подтвердить сеть. Canary не запущен.");return;
  }
  try{
   canary=new TcpListener(ip,0);canary.ExclusiveAddressUse=true;canary.Start(1);
   canary.Server.Blocking=false;
   profileDue=DateTime.UtcNow.AddSeconds(10);canaryNetwork=sample.Id;canaryAddress=sample.Ip;expires=DateTime.UtcNow.AddMinutes(15);
   canaryNote=canary.LocalEndpoint+" до "+expires.ToLocalTime().ToString("HH:mm");
  }catch{EndCanary("Не удалось открыть порт");}
  RefreshPro();
 }
}
}
