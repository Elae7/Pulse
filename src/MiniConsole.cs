using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Pulse {
internal partial class MainWindow {
 static readonly string[] Modes={"Лента","Трафик","Связь","Стекло","Сеть"};
 static readonly string[] Hints={"Последние события",Bi("Скорость и расход за сутки","Live speed and daily usage"),"Изменения подключения и VPN","Непрозрачность виджета","Устройства из памяти Windows"};
 readonly Button[] modeKeys=new Button[5];
 StackPanel miniContent,miniRows;
 Border miniNav;
 Button pulseKey,miniSort,miniUpdate,miniExpand;
 Slider opacityControl;
 TextBlock miniTitle,miniAlpha;
 bool miniUpload,syncAlpha;
 int CurrentMode{get{return widgetOptions.Lan?4:widgetOptions.View;}}
 void SelectMini(int k){
  bool changed=CurrentMode!=k||widgetOptions.Compact;
  widgetOptions.Lan=k==4;
  if(k<4)widgetOptions.View=k;
  widgetOptions.Compact=false;SyncRates();
  RefreshMini();Persist();
  if(mini!=null&&mini.IsVisible)PositionMini();
  if(changed&&mini!=null&&mini.IsVisible)FadeIn(k==4?lanPanel:miniContent);
  if(k==1&&!previewOnly)LoadFlows();
 }
 void OpenPanel(int k){
  if(k<3){OpenConsole(k==0?2:k==1?6:7);return;}
  SelectMini(k);
  if(mini==null||!mini.IsVisible)ToggleMini();else mini.Activate();
 }
 Border ModeBar(bool small){
  var keys=new Button[5];
  for(int j=0;j<5;j++){
   int k=j;
   bool selected=!small&&(page==2&&j==0||page==6&&j==1||page==7&&j==2);
   var key=Btn(Modes[k],()=>{if(small)SelectMini(k);else OpenPanel(k);},selected,Hints[k]);
   key.Margin=new Thickness(1,0,1,0);
   key.Padding=new Thickness(0,small?6:7,0,small?6:7);
   key.FontSize=small?12:13;
   if(small){
    modeKeys[k]=key;

    key.PreviewKeyDown+=(s,e)=>{
     if(e.Key!=Key.Right&&e.Key!=Key.Left)return;
     int target=(k+(e.Key==Key.Right?1:4))%5;
     e.Handled=true;SelectMini(target);modeKeys[target].Focus();
    };
   }
   keys[k]=key;
  }
  var row=Columns(new[]{1.14,1.19,1.0,1.0,.66},keys);
  return new Border{Child=row,Background=graphite?B(bg):light?B("#40476998"):B("#85030D20"),CornerRadius=new CornerRadius(10),Padding=new Thickness(3)};
 }
 void PaintKey(int k){
  var key=modeKeys[k];bool active=CurrentMode==k;
  key.Background=active?Refract(true):Brushes.Transparent;
  key.Foreground=B(active?fg:sub);
  System.Windows.Automation.AutomationProperties.SetItemStatus(key,active?L("Выбрано"):"");
 }
 Button SmallAction(string title,Action click,string hint){
  var button=MiniButton(title,click,hint);button.FontSize=12;button.Padding=new Thickness(7,3,7,3);return button;
 }
 UIElement ConsoleBody(){
  miniFirst=Mono("",17,green);miniSecond=Mono("",12,purple);
  miniPlot=new Plot(new double[0],null,purple,blue,sub,edge){Height=25,Margin=new Thickness(6,0,6,0)};
  pulseKey=Btn("",()=>{widgetOptions.ShowPing=!widgetOptions.ShowPing;RefreshMini();TracePlot(miniPlot);Persist();},false,"Переключить пинг и трафик",true);
  pulseKey.Background=Refract(false);pulseKey.Margin=M(5,5);pulseKey.Padding=new Thickness(8,1,8,1);
  pulseKey.Content=Columns(new[]{-1.0,1,-1},new Viewbox{Child=miniFirst,StretchDirection=StretchDirection.DownOnly,MaxWidth=98},miniPlot,new Viewbox{Child=miniSecond,StretchDirection=StretchDirection.DownOnly,MaxWidth=84});
  ToolTipService.SetInitialShowDelay(pulseKey,200);
  miniNav=ModeBar(true);miniNav.Margin=M(0,5);
  miniTitle=Mono("",12,sub);
  miniSort=SmallAction("",()=>{miniUpload=!miniUpload;RefreshMini();},"Сортировка по загрузке или отдаче");
  miniUpdate=SmallAction("↻",()=>{if(rateSession!=null){StopRates();DrawRates();}else if(!previewOnly)StartRates();},Bi("Переключить скорость и расход за сутки","Switch between live speed and daily usage"));
  miniExpand=SmallAction("Все ↗",()=>{int k=CurrentMode;Restore();OpenPanel(k);},"Открыть раздел в Pinglo");
  var header=Between(miniTitle,Line(miniSort,miniUpdate,miniExpand));
  header.Height=24;
  miniRows=Stack();renderedCount=-1;
  miniAlpha=Mono("",15,purple);
  opacityControl=new Slider{Minimum=35,Maximum=100,TickFrequency=5,IsSnapToTickEnabled=true,Margin=M(5,6)};
  System.Windows.Automation.AutomationProperties.SetName(opacityControl,L("Непрозрачность"));
  opacityControl.ValueChanged+=delegate{
   if(syncAlpha)return;
   widgetOptions.OpacityPercent=(int)opacityControl.Value;
   miniAlpha.Text=widgetOptions.OpacityPercent+" %";
   if(mini!=null&&!mini.IsMouseOver)mini.Opacity=opacityControl.Value/100.0;
   if(!opacityControl.IsMouseCaptureWithin)Persist();
  };
  opacityControl.LostMouseCapture+=delegate{if(!syncAlpha)Persist();};
  var presets=Line(SmallAction("35 %",()=>opacityControl.Value=35,"Минимум"),SmallAction("65 %",()=>opacityControl.Value=65,"Среднее"),SmallAction("100 %",()=>opacityControl.Value=100,"Отключить прозрачность"));
  stealthBody=Stack(Between(miniAlpha,presets),opacityControl,T("Уведи курсор, чтобы увидеть эффект.",12,sub));
  stealthBody.Margin=M(5);
  miniContent=Stack(header,miniRows,stealthBody);miniContent.Height=103;
  lanPanel=LanBody();lanPanel.Height=103;
  compactBar=MiniButton("",()=>FoldLan(false),"Развернуть LAN");
  compactBar.Margin=M(6);compactBar.Padding=new Thickness(4);
  return Stack(pulseKey,miniNav,miniContent,lanPanel,compactBar);
 }
 StackPanel stealthBody;
 void MiniLine(string left,string middle,string right){
  if(Locale.English){
   if(middle=="Шлюз")middle="Gateway";
   if(middle=="VPN / туннель")middle="VPN tunnel";
   if(middle=="Новая запись")middle="New device";
  }
  var end=Mono(right,12,purple);end.TextAlignment=TextAlignment.Right;
  var label=T(middle,12,fg,true);label.Margin=new Thickness(6,0,6,0);
  var row=Columns(CurrentMode==1?new[]{.52,2.1,1.48}:new[]{.9,1.58,1.62},Mono(left,12,sub),label,end);
  row.ToolTip=left+"  "+middle+"  "+right;
  miniRows.Children.Add(new Border{Child=row,Height=25,BorderThickness=M(1),BorderBrush=light?B("#226986B9"):B("#21FFFFFF")});
 }
 Tuple<DateTime,string,string> renderedEvent;
 bool renderedPause;
 int renderedCount=-1;
 string renderedWarning;
 void RenderConsole(){
  int k=CurrentMode;
  for(int j=0;j<5;j++)PaintKey(j);
  bool folded=k==4&&widgetOptions.Compact;
  pulseKey.Visibility=miniNav.Visibility=folded?Visibility.Collapsed:Visibility.Visible;
  compactBar.Visibility=folded?Visibility.Visible:Visibility.Collapsed;
  miniContent.Visibility=k==4?Visibility.Collapsed:Visibility.Visible;
  lanPanel.Visibility=k==4&&!folded?Visibility.Visible:Visibility.Collapsed;
  if(k==4){RefreshLan();return;}
  var latest=log.FirstOrDefault();
  var warning=DateTime.Now<warningUntil?warningText:"";
  if(k==0&&renderedCount==log.Count&&latest==renderedEvent&&renderedPause==paused&&renderedWarning==warning)return;
  renderedCount=k==0?log.Count:-1;renderedEvent=latest;renderedWarning=warning;renderedPause=paused;
  miniRows.Children.Clear();
  miniSort.Visibility=miniUpdate.Visibility=k==1?Visibility.Visible:Visibility.Collapsed;
  miniExpand.Visibility=k==3?Visibility.Collapsed:Visibility.Visible;
  stealthBody.Visibility=k==3?Visibility.Visible:Visibility.Collapsed;
  if(k==0){
   miniTitle.Text=DateTime.Now<warningUntil?L(warningText):paused?L("ЛЕНТА / ПАУЗА"):L("ЛЕНТА / ")+log.Count;
   foreach(var e in log.Take(3))MiniLine(e.Item1.ToString("HH:mm:ss"),e.Item2,PrivacyEvent(e.Item2)&&e.Item3.Contains(" → ")?e.Item3.Substring(e.Item3.LastIndexOf(" → ",StringComparison.Ordinal)+3):e.Item3);
   if(log.Count==0)miniRows.Children.Add(T("Пока нет событий",13,sub));
  }else if(k==1){
   if(rateSession!=null){
    miniTitle.Text=Bi("СЕЙЧАС","LIVE");miniUpdate.Content="24h";miniUpdate.ToolTip=Bi("Расход за сутки","Daily usage");miniUpdate.IsEnabled=true;
    miniSort.Content=L(miniUpload?"↑ Отдача":"↓ Загрузка");
    int rank=0;
    foreach(var row in liveRates.OrderByDescending(x=>miniUpload?x.Up:x.Down).Take(3))
     MiniLine(++rank==1?"★":"#0"+rank,row.App,Speed(miniUpload?row.Up:row.Down));
    if(rank==0)miniRows.Children.Add(T(RateStatus(),12,sub));
    return;
   }
   miniUpdate.Content=Bi("Сейчас","Live");miniUpdate.IsEnabled=!paused&&!rateBusy;miniUpdate.ToolTip=Bi("Скорость по программам · Windows может запросить разрешение","Live speed by app · Windows may ask for permission");
   miniTitle.Text=L(flowBusy?"ЗАГРУЗКА…":"ТОП / 24 Ч");miniTitle.ToolTip=flowTime;
   miniSort.Content=L(miniUpload?"↑ Отдача":"↓ Загрузка");if(rateError!="")miniTitle.Text=rateError;
   int n=0;
   foreach(var app in flows.OrderByDescending(x=>miniUpload?x.Up:x.Down).Take(3)){
    MiniLine("#0"+(++n),app.App,Volume(miniUpload?app.Up:app.Down));
   }
   if(n==0){var msg=T(flowTime==""?"Нажми ↻ для загрузки":flowTime,12,sub);msg.TextWrapping=TextWrapping.Wrap;miniRows.Children.Add(msg);}
  }else if(k==2){
   miniTitle.Text=L("СВЯЗЬ");
   string[] vals={now==null?"":now.PrivacyDns,now==null?"":now.Gateway,now==null?"":now.Tunnel};
   string[] names={"DNS","Роутер","VPN"};
   for(int i=0;i<3;i++){
    var val=Mono(string.IsNullOrEmpty(vals[i])?"—":vals[i],12,purple);val.TextAlignment=TextAlignment.Right;
    var row=Columns(new[]{1.0,2.1},T(names[i],12,fg,true),val);row.Height=25;
    row.ToolTip=L(names[i])+"  "+val.Text;miniRows.Children.Add(row);
   }
  }else{
   miniTitle.Text=L("ВИДИМОСТЬ");
   syncAlpha=true;opacityControl.Value=widgetOptions.OpacityPercent;syncAlpha=false;
   miniAlpha.Text=widgetOptions.OpacityPercent+" %";
  }
 }
}
}
