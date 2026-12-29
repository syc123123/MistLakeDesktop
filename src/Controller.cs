using System;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;
using System.Reflection;
[assembly:AssemblyTitle("雾湖桌面")]
[assembly:AssemblyCompany("MistLake Desktop")]
[assembly:AssemblyProduct("雾湖桌面")]
[assembly:AssemblyDescription("双屏壁纸与桌面组件")]
[assembly:AssemblyVersion("1.2.1.0")]
namespace MistLake {
internal partial class Controller : ApplicationContext {
 Options settings;
 Commands command;
 System.Windows.Forms.Timer pulse=new System.Windows.Forms.Timer();
 readonly System.Windows.Forms.Timer barPulse=new System.Windows.Forms.Timer();
 NotifyIcon tray;
 ContextMenuStrip menu;
 Catalog catalog;
 Weather weather=new Weather();
 Media audio=new Media();
 Lyrics lyrics=new Lyrics();
 readonly System.Windows.Forms.Timer lineTimer=new System.Windows.Forms.Timer();
 List<Surface> screens=new List<Surface>();
 Dictionary<string,object> ui;
 CoreWebView2Environment env;
 string signature="",runningNames="";
 bool building,finished,exiting,native,diagnosing,testing,autoEnroll,first=true,layered;
 long started,checkAt=0,nextApps=0,moreThan=0;
 int retries=0;
 volatile bool sessionLocked,suspended,checkEnergy=true;
 bool allCovered;
 long nextEnergy;
 Dictionary<string,EventWaitHandle> ipc=new Dictionary<string,EventWaitHandle>();
 internal static string[] operations={"show","toggle","next","prev","report","capture","exit","restore","first","start","launcher","settings","library","test-cycle","rebuild","repairbar"};
 public Controller(string[] args){
  testing=args.Contains("--test");autoEnroll=args.Contains("--apply");layered=args.Contains("--layer");
  Store.Log("Launch 1.2.1 "+(testing?"validation":autoEnroll?"apply":"run"));
  if(!testing)Lyrics.Restore();
  settings=testing?new Options():Store.Read<Options>("settings.json",new Options());
  if(testing&&args.Contains("--minute"))settings.minutes=1;
  settings.Normalize();
  if(settings.minutes>0&&settings.next<=Store.Now&&settings.hold<=Store.Now)settings.Advance(DateTime.Now.Hour);
  ui=testing?new Dictionary<string,object>():Store.Read("layout.json",new Dictionary<string,object>());
  catalog=new Catalog();
  command=new Commands();InitExtras();command.Toggle=()=>{if(finished)Toggle();};
  foreach(string op in operations)ipc.Add(op,new EventWaitHandle(false,EventResetMode.AutoReset,Program.prefix+op));
  menu=new ContextMenuStrip();menu.Font=new Font("Microsoft YaHei UI",10);
  menu.Opening+=(s,e)=>{FillMenu();};FillMenu();
  tray=new NotifyIcon();tray.Text="雾湖桌面";tray.Icon=TrayIcon();tray.ContextMenuStrip=menu;
  tray.DoubleClick+=(s,e)=>Toggle();tray.Visible=!testing;
  audio.Publish=d=>{
   Broadcast("media",d);
   if(!testing&&audio.LocalPlayerId==0)lyrics.Reset();
   else if(!testing&&!native&&!exiting&&!sessionLocked&&!suspended&&!lyrics.Linked)lyrics.Update(audio.LocalPlayerId);
   RefreshLineTimer();
  };
  lyrics.Publish=line=>{
   foreach(var screen in screens)if(screen.ready&&!screen.resting&&screen.wantsLine)screen.Send("line",line);
  };
  lineTimer.Interval=170;
  lineTimer.Tick+=(s,e)=>{
   if(!finished||native||testing||exiting||building||sessionLocked||suspended||allCovered)return;
   if(!screens.Any(w=>w.wantsLine&&!w.resting)){RefreshLineTimer();return;}
   lyrics.Update(audio.LocalPlayerId);
   RefreshLineTimer();
  };
  barPulse.Interval=50;
  barPulse.Tick+=(s,e)=>{
   if(!finished||building||native||exiting)return;
   foreach(var win in screens)win.UpdateBar();
  };
  pulse.Interval=400;pulse.Tick+=(s,e)=>Tick();pulse.Start();
  SystemEvents.SessionEnding+=EndSession;
  SystemEvents.PowerModeChanged+=PowerChange;
  SystemEvents.SessionSwitch+=SessionChange;
 }
 void RefreshLineTimer(){
  if(exiting||testing)return;
  bool run=finished&&!native&&!allCovered&&!sessionLocked&&!suspended&&audio.LocalPlayerId!=0&&screens.Any(w=>w.shown&&w.wantsLine&&!w.resting);
  if(!run){if(lineTimer.Enabled)lineTimer.Stop();return;}
  int delay=lyrics.Linked?(audio.LocalPlaying?170:850):450;
  if(lineTimer.Interval!=delay)lineTimer.Interval=delay;
  if(!lineTimer.Enabled)lineTimer.Start();
 }
 void SessionChange(object sender,SessionSwitchEventArgs e){
  if(e.Reason==SessionSwitchReason.SessionLock||e.Reason==SessionSwitchReason.ConsoleDisconnect||e.Reason==SessionSwitchReason.RemoteDisconnect)sessionLocked=true;
  if(e.Reason==SessionSwitchReason.SessionUnlock||e.Reason==SessionSwitchReason.ConsoleConnect||e.Reason==SessionSwitchReason.RemoteConnect||e.Reason==SessionSwitchReason.SessionLogon)sessionLocked=false;
  checkEnergy=true;
 }
 void PowerChange(object sender,PowerModeChangedEventArgs e){
  if(e.Mode==PowerModes.Suspend)suspended=true;
  if(e.Mode==PowerModes.Resume){suspended=false;weather.next=0;checkAt=0;}
  checkEnergy=true;
 }
 void Energy(long now){
  if(!checkEnergy&&now<nextEnergy)return;
  checkEnergy=false;nextEnergy=now+1500;
  bool locked=sessionLocked||suspended;
  var covered=settings.saver&&!testing&&!locked&&!native?Native.Covered(screens.Select(w=>w.monitor.Bounds).ToArray()):new bool[screens.Count];
  bool old=allCovered;
  allCovered=locked||covered.All(b=>b);
  for(int i=0;i<screens.Count;i++){
   var win=screens[i];bool wake=win.resting&&!locked&&!covered[i];
   win.Rest(locked||covered[i]);
   if(wake&&win.wantsLine&&lyrics.Current!=null)win.Send("line",lyrics.Current);
  }
  if(locked)barPulse.Stop();
  else{
   if(old&&!allCovered){BindTaskbars();nextApps=0;checkAt=0;}
   int delay=allCovered?500:50;if(barPulse.Interval!=delay)barPulse.Interval=delay;
  }
  RefreshLineTimer();
 }
 void EndSession(object sender,SessionEndingEventArgs e){if(!testing)try{lyrics.Reset();Native.RestoreBar();}catch{}}
 static Icon TrayIcon(){
  try{var ic=Icon.ExtractAssociatedIcon(Application.ExecutablePath);if(ic!=null)return ic;}catch{}return SystemIcons.Application;
 }
 void Add(string name,Action act,bool on=false){
  var mi=new ToolStripMenuItem(name);mi.Checked=on;mi.Click+=(s,e)=>{try{act();}catch(Exception x){Store.Log("menu "+x.Message);}};menu.Items.Add(mi);
 }
 void FillMenu(){
  menu.Items.Clear();
  Add(native?"显示雾湖桌面":"切到原桌面"+(command.registered?"    Ctrl+Alt+F11":""),()=>Toggle());
  Add("上一组壁纸",()=>Step(-1));Add("下一组壁纸",()=>Step(1));
  var times=new ToolStripMenuItem("轮换间隔");foreach(int m in Options.Minutes){int v=m;var it=new ToolStripMenuItem(m==0?"暂停":m>=60?(m/60)+" 小时":m+" 分钟");it.Checked=m==settings.minutes;it.Click+=(s,e)=>{settings.minutes=v;settings.hold=0;settings.Schedule();SaveSettings();};times.DropDownItems.Add(it);}menu.Items.Add(times);
  menu.Items.Add(new ToolStripSeparator());
  Add("快捷搜索"+(command.quick?"    Ctrl+Alt+"+extras.hotkey:""),()=>Quick(null));
  Add("文件暂存区",()=>ShowShelf(null,null));
  Add("窗口工作区",()=>Workspace(null));
  Add("打开桌面文件夹",()=>Native.DesktopFolder());
  Add("打开 4K 壁纸文件夹",()=>Native.Explorer("\""+Store.FileIn("web","hd")+"\""));
  Add("登录时启动",()=>{Native.AutoStart=!Native.AutoStart;SaveSettings();},Native.AutoStart);
  if(!native)Add("修复底栏",RepairBar);
  Add("自动隐藏系统任务栏",()=>{settings.taskbar=!settings.taskbar;ApplyTaskbar();SaveSettings();},settings.taskbar);
  menu.Items.Add(new ToolStripSeparator());
  Add("恢复原桌面并关闭自启",()=>Close(true));
  Add("本次退出",()=>Close(false));
 }
 void ApplyTaskbar(){
  if(testing||exiting||!finished)return;
  try{Native.ApplyBar(!native&&settings.taskbar);}catch(Exception e){Store.Log("Bar "+e.Message);}
  BindTaskbars();
 }
 void BindTaskbars(bool reset=false){
  bool active=!testing&&finished&&!native&&!exiting;
  foreach(var win in screens)win.BindBar(active,reset);
  barPulse.Enabled=active&&!sessionLocked&&!suspended&&(Native.BarState()&1)!=0;
 }
 bool repairingBar;
 async void RepairBar(){
  if(repairingBar||testing||exiting||!finished||native||sessionLocked||suspended)return;
  repairingBar=true;
  try{
   // Only cycle auto-hide when this instance of MistLake manages it.
   string original=Store.FileIn("data","taskbar.original");
   bool managed=settings.taskbar&&File.Exists(original)&&File.ReadAllText(original).Trim()=="0";
   if(managed&&(Native.BarState()&1)!=0&&Native.AutoHide(false))await Task.Delay(320);
   if(exiting||native||!finished)return;
   if(settings.taskbar)Native.ApplyBar(true);
   BindTaskbars(true);
   Broadcast("notice",settings.taskbar&&(Native.BarState()&1)==0?"系统未开启自动隐藏，已为任务栏留出空间":"已重新连接底栏");
  }catch(Exception e){
   Store.Log("Taskbar refresh "+e.GetType().Name);
   if(!exiting){ApplyTaskbar();Broadcast("notice","请检查 Windows 任务栏设置");}
  }finally{repairingBar=false;}
 }
 static string Layout(){
  return String.Join(";",Screen.AllScreens.OrderBy(s=>s.DeviceName).Select(s=>s.DeviceName+":"+s.Bounds.ToString()+":"+s.Primary));
 }
 void Broadcast(string type,object data,Surface skip=null){foreach(var s in screens.ToArray())if(s!=skip&&s.ready)s.Send(type,data);}
 void SaveSettings(){
  lyrics.SetTint(Scenes.Accent(settings.current,settings.ambient));
  if(!testing)Store.Save("settings.json",settings);Broadcast("config",settings.Snapshot());
  if(tray!=null&&!exiting)tray.Text="雾湖桌面 · "+Options.Titles[settings.current]+(settings.minutes==0?" · 已暂停":"");
 }
 void Step(int n){settings.Step(n);SaveSettings();}
 void Toggle(){
  if(!finished||exiting)return;
  ClosePreview();native=!native;foreach(var s in screens)s.Visible(!native);
  checkEnergy=true;RefreshLineTimer();
  if(native)lyrics.Reset();
  ApplyTaskbar();Store.Log(native?"Original desktop shown":"MistLake resumed");
  if(native&&!testing){tray.ShowBalloonTip(2200,"已切到原桌面","双击水墨山形托盘图标"+(command.registered?"或按 Ctrl+Alt+F11":"")+"可切回雾湖桌面。",ToolTipIcon.Info);}
 }
 async void UpdateWeather(){
  var w=weather;bool success=await w.Refresh();if(w!=weather)return;
  if(!exiting&&settings.weather)Broadcast("weather",new{value=weather.cached,offline=!success});
 }
 object Details(Surface s){
  return new{role=s.role,device=s.device,tools=ToolState(),monitor=s.monitor.DeviceName,primary=s.monitor.Primary,settings=settings.Snapshot(),data=ui,index=catalog.Snapshot(),weather=settings.weather?weather.cached:null,media=audio.state,shortcut=command.registered,testing};
 }
 async void Receive(Surface s,Dictionary<string,object> msg){
  if(exiting||s.stopped)return;
  string op=Store.Field(msg,"op"),k=Store.Field(msg,"key"),arg=Store.Field(msg,"value");int n=Store.Number(msg,"value",-1);
  try{
   if(op=="init"){s.Send("boot",Details(s));return;}
   if(op=="ready"){s.ready=true;s.pulse=Store.Now;Store.Log("Ready "+s.role+" "+arg);return;}
   if(op=="error"){Store.Log("UI "+s.role+" "+arg.Substring(0,Math.Min(arg.Length,200)));return;}
   if(op=="pulse"){s.pulse=Store.Now;return;}
   if(op=="lineview"){
    s.wantsLine=String.Equals(arg,"true",StringComparison.OrdinalIgnoreCase);
    if(s.wantsLine&&s.ready&&!s.resting&&lyrics.Current!=null)s.Send("line",lyrics.Current);
    RefreshLineTimer();return;
   }
   if(!s.ready||!finished)return;
   if(!testing&&await Extra(s,op,k,arg,n,msg))return;
   if(op=="save"){
    if((!IsViewSetting(s,k)&&!new[]{"workspace","dock","tasks","timer","pos-main","pos-side","tab","visual","zen","sidepins","clock"}.Contains(k))||!msg.ContainsKey("value"))return;
    ui[k]=msg["value"];if(!testing)Store.Save("layout.json",ui);
    Broadcast("pref",new {key=k,value=ui[k]},s);return;
   }
   if(op=="wall"){
    if(k=="step")Step(n<0?-1:1);
    else if(k=="go"){settings.Go(n);SaveSettings();}
    else if(k=="minutes"&&Options.Minutes.Contains(n)){settings.minutes=n;settings.hold=0;settings.Schedule();SaveSettings();}
    else if(k=="group"&&new[]{"all","mist","light","fav"}.Contains(arg)){
     if(arg=="fav"&&settings.favorites.Count==0){s.Send("notice","先点心形标记收藏壁纸");return;}
     settings.group=arg;settings.Normalize();settings.Schedule();SaveSettings();
    }
    else if(k=="fav"&&Options.Index.Contains(n)){
     if(settings.favorites.Contains(n))settings.favorites.Remove(n);else settings.favorites.Add(n);
     settings.Normalize();SaveSettings();
    }
    return;
   }
   if(op=="setting"){
    bool yes=String.Equals(arg,"true",StringComparison.OrdinalIgnoreCase);
    if(k=="air")settings.air=yes;
    else if(k=="ambient")settings.ambient=yes;
    else if(k=="byTime")settings.byTime=yes;
    else if(k=="saver"){settings.saver=yes;checkEnergy=true;}
    else if(k=="motion")settings.transitions=yes;
    else if(k=="weather"){
     if(yes&&!LocalProfile.HasPlace){
      s.Send("notice","请在「桌面工具 → 天气与通勤」选择城市");s.Send("config",settings.Snapshot());return;
     }
     settings.weather=yes;weather.next=0;if(!yes)Broadcast("weather",new{value=(object)null,offline=false});}
    else if(k=="autorun"&&!testing)Native.AutoStart=yes;
    else if(k=="bar"&&!testing){settings.taskbar=yes;ApplyTaskbar();}
    SaveSettings();return;
   }
   if(op=="weather"){if(!LocalProfile.HasPlace)s.Send("notice","请在「桌面工具 → 天气与通勤」选择城市");else if(settings.weather)weather.next=0;return;}
   if(op=="sync"){catalog.Scan();Broadcast("catalog",catalog.Snapshot());return;}
   if(op=="native"){Toggle();return;}
   if(op=="repairbar"){RepairBar();return;}
   if(testing){s.Send("notice","测试模式");return;}
   if(op=="windows"){await s.windows.Open(s,catalog,k,arg);return;}
   if(op=="activateWindow"){await s.windows.Select(s,k,n);return;}
   if(op=="dismissWindows"){s.windows.Dismiss(k);return;}
   if(op=="open")catalog.Open(k,arg=="new");
   else if(op=="file")catalog.OpenFile(k,arg=="locate");
   else if(op=="folder"){
    if(k=="desk")Native.DesktopFolder();
    else if(k=="walls")Native.Explorer("\""+Store.FileIn("web","hd")+"\"");
    else if(k=="home")Native.Explorer("\""+Store.Home.TrimEnd('\\')+"\"");
   }
   else if(op=="media"){
    if(k=="lyrics"&&lyrics.Linked)lyrics.Reset();
    if(!await audio.Control(k,n))s.Send("notice",audio.LocalPlayerId>0?"网易云未响应，请检查「设置 → 快捷键 → 启用全局快捷键」":"当前播放器未响应，请检查播放状态");
   }
   else if(op=="finish"&&s.monitor.Primary)tray.ShowBalloonTip(5000,"雾湖桌面","专注计时已结束，休息一下吧。",ToolTipIcon.Info);
   else if(op=="exit")Close(false);
   else if(op=="restore")Close(true);
  }catch(Exception e){Store.Log("Action "+op+" "+e.GetType().Name);s.Send("notice","没有完成操作，请检查应用或文件是否仍然可用");}
 }
 void Clear(){
  queries.Clear();cities.Clear();ClosePreview();
  var old=screens.ToArray();screens.Clear();
  foreach(var win in old)win.Dispose();
 }
 async void Mount(IntPtr shell){
  if(building||exiting||shell==IntPtr.Zero)return;
  building=true;finished=false;barPulse.Stop();lineTimer.Stop();lyrics.Reset();started=Store.Now;Clear();
  try{
   if(env==null){
    var opt=new CoreWebView2EnvironmentOptions("--disable-features=msEdgeShoppingAssistant,msEdgeSidebarV2 --disable-background-networking --no-first-run --disk-cache-size=33554432");
    env=await CoreWebView2Environment.CreateAsync(null,Store.FileIn("data",testing?"TestProfile":"WebView"),opt);
   }
   if(exiting)return;
   signature=Layout();
   var list=Screen.AllScreens.OrderByDescending(x=>x.Primary).ThenBy(x=>x.DeviceName).ToArray();
   int i=0;
   foreach(var monitor in list){
    IntPtr parent=layered?Native.GetParent(shell):shell;
    var s=new Surface(monitor,++i,parent,extras.Role(monitor));s.Drop=ShowShelf;s.Recv=Receive;screens.Add(s);
    await s.Build(env,layered);
    if(exiting)return;
   }
   for(int tries=0;tries<160&&!exiting&&!screens.All(w=>w.ready);tries++){
    if(screens.Any(w=>w.fault))break;
    await Task.Delay(150);
   }
   if(exiting)return;
   if(screens.Count!=list.Length||!screens.All(w=>w.ready&&w.Alive))throw new InvalidOperationException("桌面组件加载超时");
   foreach(var w in screens)w.Visible(!native);
   await Task.Delay(280);
   if(exiting)return;
   if(!native&&screens.Any(s=>!s.Alive||!Native.IsWindowVisible(s.root.Handle)))throw new Exception("桌面接入失败");
   finished=true;retries=0;checkAt=0;nextApps=0;runningNames="~";
   if(first){
    if(!testing&&autoEnroll)Native.AutoStart=true;
    first=false;
   }
   ApplyTaskbar();SaveSettings();Broadcast("tools",ToolState());Broadcast("catalog",catalog.Snapshot());Broadcast("media",audio.state);
   checkEnergy=true;Energy(Store.Now);
   if(!native&&!testing&&!allCovered)PollMedia();
   if(settings.weather&&weather.cached!=null)Broadcast("weather",new {value=weather.cached,offline=false});
   Store.Log("Mounted "+signature+" at "+shell+" active="+settings.current+" test="+testing);
   await Task.Delay(500);
   if(!exiting)await Report(false);
  }catch(Exception ex){
   if(exiting)return;
   Store.Log("Desktop mount failed: "+ex.ToString());
   finished=false;Clear();env=null;retries++;moreThan=Store.Now+3500;
   if(!testing)Native.RestoreBar();
   if(retries>=4){if(!testing)tray.ShowBalloonTip(5000,"雾湖桌面","桌面没有载入，已回到原系统桌面。",ToolTipIcon.Warning);Close(false);}
  }finally{building=false;}
 }
 async Task Report(bool images){
  if(diagnosing||exiting)return;diagnosing=true;
  try{
   var rows=new List<object>();
   foreach(var s in screens.ToArray()){
    if(!s.Alive)continue;
    Native.Rect r;Native.GetWindowRect(s.root.Handle,out r);
    var js=await s.Data();
    if(images&&!lyrics.Live&&!lyrics.Linked)await s.Capture("live");
    rows.Add(new{role=s.role,bounds=new[]{r.l,r.t,r.r,r.b},parent=s.holder.ToInt64(),hwnd=s.root.Handle.ToInt64(),ownLayer=Native.AtFrontOfDesktop(s.root.Handle),visible=Native.IsWindowVisible(s.root.Handle),status=js.StartsWith("{")?Store.Json().DeserializeObject(js):js});
   }
   File.WriteAllText(Store.FileIn("work","qa","running.json"),Store.Str(new{time=DateTime.Now.ToString("s"),ready=finished,testing,layered,energy=new{allCovered,locked=sessionLocked,lineTimer=lineTimer.Enabled,interval=lineTimer.Interval,barTimer=barPulse.Enabled},native,shortcut=command.registered,autorun=Native.AutoStart,bar=Native.BarState(),config=settings.Snapshot(),weather=weather.cached!=null,runtime=env.BrowserVersionString,apps=catalog.links.Count,files=catalog.docs.Count,lyrics=new{live=lyrics.Live,linked=lyrics.Linked,changes=lyrics.Changes},rows}),Encoding.UTF8);
  }catch(Exception e){Store.Log("report "+e.GetType().Name);}finally{diagnosing=false;}
 }
 async void Inspect(bool images){await Report(images);}
 async void Cycle(){
  if(!testing||diagnosing||!finished)return;
  foreach(int id in settings.Available()){
   if(exiting)return;settings.Go(id);SaveSettings();await Task.Delay(3800);
   foreach(var s in screens.ToArray())if(!s.stopped){try{await s.Capture("wall"+id.ToString("00"));}catch{}}
  }
  if(!exiting){settings.Go(11);SaveSettings();Store.Log("Test cycle complete");}
 }
 void Exec(string op){
  if(op=="exit"||op=="restore"){Close(op=="restore");return;}
  if(op=="report"||op=="capture"){Inspect(op=="capture");return;}
  if(!finished)return;
  if(op=="show"){if(native)Toggle();}
  if(op=="rebuild"){signature="";checkAt=0;}
  if(op=="repairbar")RepairBar();
  if(op=="test-cycle"){Cycle();}
  if(op=="toggle")Toggle();
  if(op=="next"||op=="prev")Step(op=="next"?1:-1);
  if(op=="first"){settings.Go(11);SaveSettings();}
  if(op=="start"){if(native)Toggle();settings.Schedule();if(!testing)Native.AutoStart=true;SaveSettings();}
  if(op=="settings"||op=="launcher"||op=="library"){
   var target=screens.FirstOrDefault(w=>w.monitor.Primary);
   if(target!=null)target.Send("action",op);
  }
 }
 void Tick(){
  if(exiting)return;
  try{
   long now=Store.Now;
   foreach(var kv in ipc)if(kv.Value.WaitOne(0)){Exec(kv.Key);if(exiting)return;}
   if(building)return;
   if(!finished){if(now>moreThan){moreThan=now+2500;Mount(Native.IconParent());}return;}
   Energy(now);
   foreach(var screen in screens)screen.windows.Expire(now);
   if(sessionLocked||suspended)return;
   if(!testing)Reminders(now);
   if(settings.minutes>0&&now>=settings.next&&now>=settings.hold){settings.Advance(DateTime.Now.Hour);SaveSettings();Store.Log("Rotated -> "+settings.current);}
   if(settings.weather&&LocalProfile.HasPlace&&now>=weather.next&&!weather.busy){UpdateWeather();}
   if(!native&&!allCovered)PollMedia();
   if(now>=checkAt){
    checkAt=now+3400;
    var parent=Native.IconParent();
    if(parent==IntPtr.Zero&&!native&&!testing){Native.RestoreBar();signature="";return;}
    if(parent!=IntPtr.Zero&&(Layout()!=signature||screens.Any(s=>!s.Alive||s.holder!=(layered?Native.GetParent(parent):parent)))){
     Mount(parent);return;
    }
    if(!native)foreach(var win in screens)if(win.Alive&&!Native.AtFrontOfDesktop(win.root.Handle))win.Visible(true);
    if(!native)BindTaskbars();
   }
   if(catalog.dirty){catalog.Scan();Broadcast("catalog",catalog.Snapshot());}
   if(now>=nextApps&&!native&&!allCovered){
    nextApps=now+7500;var live=catalog.Apps().Keys.ToArray();
    string names=String.Join("|",live);
    if(names!=runningNames){runningNames=names;Broadcast("running",live);}
   }
  }catch(Exception e){Store.Log("tick "+e.GetType().Name);}
 }
 async void PollMedia(){await audio.Poll();}
 public void Close(bool restore){
  if(exiting)return;exiting=true;pulse.Stop();barPulse.Stop();barPulse.Dispose();SystemEvents.SessionEnding-=EndSession;SystemEvents.PowerModeChanged-=PowerChange;
  SystemEvents.SessionSwitch-=SessionChange;audio.Publish=null;
  lineTimer.Stop();lineTimer.Dispose();if(!testing)lyrics.Dispose();
  try{if(!testing){Native.RestoreBar();if(restore)Native.AutoStart=false;}}catch(Exception e){Store.Log("Restore "+e.Message);}
  try{tray.Visible=false;tray.Dispose();menu.Dispose();}catch{}
  try{CloseExtras();Clear();catalog.Dispose();command.Dispose();}catch{}
  foreach(var entry in ipc.Values)entry.Dispose();
  Store.Log("Exit restore="+restore);
  Application.ExitThread();
 }
}
internal static class Program {
 internal static readonly string prefix="Local\\MistLakeDesktop_"+Environment.UserName+"_";
 [STAThread] public static void Main(string[] args){
  Store.Prepare();
  bool created;
  using(var sm=new Mutex(true,prefix+"Desktop",out created)){
   string op=args.Length==0?"show":args[0].TrimStart('-');
   if(!created){
    if(op=="apply")op="start";
    if(op=="login")op="show";
    if(Controller.operations.Contains(op))try{using(var ev=EventWaitHandle.OpenExisting(prefix+op))ev.Set();}catch{}
    return;
   }
   try{
    if(op=="restore"||op=="exit"){
     Lyrics.Restore();Native.RestoreBar();if(op=="restore")Native.AutoStart=false;return;
    }
    if(args.Length>0&&!new[]{"apply","login","test","show","layer"}.Contains(op))return;
    Native.SetProcessDpiAwarenessContext(new IntPtr(-4));
    Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
    Application.ThreadException+=(s,e)=>Store.Log("UI failure "+e.Exception.ToString());
    Application.Run(new Controller(args));
   }catch(Exception ex){Store.Log("Fatal "+ex.ToString());}
   finally{if(!args.Contains("--test"))try{Lyrics.Restore();Native.RestoreBar();}catch{}sm.ReleaseMutex();}
  }
 }
}
}
