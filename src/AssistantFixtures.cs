using System;
using System.Collections.Generic;
using System.Threading;
using System.Web.Script.Serialization;

namespace Pulse {
// No calls to local or external services. The injected fake checks the exact request boundary.
internal static class AssistantFixtures {
 const string Digest="0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
 static string Tag(string name,long size,string extra=""){
  return "{\"name\":\""+name+"\",\"model\":\""+name+"\",\"size\":"+size+",\"digest\":\""+Digest+"\",\"details\":{\"format\":\"gguf\"}"+extra+"}";
 }
 internal static bool Run(){
  var quality=new LinkQuality{Attempts=6,Missed=2,Jitter=43.2};
  var reading=new AssistantReading(Diagnosis.RouterSlow,quality,245,80,ExternalCheck.Summarize(new SiteCheck{Host=ExternalCheck.Host,Result=ExternalResult.SiteReached,DnsMilliseconds=20,Milliseconds=45},new SiteCheck{Host=ExternalCheck.OtherHost,Result=ExternalResult.DnsUnavailable}));
  var weak=new AssistantReading(Diagnosis.WeakWifi,quality,25,30,null);
  var empty=new AssistantReading(Diagnosis.Starting,new LinkQuality{Attempts=0,Jitter=double.NaN},double.NaN,double.NaN,null);
  var invalid=new AssistantReading(Diagnosis.RouterSteady,new LinkQuality{Attempts=-1,Missed=9999,Jitter=double.PositiveInfinity},999999,-1,null);
  if(!weak.Rule(false).Contains("Wi-Fi")||!weak.Rule(true).Contains("weak")||!empty.Rule(false).Contains("недостаточно")||invalid.Attempts!=0||invalid.Missed!=0||invalid.Peak!=null||invalid.Jitter!=null||invalid.Wifi!=null)return false;
  var unresponsive=new AssistantReading(Diagnosis.RouterSilent,new LinkQuality{Attempts=6,Missed=6,Jitter=double.NaN},double.NaN,90,new ExternalCheck{Result=ExternalResult.SiteReached,DnsMilliseconds=25});
  if(!unresponsive.Rule(false).Contains("не означает"))return false;
  var serializer=new JavaScriptSerializer();
  var json=serializer.DeserializeObject(LocalOllama.GenerateJson("gemma3:1b",reading,false)) as Dictionary<string,object>;
  var metrics=serializer.DeserializeObject((string)json["prompt"]) as Dictionary<string,object>;
  foreach(string key in new[]{"state","router_probes","unanswered_router_probes","router_peak_ms","router_jitter_ms","wifi_percent","site_check","site_count","sites_replied","dns_lookup_ms","https_response_ms"})if(!metrics.ContainsKey(key))return false;
  if(metrics.Count!=11||Convert.ToInt32(metrics["site_count"])!=2||Convert.ToInt32(metrics["sites_replied"])!=1||metrics["dns_lookup_ms"]!=null||metrics["https_response_ms"]!=null||(string)metrics["state"]!="RouterSlow"||Convert.ToInt32(metrics["router_probes"])!=6||Convert.ToDouble(metrics["router_peak_ms"])!=245||!(json["stream"] is bool)||(bool)json["stream"]||json.ContainsKey("keep_alive"))return false;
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
    return "{\"done\":true,\"response\":\"Compare over Ethernet.\\nRepeat when slow.\"}";
   }
   unexpected=true;return "{}";
  };
  var actual=LocalOllama.Ask(reading,true,CancellationToken.None,fake);
  if(unexpected||actual.State!=LocalAdviceStatus.Success||actual.Text!="Compare over Ethernet. Repeat when slow."||string.Join(",",paths)!="/api/tags,/api/show,/api/generate")return false;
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
  var unsafeText=LocalOllama.Ask(reading,false,CancellationToken.None,(path,body,ct)=>path=="/api/tags"?"{\"models\":["+Tag("gemma3:1b",800000000L)+"]}":path=="/api/show"?"{\"details\":{\"format\":\"gguf\"}}":"{\"done\":true,\"response\":\"Run powershell now.\"}");
  if(unsafeText.State!=LocalAdviceStatus.Incomplete)return false;
  var overlong=LocalOllama.Ask(reading,false,CancellationToken.None,(path,body,ct)=>path=="/api/tags"?"{\"models\":["+Tag("gemma3:1b",800000000L)+"]}":path=="/api/show"?"{\"details\":{\"format\":\"gguf\"}}":"{\"done\":true,\"response\":\""+new string('x',LocalOllama.MaximumAdvice+1)+"\"}");
  if(overlong.State!=LocalAdviceStatus.Incomplete)return false;

  using(var cancellation=new CancellationTokenSource()){
   cancellation.Cancel();
   try{LocalOllama.Ask(reading,true,cancellation.Token,(path,body,ct)=>{throw new Exception("must not call transport");});return false;}catch(OperationCanceledException){}
  }
  return true;
 }
}
}
