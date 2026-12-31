using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace Pulse{
internal partial class MainWindow{
 class Hour{
  public int Tests,Replies,Peak,Changes;
  public long Sum;
  public string Delay{get{return Replies==0?"—":Math.Round(Sum/(double)Replies)+" "+Locale.Ms;}}
 }
 readonly Dictionary<long,Hour> hours=new Dictionary<long,Hour>();
 string weekPath{get{return Path.Combine(Path.GetDirectoryName(config),"week-v2.dat");}}
 DateTime flushed=DateTime.MinValue;
 bool weekError;
 long HourKey(DateTime t){return t.ToUniversalTime().Ticks/TimeSpan.TicksPerHour;}
 void TrimWeek(){
  long cut=HourKey(DateTime.Today.AddDays(-6));
  foreach(var k in hours.Keys.Where(x=>x<cut||x>HourKey(DateTime.Now)).ToList())hours.Remove(k);
 }
 void LoadWeek(){
  try{
   if(File.Exists(weekPath))foreach(string line in File.ReadAllLines(weekPath)){
    var f=line.Split(',');if(f.Length!=6)continue;
    long[] n=new long[6];bool ok=true;for(int j=0;j<6;j++)if(!long.TryParse(f[j],out n[j])||n[j]<0||n[j]>int.MaxValue)ok=false;
    if(ok&&n[2]<=n[1])hours[n[0]]=new Hour{Tests=(int)n[1],Replies=(int)n[2],Sum=n[3],Peak=(int)n[4],Changes=(int)n[5]};
   }
   TrimWeek();
  }catch{weekError=true;}
 }
 void SaveWeek(){
  TrimWeek();
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(config));
   File.WriteAllLines(weekPath+".tmp",hours.Select(x=>string.Join(",",new long[]{x.Key,x.Value.Tests,x.Value.Replies,x.Value.Sum,x.Value.Peak,x.Value.Changes})));
   if(File.Exists(weekPath))File.Replace(weekPath+".tmp",weekPath,null);else File.Move(weekPath+".tmp",weekPath);
   weekError=false;
  }catch{weekError=true;}
  flushed=DateTime.UtcNow;
 }
 void CountWeek(Sample s,bool dropped){
  long key=HourKey(DateTime.Now);
  if(!hours.ContainsKey(key))hours[key]=new Hour();
  Hour h=hours[key];
  if(dropped)h.Changes++;
  if(s!=null&&s.Probe){
   h.Tests++;
   if(!double.IsNaN(s.Ping)){h.Replies++;h.Sum+=(long)s.Ping;h.Peak=Math.Max(h.Peak,(int)s.Ping);}
  }
  if(Math.Abs((DateTime.UtcNow-flushed).TotalSeconds)>=60)SaveWeek();
 }
 void Week(){
  var p=Stack(Between(T("Последние 7 дней",18,fg,true),Btn("События сеанса  →",()=>OpenHistory(1))));
  p.Children.Add(Desc("Ответы шлюза на этом ПК по часам, для всех подключений. Наведите мышь на час для подробностей."));
  var legend=Line(T("■  До 100 мс      ",12,green),T("■  Пик > 100 мс      ",12,amber),T("■  Пропуск ответа или разрыв     ",12,"#F16C82"),T("□  Нет замеров",12,sub));legend.Margin=M(0,16);p.Children.Add(legend);
  var axis=new UniformGrid{Columns=24};
  for(int j=0;j<24;j++)axis.Children.Add(T(j%3==0?j.ToString("00"):"",11,sub));
  p.Children.Add(Columns(new[]{1.0,7,1},T("День",12,sub),axis,T("Среднее",12,sub)));
  for(int i=6;i>=0;i--){
   var day=DateTime.Today.AddDays(-i);var tiles=new UniformGrid{Columns=24};long sum=0;int replies=0;
   for(int j=0;j<24;j++){
    Hour h;hours.TryGetValue(HourKey(day.AddHours(j)),out h);
    string color=edge,tip=L("Нет данных");
    if(h!=null&&(h.Tests>0||h.Changes>0)){
     sum+=h.Sum;replies+=h.Replies;
     color=h.Tests>h.Replies||h.Changes>0?"#F16C82":h.Peak>100?amber:green;
     tip=L("Среднее: ")+h.Delay+"\n"+L("Без ответа: ")+(h.Tests-h.Replies)+" "+L("из")+" "+h.Tests+"\n"+L("Разрывы: ")+h.Changes;
    }
    tiles.Children.Add(new Border{Margin=new Thickness(2),Height=29,CornerRadius=new CornerRadius(5),Background=B(color),ToolTip=day.ToString("dd.MM")+"   "+j.ToString("00")+":00\n"+tip});
   }
   var g=Columns(new[]{1.0,7,1},T(i==0?"Сегодня":day.ToString("dd.MM"),13,fg,true),tiles,T(replies>0?"  "+Math.Round(sum/(double)replies)+" "+Locale.Ms:"  —",13,sub));g.Margin=M(3,3);p.Children.Add(g);
  }
  p.Children.Add(Desc(weekError?"Не удалось сохранить историю на диске.":"Пустые часы означают отсутствие данных. Пропущенный ответ ICMP сам по себе не доказывает сбой интернета."));
  p.Children.Add(Between(T("Только локальные итоги без IP и MAC",12,sub),Btn("Очистить историю",()=>{
   if(MessageBox.Show(this,L("Удалить сводку за семь дней?"),"Pinglo",MessageBoxButton.YesNo)==MessageBoxResult.Yes){hours.Clear();SaveWeek();Draw();}
  })));
  body.Children.Add(PanelBox(p,23));
 }
}
}