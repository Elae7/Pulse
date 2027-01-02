using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System;
namespace Pulse {
internal partial class MainWindow {
 static readonly Lazy<ControlTemplate> disclosure=new Lazy<ControlTemplate>(()=>
  (ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
  <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Expander'>
   <StackPanel>
    <ToggleButton IsChecked='{Binding IsExpanded, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'
       HorizontalAlignment='Left' Cursor='Hand' Foreground='{TemplateBinding Foreground}'
       Content='{TemplateBinding Header}' FontSize='13' FontWeight='SemiBold'>
     <ToggleButton.Template>
      <ControlTemplate TargetType='ToggleButton'>
       <Border Background='Transparent' Padding='4,0,9,0' Height='32' CornerRadius='9' x:Name='surface'>
        <StackPanel Orientation='Horizontal' VerticalAlignment='Center'>
         <Path x:Name='arrow' Data='M2 1 L6 5 L2 9' Width='9' Height='10' Margin='1,0,7,0'
            Stroke='{TemplateBinding Foreground}' StrokeThickness='1.6' StrokeLineJoin='Round' RenderTransformOrigin='.5,.5'/>
         <ContentPresenter VerticalAlignment='Center'/>
        </StackPanel>
       </Border>
       <ControlTemplate.Triggers>
        <Trigger Property='IsChecked' Value='True'>
         <Setter TargetName='arrow' Property='RenderTransform'><Setter.Value><RotateTransform Angle='90'/></Setter.Value></Setter>
        </Trigger>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='surface' Property='Background' Value='#207CBFFF'/></Trigger>
       </ControlTemplate.Triggers>
      </ControlTemplate>
     </ToggleButton.Template>
    </ToggleButton>
    <ContentPresenter x:Name='items' Visibility='Collapsed' Margin='0,4,0,0'/>
   </StackPanel>
   <ControlTemplate.Triggers>
    <Trigger Property='IsExpanded' Value='True'><Setter TargetName='items' Property='Visibility' Value='Visible'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate>"));
 Button IconBtn(string kind,string label,Action action){
  string data=kind=="play"?"M6 4 L17 10 L6 16 Z":kind=="pause"?"M7 4 V16 M13 4 V16":kind=="widget"?"M2 4 H18 V15 H2 Z M10 9 H16 V13 H10 Z":kind=="report"?"M5 2 H12 L16 6 V18 H5 Z M8 9 H13 M8 13 H13":"M3 5 H17 M3 10 H17 M3 15 H17 M7 3 V7 M13 8 V12 M9 13 V17";
  if(kind=="info")data="M10 1 A9 9 0 1 1 9.99 1 M10 9 V14 M10 6 V6.2";
  if(kind=="search")data="M15 9 A6 6 0 1 1 3 9 A6 6 0 1 1 15 9 M13.5 13.5 L19 19";
  if(kind=="theme")data="M10 2 A8 8 0 1 0 10 18 A8 8 0 1 0 10 2 M10 2 V18 M13 5 V15 M16 8 V12";
  var b=Btn("",action,false,label);
  b.Padding=new Thickness(9,7,9,7);
  var path=new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Stroke=B(kind=="search"?purple:kind=="theme"?blue:kind=="report"?green:fg),StrokeThickness=1.6,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=18,Height=18,Stretch=Stretch.Uniform};
  b.Content=path;
  System.Windows.Automation.AutomationProperties.SetName(b,L(label));
  return b;
 }
 void FadeIn(UIElement element){
  if(!MotionEnabled||element==null||(!IsVisible&&!element.IsVisible))return;
  var animation=new DoubleAnimation(.68,1,TimeSpan.FromMilliseconds(155)){
   EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
  };
  element.BeginAnimation(OpacityProperty,animation);
 }
 void HoverWash(Button b,bool hot){
  if(b.Template==null||!b.IsLoaded)return;
  var layer=b.Template.FindName("HoverWash",b) as Border;
  if(layer==null)return;
  bool frame=b.Cursor==System.Windows.Input.Cursors.Arrow;
  bool close=frame&&b.Tag as string=="close";
  layer.Background=B(close?"#26FF3B30":light?"#16005BA6":"#207CC5FF");
  double duration=frame?180:240;
  FadeTo(layer,hot?1:0,duration);
  if(close)FadeTo(((Grid)b.Content).Children[1],hot?1:0,duration);
 }
 void FadeTo(UIElement item,double target,double ms){
  double from=item.Opacity;item.Opacity=target;
  if(!MotionEnabled||!((FrameworkElement)item).IsLoaded||!item.IsVisible){item.BeginAnimation(OpacityProperty,null);return;}
  item.BeginAnimation(OpacityProperty,new DoubleAnimation(from,target,TimeSpan.FromMilliseconds(ms)){
   EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
 }
 void AnimateButton(Button b){
  if(!MotionEnabled)return;
  b.MouseEnter+=ButtonMotion;b.MouseLeave+=ButtonMotion;
  b.IsKeyboardFocusedChanged+=ButtonFocus;
  b.PreviewMouseLeftButtonDown+=ButtonPress;b.PreviewMouseLeftButtonUp+=ButtonMotion;
  b.LostMouseCapture+=ButtonMotion;
 }
 void ButtonFocus(object sender,DependencyPropertyChangedEventArgs e){ButtonMotion(sender,null);}
 void ButtonPress(object sender,RoutedEventArgs e){MoveButton((Button)sender,.97);}
 void ButtonMotion(object sender,RoutedEventArgs e){
  var b=(Button)sender;
  MoveButton(b,1);
 }
 void MoveButton(Button b,double target){
  if(!b.IsVisible||!MotionEnabled)return;
  var group=b.RenderTransform as TransformGroup;
  var scale=group==null?null:group.Children[0] as ScaleTransform;
  if(scale==null){
   if(target==1&&!b.IsMouseOver)return;
   scale=new ScaleTransform();group=new TransformGroup();group.Children.Add(scale);group.Children.Add(new TranslateTransform());b.RenderTransform=group;b.RenderTransformOrigin=new Point(.5,.5);
  }
  double lift=target==1&&b.IsMouseOver&&b.Cursor!=System.Windows.Input.Cursors.Arrow?-1:0;
  var translate=(TranslateTransform)group.Children[1];
  double y=translate.Y;translate.Y=lift;
  if(y!=lift)translate.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(y,lift,TimeSpan.FromMilliseconds(230)){
   EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
  if((double)scale.GetAnimationBaseValue(ScaleTransform.ScaleXProperty)==target)return;
  double from=scale.ScaleX;
  scale.ScaleX=scale.ScaleY=target;
  var motion=new DoubleAnimation(from,target,TimeSpan.FromMilliseconds(target<1?95:175)){
   EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,motion);
  scale.BeginAnimation(ScaleTransform.ScaleYProperty,motion);
 }
 void More(){
  StackPanel p;var w=Popup("Настройки",out p);
  w.Width=408;p.Margin=new Thickness(5);
  FillSettings(w,p,false);
  w.ShowDialog();
 }
 void FillSettings(Window w,StackPanel p,bool expanded){
  p.Children.Clear();w.Background=ShellBackdrop();
  var host=w.Content as ScrollViewer;var surface=host==null?null:host.Content as Border;if(surface!=null)StyleLens(surface);
  var more=new Expander{Template=disclosure.Value,Header=Bi("Дополнительные настройки","More settings"),Foreground=B(fg),Margin=M(10,6),IsExpanded=expanded};
  Action refresh=()=>{ApplyAppearance();FillSettings(w,p,more.IsExpanded);};
  p.Children.Add(Between(T("Настройки",19,fg,true),Btn("О приложении",()=>{w.Close();About();})));
  Action<StackPanel,string,string,string,bool,Action> pair=(target,label,a,b,on,change)=>{
   var row=Between(T(label,13,sub,true),Line(Btn(a,()=>{if(!on){change();refresh();}},on),
    Btn(b,()=>{if(on){change();refresh();}},!on)));
   row.Margin=M(2,2);target.Children.Add(row);
  };
  // The common everyday controls are visible immediately; other settings are one disclosure away.
  pair(p,Bi("Тема","Theme"),Bi("Тёмная","Dark"),Bi("Светлая","Light"),!light,()=>light=!light);
  var actions=Between(Btn("Виджет и уведомления",()=>{w.Close();OpenWidgetSettings(this);}),
   Btn(paused?Bi("Продолжить","Resume"):Bi("Пауза","Pause"),()=>{w.Close();TogglePause();},paused,L(paused?"Продолжить замеры":"Пауза замеров")));
  actions.Margin=M(8,0);p.Children.Add(actions);
  var extra=Stack();
  var appearance=T(Bi("Оформление","Appearance"),13,sub,true);appearance.Margin=M(8,2);extra.Children.Add(appearance);
  AddLanguagePicker(refresh,extra);
  pair(extra,Bi("Стиль","Style"),"Liquid Glass","Graphite",!graphite,()=>graphite=!graphite);
  pair(extra,Bi("Анимация","Motion"),"Windows",Bi("Меньше","Reduced"),!reduceMotion,()=>reduceMotion=!reduceMotion);
  if(!graphite)extra.Children.Add(Btn(winter?"Выключить зимнее оформление":"Включить зимнее оформление",()=>{w.Close();winter=!winter;ApplyAppearance();}));
  var tools=T(Bi("Быстрые действия и инструменты","Quick actions and tools"),13,sub,true);tools.Margin=M(12,2);extra.Children.Add(tools);
  extra.Children.Add(Btn("Карта",()=>{w.Close();Navigate(3);}));
  extra.Children.Add(Btn("Быстрые действия   ·   Ctrl + K",()=>{w.Close();Commands();}));
  extra.Children.Add(Btn("Контроль сети",()=>{w.Close();MonitorPage();}));
  extra.Children.Add(Btn("Проверить доступ к сайту",()=>{w.Close();Tools();}));
  if(now!=null)extra.Children.Add(Btn("Сохранить отчёт",()=>{w.Close();Report();}));
  if(now!=null)extra.Children.Add(Btn("Моё подключение",()=>{w.Close();Info();}));
  more.Content=extra;p.Children.Add(more);
 }
 void About(){
  StackPanel p;var w=Popup("О Pinglo",out p);
  p.Children.Add(Desc(L("Версия ")+ReleaseVersion+L("   ·   Портативное приложение")));
  p.Children.Add(Desc(Locale.English?"Created by Elae7":"Автор проекта · Elae7"));
  Plan(p,"Pinglo для Windows","Твоя сеть изнутри. Смотри события, расход трафика и изменения подключения.");
  p.Children.Add(Desc("История за 30 дней хранится на этом ПК. Проверки внешнего IP, DNS, HTTPS и обновлений запускаются по кнопке."));
  var status=Desc("Проверка версии на GitHub запускается вручную.");
  Button check=null;
  check=Btn("Проверить обновления",async ()=>{
   check.IsEnabled=false;status.Text=L("Проверяю GitHub…");
   status.Text=await System.Threading.Tasks.Task.Run(()=>WebCheck(true));check.IsEnabled=true;
  },true);
  p.Children.Add(Line(check,Btn("Релизы ↗",()=>{
   try{System.Diagnostics.Process.Start(Releases);}
   catch{status.Text=Releases;}
  })));
  p.Children.Add(status);w.ShowDialog();
 }
 void Plan(StackPanel list,string title,string text){
  list.Children.Add(T(title,15,fg,true));list.Children.Add(Desc(text));
 }
}
}
