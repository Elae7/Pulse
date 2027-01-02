using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Pulse {
internal class FlowRow {
 internal string App;
 internal double Down,Up;
 internal FlowRow(string app,double down,double up){App=app;Down=down;Up=up;}
 static Type Win(string name){return Type.GetType("Windows.Networking.Connectivity."+name+", Windows.Networking.Connectivity, ContentType=WindowsRuntime",true);}
 internal static List<FlowRow> Read(){
  // Resolve WinRT at runtime so the portable build needs no Windows SDK.
  var profile=Win("NetworkInformation").GetMethod("GetInternetConnectionProfile").Invoke(null,null);
  if(profile==null)throw new InvalidOperationException();
  var end=DateTimeOffset.UtcNow;
  var op=Win("ConnectionProfile").GetMethod("GetAttributedNetworkUsageAsync").Invoke(profile,new object[]{end.AddHours(-24),end,Activator.CreateInstance(Win("NetworkUsageStates"))});
  var item=Win("AttributedNetworkUsage");
  var resultType=typeof(IReadOnlyList<>).MakeGenericType(item);
  var ext=Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089").GetType("System.WindowsRuntimeSystemExtensions");
  var method=ext.GetMethods().First(m=>m.Name=="AsTask"&&m.IsGenericMethod&&m.GetParameters().Length==1&&m.GetParameters()[0].ParameterType.Name=="IAsyncOperation`1");
  var task=(Task)method.MakeGenericMethod(resultType).Invoke(null,new[]{op});
  if(!task.Wait(12000))throw new TimeoutException();
  var rows=new List<FlowRow>();
  foreach(var entry in (IEnumerable<object>)task.GetType().GetProperty("Result").GetValue(task,null)){
   Func<string,object> field=k=>item.GetProperty(k).GetValue(entry,null);
   string name=Convert.ToString(field("AttributionName"));
   if(string.IsNullOrWhiteSpace(name))name=Convert.ToString(field("AttributionId"));
   if(name.Contains("\\"))name=name.Substring(name.LastIndexOf('\\')+1);
   rows.Add(new FlowRow(string.IsNullOrWhiteSpace(name)?"Система":name,Convert.ToDouble(field("BytesReceived")),Convert.ToDouble(field("BytesSent"))));
  }
  return rows.GroupBy(r=>r.App,StringComparer.OrdinalIgnoreCase).Select(g=>new FlowRow(g.Key,g.Sum(x=>x.Down),g.Sum(x=>x.Up))).Where(r=>r.Down+r.Up>0).ToList();
 }
}
internal partial class MainWindow {
 List<FlowRow> flows=new List<FlowRow>();
 bool byUpload,flowBusy,privacyOnly;
 string flowTime {get{return DailyUsageStatus();}}
 Sample lastPrivacy;
 void WatchPrivacy(Sample s){
  if(s==null)return;
  var old=lastPrivacy;lastPrivacy=s;
  if(old==null)return;
  Action<string,string,string> compare=(label,a,b)=>{if(a!=b)Note(label,(string.IsNullOrEmpty(a)?"—":a)+" → "+(string.IsNullOrEmpty(b)?"—":b));};
  compare("DNS",old.PrivacyDns,s.PrivacyDns);compare("Шлюз",old.Gateway,s.Gateway);compare("VPN / туннель",old.Tunnel,s.Tunnel);
 }
 static bool PrivacyEvent(string name){return name=="DNS"||name=="Шлюз"||name=="VPN / туннель";}
 long flowTick;
 DateTime flowReadAt;
 int flowEpoch;
 bool flowFailed;
 void ClearDailyUsage(){
  flowEpoch++;flowTick=0;flowReadAt=DateTime.MinValue;flows.Clear();flowFailed=false;
 }
 bool UsageCurrent(int epoch,int network,string id){
  return !exiting&&epoch==flowEpoch&&network==NetworkRevision&&HasFreshSample&&now.Id==id;
 }
 string DailyUsageStatus(){
  if(!HasFreshSample)return paused?Bi("Замеры на паузе","Monitoring paused"):Bi("Жду подключения…","Waiting for a connection…");
  if(flowBusy)return Bi("Обновляю данные Windows…","Updating Windows usage…");
  if(flowFailed)return Bi("Windows не вернула статистику.","Windows usage unavailable.");
  if(flows.Count==0)return Bi("В Windows пока нет данных за сутки.","No usage data yet.");
  var stamp=flowTick==0?"":flowReadAt.ToString("HH:mm")+"  ·  ";
  return stamp+Bi("Данные Windows могут запаздывать","Windows usage may be delayed");
 }
 void LoadFlows(){ReadDailyUsage(false);}
 async void ReadDailyUsage(bool force){
  if(previewOnly||flowBusy||rateSession!=null||!TrafficVisible()||!HasFreshSample)return;
  if(!force&&flowTick!=0&&MeasurementTiming.Fresh(flowTick,flowReadAt,System.Diagnostics.Stopwatch.GetTimestamp(),DateTime.Now,60))return;
  int epoch=flowEpoch,network=NetworkRevision;var id=now.Id;
  flowBusy=true;
  UpdateDailyUsage();
  List<FlowRow> result=null;
  try{result=await Task.Run(()=>FlowRow.Read());}
  catch(Exception){result=null;}
  flowBusy=false;
  if(!UsageCurrent(epoch,network,id))return;
  flowTick=System.Diagnostics.Stopwatch.GetTimestamp();flowReadAt=DateTime.Now;
  flowFailed=result==null;flows=result??new List<FlowRow>();
  if(rateSession==null)UpdateDailyUsage();
 }
 void UpdateDailyUsage(){
  if(mini!=null&&mini.IsVisible&&CurrentMode==1)RefreshMini();
  if(page==6&&IsVisible&&WindowState!=WindowState.Minimized)DrawView(true);
 }
 void OpenConsole(int target){
  Navigate(target);
  if(target==6)LoadFlows();
 }
 static string Volume(double x){
  return x>=1073741824?F(x/1073741824)+Bi(" ГБ"," GiB"):x>=1048576?F(x/1048576)+Bi(" МБ"," MiB"):x>=1024?F(x/1024)+Bi(" КБ"," KiB"):F(x)+Bi(" Б"," B");
 }
 void ConsoleView(){
  var bar=ModeBar(false);bar.Margin=M(0,12);body.Children.Add(bar);
  var panel=Stack();body.Children.Add(PanelBox(panel));
  if(page==6){
   if(rateSession!=null){RatesPanel(panel);return;}
   var live=Btn(Bi("Скорость сейчас","Live speed"),StartRates,true,Bi("Windows может попросить разрешение","Windows may ask for permission"));
   live.IsEnabled=!paused&&!rateBusy;
   panel.Children.Add(Between(T(rateError!=""?rateError:Bi("По программам","By app"),15,fg,true),live));
   var update=Btn("Обновить",()=>ReadDailyUsage(true));update.IsEnabled=!flowBusy&&HasFreshSample;
   panel.Children.Add(Between(T(Bi("За сутки · Windows","24 hours · Windows"),14,sub,true),Line(Btn("↓ Загрузка",()=>{byUpload=false;Draw();},!byUpload),Btn("↑ Отдача",()=>{byUpload=true;Draw();},byUpload),update)));
   var stamp=T(flowTime,12,sub);stamp.Margin=M(8,4);
   panel.Children.Add(stamp);
   if(!HasFreshSample)return;
   var sorted=flows.OrderByDescending(row=>byUpload?row.Up:row.Down).ToList();
   double max=sorted.Count==0?1:Math.Max(1,byUpload?sorted[0].Up:sorted[0].Down);
   foreach(var row in sorted){
    var track=new Grid{Height=6,Background=B(edge),Margin=new Thickness(10,0,20,0)};
    double fraction=(byUpload?row.Up:row.Down)/max;
    track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(fraction,GridUnitType.Star)});
    track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1-fraction,GridUnitType.Star)});
    track.Children.Add(new Border{Background=B(byUpload?blue:purple)});
    bool leader=row==sorted[0]&&fraction>0;
    var line=Columns(new[]{2.1,2.4,1.3,1.3},T((leader?"★  ":"")+(row.App=="Система"?Bi("Система","System"):row.App),14,leader?green:fg,true),track,Mono("↓ "+Volume(row.Down),13,purple),Mono("↑ "+Volume(row.Up),13,blue));
    line.Margin=M(9,9);line.ToolTip=row.App;panel.Children.Add(line);
   }
   return;
  }
  bool privacy=page==7;
  if(privacy){
   var diff=NetworkDiff.Recent(incidentPoints);
   panel.Children.Add(T(Bi("Что изменилось","What changed"),20,fg,true));
   panel.Children.Add(CompactNote(Bi("Последние 5 минут · автоматически","Last 5 minutes · automatic")));
   panel.Children.Add(CompactNote(NetworkDiffSummary(diff)));
   panel.Children.Add(CompactNote(Bi("Pinglo только читает настройки. Изменения сами по себе не означают проблему.","Pinglo only reads settings. Changes alone do not indicate a problem.")));
   var technical=NetworkDiffDetails(diff);
   technical.Children.Add(T(Bi("Текущие параметры","Current settings"),14,fg,true));
   if(now!=null){
    foreach(var item in new[]{new[]{"DNS",now.PrivacyDns},new[]{"Шлюз",now.Gateway},new[]{"VPN / туннель",now.Tunnel}}){
     var val=T(string.IsNullOrEmpty(item[1])?"—":item[1],14,purple,true);val.TextWrapping=TextWrapping.Wrap;
     var info=Columns(new[]{1.0,4},T(item[0],13,sub),val);info.Margin=M(6,5);technical.Children.Add(info);
    }
   }else technical.Children.Add(Desc("Нет подключения"));
   technical.Children.Add(Desc("DNS и шлюз выбранного адаптера. Туннели определяются по типу и имени. Это не проверка защиты VPN."));
   technical.Children.Add(T(Bi("Журнал изменений","Change log"),14,fg,true));
   var privacyItems=log.Where(e=>PrivacyEvent(e.Item2)).ToList();
   if(privacyItems.Count==0)technical.Children.Add(Desc(Bi("Нет записей за текущий сеанс.","No entries this session.")));
   foreach(var e in privacyItems){
    var val=T(e.Item3,13,fg);val.TextWrapping=TextWrapping.Wrap;
    var line=Columns(new[]{1.0,2.4,4},Mono(e.Item1.ToString("HH:mm:ss"),13,sub),T(e.Item2,14,blue,true),val);
    line.Margin=M(10,10);technical.Children.Add(line);
   }
   var details=new Expander{Template=disclosure.Value,Header=Bi("Подробности","Details"),Foreground=B(fg),IsExpanded=automaticNetworkDetails,Content=technical};
   details.Expanded+=delegate{automaticNetworkDetails=true;FadeIn(technical);};details.Collapsed+=delegate{automaticNetworkDetails=false;};
   panel.Children.Add(details);return;
  }
  panel.Children.Add(Between(T("Лента сеанса",20,fg,true),Btn(privacyOnly?"Все события":"Только связь",()=>{privacyOnly=!privacyOnly;Draw();},privacyOnly)));
  var items=log.Where(e=>!(privacy||privacyOnly)||PrivacyEvent(e.Item2)).ToList();
  if(items.Count==0)panel.Children.Add(Desc("Пока без изменений."));
  foreach(var e in items){
   var val=T(e.Item3,13,fg);val.TextWrapping=TextWrapping.Wrap;
   var line=Columns(new[]{1.0,2.4,4},Mono(e.Item1.ToString("HH:mm:ss"),13,sub),T(e.Item2,14,PrivacyEvent(e.Item2)?blue:green,true),val);
   line.Margin=M(10,10);panel.Children.Add(line);
  }
 }
}
}
