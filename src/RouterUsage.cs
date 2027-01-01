using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace Pulse {
internal partial class MainWindow {
 List<FlowRow> routerRows;
 bool readingRouter,routerError;
 static List<FlowRow> ReadRouter(string path,string local,string mask){
  var hosts=new Dictionary<string,FlowRow>();
  Action<string,bool,int> add=(ip,receive,size)=>{
   if(!SameLan(local,mask,ip))return;
   FlowRow row;
   if(!hosts.TryGetValue(ip,out row)){
    if(hosts.Count>=1024)throw new InvalidDataException();
    hosts[ip]=row=new FlowRow(ip,0,0);
   }
   if(receive)row.Down+=size;else row.Up+=size;
  };
  PacketSummary.ReadWithObserver(path,CancellationToken.None,(src,dst,len)=>{
   add(src,false,len);add(dst,true,len);
  });
  return hosts.Values.OrderByDescending(row=>row.Down+row.Up).ToList();
 }
 async void OpenRouterFile(){
  if(readingRouter||now==null)return;
  int epoch=externalEpoch;
  string ip=now.Ip,mask=now.Mask;
  var pick=new Microsoft.Win32.OpenFileDialog{Filter="PCAP|*.pcap;*.cap"};
  if(pick.ShowDialog(this)!=true||epoch!=externalEpoch)return;
  string file=pick.FileName;
  readingRouter=true;routerError=false;routerRows=null;Draw();
  try{
   var rows=await Task.Run(()=>ReadRouter(file,ip,mask));
   if(epoch==externalEpoch)routerRows=rows;
  }catch(Exception){routerError=epoch==externalEpoch;}
  finally{readingRouter=false;if(!exiting&&page==9)Draw();}
 }
 void RouterUsage(){
  var open=Btn(readingRouter?Bi("Читаю…","Reading…"):Bi("Открыть PCAP","Open PCAP"),OpenRouterFile,true);
  open.IsEnabled=!readingRouter;
  var panel=Stack(Between(T(Bi("Трафик устройств","Device traffic"),16,fg,true),open));
  panel.Children.Add(Desc(Bi("Нужна запись с LAN-стороны роутера. Показан объём по IP за время записи, включая локальный обмен.","Use a router LAN capture. Totals by IP cover the recording and include local traffic.")));
  if(routerError)panel.Children.Add(Desc(Bi("Проверь формат записи. Нужен PCAP до 64 МиБ.","Check the recording. Use classic PCAP up to 64 MiB.")));
  if(routerRows!=null){
   if(routerRows.Count==0)panel.Children.Add(Desc(Bi("В записи нет адресов текущей подсети IPv4.","No addresses from this IPv4 subnet in the recording.")));
   foreach(var row in routerRows.Take(24)){
    var line=Columns(new[]{1.3,1,1},T(row.App,13,row==routerRows[0]?green:fg,true),
     T("↓ "+(row.Down/1048576).ToString("0.###")+Bi(" МиБ"," MiB"),13,purple),
     T("↑ "+(row.Up/1048576).ToString("0.###")+Bi(" МиБ"," MiB"),13,blue));
    line.Margin=M(5,5);panel.Children.Add(line);
   }
   if(routerRows.Count>24)panel.Children.Add(T(Bi("Первые 24 адреса","Top 24 addresses"),12,sub));
  }
  body.Children.Add(Lens(panel));
 }
}
}
