using System;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;

namespace Pulse {
internal partial class MainWindow {
 const string RulePrefix="Pinglo / ";
 string armedTunnel,protectedNic,protectedName;
 static bool Elevated(){
  using(var identity=WindowsIdentity.GetCurrent())return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
 }
 static bool CanBlock(string path){
  return !string.IsNullOrEmpty(path)&&Path.IsPathRooted(path)&&path.Length>3&&path[1]==':'&&path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&
   !path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase)&&File.Exists(path);
 }
 static dynamic Policy(){return Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2",true));}
 static void AddBlock(string app,string adapter){
  if(!Elevated()||((app==null)==(adapter==null)))throw new InvalidOperationException();
  dynamic rules=Policy().Rules;
  dynamic rule=Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule",true));
  rule.Name=RulePrefix+(app==null?"VPN "+adapter:Path.GetFileName(app))+" / "+Guid.NewGuid().ToString("N").Substring(0,8);
  rule.Description=app??adapter;rule.Direction=2;rule.Action=0;rule.Profiles=0x7fffffff;
  if(app!=null){
   if(!CanBlock(app))throw new InvalidOperationException();
   rule.ApplicationName=app;
  }else{
   if(string.IsNullOrWhiteSpace(adapter))throw new InvalidOperationException();
   rule.Interfaces=new object[]{adapter};
   var scope=(Array)rule.Interfaces;
   if(scope==null||scope.Length!=1||!adapter.Equals(scope.GetValue(0)))throw new InvalidOperationException();
  }
  rule.Enabled=true;rules.Add(rule);
 }
 static bool NeedAdmin(Window owner){
  if(Elevated())return false;
  MessageBox.Show(owner,"Для изменения правил закрой Pinglo и запусти от имени администратора. Правила не изменены.");return true;
 }
 void BlockProgram(Window owner,string path){
  if(NeedAdmin(owner)||!CanBlock(path))return;
  if(MessageBox.Show(owner,"Запретить исходящие подключения для всех запусков этого файла?\n"+path+"\nПравило останется после закрытия Pinglo. Отмена в «Правила Pinglo».","Брандмауэр Windows",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  try{AddBlock(path,null);MessageBox.Show(owner,"Правило добавлено. Его действие зависит от политики Windows.");}
  catch{MessageBox.Show(owner,"Не удалось добавить правило. Проверь брандмауэр Windows.");}
 }
 void RulesDialog(Window owner){
  StackPanel p;var dialog=Popup("Правила Pinglo",out p);dialog.Owner=owner;
  p.Children.Add(Desc("Исходящие подключения. Здесь можно удалить правила, созданные Pinglo."));
  var rows=Stack();
  try{
   foreach(dynamic item in Policy().Rules){
    string name=item.Name;
    if(!name.StartsWith(RulePrefix,StringComparison.Ordinal)||item.Direction!=2||item.Action!=0)continue;
    string key=name;
    var row=Between(T(name,13,fg),Btn("Удалить",()=>{
     if(NeedAdmin(dialog))return;
     if(MessageBox.Show(dialog,"Удалить правило "+key+"?","Брандмауэр",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
     try{Policy().Rules.Remove(key);dialog.Close();}catch{MessageBox.Show(dialog,"Не удалось удалить правило.");}
    }));
    row.ToolTip=(string)item.Description;row.Margin=M(5);rows.Children.Add(row);
   }
   if(rows.Children.Count==0)rows.Children.Add(Desc("Правил пока нет."));
  }catch{rows.Children.Add(Desc("Windows не вернула список."));}
  p.Children.Add(new ScrollViewer{Content=rows,Height=220});dialog.ShowDialog();
 }
 void ArmVpn(Window owner){
  if(armedTunnel!=null){armedTunnel=null;owner.Close();return;}
  if(NeedAdmin(owner))return;
  var s=now;
  if(s==null||s.Nic==null||string.IsNullOrEmpty(s.Tunnel)||s.Tunnel=="Нет данных"){MessageBox.Show(owner,"Сначала подключи VPN.");return;}
  try{
   var nic=NetworkInterface.GetAllNetworkInterfaces().SingleOrDefault(n=>n.Name==s.Tunnel&&n.OperationalStatus==OperationalStatus.Up&&n.Id!=s.AdapterId);
   if(nic==null){MessageBox.Show(owner,"Нужен один активный VPN и отдельный основной адаптер.");return;}
   if(MessageBox.Show(owner,"Если адаптер "+nic.Name+" отключится, Pinglo попробует запретить весь исходящий трафик через "+s.Nic.Name+". Это может помешать повторному подключению VPN.\n\nПроверка при смене адреса и раз в секунду, возможна утечка до блокировки. Правило сохранится при выходе. Удаление в «Контроль → Правила Pinglo». Включить до первого срабатывания или выхода?","VPN · Блокировка",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   protectedNic=s.AdapterId;protectedName=s.Nic.Name;armedTunnel=nic.Id;owner.Close();
  }catch{MessageBox.Show(owner,"Не удалось выбрать адаптер.");}
 }
 void NetworkChangeCleanup(){NetworkChange.NetworkAddressChanged-=AddressChanged;NetworkChange.NetworkAvailabilityChanged-=AddressChanged;}
 void AddressChanged(object sender,EventArgs e){
  SignalNetworkMeasurementChange();
  if(Dispatcher.HasShutdownStarted)return;
  Dispatcher.BeginInvoke(new Action(()=>{
   if(exiting)return;
   HandleNetworkMeasurementChange();
   if(canary!=null){EndCanary("Адрес сети изменился");RefreshPro();}
   CheckTunnel();
  }));
 }
 void CheckTunnel(){
  if(armedTunnel==null||previewOnly)return;
  try{
   var all=NetworkInterface.GetAllNetworkInterfaces();
   if(all.Any(n=>n.Id==armedTunnel&&n.OperationalStatus==OperationalStatus.Up))return;
   armedTunnel=null;
   if(!all.Any(n=>n.Id==protectedNic&&n.Name==protectedName))throw new InvalidOperationException();
   AddBlock(null,protectedName);Anomaly("Отключение VPN","Добавлено правило для "+protectedName+". Удали его в «Контроль → Правила Pinglo».",true);
  }catch{armedTunnel=null;Anomaly("VPN · Ошибка","Проверь соединение и правила вручную. Блокировка не подтверждена.",true);}
 }
}
}
