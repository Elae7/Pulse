using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;

namespace Pulse {
internal partial class MainWindow {
 // Share geometry across views. Each control inherits its current palette.
 static readonly Lazy<ResourceDictionary> chromeTemplates=new Lazy<ResourceDictionary>(()=>
 (ResourceDictionary)XamlReader.Parse(@"
 <ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
   xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <ControlTemplate x:Key='menu' TargetType='ContextMenu'>
   <Border Padding='4' CornerRadius='13' Background='{TemplateBinding Background}'
      BorderThickness='1' BorderBrush='{TemplateBinding BorderBrush}'>
    <ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'>
     <ItemsPresenter KeyboardNavigation.DirectionalNavigation='Cycle'/>
    </ScrollViewer>
   </Border>
  </ControlTemplate>
  <ControlTemplate x:Key='option' TargetType='MenuItem'>
   <Border x:Name='surface' Background='Transparent' Padding='10,7' CornerRadius='9'>
    <DockPanel>
     <Path x:Name='mark' Visibility='Collapsed' Data='M1 6 L5 10 L12 2' Width='14' Height='12'
       StrokeThickness='1.7' StrokeLineJoin='Round' Stroke='{TemplateBinding Foreground}' Margin='0,0,6,0'/>
     <ContentPresenter ContentSource='Header' RecognizesAccessKey='True'/>
    </DockPanel>
   </Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsCheckable' Value='True'><Setter TargetName='mark' Property='Visibility' Value='Hidden'/></Trigger>
    <Trigger Property='IsChecked' Value='True'><Setter TargetName='mark' Property='Visibility' Value='Visible'/></Trigger>
    <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='surface' Property='Background' Value='{Binding Background,RelativeSource={RelativeSource TemplatedParent}}'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter TargetName='surface' Property='Opacity' Value='.56'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate>
  <ControlTemplate x:Key='trackButton' TargetType='RepeatButton'>
   <Border Background='Transparent'><Border Background='{TemplateBinding Background}' Height='4' CornerRadius='2'/></Border>
  </ControlTemplate>
  <ControlTemplate x:Key='alpha' TargetType='Slider'>
   <Grid Height='20' Background='Transparent'>
    <Border Height='4' CornerRadius='2' Background='{TemplateBinding Background}'/>
    <Track x:Name='PART_Track'>
     <Track.DecreaseRepeatButton>
      <RepeatButton Command='Slider.DecreaseLarge' Focusable='False' Background='{TemplateBinding Foreground}' Template='{StaticResource trackButton}'/>
     </Track.DecreaseRepeatButton>
     <Track.Thumb><Thumb Width='16' Height='20' Background='{TemplateBinding Foreground}'>
      <Thumb.Template><ControlTemplate TargetType='Thumb'>
       <Ellipse Fill='{TemplateBinding Background}' Height='16' Stroke='#60FFFFFF'/>
      </ControlTemplate></Thumb.Template>
     </Thumb></Track.Thumb>
     <Track.IncreaseRepeatButton>
      <RepeatButton Command='Slider.IncreaseLarge' Focusable='False' Background='Transparent' Template='{StaticResource trackButton}'/>
     </Track.IncreaseRepeatButton>
    </Track>
   </Grid>
  </ControlTemplate>
  <ControlTemplate x:Key='scroll' TargetType='ScrollBar'>
   <Grid Width='14' Background='Transparent'>
    <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
     <Track.DecreaseRepeatButton>
      <RepeatButton Command='ScrollBar.PageUpCommand' Focusable='False' Background='Transparent' Template='{StaticResource trackButton}'/>
     </Track.DecreaseRepeatButton>
     <Track.Thumb><Thumb Background='{TemplateBinding Foreground}'>
      <Thumb.Template><ControlTemplate TargetType='Thumb'>
       <Border Background='Transparent' Padding='4,2'>
        <Border x:Name='handle' CornerRadius='3' Background='{TemplateBinding Background}' Opacity='.5'/>
       </Border>
       <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='handle' Property='Opacity' Value='.95'/></Trigger>
        <Trigger Property='IsDragging' Value='True'><Setter TargetName='handle' Property='Opacity' Value='1'/></Trigger>
       </ControlTemplate.Triggers>
      </ControlTemplate></Thumb.Template>
     </Thumb></Track.Thumb>
     <Track.IncreaseRepeatButton>
      <RepeatButton Command='ScrollBar.PageDownCommand' Focusable='False' Background='Transparent' Template='{StaticResource trackButton}'/>
     </Track.IncreaseRepeatButton>
    </Track>
   </Grid>
  </ControlTemplate>
 </ResourceDictionary>"));

 ContextMenu PanelMenu(){
  var menu=new ContextMenu();
  if(SystemParameters.HighContrast)return menu;
  menu.Template=(ControlTemplate)chromeTemplates.Value["menu"];
  menu.Background=B(card);menu.BorderBrush=LensEdge();menu.Foreground=B(fg);
  menu.FontFamily=FontFamily;menu.FontSize=13;menu.HasDropShadow=true;
  var style=new Style(typeof(MenuItem));
  style.Setters.Add(new Setter(TemplateProperty,chromeTemplates.Value["option"]));
  style.Setters.Add(new Setter(BackgroundProperty,B(tint)));
  style.Setters.Add(new Setter(ForegroundProperty,B(fg)));
  menu.ItemContainerStyle=style;
  return menu;
 }
 void StyleSlider(Slider slider){
  slider.IsMoveToPointEnabled=true;slider.SmallChange=5;slider.LargeChange=10;
  if(SystemParameters.HighContrast)return;
  slider.Background=B(edge);slider.Foreground=B(purple);
  slider.Template=(ControlTemplate)chromeTemplates.Value["alpha"];
 }
 void StyleScroll(ScrollViewer host){
  if(SystemParameters.HighContrast)return;
  var style=new Style(typeof(ScrollBar));
  var vertical=new Trigger{Property=ScrollBar.OrientationProperty,Value=Orientation.Vertical};
  vertical.Setters.Add(new Setter(TemplateProperty,chromeTemplates.Value["scroll"]));
  vertical.Setters.Add(new Setter(WidthProperty,14d));
  vertical.Setters.Add(new Setter(ForegroundProperty,B(sub)));
  style.Triggers.Add(vertical);
  host.Resources[typeof(ScrollBar)]=style;
 }
}
}