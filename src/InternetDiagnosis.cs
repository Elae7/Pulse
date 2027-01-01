using System;
using System.Diagnostics;
using System.Net;
using System.Threading.Tasks;

namespace Pulse {
internal enum ExternalResult { DnsUnavailable, SiteUnavailable, SiteReached, Unavailable }

internal sealed class ExternalCheck {
 internal const string Host = "example.org";
 internal ExternalResult Result;
 internal double? RouterMs;
 internal long Milliseconds,DnsMilliseconds;

 internal static async Task<ExternalCheck> Run() {
  var clock=Stopwatch.StartNew();
  var lookup=Dns.GetHostAddressesAsync(Host);
  if(await Task.WhenAny(lookup,Task.Delay(5000))!=lookup) {
      GC.KeepAlive(lookup.ContinueWith(task=>{GC.KeepAlive(task.Exception);},TaskContinuationOptions.OnlyOnFaulted));
   return new ExternalCheck{Result=ExternalResult.DnsUnavailable};
  }
  try {if((await lookup).Length==0)return new ExternalCheck{Result=ExternalResult.DnsUnavailable};}
  catch(System.Net.Sockets.SocketException){return new ExternalCheck{Result=ExternalResult.DnsUnavailable};}
  clock.Stop();
  var result=await Task.Run(()=>{
   var timer=Stopwatch.StartNew();
   var request=(HttpWebRequest)WebRequest.Create("https://"+Host+"/");
   request.Method="HEAD";
   request.AllowAutoRedirect=false;
   request.Timeout=5000;
   try {
    using(var response=(HttpWebResponse)request.GetResponse())
     return new ExternalCheck{Result=ExternalResult.SiteReached,Milliseconds=timer.ElapsedMilliseconds};
   }catch(WebException error){
    if(error.Response!=null){
     using(error.Response)return new ExternalCheck{Result=ExternalResult.SiteReached,Milliseconds=timer.ElapsedMilliseconds};
    }
    return new ExternalCheck{Result=ExternalResult.SiteUnavailable};
   }
  });
  result.DnsMilliseconds=clock.ElapsedMilliseconds;
  return result;
 }
}
}
