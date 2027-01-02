using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Shapes;
namespace Pulse{
internal partial class MainWindow{
 readonly Dictionary<string,DateTime> firstSeen=new Dictionary<string,DateTime>();
 int mapPage;
 static readonly Dictionary<DeviceKind,Geometry> deviceShapes=new Dictionary<DeviceKind,Geometry>();
 UIElement DeviceIcon(Device dev,string color,double size){
  DeviceKind kind=KindOf(dev);
  Geometry shape;
  if(!deviceShapes.TryGetValue(kind,out shape)){
   string path;
   switch(kind){
    case DeviceKind.Computer:path="M3 4 H21 V17 H3 Z M12 17 V21 M8 21 H16";break;
    case DeviceKind.Router:path="M3 12 H21 V20 H3 Z M6 12 L4 4 M18 12 L20 4 M7 16 H7.3 M11 16 H11.3 M16 16 H18";break;
    case DeviceKind.Phone:path="M8 2 H16 Q18 2 18 4 V20 Q18 22 16 22 H8 Q6 22 6 20 V4 Q6 2 8 2 M11 19 H13";break;
    case DeviceKind.Printer:path="M6 9 V3 H18 V9 M6 17 H2 V9 H22 V17 H18 M6 14 H18 V21 H6 Z M17 11.5 H18";break;
    case DeviceKind.Camera:path="M3 6 H16 V18 H3 Z M16 10 L22 7 V17 L16 14";break;
    case DeviceKind.TV:path="M2 4 H22 V18 H2 Z M8 18 L6 21 M16 18 L18 21";break;
    case DeviceKind.Audio:path="M5 2 H19 V22 H5 Z M12 6 H12.1 M8 14 A4 4 0 1 1 16 14 A4 4 0 1 1 8 14";break;
    default:path="M12 2 A10 10 0 1 1 12 22 A10 10 0 1 1 12 2 M9 9 Q9 6 12 6 Q15 6 15 9 Q15 11 12 12 V13 M12 17 V17.2";break;
   }
   shape=Geometry.Parse(path);shape.Freeze();deviceShapes[kind]=shape;
  }
  return new System.Windows.Shapes.Path{Data=shape,Stroke=B(color),StrokeThickness=1.5,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Stretch=Stretch.Uniform,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(1,0,8,0)};
 }
 Button MapNode(Device dev,bool endpoint=false,bool gateway=false){
  bool replied=endpoint?(gateway&&HasFreshSample&&now.Probe&&!double.IsNaN(now.Ping)):RecentlyReplied(dev);
  var name=endpoint?(gateway?Bi("Шлюз Windows","Windows gateway"):Bi("Этот ПК","This PC")):DeviceName(dev);
  var status=endpoint?(gateway?Bi("Из параметров сети","From network settings"):(now.Wifi?"Wi-Fi":"Ethernet")):DeviceState(dev);
  var details=endpoint?Stack(T(name,13,fg,true),T(status,11,sub)):Stack(T(name,13,fg,true),T(DeviceTypeName(dev),11,sub),T(status,11,replied?green:sub));
  var key=NetworkRowKey(dev);var network=now.Id;
  var node=QuietBtn("",()=>{if(now==null||now.Id!=network)return;var current=NetworkDevice(key);if(current!=null)DeviceInfo(current);},null,true);
  node.Content=Columns(new[]{-1.0,1.0},DeviceIcon(dev,replied?green:purple,17),details);node.Background=B(card);node.BorderBrush=B(edge);node.BorderThickness=new Thickness(1);node.Padding=new Thickness(7,5,7,5);node.Margin=new Thickness(2);node.Tag="map-node-"+key;
  node.ToolTip=name+" · "+IdentityHint(dev)+" · "+status;System.Windows.Automation.AutomationProperties.SetName(node,name+" "+status);return node;
 }
 string MapGatewayReading(){
  if(now==null||!HasFreshSample)return Bi("Нет свежего замера","No recent reading");
  if(!now.Probe)return Bi("Нет данных","No data");
  if(double.IsNaN(now.Ping))return Bi("Нет ответа","No reply");
  return F(now.Ping)+" "+Locale.Ms;
 }
 UIElement Map(){
  if(now==null)return Desc(Bi("Схема недоступна: нет данных о подключении Windows.","Map unavailable: no Windows connection data."));
  var nodes=OrderedDevices().Where(CurrentDevice).ToList();int pages=Math.Max(1,(nodes.Count+3)/4);mapPage=Math.Min(mapPage,pages-1);
  var group=nodes.Skip(mapPage*4).Take(4).ToList();
  var tools=Line();if(pages>1){
   var back=QuietBtn("‹",()=>{mapPage=(mapPage+pages-1)%pages;Draw();},Bi("Предыдущие записи","Previous records"));back.Tag="map-prev";
   var next=QuietBtn("›",()=>{mapPage=(mapPage+1)%pages;Draw();},Bi("Следующие записи","Next records"));next.Tag="map-next";
   tools.Children.Add(back);tools.Children.Add(T(" "+(mapPage+1)+" / "+pages,12,sub));tools.Children.Add(next);
  }
  var title=T(Bi("Схема подключения","Connection diagram"),13,fg,true);title.Margin=M(0,4);var art=Stack(title);
  var local=now.Devices.FirstOrDefault(d=>d.Ip==now.Ip);var gateway=now.Devices.FirstOrDefault(d=>d.Ip==now.Gateway);
  if(local!=null&&gateway!=null){
   bool replied=HasFreshSample&&now.Probe&&!double.IsNaN(now.Ping);
   string tone=replied?green:HasFreshSample&&now.Probe?amber:sub;
   var linkState=T(MapGatewayReading(),13,tone,true);linkState.HorizontalAlignment=HorizontalAlignment.Center;linkState.Tag="map-link-status";
   var line=new Line{X1=0,X2=1,Y1=0,Y2=0,Stretch=Stretch.Fill,Stroke=B(tone),StrokeThickness=1.5,Margin=new Thickness(4,3,4,3),Tag="map-link-line"};
   if(!replied)line.StrokeDashArray=new DoubleCollection{3,3};
   var time=T(HasFreshSample&&now.Probe?now.At.ToString("HH:mm:ss"):"",11,sub);time.HorizontalAlignment=HorizontalAlignment.Center;
   art.Children.Add(Columns(new[]{1.1,.9,1.1},MapNode(local,true),Stack(linkState,line,time),MapNode(gateway,true,true)));
  }else{
   if(local!=null)art.Children.Add(MapNode(local,true));
   art.Children.Add(Desc(Bi("Шлюз IPv4 не определён. Связь со шлюзом не проверена.","IPv4 gateway not identified. Gateway connection not checked.")));
  }
  var reading=CurrentAssistantReading();var sites=T(HealthSiteBrief(reading),12,sub);sites.Tag="map-site-status";sites.ToolTip=Bi("Два тестовых сайта по системному маршруту. Это не проверка всей сети или VPN.","Two website tests over the system route. Not proof of the whole internet or VPN.");sites.Margin=M(4,2);art.Children.Add(sites);
  if(!string.IsNullOrEmpty(now.Tunnel)){var tunnel=T(now.Tunnel=="Нет данных"?Bi("Туннель: нет данных","Tunnel: no data"):Bi("Туннель в Windows · маршрут не проверен","Windows tunnel · route not checked"),11,sub);tunnel.TextWrapping=TextWrapping.Wrap;art.Children.Add(tunnel);}
  art.Children.Add(Rule(5,4));
  art.Children.Add(Between(T(Bi("Недавние записи Windows · ","Recent Windows records · ")+nodes.Count,12,fg,true),tools));
  var note=T(Bi("Связи между устройствами неизвестны.","Links between devices are unknown."),11,sub);note.Margin=M(2,2);art.Children.Add(note);
  if(group.Count>0){var cells=new UniformGrid{Columns=2};foreach(var dev in group)cells.Children.Add(MapNode(dev));art.Children.Add(cells);}
  else art.Children.Add(T(Bi("Других записей пока нет","No other records yet"),12,sub));
  return PanelBox(art,7);
 }
}
}
