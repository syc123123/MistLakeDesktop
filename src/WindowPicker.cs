using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MistLake {
internal sealed class WindowPicker {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder cls,int count);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder s,int size);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attr,out int value,int size);
 [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ShellLink {
  [PreserveSig]int GetPath([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int length,IntPtr info,uint flags);
 }
 // Read the local shortcut's target name only. Do not resolve or execute shortcut arguments.
 internal static string Target(string shortcut){
  object o=null;
  try{
   if(String.IsNullOrWhiteSpace(shortcut)||!shortcut.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))return null;
   o=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
   ((IPersistFile)o).Load(shortcut,0);
   var path=new StringBuilder(2048);
   if(((ShellLink)o).GetPath(path,path.Capacity,IntPtr.Zero,4)!=0)return null;
   string exe=path.ToString();
   return exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?Path.GetFileNameWithoutExtension(exe):null;
  }catch{return null;}finally{if(o!=null&&Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
 }
 internal static string Title(string value,string blank){
  if(String.IsNullOrWhiteSpace(value))return blank;
  var text=new StringBuilder();
  foreach(char ch in value){
   if(text.Length>=240)break;
   if(Char.IsControl(ch)||ch=='\u202e'||ch=='\u202d')text.Append(' ');else text.Append(ch);
  }
  if(text.Length>0&&Char.IsHighSurrogate(text[text.Length-1]))text.Length--;
  string result=text.ToString().Trim();
  return result.Length==0?blank:result;
 }
 internal sealed class Item {
  internal IntPtr Window;
  internal int Pid,Group;
  internal bool Primary,Minimized;
  internal string Caption,Screen;
  internal BrowserTab Tab;
  internal Item WithTab(BrowserTab tab){
   var copy=(Item)MemberwiseClone();copy.Tab=tab;copy.Caption=tab.Caption;return copy;
  }
  internal bool StillHere(){
   int actual;
   return Native.IsWindow(Window)&&Native.IsWindowVisible(Window)&&Native.GetWindowThreadProcessId(Window,out actual)!=0&&actual==Pid;
  }
  internal object Row(int i,Screen screen){
   return new{slot=i,local=System.Windows.Forms.Screen.FromHandle(Window).DeviceName==screen.DeviceName,group=Group,title=Caption,screen=Screen,minimized=Minimized,tab=Tab!=null,selected=Tab!=null&&Tab.Selected};
  }
 }
 static bool IsBrowser(string target){
  return new[]{"chrome","msedge","brave","vivaldi","chromium"}.Contains(target,StringComparer.OrdinalIgnoreCase);
 }
 static bool Allowed(string target){
  return !String.IsNullOrWhiteSpace(target)&&!new[]{"rundll32","cmd","msiexec","powershell","pwsh","wscript","conhost","python","pythonw","java","javaw","msedge_proxy","Update"}.Contains(target,StringComparer.OrdinalIgnoreCase);
 }
 internal static List<Item> Find(string target,string app,bool all=false){
  var matches=new List<Item>();
  if(!all&&!Allowed(target))return matches;
  bool folders=String.Equals(target,"explorer",StringComparison.OrdinalIgnoreCase);
  if(folders&&app!="文件资源管理器")return matches;
  var owners=new HashSet<int>();int self=Process.GetCurrentProcess().Id;
  if(!all){
  try{
   foreach(var process in Process.GetProcessesByName(target))using(process)owners.Add(process.Id);
  }catch{return matches;}
  if(owners.Count==0)return matches;}
  Native.EnumWindows(delegate(IntPtr h,IntPtr unused){
   try{
    if(!Native.IsWindowVisible(h)||Native.GetWindow(h,4)!=IntPtr.Zero||(Native.GetWindowLong(h,-20)&0x80)!=0)return true;
    int pid;Native.GetWindowThreadProcessId(h,out pid);if(pid<=0)return true;
    if(all?pid==self:!owners.Contains(pid))return true;
    int cloaked;
    if(DwmGetWindowAttribute(h,14,out cloaked,4)==0&&cloaked!=0)return true;
    bool minimized=Native.IsIconic(h);
    Native.Rect bounds;
    if(!minimized&&Native.GetWindowRect(h,out bounds)&&(bounds.r-bounds.l<40||bounds.b-bounds.t<28))return true;
    var cls=new StringBuilder(128);GetClassName(h,cls,cls.Capacity);
    if(all&&new[]{"Progman","WorkerW","Shell_TrayWnd","Shell_SecondaryTrayWnd","Windows.UI.Core.CoreWindow"}.Contains(cls.ToString()))return true;
    if(folders&&cls.ToString()!="CabinetWClass"&&cls.ToString()!="ExploreWClass")return true;
    if(IsBrowser(target)&&!cls.ToString().StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal))return true;
    var title=new StringBuilder(600);
    if(GetWindowText(h,title,title.Capacity)==0||String.IsNullOrWhiteSpace(title.ToString()))return true;
    var display=Screen.FromHandle(h);
    string label=display.Primary?"主屏":Screen.AllScreens.Length<=2?"副屏":"屏幕 "+(Array.IndexOf(Screen.AllScreens,display)+1);
    matches.Add(new Item{Window=h,Pid=pid,Caption=Title(title.ToString(),app),Group=matches.Count+1,Minimized=minimized,Primary=display.Primary,Screen=label});
   }catch{}
   return matches.Count<100;
  },IntPtr.Zero);
  return matches;
 }
 static async Task<List<Item>> Expand(Item item){
  var tabs=await BrowserTab.Get(item.Window,item.Pid);
  if(tabs!=null&&tabs.Count>0)return tabs.Select(t=>item.WithTab(t)).ToList();
  return new List<Item>{item};
 }
 internal static async Task<List<Item>> Options(string target,List<Item> windows){
  if(!IsBrowser(target)||windows.Count==0)return windows;
  var pages=await Task.WhenAll(windows.Select(Expand));
  return pages.SelectMany(group=>group).ToList();
 }
 internal static async Task Activate(Surface view,Item item,bool chooseTab){
  if(!item.StillHere()){view.Send("notice","窗口已关闭，请重新选择");return;}
  if(chooseTab&&item.Tab!=null){
   var live=Task.Run(()=>item.Tab.StillInStrip());
   if(await Task.WhenAny(live,Task.Delay(1000))!=live||!await live||!item.StillHere()){
    view.Send("notice","标签页已变化，请重新选择");return;
   }
  }
  bool ok=Native.ShowApp(item.Window);
  if(chooseTab&&item.Tab!=null){
   var select=Task.Run(()=>item.StillHere()&&item.Tab.Activate());
   bool changed=await Task.WhenAny(select,Task.Delay(1400))==select&&await select;
   if(!changed){view.Send("notice","标签页已变化，请重新选择");return;}
  }
  if(!ok&&Native.GetForegroundWindow()!=item.Window){
   await Task.Delay(90);
   if(item.StillHere()&&!Native.ShowApp(item.Window)&&Native.GetForegroundWindow()!=item.Window)
    view.Send("notice","请从任务栏切换到该窗口");
  }
 }
 string token;
 long expires;
 List<Item> rows;
 public bool Pending{get{return token!=null;}}
 internal Item Lookup(string id,int slot){
  return token==id&&rows!=null&&slot>=0&&slot<rows.Count&&Store.Now<expires?rows[slot]:null;
 }
 public void Cancel(){token=null;rows=null;expires=0;}
 public void Dismiss(string id){if(token==id)Cancel();}
 public void Expire(long now){if(Pending&&now>=expires)Cancel();}
 public async Task Open(Surface view,Catalog catalog,string app,string id){
  Cancel();
  int request;
  if(!int.TryParse(id,out request)||request<1)return;
  token=id;expires=Store.Now+125000;
  try{
   string name=catalog.ProcessFor(app);
   var windows=Find(name,app);
   var candidates=await Options(name,windows);
   if(view.stopped||token!=id||!view.shown)return;
   candidates.RemoveAll(row=>!row.StillHere());
   if(candidates.Count>1||(candidates.Count==1&&System.Windows.Forms.Screen.FromHandle(candidates[0].Window).DeviceName!=view.monitor.DeviceName)){
    rows=candidates;
    view.Send("windows",new{request,app,rows=rows.Select((r,i)=>r.Row(i,view.monitor)).ToArray()});
    return;
   }
   if(candidates.Count==1)await Activate(view,candidates[0],false);
   else if(windows.Count==0)catalog.Open(app,false);
   else view.Send("notice","窗口已关闭，请重新打开");
  }finally{
   if(token==id&&rows==null){Cancel();view.Send("windows",new{request,app,rows=new object[0]});}
  }
 }
 public async Task Select(Surface view,string id,int slot){
  if(token!=id||rows==null||Store.Now>=expires||slot<0||slot>=rows.Count){
   view.Send("notice","列表已更新，请再点一次应用图标");return;
  }
  var target=rows[slot];Cancel();
  await Activate(view,target,true);
 }
}
}
