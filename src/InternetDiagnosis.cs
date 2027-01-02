using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Threading;

namespace Pulse {
internal enum ExternalResult { DnsUnavailable, SiteUnavailable, SiteReached, Unavailable }

internal sealed class SiteCheck {
 internal string Host;
 internal ExternalResult Result;
 internal long Milliseconds,DnsMilliseconds;
}
internal sealed class ExternalCheck {
 internal const string Host = "example.org";
 internal const string OtherHost = "www.microsoft.com";
 internal ExternalResult Result;
 internal double? RouterMs;
 internal long Milliseconds,DnsMilliseconds;
 internal SiteCheck[] Sites=new SiteCheck[0];
 internal int SiteCount {get{return Sites.Length;}}
 internal int ReachedCount {get{return Sites.Count(site=>site.Result==ExternalResult.SiteReached);}}

 internal static ExternalCheck Summarize(params SiteCheck[] sites){
  var reached=sites.FirstOrDefault(site=>site.Result==ExternalResult.SiteReached);
  var resolved=sites.FirstOrDefault(site=>site.Result==ExternalResult.SiteUnavailable);
  var representative=reached??resolved;
  var result=reached!=null?ExternalResult.SiteReached:resolved!=null?ExternalResult.SiteUnavailable:
   sites.Length>0&&sites.All(site=>site.Result==ExternalResult.DnsUnavailable)?ExternalResult.DnsUnavailable:ExternalResult.Unavailable;
  return new ExternalCheck{Sites=sites,Result=result,Milliseconds=representative==null?0:representative.Milliseconds,
   DnsMilliseconds=representative==null?0:representative.DnsMilliseconds};
 }

 static void ObserveFault(Task task){
  GC.KeepAlive(task.ContinueWith(failed=>{GC.KeepAlive(failed.Exception);},TaskContinuationOptions.OnlyOnFaulted));
 }
 internal static async Task<ExternalCheck> Run(CancellationToken token){
  // Only from the explicit "Check internet" action; no background contacts,
  // credentials, telemetry, redirects, content body, or user-supplied host.
  return Summarize(await Task.WhenAll(RunSite(Host,token),RunSite(OtherHost,token)));
 }
 static async Task<SiteCheck> RunSite(string host,CancellationToken token){
  token.ThrowIfCancellationRequested();
  var result=new SiteCheck{Host=host,Result=ExternalResult.Unavailable};
  var clock=Stopwatch.StartNew();
  try{
   var lookup=Dns.GetHostAddressesAsync(host);
   if(await Task.WhenAny(lookup,Task.Delay(5000,token))!=lookup){
    ObserveFault(lookup);token.ThrowIfCancellationRequested();result.Result=ExternalResult.DnsUnavailable;return result;
   }
   if((await lookup).Length==0){result.Result=ExternalResult.DnsUnavailable;return result;}
  }catch(OperationCanceledException){throw;}catch(System.Net.Sockets.SocketException){result.Result=ExternalResult.DnsUnavailable;return result;}
  catch(Exception){return result;}
  token.ThrowIfCancellationRequested();
  result.DnsMilliseconds=clock.ElapsedMilliseconds;
  clock.Restart();
  HttpWebRequest request=null;
  try{
   request=(HttpWebRequest)WebRequest.Create("https://"+host+"/");
   request.Method="HEAD";
   request.AllowAutoRedirect=false;
   request.Timeout=5000;
   request.ReadWriteTimeout=5000;
   request.UseDefaultCredentials=false;
   request.Credentials=null;
   request.PreAuthenticate=false;
   request.KeepAlive=false;
   token.ThrowIfCancellationRequested();
   var response=request.GetResponseAsync();
   if(await Task.WhenAny(response,Task.Delay(5000,token))!=response){
    request.Abort();ObserveFault(response);token.ThrowIfCancellationRequested();result.Result=ExternalResult.SiteUnavailable;return result;
   }
   using(await response){result.Result=ExternalResult.SiteReached;result.Milliseconds=clock.ElapsedMilliseconds;}
  }catch(OperationCanceledException){throw;}catch(WebException error){
   // A valid HTTPS application response (including a 404) is reachability,
   // not proof that the whole site or Internet works. Proxy auth isn't one.
   using(var response=error.Response as HttpWebResponse){
    if(response!=null&&error.Status==WebExceptionStatus.ProtocolError&&response.StatusCode!=HttpStatusCode.ProxyAuthenticationRequired){
     result.Result=ExternalResult.SiteReached;result.Milliseconds=clock.ElapsedMilliseconds;
    }else result.Result=ExternalResult.SiteUnavailable;
   }
  }catch(Exception){}
  return result;
 }
}
}
