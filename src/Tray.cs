using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Threading.Tasks;
using System.Net;
using Forms=System.Windows.Forms;
namespace Pulse{
internal partial class MainWindow{
 Forms.NotifyIcon tray;
 Forms.ToolStripMenuItem notificationMenu;
 bool notify=true,exiting;
 DateTime lastWarning=DateTime.MinValue;
 int slow,loss;
 string dnsResult="Ещё не проверяли";
 bool dnsRunning;
 void SetUp(){
  LoadWeek();SetupDock();StartMeters();
  try{
   tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath),Text="Pinglo 2.8.0",Visible=true};
   tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)ToggleMini();};
   var menu=new Forms.ContextMenuStrip();
   menu.Items.Add("Открыть Pinglo",null,(s,e)=>Restore());
   menu.Items.Add("LAN · Кэш устройств",null,(s,e)=>OpenLan());
   menu.Items.Add("Строка на панели задач",null,(s,e)=>DockCommand());
   menu.Items.Add("Мини-виджет",null,(s,e)=>ToggleMini());
   notificationMenu=new Forms.ToolStripMenuItem("Уведомления"){CheckOnClick=true,Checked=notify};
   notificationMenu.CheckedChanged+=delegate{
    if(notify==notificationMenu.Checked)return;
    SetNotifications(notificationMenu.Checked);Persist();
   };
   menu.Items.Add(notificationMenu);
   menu.Items.Add("Выйти",null,(s,e)=>Close());
   tray.ContextMenuStrip=menu;
  }catch{if(tray!=null)tray.Dispose();tray=null;}
  // Give Windows cold UI pages back once after minimization, never on a polling loop.
  var idle=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
  idle.Tick+=delegate{
   idle.Stop();
   if(IsVisible||exiting||configuringMini)return;
   try{using(var proc=System.Diagnostics.Process.GetCurrentProcess())WinApiHelper.EmptyWorkingSet(proc.Handle);}catch(System.ComponentModel.Win32Exception){}
  };
  IsVisibleChanged+=delegate{idle.Stop();if(!IsVisible&&!exiting)idle.Start();};
  Closed+=delegate{idle.Stop();};
  StateChanged+=delegate{if(WindowState==WindowState.Minimized&&tray!=null)Hide();};
  Closed+=delegate{exiting=true;SaveWeek();if(mini!=null)mini.Close();if(tray!=null){tray.Visible=false;tray.Dispose();}};
 }
 void Restore(){
  if(mini!=null&&(!widgetOptions.Pinned||DockVisible))Collapse(true);Show();WindowState=WindowState.Normal;Activate();Draw();
 }
 void SetNotifications(bool enabled){
  if(notify==enabled)return;
  notify=enabled;slow=loss=0;
  if(notificationMenu!=null&&notificationMenu.Checked!=enabled)notificationMenu.Checked=enabled;
 }
 void Alert(string msg){
  if(notify&&tray!=null){try{tray.ShowBalloonTip(4500,"Pinglo",msg,Forms.ToolTipIcon.Info);}catch(System.ComponentModel.Win32Exception){}}
 }
 void RefreshTray(){
  RefreshIsland();
  if(mini!=null&&mini.IsVisible)RefreshMini();
  if(tray==null)return;
  string tip=paused?"Pinglo · Пауза":now==null?"Pinglo · Нет сети":"↓ "+F(now.Down)+"  ↑ "+F(now.Up)+" Мбит/с   ·   "+F(now.Ping)+" мс";
  tray.Text=tip.Substring(0,Math.Min(63,tip.Length));
 }
 string SampleWarning(Sample sample,DateTime at){
  int threshold=widgetOptions.AlertThreshold;
  slow=sample!=null&&sample.Probe&&sample.Ping>threshold?slow+1:0;
  loss=sample!=null&&sample.Probe&&double.IsNaN(sample.Ping)?loss+1:0;
  if((slow!=3&&loss!=3)||(at-lastWarning).TotalMinutes<5)return null;
  lastWarning=at;
  return slow==3?"Пинг до роутера выше "+threshold+" мс три замера подряд.":"Роутер не ответил три раза подряд.";
 }
 string Firewall(){
  object policy=null;
  try{
   var type=Type.GetTypeFromProgID("HNetCfg.FwPolicy2");policy=Activator.CreateInstance(type);
   dynamic f=policy;
   int profiles=f.CurrentProfileTypes;
   int off=0;
   foreach(int flag in new[]{1,2,4})if((profiles&flag)!=0&&!f.FirewallEnabled[flag])off++;
   return profiles==0?"Нет данных":off==0?"Включён":"Есть отключённый профиль";
  }catch{return "Нет данных";}finally{if(policy!=null)System.Runtime.InteropServices.Marshal.ReleaseComObject(policy);}
 }
 const string Releases="https://github.com/Elae7/Pulse/releases/latest";
 static string WebCheck(bool update){
  var sw=System.Diagnostics.Stopwatch.StartNew();
  try{
   var request=(HttpWebRequest)WebRequest.Create(update?Releases:"https://example.org/");
   request.AllowAutoRedirect=false;request.Method="HEAD";request.Timeout=6000;request.UserAgent="Pinglo/2.8.0";
   using(var response=(HttpWebResponse)request.GetResponse()){
    if(!update)return response.StatusCode==HttpStatusCode.OK?"HTTPS  ·  Сайт ответил за "+sw.ElapsedMilliseconds+" мс":"HTTPS  ·  Ответ "+(int)response.StatusCode;
    var target=response.Headers["Location"];
    Version latest;
    if(target!=null&&Version.TryParse(target.Substring(target.LastIndexOf('/')+1).TrimStart('v'),out latest)){
     var current=typeof(MainWindow).Assembly.GetName().Version;
     return latest>current?"Доступна версия "+latest+"   ·   Открой релизы":"Новых версий нет   ·   GitHub "+latest;
    }
   }
  }catch(WebException){}catch(System.IO.IOException){}
  return update?"Версию проверить не удалось. Открой релизы.":"HTTPS  ·  Нет ответа от example.org. Попробуй позже.";
 }
 void Tools(){
  StackPanel p;var w=Popup("Проверить доступ к сайту",out p);
  p.Children.Add(Pair("Брандмауэр Windows",Firewall()));
  p.Children.Add(Desc("Проверяются активные профили Windows. Состояние сторонних средств защиты здесь не учитывается."));
  p.Children.Add(T("Тестовый сайт  /  example.org",16,fg,true));
  var result=Desc(dnsResult);p.Children.Add(result);
  Button web=null,test=null;test=Btn("Найти адрес сайта",async ()=>{
   if(dnsRunning)return;
   dnsRunning=true;web.IsEnabled=false;test.IsEnabled=false;var id=now==null?"":now.Id;
   result.Text="Проверяю…";
   try{
    var sw=System.Diagnostics.Stopwatch.StartNew();
    var lookup=Dns.GetHostAddressesAsync("example.org");
    if(await Task.WhenAny(lookup,Task.Delay(5000))!=lookup)dnsResult="Ответ не получен за 5 секунд";
    else dnsResult=(await lookup).Length>0?"Адрес сайта найден за "+sw.ElapsedMilliseconds+" мс":"Адрес сайта не найден";
   }catch{dnsResult="Не удалось найти адрес сайта";}
   if(now==null||id!=now.Id)dnsResult="Подключение изменилось. Повторите проверку.";
   else Note("Проверка DNS",dnsResult);
   result.Text=dnsResult;dnsRunning=false;web.IsEnabled=true;test.IsEnabled=true;
  },true);
  web=Btn("Проверить ответ сайта",async ()=>{
   web.IsEnabled=false;test.IsEnabled=false;result.Text="Проверяю example.org…";
   result.Text=await Task.Run(()=>WebCheck(false));web.IsEnabled=true;test.IsEnabled=true;
  });
  p.Children.Add(Line(test,web));
  p.Children.Add(Desc("Первая кнопка находит адрес example.org через DNS. Вторая проверяет ответ этого сайта по HTTPS через Windows. Обе проверки запускаются только по кнопке."));
  p.Children.Add(Btn(notify?"Уведомления включены":"Уведомления выключены",()=>{SetNotifications(!notify);Persist();w.Close();},notify));
  w.ShowDialog();
 }
}
}
