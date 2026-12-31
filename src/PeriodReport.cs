using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using System.Globalization;

namespace Pulse {
internal partial class MainWindow {
 bool pdfBusy;
 DateTime pdfUntil;
 string pdfMessage;
 PeriodReport BuildReport(int days){
  var today=DateTime.Today;
  var report=new PeriodReport(today.AddDays(1-days),days,Locale.English);
  long current=HourKey(DateTime.Now);
  foreach(var entry in hours){
   var when=new DateTime(entry.Key*TimeSpan.TicksPerHour,DateTimeKind.Utc).ToLocalTime();
   int index=(when.Date-report.Start).Days;
   if(index<0||index>=days||entry.Key>current)continue;
   var h=entry.Value;
   var d=report.Days[index];
   var slot=d.Slots[when.Hour];
   if(slot==null)d.Slots[when.Hour]=slot=new Hour();
   slot.Tests+=h.Tests;slot.Replies+=h.Replies;slot.Sum+=h.Sum;slot.Changes+=h.Changes;
   slot.Peak=Math.Max(slot.Peak,h.Peak);slot.MinSignal=Math.Min(slot.MinSignal,h.MinSignal);slot.Signals+=h.Signals;
   d.Tests+=h.Tests;d.Replies+=h.Replies;d.Sum+=h.Sum;d.Changes+=h.Changes;
   d.Peak=Math.Max(d.Peak,h.Peak);d.MinSignal=Math.Min(d.MinSignal,h.MinSignal);
   report.Slow+=h.Slow;report.WeakBad+=h.WeakBad;report.Observed+=h.Observed;
  }
  return report;
 }
 async void SavePdf(){
  if(pdfBusy)return;
  var snapshot=BuildReport(reportDays);
  if(page!=4||historyTab!=2)OpenHistory(2);
  view.ScrollToTop();
  if(!snapshot.HasData){
   pdfMessage=Locale.English?"No readings to export yet.":"Пока нет замеров для отчёта.";
  }else{
   pdfBusy=true;pdfMessage=null;Draw();
   try{
    string folder=previewOnly?Path.GetDirectoryName(config):Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    if(string.IsNullOrEmpty(folder))throw new IOException();
    string file=Path.Combine(folder,"Pinglo","Pinglo-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".pdf");
    await Task.Run(()=>snapshot.Write(file));
    pdfMessage=(Locale.English?"Saved in Documents / Pinglo / ":"Сохранено в Документы / Pinglo / ")+Path.GetFileName(file);
   }catch(Exception){
    pdfMessage=Locale.English?"Could not save PDF. Check access to Documents.":"Не удалось записать PDF. Проверь доступ к папке «Документы».";
   }finally{pdfBusy=false;}
  }
  pdfUntil=DateTime.UtcNow.AddSeconds(25);
  if(!exiting&&page==4&&historyTab==2)Draw();
 }
}

// Snapshot contains only aggregate statistics, without interface or device identifiers.
internal sealed class PeriodReport {
 internal class Day {
  internal readonly MainWindow.Hour[] Slots=new MainWindow.Hour[24];
  internal long Tests,Replies,Sum,Changes;
  internal int Peak,MinSignal=101;
 }
 internal readonly DateTime Start;
 internal readonly Day[] Days;
 readonly bool en;
 internal long Slow,WeakBad,Observed;
 internal PeriodReport(DateTime start,int days,bool english){
  Start=start;en=english;Days=Enumerable.Range(0,days).Select(i=>new Day()).ToArray();
 }
 internal bool HasData{get{return Days.Any(d=>d.Tests+d.Changes>0);}}
 long Tests{get{return Days.Sum(d=>d.Tests);}}
 long Missed{get{return Tests-Days.Sum(d=>d.Replies);}}
 int Peak{get{return Days.Max(d=>d.Peak);}}
 internal string Summary{get{
  return Tests+(en?" checks    ·    Peak ":" замеров    ·    Пик ")+(Tests==Missed?"—":Peak+(en?" ms":" мс"))+
   (en?"    ·    Missed ":"    ·    Без ответа ")+Missed+(en?"    ·    Drops ":"    ·    Разрывы ")+Days.Sum(d=>d.Changes);
 }}
 internal string Insight{get{
  if(WeakBad>0)return en?"Weak Wi-Fi coincided with slow or missing router replies "+WeakBad+" time(s). Compare closer to the router.":"Слабый Wi-Fi совпал со скачком или пропуском ответа в "+WeakBad+" замерах. Сравни ближе к роутеру.";
  if(Days.Sum(d=>d.Changes)>0)return en?"Windows lost the active connection. Check the cable or Wi-Fi before testing websites.":"Windows теряла подключение. Проверь кабель или Wi-Fi, затем доступ к сайтам.";
  if(Tests==0)return en?"Waiting for router checks.":"Жду замеры до роутера.";
  if(Missed>0)return en?"Router replies were missing. Ping can be filtered. Check website access separately.":"Роутер пропускал ответы. Пинг может фильтроваться. Проверь доступ к сайту отдельно.";
  if(Peak>=100)return en?"Router latency reached 100 ms or more. Compare Wi-Fi and Ethernet.":"Задержка до роутера достигала 100 мс. Сравни Wi-Fi и кабель.";
  if(Tests<3)return en?"Too few readings to assess stability.":"Пока мало замеров для оценки.";
  return en?"Router replies stayed below 100 ms. If a site is slow, check internet access on Home.":"Роутер отвечал быстрее 100 мс. Если сайт тормозит, проверь интернет на главной.";
 }}
 internal void Write(string file){
  if(!HasData)throw new InvalidOperationException();
  using(var image=new Bitmap(1240,1754))
  using(var g=Graphics.FromImage(image))
  using(var title=new Font("Segoe UI",47,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var heading=new Font("Segoe UI",28,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var body=new Font("Segoe UI",24,FontStyle.Regular,GraphicsUnit.Pixel))
  using(var blue=new SolidBrush(Color.FromArgb(26,93,175)))
  using(var ink=new SolidBrush(Color.FromArgb(20,32,55)))
  using(var data=new MemoryStream()){
   g.Clear(Color.White);
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   g.DrawString("Pinglo Pro",title,ink,65,46);
   g.DrawString(Start.ToString("dd.MM.yyyy")+"  —  "+Start.AddDays(Days.Length-1).ToString("dd.MM.yyyy"),heading,blue,735,70);
   g.DrawString(en?"Router latency  /  All connections on this PC":"До роутера  /  Все подключения этого ПК",heading,blue,66,125);
   g.DrawString(Summary,body,ink,66,182);
   g.DrawString(Insight,body,ink,new RectangleF(66,230,1100,100));
   string[] labels=en?new[]{"Date","Checks","Avg ms","Peak ms","Missed","Drops","Min Wi-Fi"}:new[]{"Дата","Замеры","Ср. мс","Пик мс","Пропуски","Разрывы","Мин. Wi-Fi"};
   int[] x={65,215,390,540,700,880,1040};
   for(int i=0;i<x.Length;i++)g.DrawString(labels[i],body,blue,x[i],332);
   for(int i=0;i<Days.Length;i++){
    var d=Days[i];int y=380+i*39;
    if(i%2==0)g.FillRectangle(Brushes.AliceBlue,60,y,1120,39);
    string[] cells={Start.AddDays(i).ToString("dd.MM"),d.Tests==0?"—":d.Tests.ToString(),
     d.Replies==0?"—":Math.Round((double)d.Sum/d.Replies).ToString(),d.Replies==0?"—":d.Peak.ToString(),
     d.Tests==0?"—":(d.Tests-d.Replies).ToString(),d.Changes==0?"—":d.Changes.ToString(),d.MinSignal>100?"—":d.MinSignal+"%"};
    for(int j=0;j<x.Length;j++)g.DrawString(cells[j],body,j==3&&d.Peak>=100?blue:ink,x[j],y+2);
   }
   g.DrawString((en?"Extended checks: ":"Расширенные замеры: ")+Observed+"   /   ≥ 100 "+(en?"ms: ":"мс: ")+Slow,body,blue,66,1592);
   g.DrawString(en?"Missing ping replies alone do not prove an internet outage.":"Пропуск ответа роутера сам по себе не доказывает сбой интернета.",body,ink,66,1640);
   image.Save(data,ImageFormat.Jpeg);
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write)){
    WritePage(output,data.ToArray());
   }
  }
 }
 // One fixed A4 page with a JPEG stream. No printer, installed fonts on the reader or network service required.
 static void WritePage(Stream output,byte[] jpg){
  Action<string> put=s=>{var b=Encoding.ASCII.GetBytes(s);output.Write(b,0,b.Length);};
  long[] offsets=new long[6];
  Action<int> begin=i=>{offsets[i]=output.Position;put(i+" 0 obj\n");};
  put("%PDF-1.4\n");
  begin(1);put("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
  begin(2);put("<< /Type /Pages /Count 1 /Kids [3 0 R] >>\nendobj\n");
  begin(3);put("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /XObject << /Im 4 0 R >> >> /Contents 5 0 R >>\nendobj\n");
  begin(4);put("<< /Type /XObject /Subtype /Image /Width 1240 /Height 1754 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length "+jpg.Length+" >>\nstream\n");
  output.Write(jpg,0,jpg.Length);put("\nendstream\nendobj\n");
  const string draw="q 595 0 0 842 0 0 cm /Im Do Q\n";
  begin(5);put("<< /Length "+draw.Length+" >>\nstream\n"+draw+"endstream\nendobj\n");
  long start=output.Position;put("xref\n0 6\n0000000000 65535 f \n");
  for(int i=1;i<=5;i++)put(offsets[i].ToString("D10",CultureInfo.InvariantCulture)+" 00000 n \n");
  put("trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n"+start+"\n%%EOF\n");
 }
}
}
