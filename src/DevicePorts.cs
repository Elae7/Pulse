using System;
using System.Net;
using System.Net.Sockets;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Pulse {
internal partial class MainWindow {
 internal static bool SameLan(string local,string mask,string target){
  IPAddress a,b,m;
  if(!IPAddress.TryParse(local,out a)||!IPAddress.TryParse(mask,out m)||!IPAddress.TryParse(target,out b)||!HomeAddress(a)||!HomeAddress(b))return false;
  byte[] x=a.GetAddressBytes(),y=b.GetAddressBytes(),z=m.GetAddressBytes();
  uint bits=(uint)(z[0]<<24|z[1]<<16|z[2]<<8|z[3]);
  uint inv=~bits;if(bits==0||inv==0||(inv&(inv+1))!=0)return false;
  bool network=true,broadcast=true;
  for(int i=0;i<4;i++){if((x[i]&z[i])!=(y[i]&z[i]))return false;network&=(y[i]&(255-z[i]))==0;if((y[i]|z[i])!=255)broadcast=false;}
  return !network&&!broadcast;
 }
 internal static async Task<string> ProbePort(IPAddress local,IPAddress target,int port,CancellationToken cancel){
  using(var client=new TcpClient(AddressFamily.InterNetwork)){
   try{
    cancel.ThrowIfCancellationRequested();
    client.Client.Bind(new IPEndPoint(local,0));
    var attempt=client.ConnectAsync(target,port);
    var done=await Task.WhenAny(attempt,Task.Delay(900,cancel));
    cancel.ThrowIfCancellationRequested();
    if(done!=attempt){
     client.Close();
     try{await attempt;}catch{}
     return "Нет ответа";
    }
    await attempt;return "Открыт";
   }catch(OperationCanceledException){return "Отменено";}
   catch(SocketException e){return e.SocketErrorCode==SocketError.ConnectionRefused?"Закрыт":"Недоступен";}
  }
 }
 void DevicePorts(string selected=null){
  StackPanel p;var w=Popup("Порты своего устройства",out p);
  p.Children.Add(Desc("Выбери свой ПК, роутер или устройство в текущей подсети. Проверяются только TCP 22, 80, 443, 445, 3389."));
  var target=Field(selected??(now==null?"":now.Gateway));
  System.Windows.Automation.AutomationProperties.SetName(target,"Локальный IPv4 устройства");
  p.Children.Add(target);
  var output=Desc("Открытый порт не означает уязвимость. «Нет ответа» может означать фильтрацию.");
  p.Children.Add(output);
  var source=new CancellationTokenSource();
  bool busy=false;
  Button scan=null;
  scan=Btn("Проверить",async ()=>{
   if(busy)return;var sample=now;IPAddress address;
   if(!HasFreshSample||sample==null||!SameLan(sample.Ip,sample.Mask,target.Text.Trim())||!IPAddress.TryParse(target.Text.Trim(),out address)){
    output.Text="Укажи частный IPv4 из текущей подсети.";return;
   }
   if(MessageBox.Show(w,"Это твоё устройство или у тебя есть разрешение на проверку "+address+"?","Пять TCP-портов",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   if(!HasFreshSample||now.Id!=sample.Id||now.Ip!=sample.Ip){output.Text="Сеть изменилась. Повтори проверку.";return;}
   busy=true;scan.IsEnabled=false;target.IsEnabled=false;output.Text="Проверяю…";
   try{
    var ports=new[]{22,80,443,445,3389};
    var results=await Task.WhenAll(ports.Select(async n=>n+"  /  "+await ProbePort(IPAddress.Parse(sample.Ip),address,n,source.Token)));
    if(w.IsVisible)output.Text=string.Join(Environment.NewLine,results);
   }catch(Exception){if(w.IsVisible)output.Text="Не удалось проверить адрес.";}
   finally{busy=false;if(w.IsVisible){scan.IsEnabled=true;target.IsEnabled=true;}}
  },true,"Пять соединений без чтения содержимого и попыток входа.");
  p.Children.Add(scan);w.Closed+=delegate{source.Cancel();};w.ShowDialog();
 }
}
}
