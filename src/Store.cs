using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Linq;
using System.Threading.Tasks;
using System.Net;
using System.Globalization;
using System.Drawing;
using System.Drawing.Imaging;
namespace MistLake {
internal static class Store {
 public static string Home=AppDomain.CurrentDomain.BaseDirectory;
 public static string FileIn(params string[] parts){return Path.Combine(Home,Path.Combine(parts));}
 static object logLock=new object();
 public static void Log(string text){try{lock(logLock){var f=FileIn("logs","desktop.log");if(File.Exists(f)&&new FileInfo(f).Length>500000){File.Copy(f,f+".old",true);File.WriteAllText(f,"");}File.AppendAllText(f,DateTime.Now.ToString("s")+" "+text+Environment.NewLine,Encoding.UTF8);}}catch{}}
 public static JavaScriptSerializer Json(){return new JavaScriptSerializer(){MaxJsonLength=8*1024*1024,RecursionLimit=42};}
 public static string Str(object v){return Json().Serialize(v);}
 public static T Read<T>(string name,T fallback){
  string target=FileIn("data",name);
  foreach(string path in new[]{target,target+".previous"}){try{if(File.Exists(path))return Json().Deserialize<T>(File.ReadAllText(path,Encoding.UTF8));}catch(Exception e){Log("Read "+name+" "+e.GetType().Name);}}
  return fallback;
 }
 public static void Save(string name,object state){
  try{string path=FileIn("data",name);string temp=path+".tmp";File.WriteAllText(temp,Str(state),new UTF8Encoding(false));if(File.Exists(path))File.Replace(temp,path,path+".previous",true);else File.Move(temp,path);}
  catch(Exception e){Log("Save "+name+" "+e.Message);}
 }
 public static long Now {get{return (DateTime.UtcNow.Ticks-621355968000000000L)/10000;}}
 public static string Field(IDictionary<string,object> payload,string key){object v;return payload.TryGetValue(key,out v)&&v!=null?Convert.ToString(v,CultureInfo.InvariantCulture):"";}
 public static int Number(IDictionary<string,object> payload,string key,int dflt){int n;return int.TryParse(Field(payload,key),out n)?n:dflt;}
 public static void Prepare(){
  Directory.SetCurrentDirectory(Home);
  foreach(var d in new[]{"work\\tmp","data","logs","work\\qa","web\\hd","web\\icons"})Directory.CreateDirectory(FileIn(d));
  // Keep child apps on their own Windows environment. The WebView profile stays inside the application directory.
 }
}
internal class Options {
 public int current=11;
 public int minutes=30;
 public int[] phases=new[]{5,10,16,19};
 public int[][] playlists;
 public long hold;
 internal bool ValidPlan(){
  return phases!=null&&phases.Length==4&&phases.All(p=>p>=0&&p<24)&&phases.SequenceEqual(phases.Distinct().OrderBy(p=>p))&&
   (playlists==null||playlists.Length==4&&playlists.All(a=>a!=null&&a.Length<=12&&a.All(i=>Index.Contains(i))));
 }
 public string group="all";
 public long next=0;
 public bool taskbar=true;
 public bool weather=LocalProfile.HasPlace;
 public bool transitions=true;
 public bool air=true;
 public bool ambient=true;
 public bool byTime=true;
 public bool saver=true;
 public List<int> favorites=new List<int>();
 public static readonly int[] Minutes={0,1,5,10,15,30,60,120,240,720};
 public static readonly int[] Index={11,1,12,2,13,3,14,4,15,5,6,7};
 public static readonly string[] Titles={"","雾湖晨光","云屿初晴","雨过青岚","暮雪听松","枫汀秋色","远帆映霞","月泊长汀","","","","晨光穿雾","松影浮金","山亭见晓","轻舟入岚","芦汀微光"};
 public List<int> Available(){return Index.Where(i=>File.Exists(Store.FileIn("web","hd",i.ToString("00")+"-main.png"))&&File.Exists(Store.FileIn("web","hd",i.ToString("00")+"-side.png"))).ToList();}
 public List<int> Pool(){
  var list=Available();var filter=list.Where(i=>group=="light"?i>=11:group=="mist"?i<=7:group=="fav"?favorites.Contains(i):true).ToList();
  if(filter.Count==0){group="all";return list;}return filter;
 }
 public void Normalize(){
  if(!LocalProfile.HasPlace)weather=false;
  if(!ValidPlan()){phases=new[]{5,10,16,19};playlists=null;}
  if(hold<Store.Now||hold>Store.Now+86400000)hold=0;
  if(favorites==null)favorites=new List<int>();
  if(!Minutes.Contains(minutes))minutes=30;
  if(!new[]{"all","mist","light","fav"}.Contains(group))group="all";
  var list=Pool();if(list.Count==0)throw new InvalidOperationException("壁纸资源暂不可用。");
  if(!list.Contains(current))current=list.First();
  if(next<=0||next-Store.Now>minutes*60000L+5000)Schedule();
 }
 public void Schedule(){next=minutes==0?0:hold>Store.Now?hold:Store.Now+minutes*60000L;}
 public void Advance(int localHour){
  if(minutes<=0||hold>Store.Now)return;
  hold=0;
  if(!byTime){Step(1);return;}
  int phase=(phases.Count(p=>p<=localHour)+3)%4;
  var pool=Pool();
  var custom=playlists==null?new List<int>():playlists[phase].Where(pool.Contains).Distinct().ToList();
  if(custom.Count==0)current=Scenes.Pick(pool,current,new[]{6,12,17,22}[phase]);
  else current=custom[(custom.IndexOf(current)+1)%custom.Count];
  Schedule();
 }
 public void Step(int amount){
  var ids=Pool();if(ids.Count==0)return;
  int pos=ids.IndexOf(current);current=ids[(pos+amount+ids.Count)%ids.Count];Schedule();
 }
 public void Go(int id){if(!Available().Contains(id))return;if(!Pool().Contains(id))group="all";current=id;Schedule();}
 public object Snapshot(){return new{current,minutes,group,next,phases,playlists,hold,taskbar,weather,transitions,favorites,air,ambient,byTime,saver,tones=Scenes.Colors,city=LocalProfile.City,autorun=Native.AutoStart,ids=Available(),titles=Titles};}
}
internal sealed class Catalog : IDisposable {
 public Dictionary<string,string> links=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 public Dictionary<string,string> docs=new Dictionary<string,string>(StringComparer.Ordinal);
 readonly Dictionary<string,string> configuredTargets=Store.Read("processes.json",new Dictionary<string,string>());
 readonly Dictionary<string,string> targets=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 string[] roots={Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)};
 readonly ShortcutIcons pictures=new ShortcutIcons();
 List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
 public volatile bool dirty;
 public Catalog(){
  foreach(string d in roots)try{
   if(!Directory.Exists(d))continue;
   FileSystemWatcher watch=new FileSystemWatcher(d);watch.NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.Attributes;
   watch.Created+=(s,e)=>dirty=true;watch.Deleted+=(s,e)=>dirty=true;watch.Renamed+=(s,e)=>dirty=true;watch.Changed+=(s,e)=>dirty=true;
   watch.Error+=(s,e)=>dirty=true;watch.EnableRaisingEvents=true;watchers.Add(watch);
  }catch{}
  Scan();
 }
 public void Dispose(){foreach(var w in watchers)w.Dispose();}
 public void Scan(){
  dirty=false;links.Clear();docs.Clear();targets.Clear();
  foreach(string d in roots){
   try{foreach(string file in Directory.GetFileSystemEntries(d)){
    try{
     var attr=File.GetAttributes(file);
     if((attr&(FileAttributes.Hidden|FileAttributes.System))!=0)continue;
     if((attr&FileAttributes.Directory)==0&&String.Equals(Path.GetExtension(file),".lnk",StringComparison.OrdinalIgnoreCase)){
      string s=Path.GetFileNameWithoutExtension(file);
      if(!links.ContainsKey(s)){
       links[s]=file;
       string resolved;
       if(configuredTargets==null||!configuredTargets.TryGetValue(s,out resolved)||String.IsNullOrWhiteSpace(resolved))
        resolved=WindowPicker.Target(file);
       if(!String.IsNullOrWhiteSpace(resolved))targets[s]=resolved;
      }
     }else{
      string name=Path.GetFileName(file);
      if(!docs.ContainsKey(name))docs[name]=file;
     }
    }catch{}
   }}catch(Exception e){Store.Log("index "+e.GetType().Name);}
  }
 }
 public object Snapshot(){
  return new {phonetic=links.Keys.Concat(docs.Keys).Distinct().ToDictionary(k=>k,k=>Phonetic.Keys(k)),apps=links.Keys.ToArray(),pictures=pictures.Get(links),defaults=LocalProfile.Current.launcher,files=docs.Select(pair=>new {name=pair.Key,kind=Directory.Exists(pair.Value)?"folder":Path.GetExtension(pair.Value).ToLowerInvariant()}).ToArray()};
 }
 public string ProcessFor(string name){
  if(name=="文件资源管理器")return "explorer";
  string process;
  if(!links.ContainsKey(name)||!targets.TryGetValue(name,out process))return null;
  return process;
 }
 public Dictionary<string,IntPtr> Apps(){
  var map=Native.ActiveApps();var live=new Dictionary<string,IntPtr>();
  foreach(var kv in targets){IntPtr h;if(!String.IsNullOrWhiteSpace(kv.Value)&&map.TryGetValue(kv.Value,out h)&&!new[]{"explorer","rundll32","cmd","msiexec","powershell","wscript","conhost","python","pythonw","java","javaw","msedge_proxy","Update"}.Contains(kv.Value,StringComparer.OrdinalIgnoreCase)){live[kv.Key]=h;}}
  return live;
 }
 public void Open(string name,bool fresh){
  if(name=="文件资源管理器"){Native.Explorer("shell:HomeFolder");return;}
  if(name=="回收站"){Native.Explorer("shell:RecycleBinFolder");return;}
  if(name=="此电脑"){Native.Explorer("shell:MyComputerFolder");return;}
  string p;
  if(!links.TryGetValue(name,out p)||!File.Exists(p))throw new FileNotFoundException();
  if(!fresh){
   IntPtr h;if(Apps().TryGetValue(name,out h)&&Native.ShowApp(h))return;
  }
  Native.Start(p);
 }
 public void OpenFile(string name,bool reveal){
  string path;if(!docs.TryGetValue(name,out path))throw new FileNotFoundException();
  if(Directory.Exists(path)&&!reveal){Native.Explorer("\""+path+"\"");return;}
  string ext=Path.GetExtension(path).ToLowerInvariant();
  if(!reveal&&new[]{".txt",".csv",".docx",".xlsx",".pptx",".jpg",".jpeg",".png",".bmp",".pdf",".md",".html",".mp4",".webp",".mp3",".gif"}.Contains(ext)&&File.Exists(path)){Native.Start(path);return;}
  Native.Explorer("/select,\""+path+"\"");
 }
}
internal class Weather {
 // Coordinates are optional, supplied by a local file and never inferred from the machine.
 const string baseUrl="https://api.open-meteo.com/v1/forecast";
 const string parameters="&current=temperature_2m,apparent_temperature,weather_code,is_day&hourly=temperature_2m,weather_code,precipitation_probability&daily=temperature_2m_max,temperature_2m_min,sunrise,sunset&timezone=auto&forecast_days=2";
 static string Endpoint(){
  var p=LocalProfile.Current.place;
  return baseUrl+"?latitude="+p.latitude.Value.ToString("0.####",CultureInfo.InvariantCulture)
                +"&longitude="+p.longitude.Value.ToString("0.####",CultureInfo.InvariantCulture)+parameters;
 }
 public object cached=ReadCache();
 static object ReadCache(){
  if(!LocalProfile.HasPlace)return null;
  var value=Store.Read<Dictionary<string,object>>("weather.json",null);
  if(value==null||Store.Field(value,"city")!=LocalProfile.City||!value.ContainsKey("forecast"))return null;
  return value["forecast"];
 }
 public long next;public bool busy;
 public async Task<bool> Refresh(){
  if(busy||!LocalProfile.HasPlace)return false;busy=true;
  try{
   var location=LocalProfile.Current.place;
   var req=(HttpWebRequest)WebRequest.Create(Endpoint());
   req.Timeout=15000;req.ReadWriteTimeout=15000;req.AllowAutoRedirect=false;req.UserAgent="MistLakeDesktop/1.0 (private desktop)";
   using(var stop=new System.Threading.CancellationTokenSource(18000)){
    using(var cb=stop.Token.Register(()=>req.Abort()))
    using(var response=await req.GetResponseAsync())
    using(var input=response.GetResponseStream())
    using(var reader=new StreamReader(input,Encoding.UTF8)){
     string t=await reader.ReadToEndAsync();if(t.Length>95000)throw new Exception("Weather format");
     var d=Store.Json().Deserialize<Dictionary<string,object>>(t);
     var c=d["current"] as Dictionary<string,object>;
     if(!c.ContainsKey("temperature_2m")||!c.ContainsKey("weather_code")||!d.ContainsKey("daily")||!d.ContainsKey("hourly"))throw new Exception("Weather fields");
     if(location!=LocalProfile.Current.place)return false;
     cached=d;Store.Save("weather.json",new {city=LocalProfile.City,forecast=d});
    }
   }
   next=Store.Now+30*60000;return true;
  }catch(Exception e){var web=e as WebException;Store.Log("Weather update "+e.GetType().Name+" "+(web==null?"":web.Status.ToString()));next=Store.Now+(cached==null?60000:300000);return false;}
  finally{busy=false;}
 }
}
}
