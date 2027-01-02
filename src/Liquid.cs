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
  if(!UseGlass)return B(edge);
  return light?Ramp("#FFDAE4EF","#FFCAD5E2","#FFD9E2EB",70):Ramp("#FF46556B","#FF344154","#FF3C4B5F",70);
 }
 Brush Refract(bool active){
  if(!UseGlass)return B(active?tint:card);
  return active?(light?Ramp("#FFFCFFFF","#CCB6DFFF","#FCE2EBFF",73):Ramp("#CF6B98BE","#8D4A739F","#AA60739A",73)):
   (light?B("#4FFFFFFF"):B("#0DFFFFFF"));
 }
 Border Lens(UIElement content){
  var shell=PanelBox(content,11);
  shell.CornerRadius=new CornerRadius(14);
  shell.BorderBrush=LensEdge();
  if(UseGlass)shell.Background=light?Ramp("#FFFFFFFF","#FFF9FBFD","#FFF4F7FB",65):Ramp("#FF1D2838","#FF192330","#FF19212C",65);
  return shell;
 }
}
}
