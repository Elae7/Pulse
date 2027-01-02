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
 // Layered translucent WPF materials over an internal, frozen backdrop.
 // Not Desktop acrylic: no external window capture, blur effects or P/Invoke.
 Brush ShellBackdrop(){
  if(!UseGlass)return B(bg);
  var g=new RadialGradientBrush(Tone(light?"#E4F0FF":winter?"#1E354B":"#22364B"),Tone(bg)){
   Center=new Point(.18,.02),GradientOrigin=new Point(.18,.02),RadiusX=.92,RadiusY=1.1};
  g.GradientStops.Insert(1,new GradientStop(Tone(light?"#EFF4FA":"#101B29"),.55));g.Freeze();return g;
 }
 Brush LensEdge(){
  if(!UseGlass)return B(edge);
  return light?Ramp("#FFFCFFFF","#A9A7B8CF","#C5CDDBE6",75):Ramp("#789CD0FA","#334F6783","#6D54697D",75);
 }
 Brush GlassNav(){
  if(!UseGlass)return B(card);
  return light?Ramp("#F5FFFFFF","#DCEAF3FD","#DDF5F8FC",75):Ramp("#D43A4A5E","#B01E2A3A","#D31B2532",75);
 }
 Brush Refract(bool active){
  if(!UseGlass)return B(active?tint:card);
  return active?(light?Ramp("#F8FFFFFF","#E5DCEEFF","#F0E7F0FA",70):Ramp("#C65A7B9C","#A03B526A","#C32D4158",70)):
   (light?B("#40FFFFFF"):B("#0EFFFFFF"));
 }
 Border Lens(UIElement content){
  var shell=PanelBox(content,11);
  StyleLens(shell);return shell;
 }
 void StyleLens(Border shell){
  shell.CornerRadius=new CornerRadius(18);shell.BorderBrush=LensEdge();
  shell.Background=UseGlass?(light?Ramp("#F8FFFFFF","#E8F4F8FE","#EFFCFFFF",70):Ramp("#DD28394E","#D3182433","#E217202D",70)):B(card);
 }
}
}
