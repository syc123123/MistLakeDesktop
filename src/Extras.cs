using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
namespace MistLake {
internal sealed class Extras {
 public string hotkey="K";
 public bool cloud;
 public string[] folders=new string[0];
 public Dictionary<string,string> roles=new Dictionary<string,string>();
 public string Role(Screen s){string value;return roles.TryGetValue(Displays.Id(s),out value)?value:"";}
}
internal static class Phonetic {
 [DllImport("icu.dll",CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern IntPtr utrans_openU(string name,int length,int dir,IntPtr rules,int size,IntPtr parse,ref int status);
 [DllImport("icu.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
 static extern void utrans_transUChars(IntPtr t,[In,Out] ushort[] text,ref int len,int size,int start,ref int end,ref int status);
 [DllImport("icu.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
 static extern void utrans_close(IntPtr t);
 static IntPtr handle;
 static bool tried;
 static readonly object gate=new object();
 public static string Keys(string text){
  if(String.IsNullOrEmpty(text)||!text.Any(c=>c>=0x3400&&c<=0x9fff))return "";
  lock(gate)try{
   int status=0;
   if(!tried){tried=true;handle=utrans_openU("Han-Latin; Latin-ASCII",-1,0,IntPtr.Zero,0,IntPtr.Zero,ref status);}
   if(handle==IntPtr.Zero)return "";
   text=text.Replace("音乐","音 乐").Replace("重庆","chong qing ");
   int n=text.Length,end=n;
   ushort[] b=new ushort[n*10+32];for(int i=0;i<n;i++)b[i]=text[i];
   utrans_transUChars(handle,b,ref n,b.Length,0,ref end,ref status);
   if(status>0||n<=0||n>b.Length)return "";
   var p=new string(b.Take(n).Select(c=>(char)c).ToArray()).ToLowerInvariant().Split(new[]{' ','.','-','_'},StringSplitOptions.RemoveEmptyEntries);
   string full=String.Concat(p),initials=new string(p.Select(part=>part[0]).ToArray());
   return full+" "+initials+" "+full.Replace("yinle","yinyue")+" "+initials.Replace("yl","yy");
  }catch{return "";}
 }
 public static void Close(){lock(gate)if(handle!=IntPtr.Zero){utrans_close(handle);handle=IntPtr.Zero;}}
}
internal partial class Controller {
 Extras extras;
 readonly Dictionary<Surface,int> queries=new Dictionary<Surface,int>();
 int queryNumber;
 readonly Dictionary<Surface,Location[]> cities=new Dictionary<Surface,Location[]>();
 long reminderAt;
 bool IsViewSetting(Surface s,string k){
  return k=="desk-"+s.device||k=="pos-"+s.role+"-"+s.device||k=="lyricSize"||k=="commute"||k=="countdown"||k=="toolPins";
 }
 void InitExtras(){
  extras=testing?new Extras():Store.Read("tools.json",new Extras())??new Extras();
  if(extras.roles==null)extras.roles=new Dictionary<string,string>();
  if(extras.folders==null)extras.folders=new string[0];
  if(String.IsNullOrEmpty(extras.hotkey))extras.hotkey="K";
  if(!testing)command.Bind(extras.hotkey[0]);
  command.Search=()=>{if(finished&&!sessionLocked&&!suspended&&!testing)Quick(null);};
  audio.CloudOnly=extras.cloud;
 }
 object ToolState(){
  return new{extras.hotkey,available=command.quick,extras.cloud,folders=extras.folders.Select(FolderLabel).ToArray(),
   screens=screens.Select(w=>new{w.no,w.device,w.role,mode=extras.Role(w.monitor),primary=w.monitor.Primary,width=w.monitor.Bounds.Width,height=w.monitor.Bounds.Height}).ToArray()};
 }
 static string FolderLabel(string path){return !String.IsNullOrEmpty(Path.GetFileName(path.TrimEnd('\\')))?Path.GetFileName(path.TrimEnd('\\')):path;}
 void ShareTools(){if(!testing)Store.Save("tools.json",extras);Broadcast("tools",ToolState());}
 void CloseExtras(){
  if(quickView!=null)quickView.Close();
  if(basket!=null)basket.Close();
  if(workView!=null)workView.Close();
  ClosePreview();if(mini!=null)mini.Close();Phonetic.Close();
 }
 static bool Confirm(string title,string message){
  return MessageBox.Show(message,title,MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK;
 }
 void Shortcut(Surface s){
  var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"打开雾湖桌面.lnk");
  if(File.Exists(path)){s.Send("notice","桌面已有同名快捷方式，已保留");return;}
  var t=Type.GetTypeFromProgID("WScript.Shell");object shell=Activator.CreateInstance(t);
  try{
   var link=t.InvokeMember("CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,null,shell,new object[]{path});
   try{
    foreach(var kv in new Dictionary<string,string>{{"TargetPath",Application.ExecutablePath},{"Arguments","--show"},{"WorkingDirectory",Store.Home},{"IconLocation",Application.ExecutablePath+",0"}})
     link.GetType().InvokeMember(kv.Key,System.Reflection.BindingFlags.SetProperty,null,link,new object[]{kv.Value});
    link.GetType().InvokeMember("Save",System.Reflection.BindingFlags.InvokeMethod,null,link,null);
   }finally{Marshal.ReleaseComObject(link);}
  }finally{Marshal.ReleaseComObject(shell);}
  s.Send("notice","已创建「打开雾湖桌面」");
 }
 async Task SearchCity(Surface s,string q){
  if(q.Length<2||q.Length>40)return;
  cities.Remove(s);int id=++queryNumber;queries[s]=id;
  try{
   string url="https://geocoding-api.open-meteo.com/v1/search?language=zh&count=8&name="+Uri.EscapeDataString(q);
   using(var http=new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler{AllowAutoRedirect=false})){
    http.Timeout=TimeSpan.FromSeconds(12);http.MaxResponseContentBufferSize=120000;
    string result=await http.GetStringAsync(url);
    var response=Store.Json().Deserialize<Dictionary<string,object>>(result);
    var found=new List<Location>();var labels=new List<string>();
    if(response.ContainsKey("results"))foreach(Dictionary<string,object> row in (IEnumerable)response["results"]){
     var item=new Location{name=Store.Field(row,"name"),latitude=Convert.ToDouble(row["latitude"]),longitude=Convert.ToDouble(row["longitude"])};
     if(!item.Valid())continue;
     found.Add(item);
     labels.Add(String.Join(" · ",new[]{item.name,Store.Field(row,"admin1"),Store.Field(row,"country")}.Where(a=>a.Length>0).Distinct()));
    }
    if(!s.stopped&&queries.ContainsKey(s)&&queries[s]==id){cities[s]=found.ToArray();s.Send("cities",new{q,labels});}
   }
  }catch{if(!s.stopped&&queries.ContainsKey(s)&&queries[s]==id)s.Send("cities",new{q,labels=new string[0],failed=true});}
 }
 void SetCity(Surface s,int i){
  Location[] values;
  if(i!=-1&&(!cities.TryGetValue(s,out values)||i<0||i>=values.Length)){s.Send("notice","请重新搜索城市");return;}
  var city=i<0?null:cities[s][i];
  var prefs=Store.Read("preferences.json",new Dictionary<string,object>());
  prefs["place"]=city;
  Store.Save("preferences.json",prefs);
  LocalProfile.Current.place=city;
  queries.Clear();cities.Clear();weather=new Weather();weather.cached=null;
  settings.weather=city!=null;Broadcast("weather",new{value=(object)null,offline=false});SaveSettings();
  s.Send("notice",city==null?"已关闭天气，显示农历":"正在更新天气");
 }
 // Reminders use the native clock, even when both views have stopped animating.
 internal static DateTime ParseMoment(ref string text,DateTime now,out bool timed){
  var date=now.Date;
  var m=Regex.Match(text,@"^(今天|今日|明天|明早|明晚|后天|下?周[一二三四五六日天])?\s*(上午|下午|早上|晚上)?\s*(?:(\d{1,2})(?:[:：](\d{1,2})|点(半|[0-5]?\d分?)?))?\s*");
  string day=m.Groups[1].Value;
  if(day.StartsWith("明"))date=date.AddDays(1);
  else if(day=="后天")date=date.AddDays(2);
  else if(day.Contains("周")){
   int delta=("一二三四五六日".IndexOf(day.Replace("天","日").Last())-((int)now.DayOfWeek+6)%7);
   date=date.AddDays(delta+(delta<0||day.StartsWith("下")?7:0));
  }
  timed=m.Groups[3].Success;
  int hr=timed?int.Parse(m.Groups[3].Value):0;
  string part=m.Groups[4].Value+m.Groups[5].Value;
  int min=part=="半"?30:part==""?0:int.Parse(part.TrimEnd('分'));
  if(hr>23||min>59){timed=false;return now.Date;}
  if(!timed&&day=="")return date;
  if(timed&&hr<12&&(day=="明晚"||new[]{"晚上","下午"}.Contains(m.Groups[2].Value)))hr+=12;
  date=date.AddHours(hr).AddMinutes(min);
  if(timed&&day==""&&date<=now)date=date.AddDays(1);
  if(text.Length>m.Length)text=text.Substring(m.Length).Trim();
  return date;
 }
 bool AddQuickTask(string text){
  if(text.Length==0)return false;
  bool timed;
  var when=ParseMoment(ref text,DateTime.Now,out timed);
  if(text.Length>140){MessageBox.Show("待办最多 140 字");return false;}
  if(timed&&when<=DateTime.Now){MessageBox.Show("提醒时间已过，请调整日期");return false;}
  if(!Confirm("确认待办",when.ToString(timed?"yyyy-MM-dd HH:mm":"yyyy-MM-dd")+"\n"+text))return false;
  object tasks;var root=ui.TryGetValue("tasks",out tasks)?Store.Json().Deserialize<Dictionary<string,List<Dictionary<string,object>>>>(Store.Str(tasks)):null;
  if(root==null)root=new Dictionary<string,List<Dictionary<string,object>>>();
  string day=when.ToString("yyyy-MM-dd");
  if(!root.ContainsKey(day))root[day]=new List<Dictionary<string,object>>();
  root[day].Add(new Dictionary<string,object>{{"id",Guid.NewGuid().ToString("N")},{"name",text},{"done",false},{"alarm",timed?new DateTimeOffset(when).ToUnixTimeMilliseconds():0L}});
  string encoded=Store.Str(root);if(encoded.Length>200000){MessageBox.Show("待办过多，请先整理历史事项");return false;}
  ui["tasks"]=Store.Json().DeserializeObject(encoded);SyncTasks();return true;
 }
 void Reminders(long now){
  if(now<reminderAt)return;reminderAt=now+10000;
  object tasks;
  if(!ui.TryGetValue("tasks",out tasks))return;
  var dates=tasks as IDictionary<string,object>;if(dates==null)return;
  var due=new List<Dictionary<string,object>>();
  foreach(var bucket in dates.Values){
   var rows=bucket as IEnumerable;if(rows==null)continue;
   foreach(var row in rows){
    var task=row as Dictionary<string,object>;if(task==null)continue;
    long at;
    if(!long.TryParse(Store.Field(task,"alarm"),out at)||at<=0||at>now||Store.Field(task,"done")=="True")continue;
    task["alarm"]=0;due.Add(task);
   }
  }
  if(due.Count==0)return;
  SyncTasks();
  var popup=ToolForm("待办提醒",510,196,null);
  popup.TopMost=true;
  var note=LabelText(WindowPicker.Title(Store.Field(due[0],"name"),"待办提醒")+(due.Count>1?" 等 "+due.Count+" 项":""),18,12,464,88);
  popup.Controls.Add(note);
  popup.Controls.Add(ToolButton("稍后 10 分钟",20,120,186,()=>{
   foreach(var row in due){
    var id=Store.Field(row,"id");
    if(id.Length>0)SetAlarm(id,Store.Now+600000);
   }
   SyncTasks();popup.Close();
  }));
  popup.Controls.Add(ToolButton("知道了",300,120,170,()=>popup.Close()));popup.Show();
 }
 void SetAlarm(string id,long at){
  object raw;if(!ui.TryGetValue("tasks",out raw))return;
  var dates=raw as Dictionary<string,object>;if(dates==null)return;
  foreach(var list in dates.Values.OfType<IEnumerable>())foreach(var row in list.OfType<Dictionary<string,object>>())
   if(Store.Field(row,"id")==id)row["alarm"]=at;
 }
 void SyncTasks(){Store.Save("layout.json",ui);Broadcast("pref",new{key="tasks",value=ui["tasks"]});}
 async Task<bool> Extra(Surface s,string op,string key,string arg,int n,Dictionary<string,object> msg){
  if(op=="cityFind"){await SearchCity(s,key);return true;}
  if(op=="setCity"){if(arg=="-1"||n>=0)SetCity(s,n);return true;}
  if(op=="wallPlan"){
   var plan=Store.Json().Deserialize<Options>(Store.Str(msg["value"]));
   if(plan==null||!plan.ValidPlan()){s.Send("notice","请按时间先后设置四个时段");return true;}
   settings.phases=plan.phases;settings.playlists=plan.playlists;settings.byTime=true;SaveSettings();s.Send("notice","已保存分时壁纸");return true;
  }
  if(op=="hold"){
   settings.hold=n>0?Store.Now+Math.Min(1440,n)*60000L:0;
   if(n>0&&settings.minutes==0)settings.minutes=30;
   settings.Schedule();SaveSettings();return true;
  }
  if(op=="volume"){
   if(audio.LocalPlayerId==0){s.Send("notice","未连接到网易云音乐");return true;}
   int value=await Task.Run(()=>OutputSessions.Volume("cloudmusic",Math.Sign(n)));
   s.Send("notice",value<0?"未找到可调节的网易云音量":"网易云音乐音量 "+value+"%");return true;
  }
  if(op=="filePreview"){string path;if(catalog.docs.TryGetValue(key,out path))FilePreview.Open(path,s.monitor);return true;}
  if(op=="shelve"){string path;if(catalog.docs.TryGetValue(key,out path))ShowShelf(s,new[]{path});return true;}
  if(op=="openFolder"){
   if(n>=0&&n<extras.folders.Length)Browse(s,extras.folders[n]);return true;
  }
  if(op=="unpinFolder"){
   if(n>=0&&n<extras.folders.Length){extras.folders=extras.folders.Where((_,i)=>i!=n).ToArray();ShareTools();}return true;
  }
  if(op=="windowTool"){
   var row=s.windows.Lookup(key,n<0?-1-n:n);
   if(row!=null&&row.StillHere()){
    if(n<0)Preview(row,s.monitor,false);
    else MoveHere(row,s);
   }else s.Send("notice","窗口已变化，请重新选择");
   return true;
  }
  if(op=="miniWindow"){
   var row=s.windows.Lookup(key,n);if(row!=null&&row.StillHere())Preview(row,s.monitor,true);return true;
  }
  if(op!="tool")return false;
  switch(key){
   case "previewOff":ClosePreview();break;
   case "undo":Undo(s);break;
   case "work":Workspace(s);break;
   case "quick":Quick(s);break;
   case "shelf":ShowShelf(s,null);break;
   case "pin":PinFolder(s);break;
   case "shortcut":Shortcut(s);break;
   case "brightness":await Displays.Adjust(s);break;
   case "project":ChooseProject(s);break;
   case "key":
    if(arg.Length==1&&arg[0]>='A'&&arg[0]<='Z'){
     if(command.Bind(arg[0]))extras.hotkey=arg;
     else{command.Bind(extras.hotkey[0]);s.Send("notice","该快捷键已被占用，请换一个");}
     ShareTools();
    }break;
   case "cloud":
    extras.cloud=arg=="on";audio.CloudOnly=extras.cloud;ShareTools();await audio.Poll(true);break;
   case "role":
    if(new[]{"main","side",""}.Contains(arg)){
     extras.roles[s.device]=arg;ShareTools();signature="";checkAt=0;
    }break;
  }
  return true;
 }
}
}
