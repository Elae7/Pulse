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
 UIElement Node(Device dev,string color,bool hub=false){
  var ico=DeviceIcon(dev,IsFresh(dev)?green:color,18);
  var name=T(DeviceName(dev),12,fg,true);var addr=T(dev.Ip,11,sub);addr.Margin=M(4);
  var left=Columns(new[]{-1.0,1.0},ico,Stack(name,addr));
  var border=PanelBox(left,6);
  border.CornerRadius=new CornerRadius(14);border.BorderBrush=B(hub?purple:edge);border.Background=B(hub?tint:bg);
  border.MinHeight=48;border.Margin=new Thickness(2,0,2,0);border.Cursor=Cursors.Hand;border.Focusable=true;
  border.ToolTip=DeviceName(dev)+" · "+IdentityHint(dev);
  border.MouseEnter+=delegate{border.BorderBrush=B(color);};border.MouseLeave+=delegate{border.BorderBrush=B(hub?purple:edge);};
  border.MouseLeftButtonUp+=delegate{SelectDevice(dev);};border.KeyDown+=(o,e)=>{if(e.Key==Key.Enter)SelectDevice(dev);};
  return border;
 }
 UIElement CenterNode(Device dev,bool hub){var e=(FrameworkElement)Node(dev,hub?purple:blue,hub);e.Width=274;e.HorizontalAlignment=HorizontalAlignment.Center;return e;}
 UIElement Map(){
  if(!now.Devices.Any(d=>d.Ip==now.Ip)||!now.Devices.Any(d=>d.Ip==now.Gateway))return Desc(Bi("Нет данных о роутере","Router details unavailable"));
  var nodes=OrderedDevices().Where(CurrentDevice).ToList();
  int pages=Math.Max(1,(nodes.Count+3)/4);mapPage=Math.Min(mapPage,pages-1);
  var group=nodes.Skip(mapPage*4).Take(4).ToList();
  var tools=Line();if(pages>1){
   tools.Children.Add(Btn("‹",()=>{mapPage=(mapPage+pages-1)%pages;Draw();}));
   tools.Children.Add(T("   "+(mapPage+1)+" / "+pages,13,sub));
   tools.Children.Add(Btn("›",()=>{mapPage=(mapPage+1)%pages;Draw();}));
  }
  var art=Stack(Between(T(Bi("Из памяти Windows","Windows cache"),12,sub),tools));
  art.Children.Add(CenterNode(now.Devices.First(d=>d.Ip==now.Ip),false));
  var link=new Grid{Height=27};
  link.Children.Add(new Border{Width=2,Background=B(purple),HorizontalAlignment=HorizontalAlignment.Center});
  var text=T((now.Wifi?"Wi-Fi":"Ethernet")+"  ·  "+F(now.Ping)+" "+Locale.Ms,13,sub);
  text.Margin=new Thickness(14,0,0,0);link.Children.Add(Columns(new[]{1.0,1.0},new Border(),text));art.Children.Add(link);
  art.Children.Add(CenterNode(now.Devices.First(d=>d.Ip==now.Gateway),true));
  if(group.Count>0){
   var fork=new Grid{Height=28};
   var cells=new UniformGrid{Columns=group.Count};
   foreach(var dev in group)cells.Children.Add(Node(dev,sub));
   fork.SizeChanged+=(o,e)=>{
    fork.Children.Clear();double w=e.NewSize.Width,delta=w/group.Count;
    Action<double,double,double,double> line=(x,y,x2,y2)=>fork.Children.Add(new Line{X1=x,Y1=y,X2=x2,Y2=y2,Stroke=B(sub),StrokeThickness=1.5,StrokeDashArray=new DoubleCollection{4,4},Opacity=.62});
    line(w/2,0,w/2,14);line(delta/2,14,w-delta/2,14);
    for(int k=0;k<group.Count;k++)line(delta*(k+.5),14,delta*(k+.5),28);
   };
   art.Children.Add(fork);art.Children.Add(cells);
  }
  return PanelBox(art,7);
 }
}
}