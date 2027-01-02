using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Web.Script.Serialization;

namespace Pulse {
// Offline deterministic fixtures. No actual model or external endpoint.
internal static class AssistantFixtures {
 const string Digest="0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
 static readonly DateTime Start=new DateTime(2026,1,1);
 static string Tag(string name,long size,string extra=""){
  return "{\"name\":\""+name+"\",\"model\":\""+name+"\",\"size\":"+size+",\"digest\":\""+Digest+"\",\"details\":{\"format\":\"gguf\"}"+extra+"}";
 }
 static Sample Sample(int i,double ping,bool probe=true,double wifi=80){
  return new Sample{At=Start.AddSeconds(i*2),CounterTick=Stopwatch.Frequency*(1+i*2),Id="PRIVATE_ID",Ip="192.0.2.99",Ssid="PRIVATE_SSID",Mac="02:00:00:00:00:99",
   Adapter="PRIVATE_ADAPTER",Probe=probe,Ping=ping,Wifi=true,Signal=wifi};
 }
 static AssistantReading Read(double[] pings,ExternalCheck site=null,Diagnosis state=Diagnosis.RouterSteady,bool probe=true,double wifi=80,double age=0,SiteEvidence status=SiteEvidence.Fresh,double siteAge=5){
  var readings=pings.Select((x,i)=>Sample(i,x,probe,wifi)).ToList();
  var latest=readings.LastOrDefault();
  return new AssistantReading(state,latest,readings,100,latest==null?Start:latest.At.AddSeconds(age),latest==null?0:latest.CounterTick+(long)(age*Stopwatch.Frequency),
   site,site==null&&status==SiteEvidence.Fresh?SiteEvidence.NotChecked:status,siteAge);
 }
 static string Result(string text){return new JavaScriptSerializer().Serialize(new Dictionary<string,object>{{"done",true},{"response",text}});}
 static string Pick(string id){return "{\"next_check\":\""+id+"\"}";}
 internal static bool Run(){
  var site=ExternalCheck.Summarize(new SiteCheck{Host="PRIVATE_HOST",Result=ExternalResult.SiteReached,DnsMilliseconds=20,Milliseconds=45},
   new SiteCheck{Host="PRIVATE_OTHER",Result=ExternalResult.DnsUnavailable});
  var both=ExternalCheck.Summarize(new SiteCheck{Host="a",Result=ExternalResult.SiteReached},new SiteCheck{Host="b",Result=ExternalResult.SiteReached});
  var reading=Read(new[]{12.0,12,245,65,double.NaN,9},site);
  if(reading.Attempts!=6||reading.Missed!=1||reading.Slow!=1||reading.Peak!=245||reading.Median!=12||reading.P95!=null||reading.Span!=10||
   reading.SiteCount!=2||reading.ReachedCount!=1||reading.DnsFailures!=1||reading.Observation(false).IndexOf("5/6",StringComparison.Ordinal)<0||
   !reading.Website(true).Contains("1/2")||!reading.Website(false).Contains("DNS")||!reading.Uncertainty(true).Contains("whole internet")||
   reading.Checks[0]!=NextCheck.CompareWebsite)return false;
  var empty=Read(new double[0],null,Diagnosis.Starting);
  var noProbe=Read(new[]{double.NaN,double.NaN,double.NaN},both,Diagnosis.NoProbe,false);
  var silent=Read(Enumerable.Repeat(double.NaN,6).ToArray(),both,Diagnosis.RouterSilent);
  if(empty.Attempts!=0||empty.CanAsk||empty.Observation(true).IndexOf("No fresh",StringComparison.Ordinal)<0||
   noProbe.Attempts!=0||noProbe.Missed!=0||noProbe.Unprobed!=3||noProbe.NeedsAttention||noProbe.Steady||!noProbe.Uncertainty(true).Contains("different")||
   silent.Attempts!=6||silent.Missed!=6||!silent.Uncertainty(false).Contains("не доказывает")||silent.Checks[0]!=NextCheck.CompareApplication)return false;
  var low=Read(new[]{8.0,double.NaN},null);
  if(low.Median!=null||low.P95!=null||low.Jitter!=null||low.Checks[0]!=NextCheck.Wait||!low.Uncertainty(false).Contains("Мало")||
   low.Observation(false).IndexOf("1/2",StringComparison.Ordinal)<0)return false;
  var oneTimeout=Read(new[]{8.0,8,8,8,8,double.NaN},both,Diagnosis.RouterSilent);
  if(oneTimeout.Checks[0]!=NextCheck.Repeat||oneTimeout.Title(false)!="Последний запрос без ответа"||!oneTimeout.Observation(true).Contains("5/6"))return false;
  var spike=Read(new[]{9.0,9,180,9,9,9});var previousTimeout=Read(new[]{9.0,9,double.NaN,9,9,9});
  var high=Read(Enumerable.Repeat(150.0,6).ToArray());
  if(spike.Title(false)!="Были скачки задержки"||spike.Title(true)!="Latency spikes observed"||
   previousTimeout.Title(true)!="Some checks got no reply"||reading.Title(true)!="Latency and missed replies"||
   high.Title(true)!="Latency above threshold")return false;
  var healthy=Read(Enumerable.Repeat(9.0,20).ToArray(),both);
  if(healthy.Median!=9||healthy.P95!=9||healthy.Jitter!=0||healthy.JitterPairs!=19||healthy.Peak!=9||healthy.Checks[0]!=NextCheck.CompareApplication||healthy.Title(true)!="Router responding")return false;
  var stats=Read(Enumerable.Range(1,20).Select(x=>(double)x).ToArray());
  if(stats.Median!=10.5||stats.P95!=19||!stats.Statistics(true).Contains("10.5")||!stats.Statistics(false).Contains("10,5"))return false;
  var weak=Read(new[]{12.0,245,10,160,20,19},null,Diagnosis.WifiAndDelay,true,30);
  var weakHealthy=Read(new[]{12.0,12,10,16,20,19},null,Diagnosis.WeakWifi,true,30);
  if(weak.WeakAndIssue!=2||!weak.Uncertainty(true).Contains("unproven")||weak.Checks[0]!=NextCheck.CompareNearRouter||
   weakHealthy.WeakAndIssue!=0||weakHealthy.Uncertainty(true).Contains("coincided"))return false;
  var running=Read(new[]{9.0,9,9,9,9,9},status:SiteEvidence.Running);
  if(running.CanAsk||running.Rule(true).Contains("Check internet")||running.Rule(false).Contains("Проверить интернет"))return false;
  var expired=Read(new[]{12.0,20,10,10,10},both,siteAge:120);
  var stale=Read(new[]{12.0,20,10,10,10},site,age:30);
  var paused=Read(new[]{12.0,20,10,10,10},null,Diagnosis.Paused);
  var unknownPartial=Read(new[]{12.0,20,10,10,10},ExternalCheck.Summarize(new SiteCheck{Result=ExternalResult.Unavailable},new SiteCheck{Result=ExternalResult.SiteReached}));
  if(unknownPartial.Checks[0]!=NextCheck.RetryInternet||!unknownPartial.Uncertainty(true).Contains("unknown"))return false;
  var partial=Read(new[]{12.0,20,10,10,10},ExternalCheck.Summarize(new SiteCheck{Result=ExternalResult.Unavailable},new SiteCheck{Result=ExternalResult.SiteUnavailable}));
  if(expired.SiteStatus!=SiteEvidence.Expired||expired.SiteCount!=0||!expired.Website(true).Contains("stale")||
   stale.Attempts!=0||stale.CanAsk||stale.Checks[0]!=NextCheck.Wait||paused.CanAsk||paused.Attempts!=0||
   partial.SiteUnknown!=1||partial.HttpsFailures!=1||partial.ReachedCount!=0||!partial.Website(true).Contains("Unavailable: 1"))return false;
  var discontinuous=new[]{Sample(0,245),Sample(1,245),Sample(20,9),Sample(21,10)};
  var last=discontinuous.Last();
  var recent=new AssistantReading(Diagnosis.RouterSlow,last,discontinuous,100,last.At,last.CounterTick,null,SiteEvidence.NotChecked,0);
  var clockJump=new AssistantReading(Diagnosis.RouterSlow,last,discontinuous,100,last.At.AddSeconds(12),last.CounterTick,null,SiteEvidence.NotChecked,0);
  if(clockJump.Attempts!=0||clockJump.HasFreshReadings||clockJump.CanAsk)return false;
  if(recent.Attempts!=2||recent.Peak!=10||recent.Slow!=0||recent.Span!=2)return false;
  var serializer=new JavaScriptSerializer();
  string generate=LocalOllama.GenerateJson("gemma3:1b",reading,false);
  var json=serializer.DeserializeObject(generate) as Dictionary<string,object>;
  var metrics=serializer.DeserializeObject((string)json["prompt"]) as Dictionary<string,object>;
  foreach(string key in new[]{"router_probes","router_unanswered","router_not_measured","router_over_threshold","threshold_ms","latest_probe","latest_reply",
   "router_peak_ms","router_median_ms","router_p95_ms","router_jitter_ms","router_jitter_pairs","window_seconds","latest_age_seconds","wifi_percent","wifi_samples","weak_wifi_samples","weak_wifi_and_issue_samples",
   "site_status","site_count","sites_replied","site_dns_failures","site_https_failures","site_unknown","site_age_seconds","allowed_next_checks"})if(!metrics.ContainsKey(key))return false;
  if(metrics.Count!=26||Convert.ToInt32(metrics["site_count"])!=2||Convert.ToInt32(metrics["sites_replied"])!=1||metrics["router_p95_ms"]!=null||
   Convert.ToInt32(metrics["router_probes"])!=6||Convert.ToDouble(metrics["router_peak_ms"])!=245||!(json["stream"] is bool)||(bool)json["stream"]||
   json.ContainsKey("keep_alive")||!json.ContainsKey("format")||generate.Contains("PRIVATE_")||generate.Contains("192.0.2.99")||generate.Contains("02:00:00:00:00:99"))return false;
  var paths=new List<string>();bool unexpected=false;
  Func<string,string,CancellationToken,string> fake=(path,body,ct)=>{
   paths.Add(path);
   if(path=="/api/tags"){
    if(body!=null)unexpected=true;
    return "{\"models\":["+Tag("gemma3:4b",3500000000L)+","+Tag("gemma3:cloud",140000000L)+","+Tag("remote-alias:latest",180000000L,",\"remote_host\":\"https://example.test\"")+","+Tag("all-minilm:embed",160000000L)+","+Tag("gemma3:1b",800000000L)+"]}";
   }
   if(path=="/api/show"){
    if(!body.Contains("gemma3:1b"))unexpected=true;
    return "{\"details\":{\"format\":\"gguf\"},\"capabilities\":[\"completion\"]}";
   }
   if(path=="/api/generate"){
    if(!body.Contains("gemma3:1b")||body.Contains("remote-alias")||body.Contains(Digest))unexpected=true;
    return Result(Pick("CompareWebsite"));
   }
   unexpected=true;return "{}";
  };
  var actual=LocalOllama.Ask(reading,true,CancellationToken.None,fake);
  if(unexpected||actual.State!=LocalAdviceStatus.Success||actual.Text!=AssistantReading.CheckText(NextCheck.CompareWebsite,true)||
   string.Join(",",paths)!="/api/tags,/api/show,/api/generate")return false;
  if(LocalOllama.ValidatedAdvice("  "+Pick("RetryInternet")+" ",reading,false)!=AssistantReading.CheckText(NextCheck.RetryInternet,false)||
   LocalOllama.ValidatedAdvice(Pick("CompareEthernet"),reading,true)!=null)return false;
  foreach(string unsafeText in new[]{"Run powershell now.",Pick("RetryInternet")+" extra","{\"next_check\":\"Repeat\",\"cause\":\"router broken\"}",
   "{\"next_check\":\"Repeat\",\"next_check\":\"CompareWebsite\"}","{\"next_check\":3}","{\"next_check\":\"repeat\"}",new string('x',LocalOllama.MaximumAdvice+1)}){
   var rejected=LocalOllama.Ask(reading,false,CancellationToken.None,(path,body,ct)=>path=="/api/tags"?"{\"models\":["+Tag("gemma3:1b",800000000L)+"]}":
    path=="/api/show"?"{\"details\":{\"format\":\"gguf\"}}":Result(unsafeText));
   if(rejected.State!=LocalAdviceStatus.Incomplete)return false;
  }
  int count=0;
  var remote=LocalOllama.Ask(reading,false,CancellationToken.None,(path,body,ct)=>{
   count++;
   return path=="/api/tags"?"{\"models\":["+Tag("hidden:latest",800000000L)+"]}":"{\"details\":{\"format\":\"gguf\"},\"remote_model\":\"remote\"}";
  });
  if(remote.State!=LocalAdviceStatus.NoModel||count!=2)return false;
  var noModel=LocalOllama.Ask(reading,false,CancellationToken.None,(path,body,ct)=>"{\"models\":[]}");
  if(noModel.State!=LocalAdviceStatus.NoModel)return false;
  var failure=LocalOllama.Ask(reading,false,CancellationToken.None,(path,body,ct)=>{throw new InvalidOperationException();});
  if(failure.State!=LocalAdviceStatus.Unavailable)return false;
  if(LocalOllama.Ask(empty,true,CancellationToken.None,(path,body,ct)=>{throw new Exception("must not call transport");}).State!=LocalAdviceStatus.Incomplete)return false;
  using(var cancellation=new CancellationTokenSource()){
   cancellation.Cancel();
   try{LocalOllama.Ask(reading,true,cancellation.Token,(path,body,ct)=>{throw new Exception("must not call transport");});return false;}catch(OperationCanceledException){}
  }
  return true;
 }
}
}
