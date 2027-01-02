using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Pulse {
internal partial class MainWindow {
 bool automaticNetworkDetails;
 TextBlock CompactNote(string value){var note=Desc(value);note.Margin=M(2,7);return note;}
 static string NetworkChangeTitle(NetworkField field){
  switch(field){
   case NetworkField.Adapter:return Bi("Сменилось подключение","Connection changed");
   case NetworkField.Wifi:return Bi("Сменился Wi-Fi","Wi-Fi changed");
   case NetworkField.AccessPoint:return Bi("Сменилась точка Wi-Fi","Wi-Fi access point changed");
   case NetworkField.LocalIp:return Bi("Изменился адрес ПК","PC address changed");
   case NetworkField.Gateway:return Bi("Изменился шлюз","Gateway changed");
   case NetworkField.Dns:return Bi("Поменялся DNS","DNS changed");
   default:return Bi("Изменился VPN / туннель","VPN / tunnel changed");
  }
 }
 static string NetworkDiffSummary(NetworkDiff diff){
  if(diff.Changes.Count>0)return string.Join(" · ",diff.Changes.Select(x=>NetworkChangeTitle(x.Field)).Distinct())+(diff.Incomplete?Bi(" · часть данных недоступна"," · some readings unavailable"):"");
  if(diff.Compared==0)return Bi("Нет данных для сравнения.","No comparison data.");
  return diff.Incomplete?Bi("Нет изменений в доступных параметрах. Часть данных недоступна.","No changes in comparable settings. Some readings were unavailable."):
   Bi("За время записи изменений не замечено.","No changes observed during the recording.");
 }
 static string NetworkDetailValue(string value){return value.Length==0?Bi("Нет активного туннеля","No active tunnel"):value;}
 StackPanel NetworkDiffDetails(NetworkDiff diff){
  var panel=Stack();
  var recent=diff.Changes.Skip(Math.Max(0,diff.Changes.Count-24)).ToList();
  if(recent.Count>0){
   panel.Children.Add(T(Bi("Изменения настроек · до → после","Setting changes · before → after"),13,sub,true));
   if(diff.Changes.Count>recent.Count)panel.Children.Add(Desc(Bi("Показаны последние 24 изменения.","Showing the latest 24 changes.")));
   foreach(var change in recent){
    panel.Children.Add(T(change.At.ToString("HH:mm:ss")+" · "+NetworkChangeTitle(change.Field),13,sub,true));
    panel.Children.Add(Desc(NetworkDetailValue(change.Before)+" → "+NetworkDetailValue(change.After)));
   }
  }else panel.Children.Add(Desc(NetworkDiffSummary(diff)));
  if(diff.Incomplete&&recent.Count>0)panel.Children.Add(Desc(Bi("Часть параметров или замеров недоступна.","Some settings or readings were unavailable.")));
  if(diff.Changes.Any(x=>x.Field==NetworkField.Tunnel))panel.Children.Add(Desc(Bi("VPN определяется по списку туннелей Windows. Это не проверка защиты VPN.","VPN is inferred from the Windows tunnel list, not a VPN security test.")));
  panel.Children.Add(Desc(Bi("Сведения только из Windows, хранятся в памяти текущего сеанса.","Read-only Windows data, retained in memory for this session.")));
  return panel;
 }
}
}
