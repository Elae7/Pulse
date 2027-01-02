using System.Collections.Generic;
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Pulse{
internal partial class MainWindow{
 int Preview(string dir){
  Directory.CreateDirectory(dir);labels.Clear();winter=false;firstRun=false;reduceMotion=true;minutes=5;
  var start=new DateTime(2026,1,1,15,37,0);
  for(int j=0;j<=75;j++){
   now=new Sample{At=start.AddSeconds(4*j),Id="demo",AdapterId="demo-adapter",Ip="192.0.2.18",Gateway="192.0.2.1",Dns=j>=64?"192.0.2.53":"192.0.2.1",PrivacyDns=j>=64?"192.0.2.53":"192.0.2.1",Ssid="Demo Wi-Fi",Bssid="02:00:00:00:00:02",Adapter=Bi("Пример данных","Sample data"),Wifi=true,Probe=true,Link=300,Down=6+3*Math.Sin(j/3.0)+22*Math.Pow(Math.Sin(j/8.0),8)+24*Math.Pow(Math.Sin(j/5.3),16)+j%4,Up=1.6+5*Math.Pow(Math.Sin(j/3.0),8)+j%3,Ping=14+Math.Round(5*Math.Sin(j*.9))+j%3,Signal=81+j%6};
   history.Add(now);RememberIncidentPoint(now);connectionStatus.Observe(now,false,widgetOptions.AlertThreshold);
  }
  history[64].Ping=173;
  history[65].Ping=245;
  history[66].Ping=187;
  incidentPoints.Clear();
  foreach(var item in history)RememberIncidentPoint(item);
  now.Devices.Add(new Device(now.Ip,"02:00:00:00:00:01","Этот компьютер","Адаптер"));
  now.Devices.Add(new Device(now.Gateway,"02:00:00:00:00:02","Шлюз","Отвечает"));
  now.Devices.Add(new Device("192.0.2.24","D0:4D:2C:00:00:03","Без имени","В кэше",true));
  now.Devices.Add(new Device("192.0.2.36","00:80:77:00:00:04","Без имени","В кэше",true));
  now.Devices[2].Recent=true;
  initialCache=start;firstSeen[now.Devices[3].Mac]=now.At;
  for(int i=1;i<=6;i++)now.Devices.Add(new Device("192.0.2."+(60+i),"02:00:00:00:00:1"+i,Bi("Устройство ","Device ")+i,"В кэше",true));
  for(int j=0;j<30;j++)for(int k=8;k<21;k++)if(k%7!=2&&(j>0||k<=DateTime.Now.Hour))hours[HourKey(DateTime.Today.AddDays(-j).AddHours(k))]=new Hour{Tests=140,Replies=(j+k)%17==0?138:140,Observed=140,Signals=140,MinSignal=53,Slow=(j+k)%9==0?1:0,Sum=1600+j*90,Peak=(j+k)%9==0?149:51};
  using(var icon=ShellMeter.Face("9",false))icon.Save(Path.Combine(dir,"meter.png"),System.Drawing.Imaging.ImageFormat.Png);
  foreach(string capture in new[]{"overview-compact","overview-stale","overview-history","overview-light","overview-warning","overview-wide","health-steady","health-graphite","network-compact","network-blocked","device-card","device-card-technical","network-light","health","health-warning","health-compact","health-light","health-warning-light","health-125","health-150","health-helper","health-details","network","device","radar","netmap","netmap-compact","netmap-timeout","netmap-unmeasured","capture","pro","settings","settings-more","dark","light","graphite","graphite-light","map","week","mini","mini-ping","mini-lan","mini-strip","ping","wifi","compact","lab","incident","guard","flow","feed","privacy","mini-feed","mini-flow","mini-privacy","mini-stealth","mini-feed-traffic","mini-flow-traffic","mini-privacy-traffic","mini-stealth-traffic","mini-lan-traffic"}){
   if(currentPlot!=null)currentPlot.RestoreMarker(null);
   var screen=capture.Replace("-traffic","");
   bool staleOverview=screen=="overview-stale",mapVariant=screen.StartsWith("netmap-"),mapTimeout=screen=="netmap-timeout",mapUnmeasured=screen=="netmap-unmeasured";
   if(staleOverview)screen="overview-compact";if(mapVariant)screen="netmap";
   bool originalProbe=now.Probe;double originalGatewayPing=now.Ping;sampleInvalidated=staleOverview;
   if(mapTimeout||mapUnmeasured){now.Probe=mapTimeout;now.Ping=double.NaN;}
   bool overviewHistory=screen=="overview-history",overviewCompact=screen=="overview-compact"||overviewHistory,overviewLight=screen=="overview-light",overviewWide=screen=="overview-wide",overviewWarning=screen=="overview-warning";
   bool networkBlocked=screen=="network-blocked",deviceCard=screen.StartsWith("device-card"),networkCompact=screen=="network-compact"||networkBlocked,networkLight=screen=="network-light";
   discoveryPhase=networkBlocked?"profile-failed":"";
   bool healthSteady=screen=="health-steady",healthGraphite=screen=="health-graphite";
   if(networkCompact||networkLight)screen="network";
   if(overviewCompact||overviewLight||overviewWide||overviewWarning)screen="ping";
   assistantExpanded=screen=="health-helper";
   healthExpanded=screen=="health-details";moreChecksExpanded=false;
   bool healthWarning=screen=="health-warning"||screen=="health-warning-light"||overviewWarning;
   bool healthLight=screen=="health-light"||screen=="health-warning-light";
   bool healthCompact=screen=="health-compact";
   double previewScale=screen=="health-125"?1.25:screen=="health-150"?1.5:1;
   var changedReadings=healthWarning?history.Skip(history.Count-3).ToArray():healthSteady?history.Skip(history.Count-16).ToArray():new Sample[0];
   var originalPing=changedReadings.Select(x=>x.Ping).ToArray();var originalSignal=changedReadings.Select(x=>x.Signal).ToArray();
   if(healthWarning||healthSteady){connectionStatus.Reset();foreach(var reading in changedReadings){reading.Ping=healthSteady?14:245;reading.Signal=healthSteady?84:32;connectionStatus.Observe(reading,false,widgetOptions.AlertThreshold);}incidentPoints.Clear();foreach(var item in history)RememberIncidentPoint(item);}
   if(screen.StartsWith("health"))screen="health";
   bool settingsMore=screen=="settings-more";if(settingsMore)screen="settings";
   if(screen=="week")historyTab=2;
   if(screen=="lab"){
    history[27].Ping=129;history[27].Signal=58;
    history[43].Ping=245;history[43].Signal=44;history[44].Ping=125;history[44].Signal=48;
    incidentPoints.Clear();foreach(var item in history)RememberIncidentPoint(item);
   }
   if(screen=="incident"){selectedIncident=ConnectionIncident.Find(incidentPoints)[0];incidentDetailsExpanded=false;}
   if(screen=="guard"){
    labTab=3;now.Dns="192.0.2.10";checkpoint=Capture(now,"Включён");checkpointAt=start;
    now.Dns="192.0.2.53";reading=Capture(now,"Включён");readingAt=now.At;comparedSettings=true;
   }
   if(screen=="flow"){
    flows=new List<FlowRow>{new FlowRow("Steam",2400000000,40000000),new FlowRow("Discord",270000000,187000000),new FlowRow("Edge",530000000,16000000)};
    now.PrivacyDns="192.0.2.1";now.Tunnel=Bi("Домашний VPN","Home VPN");
    log.Insert(0,Tuple.Create(start,"Новая запись","192.0.2.24"));log.Insert(0,Tuple.Create(start.AddSeconds(44),"Шлюз","192.0.2.2 → 192.0.2.1"));log.Insert(0,Tuple.Create(start.AddSeconds(52),"VPN / туннель","— → "+now.Tunnel));
   }
   if(screen=="pro"){labTab=4;initialCache=start;firstSeen[now.Devices[2].Mac]=start.AddSeconds(12);}else if(screen=="lab")labTab=0;
   networkView=screen=="radar"?2:screen=="netmap"?1:0;
   if(screen=="device"||networkBlocked){watchNetwork=now.Id;watchMac=now.Devices[3].Mac;watchIp=now.Devices[3].Ip;}
   else ClearWatch();
   page=networkView>0||screen=="device"?9:screen=="health"?8:screen=="network"?9:screen=="pro"?5:screen=="flow"?6:screen=="feed"?2:screen=="privacy"?7:screen=="lab"||screen=="incident"||screen=="guard"?5:screen=="map"?3:screen=="week"?4:0;light=healthLight||overviewLight||networkLight||screen=="light"||screen=="graphite-light";graphite=healthGraphite||screen=="graphite"||screen=="graphite-light";mode=screen=="ping"||screen.StartsWith("graphite")?1:0;Draw();if(overviewHistory)currentPlot.RestoreMarker(history[65].At);
   if(screen=="wifi"||screen=="compact"){
    for(int key=0;key<4;key++){
     tiles[key].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
     if(mode!=key+1||currentPlot.Times.Length!=76)return 11;
    }
   }
   FrameworkElement el=(FrameworkElement)Content;
   var size=screen=="pro"||screen=="incident"||screen=="privacy"||page==8||page==9||page==6?new Size(614,392):new Size(page==0?(screen=="compact"?600:614):screen=="week"?658:960,page==0?392:screen=="week"?440:page==5?570:690);
   if(healthCompact||overviewCompact||networkCompact||mapVariant)size=new Size(600,355);
   if(overviewWide)size=new Size(960,480);
   if(deviceCard){var panel=Stack(T(DeviceName(now.Devices[2]),21,fg,true));panel.Margin=new Thickness(10);FillDeviceInfo(now.Devices[2],new Window(),panel,screen.EndsWith("technical"));el=Lens(panel);el.Measure(new Size(460,double.PositiveInfinity));size=new Size(460,Math.Ceiling(el.DesiredSize.Height));}
   if(screen=="settings"){
    var panel=Stack();FillSettings(new Window(),panel,settingsMore);
    el=panel;el.Margin=new Thickness(16);el.Measure(new Size(390,double.PositiveInfinity));
    size=new Size(390,Math.Ceiling(el.DesiredSize.Height));
   }
   if(screen=="capture"){
    var demo=new PacketSummary{Packets=182,Bytes=147456};
    demo.Flows.Add("TCP  192.0.2.18:54120 → 198.51.100.8:443",new long[]{120,131072});
    demo.Flows.Add("UDP  192.0.2.18:5353 → 224.0.0.251:5353",new long[]{42,12288});
    demo.Flows.Add("ICMP  192.0.2.18 → 192.0.2.1",new long[]{20,4096});
    el=CapturePanel(null,demo);size=new Size(810,480);
   }
   if(screen.StartsWith("mini")){
    widgetOptions.View=screen=="mini-flow"?1:screen=="mini-privacy"?2:screen=="mini-stealth"?3:0;
    widgetOptions.OpacityPercent=65;
    widgetOptions.Compact=screen=="mini-strip";
    widgetOptions.Lan=screen=="mini-lan"||widgetOptions.Compact;
    if(widgetOptions.Lan){
     initialCache=start;firstSeen.Clear();
     foreach(var d in now.Devices)firstSeen[d.Mac]=start;
     now.Devices[4].Name="Без имени";
     firstSeen[now.Devices[2].Mac]=start.AddSeconds(292);
     firstSeen[now.Devices[3].Mac]=start.AddSeconds(163);
    }
    widgetOptions.ShowPing=screen!="mini"&&!capture.EndsWith("-traffic");widgetOptions.Pinned=screen=="mini-ping";
    widgetOptions.AlertThreshold=widgetOptions.ShowPing?120:100;
    el=MiniBody();el.Measure(new Size(WidgetWidth,double.PositiveInfinity));
    size=new Size(WidgetWidth,Math.Ceiling(el.DesiredSize.Height));
   }

   el.Measure(size);el.Arrange(new Rect(size));el.UpdateLayout();
   var bmp=new RenderTargetBitmap((int)Math.Ceiling(size.Width*previewScale),(int)Math.Ceiling(size.Height*previewScale),96*previewScale,96*previewScale,PixelFormats.Pbgra32);
   var visual=new DrawingVisual();
   using(var dc=visual.RenderOpen()){dc.DrawRectangle(!screen.StartsWith("mini")?Background:B(bg),null,new Rect(size));}
   bmp.Render(visual);bmp.Render(el);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
   using(var file=File.Create(Path.Combine(dir,capture+".png")))png.Save(file);
   if(healthWarning||healthSteady){connectionStatus.Reset();for(int i=0;i<changedReadings.Length;i++){changedReadings[i].Ping=originalPing[i];changedReadings[i].Signal=originalSignal[i];connectionStatus.Observe(changedReadings[i],false,widgetOptions.AlertThreshold);}incidentPoints.Clear();foreach(var item in history)RememberIncidentPoint(item);}
   sampleInvalidated=false;now.Probe=originalProbe;now.Ping=originalGatewayPing;
  }return 0;
 }
 int SelfTest(){
  if(!AssistantFixtures.Run())return 140;
  if(Locale.Resolve("system","ru")!="ru"||Locale.Resolve("system","fr")!="en"||Locale.Resolve("en","ru")!="en")return 27;
  Locale.Choice="en";
  if(L("Главная")!="Home"||L("Закрепить")!="Pin")return 28;
  Locale.Choice="ru";
  if(HealthHeadline(Diagnosis.RouterSteady)!="Роутер отвечает")return 152;
  previewOnly=true;
  if(!MatchesFlow("TCP  192.0.2.18:123 → 192.0.2.4:443","192.0.2.18 443","TCP")||MatchesFlow("UDP  192.0.2.1","192","TCP"))return 97;
  if(!CaptureSession.Failure(new System.ComponentModel.Win32Exception(1223)).Contains("отменён"))return 98;
  if(HomeAddress(System.Net.IPAddress.Loopback)||HomeAddress(System.Net.IPAddress.Parse("172.32.0.1"))||!HomeAddress(System.Net.IPAddress.Parse("172.16.0.1")))return 93;
  var row=System.Runtime.InteropServices.Marshal.AllocHGlobal(56);
  try{
   foreach(bool v6 in new[]{false,true}){
    var bytes=new byte[56];bytes[v6?48:0]=5;bytes[v6?39:15]=1;bytes[v6?44:16]=1;bytes[v6?45:17]=187;
    System.Runtime.InteropServices.Marshal.Copy(bytes,0,row,56);
    if(WinApiHelper.TcpPeer(row,v6)!=(v6?"[::1]:443":"0.0.0.1:443"))return 94;
    System.Runtime.InteropServices.Marshal.WriteInt32(row,v6?48:0,2);
    if(WinApiHelper.TcpPeer(row,v6)!=null)return 95;
   }
  }finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(row);}
  var start=new Sample{At=DateTime.Now,Id="A",Rx=200,Tx=500};
  var next=new Sample{At=start.At.AddSeconds(4),Id="A",Rx=500200,Tx=10};
  var timed=new Sample{At=start.At.AddSeconds(2),Id="A",CounterTick=3*System.Diagnostics.Stopwatch.Frequency,Rx=500000,Tx=250000};
  timed.Rates(new Sample{At=start.At,Id="A",CounterTick=System.Diagnostics.Stopwatch.Frequency});
  if(timed.Down!=2||timed.Up!=1)return 101;
  next.Rates(start);
  if(next.Down!=1||!double.IsNaN(next.Up))return 11;
  var changed=new Sample{At=next.At.AddSeconds(4),Id="B",Rx=700200};
  changed.Rates(next);if(!double.IsNaN(changed.Down))return 12;
  if(Cell("=x")!="\"'=x\"")return 13;
  now=new Sample{Ip="192.0.2.1",Gateway="192.0.2.2",Mac="02:00:00:00:00:01",Adapter="Example"};
  history.Add(now);string text=Summary();
  if(text.Contains(now.Ip)||text.Contains(now.Gateway)||text.Contains(now.Mac)||text.Contains(now.Adapter))return 14;
  now.Devices.Add(new Device(now.Ip,now.Mac,"ПК","Тест"));now.Devices.Add(new Device(now.Gateway,"—","Шлюз","Тест"));
  for(page=0;page<=4;page++)Draw();
  hours[HourKey(DateTime.Today.AddDays(-30))]=new Hour();
  hours[HourKey(DateTime.Now)]=new Hour();
  TrimWeek();if(hours.Count!=1)return 15;
  if(MiniBody()==null)return 16;
  var series=Enumerable.Range(1,20).Select(i=>new Sample{Ping=i,Probe=true,At=DateTime.Today.AddSeconds(i)}).ToList();
  series.Add(new Sample{Ping=double.NaN,Probe=true,At=DateTime.Today.AddSeconds(22)});
  if(Percentile95(series)!=19||!double.IsNaN(Percentile95(new List<Sample>())))return 20;
  if(Changes(new[]{"A","B"},new[]{"B","C"}).Length!=2)return 21;
  page=5;for(labTab=0;labTab<5;labTab++)Draw();
  var digest=new string('A',64);
  if(!MatchDigest(digest,digest.ToLowerInvariant()+"  Pinglo.exe").StartsWith("Совпадает")||
     !MatchDigest(digest,new string('0',64)).StartsWith("Не совпадает"))return 22;
  var oldConfig=Capture(now,"Включён");now.Dns="192.0.2.53";
  if(oldConfig[3]==Capture(now,"Включён")[3])return 23;
  var slowWave=new Signal(245,false,0);
  var fastWave=new Signal(9,true,0);
  if(!fastWave.Connected||slowWave.Period<=fastWave.Period||new Signal(double.NaN,false,0).Connected)return 17;
  slowWave.Measure(new Size(400,46));slowWave.Arrange(new Rect(0,0,400,46));
  slowWave.Move(.5);
  var marker=(TranslateTransform)slowWave.Children[0].RenderTransform;
  if(marker.X<390)return 18;
  slowWave.Move(1);
  if(marker.X>0)return 19;
  if(!LanDiscoveryChecks.Verify())return 151;
  if(!TestIncidents())return 24;
  if(!IncidentDataChecks.Run())return 117;
  if(!PrecisionChecks.Run())return 153;
  if(!TestLiveConnection())return 29;
  var qualityAt=new DateTime(2026,1,1);
  var quality=LinkQuality.Measure(new[]{
   new Sample{At=qualityAt,Id="A",Probe=true,Ping=8},
   new Sample{At=qualityAt.AddSeconds(4),Id="A",Probe=true,Ping=14},
   new Sample{At=qualityAt.AddSeconds(8),Id="A",Probe=true,Ping=double.NaN},
   new Sample{At=qualityAt.AddSeconds(12),Id="A",Probe=true,Ping=20},
   new Sample{At=qualityAt.AddSeconds(16),Id="A",Probe=false}});
  if(quality.Attempts!=4||quality.MissedPercent!=25||quality.Jitter!=6||
   !double.IsNaN(LinkQuality.Measure(new Sample[0]).Jitter))return 30;
  var reached=ExternalCheck.Summarize(new SiteCheck{Host=ExternalCheck.Host,Result=ExternalResult.SiteReached,DnsMilliseconds=12,Milliseconds=45},new SiteCheck{Host=ExternalCheck.OtherHost,Result=ExternalResult.DnsUnavailable});
  if(!WebsiteSummary(reached).Contains("1/2"))return 102;
  if(!WebsiteDetail(reached.Sites[0]).Contains("45"))return 104;
  if(!WebsiteDetail(reached.Sites[1]).Contains("нет адреса")||WebsiteSummary(new ExternalCheck()).Contains("0/0"))return 105;
  if(Returned(true)||Returned(false)||Returned(true)||Returned(false)||Returned(false)||Returned(false)||!Returned(true)||Returned(true))return 114;
  var safe=MetricsJson(quality,15.2,double.NaN,2,new FlowRow("private.exe",1000000,0));
  if(safe.Contains("private")||!safe.Contains("15.2")||!safe.Contains("null"))return 115;
  watchNetwork="other";watchPinned=true;TrackSelectedDevice();
  if(watchPinned||watchNetwork!=null)return 106;
  if(!IsNewerRelease(new Version("2.27.3"))||IsNewerRelease(new Version("2.27.2"))||IsNewerRelease(new Version("2.13.9")))return 26;
  if(DeviceIdentity.Lookup("00-80-77-00-00-01").Kind!=DeviceKind.Printer||
     DeviceIdentity.Lookup("f0ee.7a00.0001").Kind!=DeviceKind.Unknown||
     DeviceIdentity.Lookup("f0ee7a000001").Make!="Apple"||
     DeviceIdentity.Lookup("C85CE2700001").Make!="SYNERGY SYSTEMS AND SOLUTIONS"||
     !DeviceIdentity.Lookup("8C1F64AFA001").Make.StartsWith("DATA ELECTRONIC")||
     !DeviceIdentity.Lookup("02:80:77:00:00:01").Local||
     DeviceIdentity.Lookup("FF:FF:FF:FF:FF:FF").Make!=""||
     DeviceIdentity.Lookup("bad-mac").Make!="")return 116;
  if(!TestWidget())return 25;
  var before=log.Count;
  WatchPrivacy(new Sample{PrivacyDns="a",Gateway="a"});
  WatchPrivacy(new Sample{PrivacyDns="b",Gateway="b",Tunnel="vpn"});
  if(log.Count!=before+3||!log.Take(3).All(e=>PrivacyEvent(e.Item2)))return 26;
  var savedOpacity=new WidgetOptions();savedOpacity.Read("widgetOpacity","55");savedOpacity.Read("widgetOpacity","5");
  if(savedOpacity.OpacityPercent!=55)return 27;
  widgetOptions.OpacityPercent=55;
  CreateMini();
  if(Math.Abs(mini.Opacity-.55)>.001)return 28;
  mini.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=MouseEnterEvent});
  if(mini.Opacity!=1)return 29;
  mini.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=MouseLeaveEvent});
  if(Math.Abs(mini.Opacity-.55)>.001)return 30;
  var surface=(FrameworkElement)mini.Content;
  var measurements=new List<double>();
  flows=new List<FlowRow>{new FlowRow("A",500,1),new FlowRow("B",2,600)};
  for(int i=0;i<5;i++){
   modeKeys[i].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   surface.Measure(new Size(WidgetWidth,double.PositiveInfinity));
   measurements.Add(surface.DesiredSize.Height);
   if(CurrentMode!=i||surface.DesiredSize.Height>250||lanPanel.Visibility!=(i==4?Visibility.Visible:Visibility.Collapsed))return 31+i;
   if(i==1){
    miniSort.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
    if(!miniUpload||miniRows.Children.Count!=2)return 36;
   }
   if(i==3){
    opacityControl.Value=70;if(Math.Abs(mini.Opacity-.7)>.001)return 37;
   }
   var restore=new WidgetOptions();
   foreach(var setting in widgetOptions.Save()){var parts=setting.Split('=');restore.Read(parts[0],parts[1]);}
   if((restore.Lan?4:restore.View)!=i)return 38;
  }
  if(measurements.Min()!=measurements.Max())return 39;
  var oldPing=widgetOptions.ShowPing;
  pulseKey.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(oldPing==widgetOptions.ShowPing)return 40;
  var packet=LanScanner.Packet("00:11:22:33:44:55");
  if(packet.Length!=102||packet[5]!=255||packet[101]!=85||!DeviceIdentity.Lookup("00:00:0C:00:00:00").Make.StartsWith("Cisco",StringComparison.OrdinalIgnoreCase))return 41;
  if(!Stats(new[]{new Sample{Id="fixture",At=start.At,Probe=true,Ping=9},new Sample{Id="fixture",At=start.At.AddSeconds(1),Probe=true,Ping=13}}).StartsWith("4 мс"))return 42;
  var first=new Sample{Gateway="192.0.2.1",AdapterId="nic",Ssid="example",Bssid="sample"};
  first.Devices.Add(new Device(first.Gateway,"00:01:02:03:04:05","router",""));
  labels.Remove(WifiKey(first));labels.Remove("wifi-6F-66-66-69-63-65");
  first.Wifi=true;first.PrivacyDns="192.0.2.1";
  for(int n=0;n<3;n++)SecurityMonitor(first);
  int baseCount=log.Count;
  first.Bssid="other";
  for(int n=0;n<3;n++)SecurityMonitor(first);
  first.Ssid="office";first.PrivacyDns="192.0.2.2";
  for(int n=0;n<3;n++)SecurityMonitor(first);
  first.Ssid="example";first.Tunnel="vpn";
  for(int n=0;n<3;n++)SecurityMonitor(first);
  first.Tunnel="";first.PrivacyDns="192.0.2.1";
  for(int n=0;n<3;n++)SecurityMonitor(first);
  first.Devices[0].Mac="00:01:02:03:04:06";
  SecurityMonitor(first);SecurityMonitor(first);
  if(log.Count!=baseCount)return 43;
  SecurityMonitor(first);SecurityMonitor(first);
  if(log.Count!=baseCount+1)return 43;
  if(!widgetOptions.Read("dock","1")||!widgetOptions.Docked)return 44;
  var area=new System.Drawing.Rectangle(0,0,1920,1032);
  foreach(var icon in new[]{new System.Drawing.Rectangle(1800,1032,24,24),new System.Drawing.Rectangle(340,-30,24,24),new System.Drawing.Rectangle(-32,50,24,24),new System.Drawing.Rectangle(1920,200,24,24)}){
   var size=new System.Drawing.Size(336,244);
   var box=new System.Drawing.Rectangle(Anchor(area,icon,System.Drawing.Rectangle.Empty,size),size);
   if(!area.Contains(box)||box.IntersectsWith(icon))return 45;
  }
  var slim=new Sample{At=DateTime.Now,Ping=32,Id="n",Devices=new List<Device>{new Device("x","y","z","")}}.Measurement();
  if(slim.Devices.Count!=0||slim.Ping!=32||slim.Id!="n")return 46;
  var overflow=new System.Drawing.Rectangle(1510,800,400,220);
  var size2=new System.Drawing.Size(336,244);
  if(new System.Drawing.Rectangle(Anchor(area,new System.Drawing.Rectangle(1780,850,24,24),overflow,size2),size2).IntersectsWith(overflow))return 47;
  return 0;
 }
 bool TestWidget(){
  var source=new WidgetOptions{ShowPing=true,Pinned=true,AlertThreshold=150,Position=new System.Drawing.Point(-700,90)};
  var restored=new WidgetOptions();
  foreach(var setting in source.Save()){
   int sep=setting.IndexOf('=');
   if(!restored.Read(setting.Substring(0,sep),setting.Substring(sep+1)))return false;
  }
  if(!restored.ShowPing||!restored.Pinned||restored.AlertThreshold!=150||restored.Position!=source.Position)return false;
  restored.Read("widgetThreshold","0");restored.Read("widgetPosition","outside");
  if(restored.AlertThreshold!=150||restored.Position!=source.Position)return false;
  int threshold;
  if(!WidgetOptions.TryThreshold("1000",out threshold)||threshold!=1000||
     WidgetOptions.TryThreshold("1001",out threshold)||WidgetOptions.TryThreshold("50.5",out threshold))return false;

  var secondary=new System.Drawing.Rectangle(-1280,0,1280,760);
  var widgetSize=new System.Drawing.Size(312,226);
  if(WidgetOptions.Fit(restored.Position.Value,secondary,widgetSize)!=restored.Position.Value||
     WidgetOptions.Fit(new System.Drawing.Point(-1900,950),secondary,widgetSize)!=new System.Drawing.Point(-1280,534))return false;

  widgetOptions.Lan=false;widgetOptions.ShowPing=true;widgetOptions.AlertThreshold=150;
  now=new Sample{Ping=151,Probe=true,Wifi=true,Signal=73};
  connectionStatus.Reset();
  for(int i=0;i<3;i++)connectionStatus.Observe(new Sample{Id="widget-test",At=now.At.AddSeconds(i),Probe=true,Ping=151},false,widgetOptions.AlertThreshold);
  MiniBody();
  if(miniFirst.Text!="151 мс"||miniSecond.Text!="Wi-Fi 73%"||miniStatus.Text!="Медленный ответ"||
     !pulseKey.ToolTip.ToString().StartsWith("Пинг до роутера · "+ConnectionText+" · "))return false;
  connectionStatus.Reset();
  widgetOptions.ShowPing=false;
  RefreshMini();
  if(!miniFirst.Text.StartsWith("↓")||!miniSecond.Text.StartsWith("↑"))return false;

  widgetOptions.Lan=true;widgetOptions.Compact=true;
  var saved=new WidgetOptions();
  foreach(var opt in widgetOptions.Save()){var parts=opt.Split('=');saved.Read(parts[0],parts[1]);}
  if(!saved.Lan||!saved.Compact)return false;
  now.Id="A";now.Ip="192.0.2.3";now.Gateway="192.0.2.1";
  now.Devices.Add(new Device(now.Ip,"01","PC",""));
  now.Devices.Add(new Device(now.Gateway,"02","GW",""));
  now.Devices.Add(new Device("192.0.2.9","03","A",""));
  TrackCache(now);RefreshMini();
  if(Neighbours(now).Count()!=1||IsFresh(now.Devices[2])||compactBar.Visibility!=Visibility.Visible)return false;
  now.At=now.At.AddSeconds(4);
  var extra=new Device("192.0.2.10","04","B","");
  now.Devices.Add(extra);now.Devices.Add(extra);TrackCache(now);
  onlyNew=true;widgetOptions.Compact=false;RefreshMini();
  if(lanRows[0].Tag!=extra||lanRows[1].Tag!=null||!IsFresh(extra))return false;
  now.Id="B";now.At=now.At.AddSeconds(4);TrackCache(now);RefreshMini();
  if(onlyNew||IsFresh(extra)||Neighbours(now).Count()!=2)return false;
  var demo=new Sample{Id="fresh",Ssid="test-cache",At=now.At};
  var old=new Device("192.168.1.3","00:80:77:00:00:01","Без имени","",true);
  demo.Devices.Add(old);labels[WifiKey(demo)+"-devices"]="known";
  var savedSample=now;now=demo;TrackCache(now);
  if(IsFresh(old)||CurrentDevice(old))return false;
  demo.At=demo.At.AddSeconds(3);old.Recent=true;TrackCache(now);
  if(!IsFresh(old)||!CurrentDevice(old))return false;
  old.Recent=false;demo.At=demo.At.AddSeconds(61);
  if(CurrentDevice(old))return false;
  now=savedSample;TrackCache(now);
  widgetOptions.Lan=false;
  return true;
 }
 static bool TestLiveConnection(){
  var tracker=new LiveConnection();
  var start=new DateTime(2026,1,1);
  int seconds=0;
  Action<double,string> feed=(ping,id)=>tracker.Observe(new Sample{
   Id=id,At=start.AddSeconds(seconds++),Probe=true,Ping=ping},false,150);
  for(int i=0;i<3;i++)feed(150,"A");
  if(tracker.Status!=Diagnosis.RouterSteady)return false;
  feed(double.NaN,"A");feed(9,"A");
  if(tracker.Status!=Diagnosis.RouterSteady)return false;
  for(int i=0;i<3;i++)feed(151,"A");
  if(tracker.Status!=Diagnosis.RouterSlow)return false;
  feed(9,"A");feed(9,"A");
  if(tracker.Status!=Diagnosis.RouterSlow)return false;
  feed(9,"A");
  if(tracker.Status!=Diagnosis.Recovered)return false;
  for(int i=0;i<46;i++)feed(9,"A");
  if(tracker.Status!=Diagnosis.RouterSteady)return false;
  for(int i=0;i<3;i++)feed(double.NaN,"A");
  if(tracker.Status!=Diagnosis.RouterSilent)return false;
  feed(9,"B");
  if(tracker.Status!=Diagnosis.Starting)return false;
  tracker.Observe(null,false,150);
  if(tracker.Status!=Diagnosis.NoAdapter)return false;
  for(int i=0;i<3;i++)feed(9,"B");
  if(tracker.Status!=Diagnosis.Recovered)return false;
  seconds+=16;feed(9,"B");
  return tracker.Status==Diagnosis.Starting;
 }
 bool TestIncidents(){
  var at=new DateTime(2026,1,1,15,37,0);
  var samples=new List<IncidentPoint>();
  Action<int,double,double,string,bool> probe=(second,ping,signal,connection,checkedRouter)=>{
   var sample=new Sample{At=at.AddSeconds(second),Ping=ping,Signal=signal,Id=connection,Wifi=true,Probe=checkedRouter};
   samples.Add(new IncidentPoint(sample,sample.At));
  };
  probe(0,12,82,"A",true);
  probe(4,101,53,"A",true);
  probe(8,double.NaN,38,"A",true);
  probe(12,245,44,"A",true);
  probe(16,12,71,"A",true);
  probe(20,double.NaN,71,"A",false);
  probe(24,130,61,"A",true);
  probe(28,180,51,"B",true);
  probe(32,double.NaN,43,"B",true);
  probe(51,double.NaN,double.NaN,"B",true);
  if(Diagnostics.Assess(samples,0,3)!=Diagnosis.WifiAndDelay||
     Diagnostics.Assess(samples,0,1)!=Diagnosis.RouterSlow||
     Diagnostics.Assess(samples,0,5)!=Diagnosis.NoProbe||
     Diagnostics.Assess(samples,0,7)!=Diagnosis.RouterSlow||
     Diagnostics.Assess(samples,0,9)!=Diagnosis.RouterSilent||
     Diagnostics.Assess(samples,5,5)!=Diagnosis.NoProbe)return false;
  var episodes=ConnectionIncident.Find(samples);
  if(episodes.Count!=4)return false;
  var complete=episodes[3];
  if(complete.Start!=at.AddSeconds(4)||complete.End!=at.AddSeconds(16)||complete.Open||complete.Peak!=245||
     complete.Marker!=at.AddSeconds(12)||complete.LowestWifi!=38||complete.Segment.Length!=5)return false;
  if(episodes[2].Start!=at.AddSeconds(24)||episodes[2].Segment.Length!=1||episodes[1].Start!=at.AddSeconds(28)||
     episodes[1].End!=at.AddSeconds(32)||episodes[1].Open||episodes[0].Start!=at.AddSeconds(51)||!episodes[0].Open||
     !double.IsNaN(episodes[0].Peak)||!double.IsNaN(episodes[0].LowestWifi))return false;
  page=5;labTab=0;OpenIncident(complete);
  if(incidentPlot==null||incidentPlot.SelectedTime!=complete.Marker||incidentPlot.HighlightedStart!=complete.Start||
     incidentPlot.HighlightedEnd!=complete.LastBad||incidentPlot.Times.First()!=at||incidentPlot.Times.Last()!=complete.End)return false;
  if(incidentDetailsExpanded)return false;
  OpenIncident(null);
  probe(361,10,88,"B",true);
  if(incidentPlot!=null||ConnectionIncident.Find(samples).Count!=0)return false;
  incidentPoints.Clear();
  var firstLive=new Sample{At=at,Id="live",Probe=true,Ping=180};
  RememberIncidentPoint(firstLive);
  OpenIncident(ConnectionIncident.Find(incidentPoints)[0]);
  RememberIncidentPoint(new Sample{At=at.AddSeconds(4),Id="live",Probe=true,Ping=12});
  RememberIncidentPoint(new Sample{At=at.AddSeconds(8),Id="live",Probe=true,Ping=13});
  Draw();
  bool updated=selectedIncident!=null&&selectedIncident.Recovered&&selectedIncident.Segment.Length==3&&incidentPlot.Times.Last()==at.AddSeconds(8);
  incidentPoints.Clear();OpenIncident(null);
  return updated;
 }
 int Check(string file){
  var old=new Sample{At=DateTime.Now,Id="A",Rx=0};var next=new Sample{At=old.At.AddSeconds(4),Id="A",Rx=500000};next.Rates(old);
  if(next.Down!=1||Cell("=x")!="\"'=x\"")return 2;
  Sample s=Network.Read("");if(s==null)return 3;
  history.Add(s);now=s;Draw();page=1;Draw();page=2;Draw();
  if(Summary().Contains(s.Ip)||Summary().Contains(s.Gateway))return 4;
  File.WriteAllText(file,"OK | rows="+s.Devices.Count+" | "+Summary()+" | Firewall: "+Firewall());return 0;
 }
}
}
