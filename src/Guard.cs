using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Pulse {
internal partial class MainWindow {
 string[] checkpoint,reading;
 DateTime checkpointAt,readingAt;
 bool revealNetwork;
 static readonly string[] Fields={"Адаптер","IPv4","Шлюз","DNS IPv4","Брандмауэр Windows"};
 static string[] Capture(Sample sample,string firewall){
  if(sample==null)return null;
  return new[]{sample.Adapter,sample.Ip,sample.Gateway,sample.Dns,firewall};
 }
 void Snapshot(bool reset){
  if(now==null)return;
  reading=Capture(now,Firewall());readingAt=now.At;
  if(reset||checkpoint==null){checkpoint=reading;checkpointAt=readingAt;}
  Draw();
 }
 void Guard(){
  var p=Stack();
  var check=Btn(checkpoint==null?"Запомнить":"Сравнить",()=>Snapshot(false),true);
  check.IsEnabled=now!=null&&!paused;
  var row=Line(check);
  if(checkpoint!=null){
   var reset=Btn("Обновить эталон",()=>Snapshot(true));reset.IsEnabled=check.IsEnabled;
   row.Children.Add(reset);
   row.Children.Add(Btn(revealNetwork?"Скрыть":"Значения",()=>{revealNetwork=!revealNetwork;Draw();}));
  }
  p.Children.Add(Between(T("Настройки сети",17,fg,true),row));
  p.Children.Add(Desc(now==null?"Нет подключения.":paused?"Сними паузу для проверки.":checkpoint==null?
   "Сохрани текущие настройки, затем сравни их после подключения VPN или смены сети.":
   "Эталон "+checkpointAt.ToString("HH:mm:ss")+"    /    Проверка "+readingAt.ToString("HH:mm:ss")+"    ·    Изменения сами по себе не означают взлом."));
  for(int i=0;i<Fields.Length;i++){
   bool changed=reading!=null&&checkpoint[i]!=reading[i];
   bool unknown=reading==null||string.IsNullOrEmpty(reading[i])||reading[i]=="Нет данных";
   string state=unknown?"Нет данных":changed?"Изменилось":"Без изменений";
   string value=reading==null?"—":!revealNetwork&&i<4?"Скрыто":(changed?checkpoint[i]+" → ":"")+reading[i];
   var field=T(value,13,fg);
   if(revealNetwork)field.ToolTip=value;
   var line=Columns(new[]{1.35,2.4,-1},T(Fields[i],13,sub),field,T(reading==null?"—":state,13,unknown?sub:changed?amber:green,true));
   line.Margin=M(6,6);p.Children.Add(line);
  }
  p.Children.Add(Desc("Только чтение. Снимки хранятся в памяти до выхода."));
  body.Children.Add(PanelBox(p,15));
  var files=Between(T("Целостность файла",16,fg,true),Btn("Проверить SHA-256",VerifyFile,true));
  files.Margin=M(14,0);body.Children.Add(files);
 }
 static string FileDigest(string path){
  using(var input=File.OpenRead(path))
  using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
 }
 static string MatchDigest(string actual,string expected){
  var token=expected.Trim().Split(new[]{' ','\t','\n','\r'},StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
  if(string.IsNullOrEmpty(token))return "Вставь SHA-256 или строку из SHA256SUMS.txt.";
  if(token.Length!=64||!token.All(Uri.IsHexDigit))return "Ожидается 64 шестнадцатеричных символа.";
  if(actual==null)return "Выбери файл для сравнения.";
  return String.Equals(token,actual,StringComparison.OrdinalIgnoreCase)?"Совпадает с образцом":"Не совпадает с образцом";
 }
 void VerifyFile(){
  StackPanel p;var dialog=Popup("Проверка SHA-256",out p);
  p.Children.Add(Desc("Выбери локальный файл и вставь сумму из доверенного источника. Файл не запускается и не отправляется."));
  var filename=T("Файл не выбран",14,fg,true);
  var output=Field("");output.IsReadOnly=true;output.FontSize=10;output.FontFamily=new FontFamily("Consolas");
  var expected=Field("");expected.MaxLength=1024;expected.FontSize=10;expected.FontFamily=output.FontFamily;
  var result=Desc("");string actual=null;
  Action refresh=()=>{
   result.Text=MatchDigest(actual,expected.Text);
   result.Foreground=B(result.Text.StartsWith("Совпадает")?green:result.Text.StartsWith("Не совпадает")?amber:sub);
  };
  expected.TextChanged+=delegate{refresh();};
  Button pick=null,copy=null;
  copy=Btn("Копировать",()=>Copy(actual,copy));copy.IsEnabled=false;
  pick=Btn("Выбрать файл…",async ()=>{
   var picker=new Microsoft.Win32.OpenFileDialog{CheckFileExists=true};
   if(picker.ShowDialog(dialog)!=true)return;
   string path=picker.FileName;
   filename.Text=Path.GetFileName(path);pick.IsEnabled=copy.IsEnabled=false;copy.Content="Копировать";result.Text="";
   actual=null;output.Text="Считаю…";
   try{
    actual=await Task.Run(()=>FileDigest(path));output.Text=actual;copy.IsEnabled=true;refresh();
   }catch(IOException){output.Text="Не удалось прочитать файл.";}
    catch(UnauthorizedAccessException){output.Text="Нет доступа к файлу.";}
   finally{pick.IsEnabled=true;}
  },true);
  p.Children.Add(Between(filename,Line(pick,copy)));
  p.Children.Add(Desc("Сумма файла"));p.Children.Add(output);
  p.Children.Add(Desc("Ожидаемая сумма"));p.Children.Add(expected);p.Children.Add(result);
  refresh();dialog.ShowDialog();
 }
}
}