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
 Window mini;
 bool notify=true,pin,exiting;
 DateTime lastWarning=DateTime.MinValue;
 int slow,loss;
 string dnsResult="Ещё не проверяли";
 bool dnsRunning;
 void SetUp(){
  LoadWeek();
  try{
   tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath),Text="Pinglo 2.6.2",Visible=true};
   tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)ToggleMini();};
   var menu=new Forms.ContextMenuStrip();
   menu.Items.Add("Открыть Pinglo",null,(s,e)=>Restore());
   menu.Items.Add("Мини-виджет",null,(s,e)=>ToggleMini());
   var alarm=new Forms.ToolStripMenuItem("Уведомления"){CheckOnClick=true,Checked=notify};
   alarm.CheckedChanged+=delegate{notify=alarm.Checked;Persist();};
   menu.Items.Add(alarm);
   menu.Items.Add("Выйти",null,(s,e)=>Close());
   tray.ContextMenuStrip=menu;
  }catch{if(tray!=null)tray.Dispose();tray=null;}
  StateChanged+=delegate{if(WindowState==WindowState.Minimized&&tray!=null)Hide();};
  Closed+=delegate{exiting=true;SaveWeek();if(mini!=null)mini.Close();if(tray!=null){tray.Visible=false;tray.Dispose();}};
 }
 void Restore(){
  if(mini!=null&&!pin)mini.Hide();Show();WindowState=WindowState.Normal;Activate();Draw();
 }
 void ToggleMini(){
  if(mini!=null&&mini.IsVisible){mini.Hide();return;}
  if(mini==null){
   mini=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,Topmost=true,ResizeMode=ResizeMode.NoResize,Width=312,SizeToContent=SizeToContent.Height,FontFamily=FontFamily};
   mini.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)mini.DragMove();};
   mini.Deactivated+=delegate{if(!exiting&&!pin&&mini.IsVisible)mini.Hide();};
   mini.KeyDown+=(s,e)=>{if(e.Key==Key.Escape)mini.Hide();};
   mini.Closing+=(s,e)=>{if(!exiting){e.Cancel=true;mini.Hide();}};
  }
  mini.Content=MiniBody();
  mini.Measure(new Size(312,double.PositiveInfinity));
  var area=SystemParameters.WorkArea;
  mini.Left=area.Right-324;mini.Top=area.Bottom-mini.DesiredSize.Height-12;
  mini.Show();mini.Top=Math.Max(area.Top,area.Bottom-mini.ActualHeight-12);mini.Activate();
 }
 Border MiniBody(){
  var title=Between(T("Pinglo",17,fg,true),Line(Btn(pin?"Открепить":"Закрепить",()=>{pin=!pin;mini.Content=MiniBody();},pin),Btn("×",()=>mini.Hide())));
  var speed=Between(T("↓  "+(now==null?"—":F(now.Down)),21,purple,true),T("↑  "+(now==null?"—":F(now.Up)),21,blue,true));speed.Margin=M(12,2);
  var list=history.Skip(Math.Max(history.Count-24,0)).ToList();
  var plot=new Plot(list.Select(x=>x.Down).ToArray(),null,purple,blue,sub,edge){Height=32,Margin=M(5,8)};
  string info=paused?"Пауза":now==null?"Нет сети":F(now.Ping)+" мс   ·   "+(now.Wifi?"Wi-Fi  "+F(now.Signal)+" %":"Ethernet");
  return Frost(PanelBox(Stack(title,speed,T("Мбит/с  ·  график загрузки",11,sub),plot,Between(T(info,12,sub),Btn("Открыть",Restore,true))),14),purple);
 }
 void Alert(string msg){
  if(notify&&tray!=null){try{tray.ShowBalloonTip(4500,"Pinglo",msg,Forms.ToolTipIcon.Info);}catch(System.ComponentModel.Win32Exception){}}
 }
 void RefreshTray(){
  if(mini!=null&&mini.IsVisible)mini.Content=MiniBody();
  if(tray==null)return;
  string tip=paused?"Pinglo · Пауза":now==null?"Pinglo · Нет сети":"↓ "+F(now.Down)+"  ↑ "+F(now.Up)+" Мбит/с   ·   "+F(now.Ping)+" мс";
  tray.Text=tip.Substring(0,Math.Min(63,tip.Length));
  if(paused)return;
  slow=now!=null&&now.Ping>100?slow+1:0;
  loss=now!=null&&now.Probe&&double.IsNaN(now.Ping)?loss+1:0;
  if((slow==3||loss==3)&&(DateTime.Now-lastWarning).TotalMinutes>=5){
   Alert(slow==3?"Задержка до шлюза выше 100 мс три замера подряд.":"Шлюз не ответил три раза подряд. Возможна фильтрация ICMP.");
   lastWarning=DateTime.Now;
  }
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
   request.AllowAutoRedirect=false;request.Method="HEAD";request.Timeout=6000;request.UserAgent="Pinglo/2.6.2";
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
  p.Children.Add(Btn(notify?"Уведомления включены":"Уведомления выключены",()=>{notify=!notify;Persist();if(tray!=null)((Forms.ToolStripMenuItem)tray.ContextMenuStrip.Items[2]).Checked=notify;w.Close();},notify));
  w.ShowDialog();
 }
}
}
