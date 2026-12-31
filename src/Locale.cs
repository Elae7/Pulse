using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Pulse {
internal static class Locale {
 static readonly string SystemLanguage=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
 internal static string Choice = "system";
 internal static bool English {get{return Resolve(Choice,SystemLanguage)=="en";}}
 internal static string Resolve(string choice,string system) {
  if(choice=="ru"||choice=="en")return choice;
  return system=="ru"?"ru":"en";
 }
 static readonly Lazy<Dictionary<string,string>> Text = new Lazy<Dictionary<string,string>>(() => {
  var entries=new Dictionary<string,string>(StringComparer.Ordinal);
  using(var reader=new StreamReader(typeof(Locale).Assembly.GetManifestResourceStream("pinglo.en"))) {
   string line;
   while((line=reader.ReadLine())!=null) {
    int split=line.IndexOf('\t');
    if(split>0)entries.Add(line.Substring(0,split),line.Substring(split+1));
   }
  }
  return entries;
 });
 internal static string Get(string value) {
  string translated;
  if(value==null||!English)return value;
  string key=value.Trim();
  if(!Text.Value.TryGetValue(key,out translated))return value;
  int leading=value.Length-value.TrimStart().Length;
  int trailing=value.Length-leading-key.Length;
  return leading==0&&trailing==0?translated:
   value.Substring(0,leading)+translated+value.Substring(value.Length-trailing);
 }
 internal static CultureInfo NumberCulture {get{return CultureInfo.GetCultureInfo(English?"en-US":"ru-RU");}}
 internal static string Ms {get{return English?"ms":"мс";}}
 internal static string Mbps {get{return English?"Mbps":"Мбит/с";}}
}
}
