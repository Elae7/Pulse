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
 ShellMeter tray;
 Forms.ToolStripMenuItem notificationMenu;
 bool notify=true,exiting;
 DateTime lastWarning=DateTime.MinValue;
 int slow,loss;
 string dnsResult="Ещё не проверяли";
 bool dnsRunning;
 readonly System.Windows.Threading.DispatcherTimer idle=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
 void ScheduleIdle(){idle.Stop();if(!IsVisible&&!exiting)idle.Start();}
 void SetUp(){
  LoadWeek();StartMeters();
  try{
   tray=new ShellMeter(new System.Windows.Interop.WindowInteropHelper(this).Handle);
   var menu=new Forms.ContextMenuStrip();
   menu.Items.Add("Открыть Pinglo",null,(s,e)=>Restore());
   menu.Items.Add("Pro · Инструменты",null,(s,e)=>{Restore();OpenLab(4);});
   menu.Items.Add("Устройства в сети",null,(s,e)=>OpenLan());
   var dockItem=menu.Items.Add("Виджет",null,(s,e)=>DockCommand());
   menu.Opening+=delegate{
    foreach(Forms.ToolStripItem item in menu.Items)if(item.Tag is string)item.Text=L((string)item.Tag);
    dockItem.Text=L(DockVisible?"Отделить виджет":"Встроить в трей");enterDelay.Stop();CollapseIfHover();
   };
   menu.Items.Add("Мини-виджет",null,(s,e)=>ToggleMini());
   notificationMenu=new Forms.ToolStripMenuItem("Уведомления"){CheckOnClick=true,Checked=notify};
   notificationMenu.CheckedChanged+=delegate{
    if(notify==notificationMenu.Checked)return;
    SetNotifications(notificationMenu.Checked);Persist();
   };
   menu.Items.Add(notificationMenu);
   menu.Items.Add("Выйти",null,(s,e)=>Close());
   foreach(Forms.ToolStripItem item in menu.Items)item.Tag=item.Text;
   tray.Menu=menu;
   SetupDock();
  }catch{if(tray!=null)tray.Dispose();tray=null;}
  // Release unused dashboard pages after a change of window state, never on a polling loop.

  idle.Tick+=delegate{
   idle.Stop();
   if(IsVisible||exiting||configuringMini)return;
   if(Content!=null&&page==0){
    Content=null;body=null;view=null;signal=null;tiles.Clear();
    liveDown=liveUp=null;currentPlot=null;diagnosisHistory=null;externalButton=null;
   }
   try{using(var proc=System.Diagnostics.Process.GetCurrentProcess())WinApiHelper.EmptyWorkingSet(proc.Handle);}catch(System.ComponentModel.Win32Exception){}
  };
  IsVisibleChanged+=delegate{ScheduleIdle();};
  Closed+=delegate{idle.Stop();};
  StateChanged+=delegate{if(WindowState==WindowState.Minimized&&tray!=null&&tray.Ready)Hide();};
  Closed+=delegate{exiting=true;SaveWeek();if(mini!=null)mini.Close();if(tray!=null){tray.Dispose();}};
 }
 void Restore(){
  if(mini!=null&&(!widgetOptions.Pinned||DockVisible))Collapse(true);
  bool wasHidden=!IsVisible;
  Show();WindowState=WindowState.Normal;Activate();Draw();
  if(wasHidden)FadeIn(body);
 }
 void SetNotifications(bool enabled){
  if(notify==enabled)return;
  notify=enabled;slow=loss=0;
  if(notificationMenu!=null&&notificationMenu.Checked!=enabled)notificationMenu.Checked=enabled;
 }
 void Alert(string msg){
  if(notify&&tray!=null){try{tray.Notify(L(msg));}catch(System.ComponentModel.Win32Exception){}}
 }
 void RefreshTray(){
  RefreshMeter();
  if(mini!=null&&mini.IsVisible)RefreshMini();
 }
 string SampleWarning(Sample sample,DateTime at){
  int threshold=widgetOptions.AlertThreshold;
  slow=sample!=null&&sample.Probe&&sample.Ping>threshold?slow+1:0;
  loss=sample!=null&&sample.Probe&&double.IsNaN(sample.Ping)?loss+1:0;
  if((slow!=3&&loss!=3)||(at-lastWarning).TotalMinutes<5)return null;
  lastWarning=at;
  return slow==3?L("Пинг до роутера выше ")+threshold+L(" мс три замера подряд."):"Роутер не ответил три раза подряд. Если сайты тоже недоступны, проверь Wi-Fi или кабель.";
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
 static readonly string ReleaseVersion=typeof(MainWindow).Assembly.GetName().Version.ToString(3);
 static bool IsNewerRelease(Version candidate){
  var current=typeof(MainWindow).Assembly.GetName().Version;
  return new Version(candidate.Major,candidate.Minor,Math.Max(0,candidate.Build))>
    new Version(current.Major,current.Minor,current.Build);
 }
 static string WebCheck(bool update){
  var sw=System.Diagnostics.Stopwatch.StartNew();
  try{
   var request=(HttpWebRequest)WebRequest.Create(update?Releases:"https://example.org/");
   request.AllowAutoRedirect=false;request.Method="HEAD";request.Timeout=6000;request.UserAgent="Pinglo/"+ReleaseVersion;
   using(var response=(HttpWebResponse)request.GetResponse()){
    if(!update)return response.StatusCode==HttpStatusCode.OK?"HTTPS  ·  Сайт ответил за "+sw.ElapsedMilliseconds+" мс":"HTTPS  ·  Ответ "+(int)response.StatusCode;
    var target=response.Headers["Location"];
    Version latest;
    if(target!=null&&Version.TryParse(target.Substring(target.LastIndexOf('/')+1).TrimStart('v'),out latest)){
     return IsNewerRelease(latest)?L("Доступна версия ")+latest+L("   ·   Открой релизы"):L("Новых версий нет   ·   GitHub ")+latest;
    }
   }
  }catch(WebException){}catch(System.IO.IOException){}
  return update?L("Версию проверить не удалось. Открой релизы."):"HTTPS  ·  Нет ответа от example.org. Попробуй позже.";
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
