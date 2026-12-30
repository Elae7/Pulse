using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Collections.Generic;
namespace Pulse {
internal partial class MainWindow{
 static string ExitAddresses(){
  var request=(HttpWebRequest)WebRequest.Create("https://api.ipify.org/");
  request.Timeout=request.ReadWriteTimeout=6000;request.AllowAutoRedirect=false;
  using(var response=request.GetResponse())
  using(var stream=new StreamReader(response.GetResponseStream())){
   var ip=IPAddress.Parse(stream.ReadLine().Trim());
   var resolver=Dns.GetHostAddresses("whoami.akamai.net").First(x=>x.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork);
   return "Внешний IPv4  ·  "+ip+"\nВыход DNS  ·  "+resolver+"\n"+(ip.Equals(resolver)?"Адреса совпали.":"Адреса различаются.")+" Само сравнение не подтверждает и не исключает утечку DNS.";
  }
 }
 void ConnectionTests(Window parent){
  StackPanel p;var dialog=Popup("Проверки по запросу",out p);dialog.Owner=parent;
  p.Children.Add(Desc("Один свой адрес. Десять запросов с интервалом не менее секунды. Не все узлы отвечают на ping."));
  var address=Field(now==null?"":now.Gateway);p.Children.Add(address);
  var output=Desc("Задержка · джиттер · потери");p.Children.Add(output);
  Button begin=null;
  begin=Btn("Начать замер",async ()=>{
   string host=address.Text.Trim();
   if(Uri.CheckHostName(host)==UriHostNameType.Unknown||host.Length>253){output.Text="Укажи IP или доменное имя.";return;}
   begin.IsEnabled=address.IsEnabled=false;
   try{
    var list=new List<Sample>();
    using(var ping=new Ping()){
     for(int i=1;i<=10&&dialog.IsVisible;i++){
      var r=await ping.SendPingAsync(host,1200);
      var s=new Sample{Probe=true,Ping=r.Status==IPStatus.Success?r.RoundtripTime:double.NaN};
      list.Add(s);output.Text=i+"/10    "+F(s.Ping)+" мс   /   "+Stats(list);
      if(i<10)await Task.Delay(1000);
     }
    }
   }catch{output.Text="Замер недоступен. Проверь адрес и подключение.";}
   finally{begin.IsEnabled=address.IsEnabled=true;}
  });
  p.Children.Add(begin);
  p.Children.Add(Desc("Проверка IP обращается к api.ipify.org и запрашивает whoami.akamai.net через системный DNS. Сервисы увидят адреса запросов. Возможен ответ из кэша."));
  var info=Desc("");p.Children.Add(info);
  Button check=null;check=Btn("Сравнить IP и DNS",async ()=>{
   check.IsEnabled=false;info.Text="Проверяю…";
   try{info.Text=await Task.Run(()=>ExitAddresses());}
   catch{info.Text="Один из адресов недоступен.";}finally{check.IsEnabled=true;}
  });p.Children.Add(check);dialog.ShowDialog();
 }
}
}
