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
// This object deliberately contains only bounded metrics and fixed enum values. No network identity,
// addresses, names, process data, clipboard, or user input can enter the model prompt.
internal sealed class AssistantReading {
 internal readonly Diagnosis State;
 internal readonly int Attempts,Missed;
 internal readonly int? SiteCount,ReachedCount;
 internal readonly double? Peak,Jitter,Wifi,DnsMs,WebMs;
 internal readonly ExternalResult? Site;
 static double? Valid(double value,double max){
  return value>=0&&value<=max&&!double.IsNaN(value)&&!double.IsInfinity(value)?(double?)Math.Round(value,1):null;
 }
 internal AssistantReading(Diagnosis state,LinkQuality quality,double peak,double wifi,ExternalCheck site){
  State=state;Attempts=Math.Max(0,Math.Min(960,quality.Attempts));Missed=Math.Max(0,Math.Min(Attempts,quality.Missed));
  Peak=Attempts>Missed?Valid(peak,60000):null;Jitter=Attempts-Missed>=2?Valid(quality.Jitter,60000):null;Wifi=Valid(wifi,100);
  Site=site==null?(ExternalResult?)null:site.Result;
  SiteCount=site==null?(int?)null:site.SiteCount;ReachedCount=site==null?(int?)null:site.ReachedCount;
  if(site!=null&&site.SiteCount==1&&(site.Result==ExternalResult.SiteReached||site.Result==ExternalResult.SiteUnavailable))DnsMs=Valid(site.DnsMilliseconds,60000);
  if(site!=null&&site.SiteCount==1&&site.Result==ExternalResult.SiteReached)WebMs=Valid(site.Milliseconds,60000);
 }
 internal Dictionary<string,object> Metrics(){
  return new Dictionary<string,object>{{"state",State.ToString()},{"router_probes",Attempts},{"unanswered_router_probes",Missed},
   {"router_peak_ms",Peak},{"router_jitter_ms",Jitter},{"wifi_percent",Wifi},{"site_check",Site.HasValue?Site.Value.ToString():null},
   {"site_count",SiteCount},{"sites_replied",ReachedCount},{"dns_lookup_ms",DnsMs},{"https_response_ms",WebMs}};
 }
 internal string Rule(bool english){
  Func<string,string,string> choose=(ru,en)=>english?en:ru;
  if(State==Diagnosis.Paused)return choose("Замеры на паузе. Возобнови их и подожди немного.","Monitoring is paused. Resume it and wait a moment.");
  if(State==Diagnosis.NoAdapter)return choose("Подключение не найдено. Проверь Wi-Fi или сетевой кабель.","No connection was found. Check Wi-Fi or your network cable.");
  if(State==Diagnosis.ReadUnavailable||State==Diagnosis.NoProbe||State==Diagnosis.Starting||Attempts<3)
   return choose("Данных пока недостаточно. Дождись нескольких замеров или нажми «Проверить связь».","There is not enough data yet. Wait for more readings or select Check connection.");
  if(State==Diagnosis.WeakWifi||State==Diagnosis.WifiAndDelay)
   return choose("Сигнал Wi-Fi был слабым. Сравни замеры рядом с роутером или по кабелю; это ещё не доказывает причину.","Wi-Fi signal was weak. Compare readings near the router or over Ethernet; this does not prove the cause.");
  if(State==Diagnosis.RouterSilent||Missed==Attempts){
   if(Site==ExternalResult.SiteReached)return choose("Роутер не отвечал на часть запросов, но один из тестовых сайтов ответил. Это не означает, что интернет пропал.","Some router probes went unanswered, but a test site replied. That does not mean the internet went down.");
   return choose("Роутер пропускал ответы. Проверь, открываются ли привычные сайты, и сравни связь по кабелю.","The router missed replies. Check whether familiar websites load and compare over Ethernet.");
  }
  if(State==Diagnosis.RouterSlow||(Jitter.HasValue&&Jitter.Value>=20))
   return choose("До роутера заметны всплески задержки. Повтори проверку ближе к роутеру или по кабелю.","Latency to the router spiked. Repeat the check near the router or over Ethernet.");
  if(Site==ExternalResult.DnsUnavailable)return choose("Не удалось найти адрес тестового сайта. Повтори проверку; один неудачный запрос не доказывает сбой DNS.","The test site's address was not found. Retry; one failed lookup does not prove a DNS fault.");
  if(Site==ExternalResult.SiteUnavailable)return choose("Тестовый сайт не ответил. Открой другой привычный сайт, чтобы сравнить.","The test site did not reply. Open another familiar site to compare.");
  if(Site==ExternalResult.SiteReached&&DnsMs.HasValue&&DnsMs.Value>=500)
   return choose("Тестовый сайт ответил, но поиск адреса занял больше времени. Повтори замер позже.","The test site replied, but address lookup was slower. Repeat the check later.");
  if(State==Diagnosis.RouterSteady||State==Diagnosis.Recovered)return choose("Роутер сейчас отвечает нормально. Если приложение всё ещё тормозит, проверь связь в нём отдельно.","The router is replying normally now. If an app is still slow, check that app's connection separately.");
  return choose("Причина пока неясна. Сравни следующие замеры с текущими.","The cause is not clear yet. Compare the next readings with these.");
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
  string system=english?
   "You explain measured network diagnostics to a beginner. Use English and at most two short plain-text sentences. Suggest one harmless observation, such as comparing Wi-Fi with Ethernet, and say when data is insufficient. Router probes test the local router only. Do not claim a proven cause. Never give commands, links, instructions to change firewall, security settings, DNS, registry, install software or scan networks.":
   "Объясни начинающему пользователю сетевые замеры по-русски, максимум два коротких предложения обычным текстом. Предложи одно безопасное наблюдение, например сравнить Wi-Fi с кабелем. Если данных мало, скажи об этом. Запросы к роутеру проверяют только локальную связь. Не называй причину доказанной. Не давай команды, ссылки, советы изменять брандмауэр, защиту, DNS, реестр, ставить программы или сканировать сети.";
  // Deliberately do not use UI text, third-party strings, or network names in the prompt.
  return Json().Serialize(new Dictionary<string,object>{{"model",model},{"system",system},{"prompt",Json().Serialize(reading.Metrics())},
   {"stream",false},{"options",new Dictionary<string,object>{{"num_predict",120},{"num_ctx",1024},{"temperature",0.2}}}});
 }
 static string CleanAdvice(string text){
  if(string.IsNullOrWhiteSpace(text))return null;
  var clean=new StringBuilder();
  foreach(char c in text){
   if(char.IsWhiteSpace(c)){if(clean.Length>0&&clean[clean.Length-1]!=' ')clean.Append(' ');}
   else if(!char.IsControl(c)&&char.GetUnicodeCategory(c)!=UnicodeCategory.Format)clean.Append(c);
   if(clean.Length>MaximumAdvice)return null;
  }
  if(clean.Length>0&&char.IsHighSurrogate(clean[clean.Length-1]))clean.Length--;
  var value=clean.ToString().Trim();
  // The text is displayed as an untrusted suggestion. Reject obvious code/URL output as well.
  if(value.Length==0||Regex.IsMatch(value,@"https?://|`|\bpowershell\b|\bcmd\.exe\b|\bnetsh\b|\bregedit\b|\bipconfig\b|\bwinget\b|\bfirewall\b|\bantivirus\b|\bdefender\b|антивирус|брандмауэр|защитник",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return null;
  return value;
 }
 internal static LocalAdviceResult Ask(AssistantReading reading,bool english,CancellationToken cancel){
  return Ask(reading,english,cancel,Request);
 }
 // Injected transport is used by offline fixtures only, never by the production UI.
 internal static LocalAdviceResult Ask(AssistantReading reading,bool english,CancellationToken cancel,Func<string,string,CancellationToken,string> transport){
  cancel.ThrowIfCancellationRequested();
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
   string result=CleanAdvice(Text(response,"response"));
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
