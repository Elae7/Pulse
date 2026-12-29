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
 UIElement Node(Device dev,string color,bool hub=false){
  var ico=new System.Windows.Shapes.Path{
   Data=Geometry.Parse(dev.Ip==now.Gateway?"M2,15 H30 V26 H2 Z M6,15 L3,4 M26,15 L29,4 M7,20 h2 M13,20 h2 M21,20 h4":dev.Ip==now.Ip?"M2,3 H30 V23 H2 Z M16,23 V29 M9,29 H23":"M4,4 H28 V27 H4 Z M4,12 H28 M4,20 H28 M9,8 h2 M9,16 h2 M9,24 h2"),
   Stroke=B(color),StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=33,Height=33,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,13,0)};
  var name=T(Label(dev),15,fg,true);var addr=T(dev.Ip,13,sub);addr.Margin=M(4);
  var left=Columns(new[]{-1.0,1.0},ico,Stack(name,addr));
  var border=PanelBox(left,15);
  border.CornerRadius=new CornerRadius(14);border.BorderBrush=B(hub?purple:edge);border.Background=B(hub?tint:bg);
  border.MinHeight=82;border.Margin=new Thickness(8,0,8,0);border.Cursor=Cursors.Hand;border.Focusable=true;
  border.ToolTip=dev.Mac+"  ·  "+dev.Status;
  border.MouseEnter+=delegate{border.BorderBrush=B(color);};border.MouseLeave+=delegate{border.BorderBrush=B(hub?purple:edge);};
  border.MouseLeftButtonUp+=delegate{DeviceInfo(dev);};border.KeyDown+=(o,e)=>{if(e.Key==Key.Enter)DeviceInfo(dev);};
  return border;
 }
 UIElement CenterNode(Device dev,bool hub){var e=(FrameworkElement)Node(dev,hub?purple:blue,hub);e.Width=274;e.HorizontalAlignment=HorizontalAlignment.Center;return e;}
 void Map(){
  var nodes=now.Devices.Where(d=>d.Ip!=now.Ip&&d.Ip!=now.Gateway).ToList();
  int pages=Math.Max(1,(nodes.Count+3)/4);mapPage=Math.Min(mapPage,pages-1);
  var group=nodes.Skip(mapPage*4).Take(4).ToList();
  var tools=Line();if(pages>1){
   tools.Children.Add(Btn("‹",()=>{mapPage=(mapPage+pages-1)%pages;Draw();}));
   tools.Children.Add(T("   "+(mapPage+1)+" / "+pages,13,sub));
   tools.Children.Add(Btn("›",()=>{mapPage=(mapPage+1)%pages;Draw();}));
  }
  tools.Children.Add(Btn("Список  ·  "+now.Devices.Count,()=>Navigate(1),true));
  var art=Stack(Between(T("Карта сети",19,fg,true),tools));
  var legend=Line(T("●   Этот ПК       ",13,blue),T("●   Шлюз       ",13,purple),T("┄   Соседи из кэша Windows",13,sub));legend.Margin=M(9,24);art.Children.Add(legend);
  art.Children.Add(CenterNode(now.Devices.First(d=>d.Ip==now.Ip),false));
  var link=new Grid{Height=66};
  link.Children.Add(new Border{Width=2,Background=B(purple),HorizontalAlignment=HorizontalAlignment.Center});
  var text=T((now.Wifi?"Wi-Fi":"Ethernet")+"  ·  "+F(now.Ping)+" мс",13,sub);
  text.Margin=new Thickness(14,0,0,0);link.Children.Add(Columns(new[]{1.0,1.0},new Border(),text));art.Children.Add(link);
  art.Children.Add(CenterNode(now.Devices.First(d=>d.Ip==now.Gateway),true));
  if(group.Count>0){
   var fork=new Grid{Height=76};
   var cells=new UniformGrid{Columns=group.Count};
   foreach(var dev in group)cells.Children.Add(Node(dev,sub));
   fork.SizeChanged+=(o,e)=>{
    fork.Children.Clear();double w=e.NewSize.Width,delta=w/group.Count;
    Action<double,double,double,double> line=(x,y,x2,y2)=>fork.Children.Add(new Line{X1=x,Y1=y,X2=x2,Y2=y2,Stroke=B(sub),StrokeThickness=1.5,StrokeDashArray=new DoubleCollection{4,4},Opacity=.62});
    line(w/2,0,w/2,36);line(delta/2,36,w-delta/2,36);
    for(int k=0;k<group.Count;k++)line(delta*(k+.5),36,delta*(k+.5),76);
   };
   art.Children.Add(fork);art.Children.Add(cells);
  }
  var foot=Desc(group.Count==0?"Других записей в кэше Windows пока нет.":"Нажмите на устройство для подробностей. Пунктир обозначает записи в кэше. Сейчас эти устройства могут быть отключены.");foot.Margin=M(26,3);art.Children.Add(foot);
  body.Children.Add(PanelBox(art,24));
  var toolsPanel=PanelBox(Between(Stack(T("Безопасность и DNS",16,fg,true),T("Состояние брандмауэра Windows и проверка DNS по кнопке",13,sub)),Btn("Проверить",Tools,true)));toolsPanel.Margin=M(14);body.Children.Add(toolsPanel);
 }
}
}