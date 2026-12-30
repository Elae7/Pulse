using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Pulse {
internal partial class MainWindow {
 static Color Tone(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
 static Brush Ramp(string a,string b,string c,double angle){
  var brush=new LinearGradientBrush(Tone(a),Tone(c),angle);
  brush.GradientStops.Add(new GradientStop(Tone(b),.49));brush.Freeze();return brush;
 }
 Brush LensEdge(){
  var g=new LinearGradientBrush{StartPoint=new Point(.14,0),EndPoint=new Point(.84,1)};
  string[] stops=light?new[]{"#FFFFFFFF","#966784B2","#59FFFFFF","#9CA4C6F0","#FFFFFFFF"}:new[]{"#D9E7FAFF","#6973C5EE","#2CFFFFFF","#84799ADC","#BCCCEBFF"};
  for(int i=0;i<stops.Length;i++)g.GradientStops.Add(new GradientStop(Tone(stops[i]),i*.25));
  g.Freeze();return g;
 }
 Brush Refract(bool active){
  if(SystemParameters.HighContrast)return B(active?tint:card);
  return active?(light?Ramp("#FFFCFFFF","#CCB6DFFF","#FCE2EBFF",73):Ramp("#CF6B98BE","#8D4A739F","#AA60739A",73)):
   (light?B("#4FFFFFFF"):B("#0DFFFFFF"));
 }
 Border Lens(UIElement content){
  var shell=PanelBox(content,11);
  if(SystemParameters.HighContrast)return shell;
  shell.CornerRadius=new CornerRadius(26);
  shell.BorderBrush=LensEdge();
  shell.Background=light?Ramp("#F5FFFFFF","#E1E3EEFC","#F4F4F1FF",65):Ramp("#EF30445C","#E4111B30","#F02B2949",65);
  shell.Child=null;
  var layers=new Grid{Margin=new Thickness(-11)};
  var shine=new RadialGradientBrush(Tone(light?"#E8FFFFFF":"#4253DDF9"),Colors.Transparent);
  shine.Center=shine.GradientOrigin=new Point(.25,.02);shine.RadiusX=.8;shine.RadiusY=.53;
  layers.Children.Add(new Border{Background=shine,CornerRadius=new CornerRadius(25),IsHitTestVisible=false});
  layers.Children.Add(new Border{CornerRadius=new CornerRadius(25),BorderThickness=new Thickness(1.5,1.5,1.5,1),BorderBrush=Ramp("#54FFFFFF","#01FFFFFF","#29DDFEFF",82),IsHitTestVisible=false});
  layers.Children.Add(new Border{Child=content,Padding=new Thickness(11)});
  shell.Child=layers;
  if(SystemParameters.ClientAreaAnimation){
   shell.MouseMove+=(sender,e)=>{
    var pos=e.GetPosition(shell);
    if(shell.ActualWidth<=0||Math.Abs(pos.X/shell.ActualWidth-shine.Center.X)<.025)return;
    shine.Center=shine.GradientOrigin=new Point(pos.X/shell.ActualWidth,.03);
   };
   shell.MouseLeave+=delegate{shine.Center=shine.GradientOrigin=new Point(.25,.02);};
  }
  return shell;
 }
}
}
