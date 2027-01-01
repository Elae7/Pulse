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
 bool revealNetwork,comparedSettings;
 static readonly string[] Fields={"Подключение Windows","Адрес компьютера","Роутер / шлюз","DNS-серверы","Брандмауэр Windows"};
 static readonly string[] SettingChanges={
  "Windows использует другой сетевой адаптер.",
  "У компьютера изменился локальный адрес.",
  "Изменился адрес роутера или шлюза подключения.",
  "Изменились DNS-серверы, через которые Windows находит сайты.",
  "Изменилось состояние брандмауэра Windows."
 };
 static string[] Capture(Sample sample,string firewall){
  if(sample==null)return null;
  return new[]{sample.Adapter,sample.Ip,sample.Gateway,sample.Dns,firewall};
 }
 void Snapshot(bool reset){
  if(now==null)return;
  reading=Capture(now,Firewall());readingAt=now.At;
  if(reset||checkpoint==null){checkpoint=reading;checkpointAt=readingAt;comparedSettings=false;}
  else comparedSettings=true;
  Draw();
 }
 void Guard(){
  var p=Stack();
  var check=Btn(checkpoint==null?"Сохранить состояние":"Сравнить",()=>Snapshot(false),true);
  check.IsEnabled=now!=null&&!paused;
  var row=Line(check);
  if(checkpoint!=null){
   var reset=Btn("Сохранить заново",()=>Snapshot(true));reset.IsEnabled=check.IsEnabled;
   row.Children.Add(reset);
   row.Children.Add(Btn(revealNetwork?"Скрыть детали":"Показать детали",()=>{revealNetwork=!revealNetwork;Draw();}));
  }
  p.Children.Add(T("Что изменилось в подключении",19,fg,true));
  p.Children.Add(Desc(now==null?"Подключение не найдено. Подключись к сети, чтобы сохранить состояние.":paused?"Сними паузу, чтобы сравнить с актуальными данными.":checkpoint==null?
   "Сохрани состояние, затем включи VPN, смени сеть или перезапусти роутер. Нажми «Сравнить», чтобы увидеть изменения.":
   "Сохранено в "+checkpointAt.ToString("HH:mm:ss")+"    ·    "+(comparedSettings?"Сравнение в "+readingAt.ToString("HH:mm:ss"):"Теперь можно сравнить после изменения сети.")));
  row.Margin=M(0,14);p.Children.Add(row);
  if(checkpoint!=null&&reading!=null){
   var changed=Enumerable.Range(0,Fields.Length).Where(i=>!string.IsNullOrEmpty(reading[i])&&reading[i]!="Нет данных"&&checkpoint[i]!=reading[i]).ToArray();
   bool incomplete=reading.Any(value=>string.IsNullOrEmpty(value)||value=="Нет данных");
   string title=!comparedSettings?"Состояние сохранено":changed.Length>0?"Есть изменения в подключении":incomplete?"Доступные данные без изменений":"Изменения не найдены";
   p.Children.Add(T(title,21,!comparedSettings?purple:changed.Length>0?amber:incomplete?sub:green,true));
   if(!comparedSettings)p.Children.Add(Desc("Pinglo запомнил параметры подключения, ничего не меняя в Windows."));
   else if(changed.Length==0)p.Children.Add(Desc(incomplete?"Доступные параметры совпадают с сохранёнными. Часть данных Windows не предоставила.":"Подключение, адреса и состояние брандмауэра совпадают с сохранёнными."));
   else{
    foreach(int i in changed)p.Children.Add(Desc("• "+SettingChanges[i]));
    p.Children.Add(Desc("Это бывает после смены сети, включения VPN или обновления настроек. Сами изменения не означают проблему."));
   }
   if(revealNetwork){
    p.Children.Add(Desc("Точные значения: сохранённое → текущее."));
    for(int i=0;i<Fields.Length;i++){
     bool differs=checkpoint[i]!=reading[i];
     bool unknown=string.IsNullOrEmpty(reading[i])||reading[i]=="Нет данных";
     string value=unknown?"Нет данных":(differs?(string.IsNullOrEmpty(checkpoint[i])?"Нет данных":checkpoint[i])+" → ":"")+reading[i];
     var field=T(value,13,fg);field.ToolTip=value;
     var line=Columns(new[]{1.35,2.4,-1},T(Fields[i],13,sub),field,T(unknown?"Нет данных":differs?"Изменилось":"Совпадает",13,unknown?sub:differs?amber:green,true));
     line.Margin=M(6,6);p.Children.Add(line);
    }
   }
  }
  p.Children.Add(Desc("Pinglo только читает настройки. Сохранённое состояние остаётся в памяти до выхода из приложения."));
  body.Children.Add(PanelBox(p,15));
  var files=new Expander{Template=disclosure.Value,Header=T("Дополнительно: сравнить файл",14,sub),Foreground=B(sub),Margin=M(14,0),Content=Stack(
   Desc("Сравни файл с контрольной суммой из релиза. Совпадение подтверждает одинаковое содержимое, но не безопасность файла."),
   Btn("Сравнить файл по SHA-256…",VerifyFile))};
  body.Children.Add(files);
 }
 static string FileDigest(string path){
  using(var input=File.OpenRead(path))
  using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
 }
 static string MatchDigest(string actual,string expected){
  var token=expected.Trim().Split(new[]{' ','\t','\n','\r'},StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
  if(string.IsNullOrEmpty(token))return "Вставь контрольную сумму из релиза: SHA-256 или строку из SHA256SUMS.txt.";
  if(token.Length!=64||!token.All(Uri.IsHexDigit))return "В сумме SHA-256 должно быть 64 символа: цифры 0–9 и буквы A–F.";
  if(actual==null)return "Выбери файл для сравнения.";
  return String.Equals(token,actual,StringComparison.OrdinalIgnoreCase)?"Совпадает с образцом":"Не совпадает с образцом";
 }
 void VerifyFile(){
  StackPanel p;var dialog=Popup("Совпадает ли файл с образцом?",out p);
  p.Children.Add(Desc("Выбери файл и вставь контрольную сумму SHA-256 из доверенного источника, например из релиза. Файл не запускается и не отправляется."));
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
  p.Children.Add(Desc("Контрольная сумма выбранного файла"));p.Children.Add(output);
  p.Children.Add(Desc("Контрольная сумма из источника"));p.Children.Add(expected);p.Children.Add(result);
  p.Children.Add(Desc("Совпадение означает одинаковое содержимое. Эта проверка не заменяет проверку безопасности файла."));
  refresh();dialog.ShowDialog();
 }
}
}
