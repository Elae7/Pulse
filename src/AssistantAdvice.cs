using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Pulse {
// A short, contiguous window of actual observations. Only bounded numbers and fixed
// codes leave this class. Site checks use the system route, not necessarily this adapter.
internal enum SiteEvidence { NotChecked, Running, Expired, Fresh }
internal enum NextCheck { Resume, CheckConnection, Wait, CheckInternet, RetryInternet, CompareWebsite, CompareApplication, Repeat, CompareNearRouter, CompareEthernet }
internal sealed class AssistantReading {
 internal readonly Diagnosis State;
 internal readonly SiteEvidence SiteStatus;
 internal readonly int Attempts,Missed,Slow,Unprobed,WifiSamples,WeakWifiSamples,WeakAndIssue,Threshold,JitterPairs;
 internal readonly int SiteCount,ReachedCount,DnsFailures,HttpsFailures,SiteUnknown;
 internal readonly double? Peak,Median,P95,Jitter,Wifi,Age,Span,SiteAge;
 internal readonly bool LatestProbe,LatestReply;
 internal readonly NextCheck[] Checks;
 static double? Valid(double v,double max){return v>=0&&v<=max&&!double.IsNaN(v)&&!double.IsInfinity(v)?(double?)Math.Round(v,1):null;}
 static double MedianOf(List<double> v){int m=v.Count/2;return v.Count%2==1?v[m]:(v[m-1]+v[m])/2;}
 static string N(double x,bool english){return x.ToString("0.#",CultureInfo.GetCultureInfo(english?"en-US":"ru-RU"));}
 static string B(bool english,string ru,string en){return english?en:ru;}
 // nowTick is injected for fixtures/preview. Treat a sleeping or stale reader as unknown.
 internal AssistantReading(Diagnosis state,Sample latest,IList<Sample> history,int threshold,
  DateTime nowAt,long nowTick,ExternalCheck site,SiteEvidence siteStatus,double siteAge){
  State=state;Threshold=Math.Max(1,Math.Min(60000,threshold));
  SiteStatus=siteStatus;
  if(siteStatus==SiteEvidence.Fresh&&site!=null&&Valid(siteAge,120).HasValue&&siteAge<120){
   SiteAge=Valid(siteAge,120);
   foreach(var result in site.Sites){
    if(result==null)continue;SiteCount++;
    switch(result.Result){case ExternalResult.SiteReached:ReachedCount++;break;
     case ExternalResult.DnsUnavailable:DnsFailures++;break;case ExternalResult.SiteUnavailable:HttpsFailures++;break;
     default:SiteUnknown++;break;}
   }
  }else if(siteStatus==SiteEvidence.Fresh)SiteStatus=SiteEvidence.Expired;
  if(state==Diagnosis.Paused||state==Diagnosis.NoAdapter||state==Diagnosis.ReadUnavailable||latest==null){
   Checks=Choose();return;
  }
  double age=MeasurementTiming.Seconds(latest.CounterTick,latest.At,nowTick,nowAt);
  double wall=(nowAt-latest.At).TotalSeconds;
  if(!Valid(age,15).HasValue||wall<0||wall>15||Math.Abs(wall-age)>2){Checks=Choose();return;}
  Age=Valid(age,15);
  Wifi=latest.Wifi?Valid(latest.Signal,100):null;
  LatestProbe=latest.Probe&&(double.IsNaN(latest.Ping)||Valid(latest.Ping,60000).HasValue);
  LatestReply=LatestProbe&&!double.IsNaN(latest.Ping);
  var replies=new List<double>();
  Sample newer=latest;
  // History normally includes latest.Measurement(). Walk backwards, stopping at
  // a network change, real sampling gap or time discontinuity. Never count duplicates.
  double span=0,delta=0;
  bool first=true;
  for(int i=history.Count-1;i>=0&&i>=history.Count-960;i--){
   var item=history[i];
   double dt=MeasurementTiming.Seconds(item,latest);
   if(item.Id!=latest.Id||dt<0||dt>60)break;
   bool same=first&&dt==0&&item.At==latest.At;
   first=false;
   if(!same&&!MeasurementTiming.WallContinuous(item.CounterTick,item.At,newer.CounterTick,newer.At))break;
   span=dt;
   var ping=Valid(item.Ping,60000);
   if(!same&&item.Probe&&ping.HasValue&&newer.Probe&&Valid(newer.Ping,60000).HasValue){delta+=Math.Abs(item.Ping-newer.Ping);JitterPairs++;}
   newer=item;
   bool measured=item.Probe&&(double.IsNaN(item.Ping)||ping.HasValue);
   if(!measured)Unprobed++;
   else{
    Attempts++;
    if(!ping.HasValue)Missed++;
    else{replies.Add(item.Ping);if(item.Ping>Threshold)Slow++;}
   }
   if(item.Wifi&&Valid(item.Signal,100).HasValue){
    WifiSamples++;
    if(item.Signal<45){WeakWifiSamples++;if(measured&&(!ping.HasValue||item.Ping>Threshold))WeakAndIssue++;}
   }
  }
  if(Attempts+Unprobed>0)Span=Valid(span,60);
  replies.Sort();
  if(replies.Count>0)Peak=Valid(replies[replies.Count-1],60000);
  if(replies.Count>=5)Median=Valid(MedianOf(replies),60000);
  if(JitterPairs>=4)Jitter=Valid(delta/JitterPairs,60000);
  if(replies.Count>=20)P95=Valid(replies[(int)Math.Ceiling(.95*replies.Count)-1],60000);
  Checks=Choose();
 }
 bool Current {get{return Age.HasValue&&State!=Diagnosis.Paused&&State!=Diagnosis.NoAdapter&&State!=Diagnosis.ReadUnavailable;}}
 bool Enough {get{return Attempts>=5&&Span.GetValueOrDefault()>=4;}}
 bool WeakNow {get{return Wifi.HasValue&&Wifi.Value<45;}}
 bool Partial {get{return SiteStatus==SiteEvidence.Fresh&&SiteCount>0&&ReachedCount>0&&ReachedCount<SiteCount;}}
 bool BothReached {get{return SiteStatus==SiteEvidence.Fresh&&SiteCount==2&&ReachedCount==2;}}
 bool SiteConcern {get{return SiteStatus==SiteEvidence.Fresh&&DnsFailures+HttpsFailures>0;}}
 internal bool HasFreshReadings {get{return Current;}}
 internal bool NeedsAttention {get{return Current&&LatestProbe&&(!LatestReply||WeakNow||Missed+Slow>0);}}
 internal bool Steady {get{return Current&&LatestReply&&Enough&&!NeedsAttention;}}
 internal bool CanAsk {get{return Current&&SiteStatus!=SiteEvidence.Running&&Checks.Length>1&&(Attempts>0||ReachedCount+DnsFailures+HttpsFailures>0);}}
 NextCheck[] Choose(){
  if(State==Diagnosis.Paused)return new[]{NextCheck.Resume};
  if(State==Diagnosis.NoAdapter)return new[]{NextCheck.CheckConnection};
  if(!Current)return new[]{NextCheck.Wait};
  if(!LatestProbe||Attempts==0)return SiteStatus==SiteEvidence.Fresh&&ReachedCount>0?new[]{NextCheck.Wait,NextCheck.CompareApplication}:new[]{NextCheck.Wait,NextCheck.CheckInternet};
  // Site reachability and router ICMP observations are independent. If the
  // tested sites respond, missed ICMP is not a reason to reset anything.
  if(SiteConcern)return new[]{NextCheck.CompareWebsite,NextCheck.RetryInternet};
  if(Partial&&SiteUnknown>0)return new[]{NextCheck.RetryInternet,NextCheck.CompareApplication};
  if(Missed==Attempts&&ReachedCount>0)return new[]{NextCheck.CompareApplication,NextCheck.Repeat};
  if(!Enough)return new[]{NextCheck.Wait,NextCheck.Repeat};
  if(WeakNow&&(WeakAndIssue>=2||WeakWifiSamples>=3))return new[]{NextCheck.CompareNearRouter,NextCheck.CompareEthernet};
  if(Slow>=2||Missed>=2)
   return Wifi.HasValue?new[]{NextCheck.CompareEthernet,NextCheck.CompareNearRouter}:new[]{NextCheck.Repeat,NextCheck.CompareApplication};
  if(Slow+Missed>0)return new[]{NextCheck.Repeat,NextCheck.Wait};
  if(!BothReached)return new[]{NextCheck.CheckInternet,NextCheck.CompareApplication};
  return new[]{NextCheck.CompareApplication,NextCheck.Repeat};
 }
 internal string Title(bool en){
  if(State==Diagnosis.Paused)return B(en,"Замеры на паузе","Monitoring paused");
  if(State==Diagnosis.NoAdapter)return B(en,"Подключение не найдено","No connection found");
  if(!Current)return B(en,"Нет свежих замеров","No recent readings");
  if(!LatestProbe)return B(en,"Ответ роутера неизвестен","Router response unknown");
  if(!LatestReply)return B(en,"Последний запрос без ответа","Last router probe unanswered");
  if(!Enough)return B(en,"Собираю замеры…","Collecting readings…");
  if(WeakNow)return B(en,"Слабый сигнал Wi-Fi","Weak Wi-Fi signal");
  if(Missed>0&&Slow>0)return B(en,"Задержка и пропуски ответов","Latency and missed replies");
  if(Missed>0)return B(en,"Не все запросы получили ответ","Some checks got no reply");
  if(Slow>0)return Slow==Attempts?B(en,"Задержка выше порога","Latency above threshold"):B(en,"Были скачки задержки","Latency spikes observed");
  return B(en,"Роутер отвечает","Router responding");
 }
 internal string Observation(bool en){
  if(!Current)return State==Diagnosis.Paused?B(en,"Новые замеры остановлены.","New readings are paused."):B(en,"Нет свежих данных о роутере.","No fresh router measurements.");
  if(Attempts==0)return B(en,"Нет выполненных замеров до роутера.","No measured router probes.");
  string text=B(en,"Роутер: ответили ","Router replies: ")+(Attempts-Missed)+"/"+Attempts+B(en," · за "," · over ")+N(Span.GetValueOrDefault(),en)+B(en," с."," s.");
  if(Slow>0)text+=" "+B(en,"Выше порога ","Above threshold ")+Threshold+" "+B(en,"мс: ","ms: ")+Slow+".";
  if(Peak.HasValue&&Slow>0)text+=" "+B(en,"Пик ","Peak ")+N(Peak.Value,en)+" "+B(en,"мс.","ms.");
  if(WeakNow)text+=" Wi-Fi: "+N(Wifi.Value,en)+"%.";
  if(Unprobed>0)text+=" "+B(en,"Без замера: ","Not measured: ")+Unprobed+".";
  return text;
 }
 internal string Statistics(bool en){
  var parts=new List<string>();
  if(Median.HasValue)parts.Add(B(en,"медиана ","median ")+N(Median.Value,en)+" "+B(en,"мс","ms"));
  if(P95.HasValue)parts.Add("p95 "+N(P95.Value,en)+" "+B(en,"мс","ms"));
  if(Jitter.HasValue)parts.Add(B(en,"джиттер ","jitter ")+N(Jitter.Value,en)+" "+B(en,"мс","ms"));
  if(parts.Count==0)return B(en,"Мало ответов для статистики.","Too few replies for statistics.");
  return string.Join(" · ",parts);
 }
 internal string Website(bool en){
  if(SiteStatus==SiteEvidence.Running)return B(en,"Проверяются два сайта.","Checking two websites.");
  if(SiteStatus==SiteEvidence.Expired)return B(en,"Результат проверки сайтов устарел.","Website test is stale.");
  if(SiteStatus!=SiteEvidence.Fresh)return B(en,"Свежей проверки сайтов нет.","No recent website test.");
  if(SiteCount==0||SiteUnknown==SiteCount)return B(en,"Проверка сайтов недоступна.","Website test unavailable.");
  string text=B(en,"HTTPS-ответы: ","HTTPS replies: ")+ReachedCount+"/"+SiteCount+".";
  if(DnsFailures>0)text+=" DNS: "+DnsFailures+B(en," без адреса."," lookup failures.");
  if(HttpsFailures>0)text+=" HTTPS: "+HttpsFailures+B(en," без ответа."," no reply.");
  if(SiteUnknown>0)text+=" "+B(en,"Нет результата: ","Unavailable: ")+SiteUnknown+".";
  return text;
 }
 internal string Uncertainty(bool en){
  if(!Current)return B(en,"Причину пока определить нельзя.","The cause cannot be assessed yet.");
  if(Missed==Attempts&&Attempts>0&&ReachedCount>0)return B(en,"HTTPS ответил: отсутствие ответов роутера не доказывает обрыв интернета.","HTTPS replied: unanswered router probes do not prove an internet outage.");
  if(Partial)return SiteConcern?B(en,"Ответ одного сайта не подтверждает работу всего интернета.","One reply does not establish that the whole internet works."):B(en,"Часть проверок недоступна: об их результате ничего не известно.","Some tests are unavailable; their result is unknown.");
  if(!LatestProbe)return B(en,"Нет замера — не то же самое, что нет ответа.","No measurement is different from no reply.");
  if(!Enough)return B(en,"Мало замеров для устойчивого вывода.","Too few readings for a stable conclusion.");
  if(WeakNow&&WeakAndIssue>=2)return B(en,"Слабый Wi-Fi совпал с перебоями, но причина не доказана.","Weak Wi-Fi coincided with irregular readings, but the cause is unproven.");
  if(SiteConcern)return B(en,"Два сайта не определяют причину или состояние всего интернета.","Two websites cannot establish the cause or the state of the whole internet.");
  if(Missed+Slow>0)return B(en,"Эти замеры показывают связь до роутера, а не до приложений.","These readings measure the router, not individual apps.");
  return B(en,"Ответы роутера не измеряют скорость сайтов и игр.","Router replies do not measure website or game speed.");
 }
 internal static string CheckText(NextCheck check,bool en){
  switch(check){
   case NextCheck.Resume:return B(en,"Возобнови замеры.","Resume monitoring.");
   case NextCheck.CheckConnection:return B(en,"Проверь Wi-Fi или сетевой кабель.","Check your Wi-Fi or network cable.");
   case NextCheck.Wait:return B(en,"Дождись ещё нескольких замеров.","Wait for a few more readings.");
   case NextCheck.RetryInternet:return B(en,"Повтори проверку интернета.","Repeat the internet check.");
   case NextCheck.CheckInternet:return B(en,"Если связь тормозит, нажми «Проверить интернет».","If the connection is slow, select Check internet.");
   case NextCheck.CompareWebsite:return B(en,"Сравни с привычным сайтом, который не участвует в тесте.","Compare with a familiar website outside the test.");
   case NextCheck.CompareApplication:return B(en,"Если тормозит приложение, сравни с другим.","If an app is slow, compare with another.");
   case NextCheck.CompareNearRouter:return B(en,"Повтори замер ближе к роутеру.","Repeat the check near your router.");
   case NextCheck.CompareEthernet:return B(en,"Если есть возможность, сравни замер по сетевому кабелю.","If possible, compare over Ethernet.");
   default:return B(en,"Повтори замер, когда проблема проявится снова.","Repeat the check when the problem occurs again.");
  }
 }
 internal string Rule(bool english){
  if(Current&&SiteStatus==SiteEvidence.Running)return B(english,"Дождись ответа тестовых сайтов.","Wait for the website checks to finish.");
  return CheckText(Checks[0],english);
 }
 internal Dictionary<string,object> Metrics(){
  return new Dictionary<string,object>{{"router_probes",Attempts},{"router_unanswered",Missed},{"router_not_measured",Unprobed},
   {"router_over_threshold",Slow},{"threshold_ms",Threshold},{"latest_probe",LatestProbe},{"latest_reply",LatestReply},
   {"router_peak_ms",Peak},{"router_median_ms",Median},{"router_p95_ms",P95},{"router_jitter_ms",Jitter},{"router_jitter_pairs",JitterPairs},{"window_seconds",Span},{"latest_age_seconds",Age},
   {"wifi_percent",Wifi},{"wifi_samples",WifiSamples},{"weak_wifi_samples",WeakWifiSamples},{"weak_wifi_and_issue_samples",WeakAndIssue},
   {"site_status",SiteStatus.ToString()},{"site_count",SiteCount},{"sites_replied",ReachedCount},{"site_dns_failures",DnsFailures},
   {"site_https_failures",HttpsFailures},{"site_unknown",SiteUnknown},{"site_age_seconds",SiteAge}};
 }
 internal string[] AllowedIds(){
  var codes=new string[Checks.Length];for(int i=0;i<Checks.Length;i++)codes[i]=Checks[i].ToString();return codes;
 }
 internal bool TryCheck(string id,out NextCheck value){
  foreach(var candidate in Checks)if(string.Equals(candidate.ToString(),id,StringComparison.Ordinal)){value=candidate;return true;}
  value=Checks[0];return false;
 }
}
internal enum LocalAdviceStatus { Success,NoModel,Unavailable,Incomplete }
internal sealed class LocalAdviceResult {
 internal readonly LocalAdviceStatus State;
 internal readonly string Text;
 internal LocalAdviceResult(LocalAdviceStatus state,string text=null){State=state;Text=text;}
}

// Only the two metadata endpoints and generate are allowed, on literal IPv4 loopback.
// Local model selection is intentionally conservative; cloud/remote models are never selected.
internal static class LocalOllama {
 internal const string Origin="http://127.0.0.1:11434";
 internal const int MaximumResponse=262144;
 internal const int MaximumAdvice=700;
 internal const int DeadlineMilliseconds=20000;
 const long SmallestModel=128L*1024*1024, LargestModel=8L*1024*1024*1024;
 static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=MaximumResponse,RecursionLimit=32};}
 static Dictionary<string,object> Object(string json){return Json().DeserializeObject(json) as Dictionary<string,object>;}
 static object Value(Dictionary<string,object> entry,string key){object result;return entry!=null&&entry.TryGetValue(key,out result)?result:null;}
 static string Text(Dictionary<string,object> entry,string key){return Value(entry,key) as string;}
 static bool StringEquals(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 static bool HasRemote(Dictionary<string,object> model){
  foreach(string key in new[]{"remote_host","remote_model"}){
   object value=Value(model,key);if(value!=null&&(!(value is string)||!string.IsNullOrWhiteSpace((string)value)))return true;
  }
  return false;
 }
 static bool LocalFormat(Dictionary<string,object> model){
  return StringEquals(Text(Value(model,"details") as Dictionary<string,object>,"format"),"gguf");
 }
 static bool CompletionModel(Dictionary<string,object> model){
  var capabilities=Value(model,"capabilities") as System.Collections.IList;
  if(capabilities==null||capabilities.Count==0)return true; // Older local servers omit the field.
  foreach(object capability in capabilities)if(StringEquals(capability as string,"completion"))return true;
  return false;
 }
 static bool SafeName(string name){
  return !string.IsNullOrWhiteSpace(name)&&name.Length<=128&&Regex.IsMatch(name,@"\A[A-Za-z0-9._-]+(?:/[A-Za-z0-9._-]+)?(?::[A-Za-z0-9._-]+)?\z",RegexOptions.CultureInvariant)&&
   name.IndexOf("cloud",StringComparison.OrdinalIgnoreCase)<0&&name.IndexOf("embed",StringComparison.OrdinalIgnoreCase)<0&&
   name.IndexOf("rerank",StringComparison.OrdinalIgnoreCase)<0&&!name.Contains("..");
 }
 static string ChooseModel(string modelsJson){
  var models=Value(Object(modelsJson),"models") as System.Collections.IList;
  if(models==null)return null;
  string selected=null;long minimum=long.MaxValue;
  foreach(object item in models){
   var model=item as Dictionary<string,object>;
   if(model==null||HasRemote(model)||!LocalFormat(model)||!CompletionModel(model))continue;
   string name=Text(model,"name"),id=Text(model,"model"),digest=Text(model,"digest");
   if(string.IsNullOrEmpty(name))name=id;
   if(!SafeName(name)||(!string.IsNullOrEmpty(id)&&!string.Equals(id,name,StringComparison.Ordinal))||
      string.IsNullOrEmpty(digest)||!Regex.IsMatch(digest,@"\A[0-9a-fA-F]{64}\z"))continue;
   long size;
   if(!long.TryParse(Convert.ToString(Value(model,"size"),CultureInfo.InvariantCulture),NumberStyles.Integer,CultureInfo.InvariantCulture,out size)||size<SmallestModel||size>LargestModel)continue;
   if(size<minimum){selected=name;minimum=size;}
  }
  return selected;
 }
 internal static string GenerateJson(string model,AssistantReading reading,bool english){
  if(!SafeName(model)||reading==null)throw new ArgumentException();
  // The model chooses a bounded next observation, not facts, causes or commands.
  // We construct every displayed sentence ourselves from checked observations.
  string system="Select precisely one useful safe next observation from allowed_next_checks for the measurements. Router ICMP is only a local measurement, no reply is not proof of outage, and an HTTPS test uses the system route. Distinguish missing measurements and missing replies, and avoid assuming causation. Return JSON with exactly one key, next_check, and an allowed value. Do not invent facts, provide commands, change settings, or return explanations.";
  var schema=new Dictionary<string,object>{{"type","object"},{"properties",new Dictionary<string,object>{{"next_check",new Dictionary<string,object>{{"type","string"},{"enum",reading.AllowedIds()}}}}},{"required",new[]{"next_check"}},{"additionalProperties",false}};
  var facts=reading.Metrics();facts.Add("allowed_next_checks",reading.AllowedIds());
  return Json().Serialize(new Dictionary<string,object>{{"model",model},{"system",system},{"prompt",Json().Serialize(facts)},
   {"format",schema},{"stream",false},{"options",new Dictionary<string,object>{{"num_predict",48},{"num_ctx",2048},{"temperature",0.0}}}});
 }
 internal static string ValidatedAdvice(string text,AssistantReading reading,bool english){
  if(string.IsNullOrWhiteSpace(text)||text.Length>MaximumAdvice)return null;
  try{
   var result=Object(text);
   NextCheck next;
   if(result==null||result.Count!=1||!reading.TryCheck(Text(result,"next_check"),out next))return null;
   // Reject text before/after JSON, duplicate keys, alternate escapes or control
   // characters. Whitespace is the only permitted serialization variation.
   string pattern=@"\A\s*\{\s*""next_check""\s*:\s*"""+Regex.Escape(next.ToString())+@"""\s*\}\s*\z";
   if(!Regex.IsMatch(text,pattern,RegexOptions.CultureInvariant))return null;
   return AssistantReading.CheckText(next,english);
  }catch(Exception){return null;}
 }
 internal static LocalAdviceResult Ask(AssistantReading reading,bool english,CancellationToken cancel){
  return Ask(reading,english,cancel,Request);
 }
 // Injected transport is used by offline fixtures only, never by the production UI.
 internal static LocalAdviceResult Ask(AssistantReading reading,bool english,CancellationToken cancel,Func<string,string,CancellationToken,string> transport){
  cancel.ThrowIfCancellationRequested();
  if(reading==null||!reading.CanAsk)return new LocalAdviceResult(LocalAdviceStatus.Incomplete);
  try{
   string model=ChooseModel(transport("/api/tags",null,cancel));
   cancel.ThrowIfCancellationRequested();
   if(model==null)return new LocalAdviceResult(LocalAdviceStatus.NoModel);
   var shown=Object(transport("/api/show",Json().Serialize(new Dictionary<string,object>{{"model",model}}),cancel));
   cancel.ThrowIfCancellationRequested();
   // Re-check the model beyond the tags list so aliases to remote/cloud models are rejected.
   if(shown==null||HasRemote(shown)||!LocalFormat(shown)||!CompletionModel(shown))return new LocalAdviceResult(LocalAdviceStatus.NoModel);
   var response=Object(transport("/api/generate",GenerateJson(model,reading,english),cancel));
   cancel.ThrowIfCancellationRequested();
   if(response==null||HasRemote(response)||!(Value(response,"done") is bool)||!(bool)Value(response,"done"))return new LocalAdviceResult(LocalAdviceStatus.Incomplete);
   string result=ValidatedAdvice(Text(response,"response"),reading,english);
   return result==null?new LocalAdviceResult(LocalAdviceStatus.Incomplete):new LocalAdviceResult(LocalAdviceStatus.Success,result);
  }catch(OperationCanceledException){throw;}
  catch(Exception){cancel.ThrowIfCancellationRequested();return new LocalAdviceResult(LocalAdviceStatus.Unavailable);}
 }
 static string Request(string path,string body,CancellationToken cancel){
  if(path!="/api/tags"&&path!="/api/show"&&path!="/api/generate")throw new InvalidOperationException();
  var request=(HttpWebRequest)WebRequest.Create(Origin+path);
  request.Proxy=null;request.AllowAutoRedirect=false;request.UseDefaultCredentials=false;request.Credentials=null;request.PreAuthenticate=false;
  request.KeepAlive=false;request.Timeout=path=="/api/generate"?DeadlineMilliseconds:2500;request.ReadWriteTimeout=request.Timeout;
  request.Method=body==null?"GET":"POST";request.Accept="application/json";
  using(cancel.Register(()=>request.Abort())){
   cancel.ThrowIfCancellationRequested();
   try{
    if(body!=null){var bytes=Encoding.UTF8.GetBytes(body);request.ContentType="application/json";request.ContentLength=bytes.Length;
     using(var stream=request.GetRequestStream())stream.Write(bytes,0,bytes.Length);}
    using(var response=(HttpWebResponse)request.GetResponse()){
     if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>MaximumResponse)throw new IOException();
     using(var stream=response.GetResponseStream())using(var bytes=new MemoryStream()){
      var buffer=new byte[4096];int read;
      while((read=stream.Read(buffer,0,buffer.Length))>0){cancel.ThrowIfCancellationRequested();if(bytes.Length+read>MaximumResponse)throw new IOException();bytes.Write(buffer,0,read);}
      return new UTF8Encoding(false,true).GetString(bytes.ToArray());
     }
    }
   }catch(WebException e){if(e.Response!=null)e.Response.Close();cancel.ThrowIfCancellationRequested();throw;}
  }
 }
}
}
