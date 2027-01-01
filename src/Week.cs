using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace Pulse{
internal partial class MainWindow{
 internal class Hour{
  public int Tests,Replies,Peak,Changes,Slow,WeakBad,Signals,MinSignal=101,Observed;
  public long Sum;
  public string Delay{get{return Replies==0?"—":Math.Round(Sum/(double)Replies)+" "+Locale.Ms;}}
 }
 readonly Dictionary<long,Hour> hours=new Dictionary<long,Hour>();
 string weekPath{get{return Path.Combine(Path.GetDirectoryName(config),"week-v2.dat");}}
 DateTime flushed=DateTime.MinValue;
 bool weekError;
 long HourKey(DateTime t){return t.ToUniversalTime().Ticks/TimeSpan.TicksPerHour;}
 void TrimWeek(){
  long cut=HourKey(DateTime.Today.AddDays(-29));
  foreach(var k in hours.Keys.Where(x=>x<cut||x>HourKey(DateTime.Now)).ToList())hours.Remove(k);
 }
 void LoadWeek(){
  try{
   if(File.Exists(weekPath))foreach(string line in File.ReadAllLines(weekPath)){
    var f=line.Split(',');if(f.Length!=6&&f.Length!=11)continue;
    long[] n=new long[11];bool ok=true;for(int j=0;j<f.Length;j++)if(!long.TryParse(f[j],out n[j])||n[j]<0||n[j]>int.MaxValue)ok=false;
    if(ok&&n[2]<=n[1]&&n[6]<=n[2]&&n[7]<=n[8]&&n[9]<=101&&n[10]<=n[1])hours[n[0]]=new Hour{Tests=(int)n[1],Replies=(int)n[2],Sum=n[3],Peak=(int)n[4],Changes=(int)n[5],Slow=(int)n[6],WeakBad=(int)n[7],Signals=(int)n[8],MinSignal=n[8]==0?101:(int)n[9],Observed=(int)n[10]};
   }
   TrimWeek();
  }catch{weekError=true;}
 }
 void SaveWeek(){
  TrimWeek();
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(config));
   File.WriteAllLines(weekPath+".tmp",hours.Select(x=>string.Join(",",new long[]{x.Key,x.Value.Tests,x.Value.Replies,x.Value.Sum,x.Value.Peak,x.Value.Changes,x.Value.Slow,x.Value.WeakBad,x.Value.Signals,x.Value.MinSignal,x.Value.Observed})));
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
   h.Tests++;h.Observed++;
   if(s.Ping>=100)h.Slow++;
   if(s.Wifi&&s.Signal>=0&&s.Signal<=100){
    h.Signals++;h.MinSignal=Math.Min(h.MinSignal,(int)s.Signal);
    if(s.Signal<45&&(s.Ping>=100||double.IsNaN(s.Ping)))h.WeakBad++;
   }
   if(!double.IsNaN(s.Ping)){h.Replies++;h.Sum+=(long)s.Ping;h.Peak=Math.Max(h.Peak,(int)s.Ping);}
  }
  if(Math.Abs((DateTime.UtcNow-flushed).TotalSeconds)>=60)SaveWeek();
 }
 DateTime nextReportRefresh;
 int reportDays=30;
 void Week(){
  nextReportRefresh=DateTime.UtcNow.AddSeconds(30);
  var report=BuildReport(reportDays);
  var pdf=Btn(pdfBusy?"…":"↓ PDF",SavePdf,true,Locale.English?"Save in Documents / Pinglo":"Сохранить в Документы / Pinglo");
  pdf.IsEnabled=!pdfBusy&&report.HasData;
  pdf.Opacity=pdf.IsEnabled?1:.5;
  var p=Stack(Between(Line(T(Bi("До роутера    ","Router ping    "),18,fg,true),Btn("7 "+L("дней"),()=>{reportDays=7;Draw();},reportDays==7),Btn("30 "+L("дней"),()=>{reportDays=30;Draw();},reportDays==30)),Line(Btn("CSV",Report,false,Locale.English?"Current session only":"Только текущий сеанс"),pdf)));
  if(weekError)p.Children.Add(Desc("Не удалось сохранить историю на диске."));
  if(pdfMessage!=null&&DateTime.UtcNow<pdfUntil)p.Children.Add(Desc(pdfMessage));
  var summary=T(report.Summary,13,fg,true);summary.TextWrapping=TextWrapping.Wrap;summary.Margin=M(8,4);
  p.Children.Add(summary);
  var insight=Desc(report.Insight);insight.Margin=M(0,8);p.Children.Add(insight);
  var legend=Line(T("■  < 100 "+Locale.Ms+"     ",12,green),T("■  ≥ 100 "+Locale.Ms+"     ",12,amber),T("■  "+L("Пропуск ответа или разрыв")+"     ",12,"#F16C82"),T("□  "+L("Нет данных"),12,sub));legend.Margin=M(2,7);p.Children.Add(legend);
  var axis=new UniformGrid{Columns=24};
  for(int j=0;j<24;j++)axis.Children.Add(T(j%3==0?j.ToString("00"):"",11,sub));
  p.Children.Add(Columns(new[]{1.2,7,1.3},T("День",12,sub),axis,T("Среднее",12,sub)));
  for(int i=0;i<reportDays;i++){
   var daily=report.Days[reportDays-i-1];
   var day=report.Start.AddDays(reportDays-i-1);var tiles=new UniformGrid{Columns=24};
   for(int j=0;j<24;j++){
    Hour h=daily.Slots[j];
    string color=edge,tip=L("Нет данных");
    if(h!=null&&(h.Tests>0||h.Changes>0)){
     color=h.Tests>h.Replies||h.Changes>0?"#F16C82":h.Peak>=100?amber:green;
     tip=L("Пик")+" "+(h.Replies==0?"—":h.Peak+" "+Locale.Ms)+(h.Signals>0?"   Wi-Fi min "+h.MinSignal+"%":"")+"\n"+L("Среднее: ")+h.Delay+"\n"+L("Без ответа: ")+(h.Tests-h.Replies)+" "+L("из")+" "+h.Tests+"\n"+L("Разрывы: ")+h.Changes;
    }
    tiles.Children.Add(new Border{Margin=new Thickness(2),Height=21,CornerRadius=new CornerRadius(5),Background=B(color),ToolTip=day.ToString("dd.MM")+"   "+j.ToString("00")+":00\n"+tip});
   }
   var g=Columns(new[]{1.2,7,1.3},T(i==0?"Сегодня":day.ToString("dd.MM"),13,fg,true),tiles,T(daily.Replies>0?"  "+Math.Round(daily.Sum/(double)daily.Replies)+" "+Locale.Ms:"  —",13,sub));g.Margin=M(1,1);p.Children.Add(g);
  }
  p.Children.Add(Desc(weekError?"Не удалось сохранить историю на диске.":"Пустые часы означают отсутствие данных. Пропущенный ответ ICMP сам по себе не доказывает сбой интернета."));
  p.Children.Add(Between(T("Только локальные итоги без IP и MAC",12,sub),Btn("Очистить историю",()=>{
   if(MessageBox.Show(this,L("Удалить всю историю за 30 дней?"),"Pinglo",MessageBoxButton.YesNo)==MessageBoxResult.Yes){hours.Clear();pdfMessage=null;SaveWeek();Draw();}
  })));
  body.Children.Add(Lens(p));
 }
}
}