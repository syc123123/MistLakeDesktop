using System;
using System.Text;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MistLake {
internal static class Native {
 public delegate bool EnumFn(IntPtr h,IntPtr tag);
 [StructLayout(LayoutKind.Sequential)] public struct Rect { public int l,t,r,b; }
 [StructLayout(LayoutKind.Sequential)] public struct Bar {public int size;public IntPtr hwnd;public uint msg,edge;public Rect rect;public IntPtr parameter;}
 [DllImport("user32.dll")] public static extern IntPtr GetShellWindow();
 [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
 [DllImport("user32.dll")] public static extern bool EnumWindows(EnumFn fn,IntPtr l);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Rect r);
 [DllImport("user32.dll")] public static extern bool ScreenToClient(IntPtr h,ref Point p);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll",SetLastError=true)] public static extern bool SetWindowPos(IntPtr h,IntPtr z,int x,int y,int w,int height,uint flags);
 [DllImport("user32.dll",SetLastError=true)] public static extern IntPtr SetParent(IntPtr h, IntPtr parent);
 [DllImport("user32.dll",SetLastError=true)] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key,byte alpha,uint flags);
 [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h,int index,int value);
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
 [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint vk);
 [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h,uint type);
 [DllImport("user32.dll")] public static extern IntPtr ChildWindowFromPointEx(IntPtr h,Point p,uint flags);
 [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
 [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint id,ref Bar data);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int val,int bytes);
 [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int FrameBounds(IntPtr h,int attr,out Rect value,int bytes);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
 internal static bool Covers(Rectangle display,Rect r){
  const int edge=2;
  return display.Width>0&&display.Height>0&&r.l<=display.Left+edge&&r.t<=display.Top+edge&&r.r>=display.Right-edge&&r.b>=display.Bottom-edge;
 }
 // Inspect only the bounds and visibility of normal windows. There is no window capture here.
 internal static bool[] Covered(Rectangle[] bounds){
  var covered=new bool[bounds.Length];
  IntPtr shell=GetShellWindow();
  var kind=new StringBuilder(128);
  EnumWindows(delegate(IntPtr h,IntPtr unused){
   if(h==shell||!IsWindowVisible(h)||IsIconic(h)||(GetWindowLong(h,-20)&0x000000a0)!=0)return true;
   Rect r;
   if(!GetWindowRect(h,out r)||!bounds.Any(b=>Covers(b,r)))return true;
   int hidden;
   if(DwmGetWindowAttribute(h,14,out hidden,4)==0&&hidden!=0)return true;
   kind.Clear();GetClassName(h,kind,kind.Capacity);
   switch(kind.ToString()){
    case "WorkerW":case "Progman":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":return true;
   }
   Rect real;
   if(FrameBounds(h,9,out real,16)==0&&real.r>real.l&&real.b>real.t)r=real;
   for(int i=0;i<bounds.Length;i++)if(!covered[i]&&Covers(bounds[i],r))covered[i]=true;
   return Array.IndexOf(covered,false)>=0;
  },IntPtr.Zero);
  return covered;
 }
 public static IntPtr IconParent(){
  IntPtr view=FindWindowEx(GetShellWindow(),IntPtr.Zero,"SHELLDLL_DefView",null);
  if(view!=IntPtr.Zero)return view;
  EnumWindows(delegate(IntPtr w,IntPtr unused){
   IntPtr candidate=FindWindowEx(w,IntPtr.Zero,"SHELLDLL_DefView",null);
   if(candidate!=IntPtr.Zero&&FindWindowEx(candidate,IntPtr.Zero,"SysListView32",null)!=IntPtr.Zero){
    int p,q;GetWindowThreadProcessId(GetShellWindow(),out p);GetWindowThreadProcessId(candidate,out q);
    if(p==q){view=candidate;return false;}
   } return true;
  },IntPtr.Zero);return view;
 }
 public static Point LocalPoint(IntPtr h,Point p){ScreenToClient(h,ref p);return p;}
 public static int BarState(){
  Bar d=new Bar();d.size=Marshal.SizeOf(typeof(Bar));return unchecked((int)SHAppBarMessage(4,ref d).ToInt64());
 }
 public static bool AutoHide(bool yes){
  int now=BarState();
  if(((now&1)!=0)==yes)return true;
  Bar d=new Bar();d.size=Marshal.SizeOf(typeof(Bar));d.parameter=new IntPtr(yes?now|1:now&~1);
  SHAppBarMessage(10,ref d);return (BarState()&1)==(yes?1:0);
 }
 // ABM_GETAUTOHIDEBAREX resolves each monitor's bottom edge separately.
 public static IntPtr BottomTaskbar(Rectangle area){
  Bar d=new Bar();d.size=Marshal.SizeOf(typeof(Bar));d.edge=3;
  d.rect=new Rect{l=area.Left,t=area.Top,r=area.Right,b=area.Bottom};
  IntPtr h=SHAppBarMessage(11,ref d);
  if(h!=IntPtr.Zero&&IsWindow(h)){
   var name=new StringBuilder(64);GetClassName(h,name,name.Capacity);
   Rect r;
   if((name.ToString()=="Shell_TrayWnd"||name.ToString()=="Shell_SecondaryTrayWnd")&&GetWindowRect(h,out r)&&MatchesBottom(area,r))return h;
  }
  foreach(string cls in new[]{"Shell_TrayWnd","Shell_SecondaryTrayWnd"}){
   IntPtr item=IntPtr.Zero;
   while((item=FindWindowEx(IntPtr.Zero,item,cls,null))!=IntPtr.Zero){
    Rect r;if(GetWindowRect(item,out r)&&MatchesBottom(area,r))return item;
   }
  }
  return IntPtr.Zero;
 }
 // The tray can be entirely below the edge or expose a thin activation strip.
 internal static bool MatchesBottom(Rectangle area,Rect r){
  if(area.Width<=0||area.Height<=0||r.b<area.Bottom-1||r.t<=area.Top||r.t>area.Bottom+8||r.b<=r.t)return false;
  int span=Math.Min(r.r,area.Right)-Math.Max(r.l,area.Left);
  return span>=area.Width/2&&r.b-r.t<=area.Height/3;
 }
 internal static int BottomInset(Rectangle area,Rect r,bool raised){
  if(!MatchesBottom(area,r))return 0;
  int height=r.b-r.t;
  int strip=Math.Max(3,Math.Min(8,height/12));
  // Reserve the full height once, even when the tray is still animating.
  return area.Bottom-r.t>strip+(raised?0:2)?height:0;
 }
 public static int TaskbarHeight(IntPtr h,Rectangle area,bool raised){
  Rect r;
  if(h==IntPtr.Zero||!IsWindowVisible(h)||!GetWindowRect(h,out r))return 0;
  return BottomInset(area,r,raised);
 }
 public static bool AtFrontOfDesktop(IntPtr h){
  IntPtr parent=GetParent(h);if(parent==IntPtr.Zero)return false;
  Rect r;GetWindowRect(h,out r);
  var pt=LocalPoint(parent,new Point((r.l+r.r)/2,(r.t+r.b)/2));
  return ChildWindowFromPointEx(parent,pt,1|2|4)==h;
 }
 public static IDictionary<string,IntPtr> ActiveApps(){
  var apps=new Dictionary<string,IntPtr>(StringComparer.OrdinalIgnoreCase);
  var seen=new HashSet<int>();
  EnumWindows(delegate(IntPtr h,IntPtr tag){
   try{
    if(!IsWindowVisible(h)||(GetWindowLong(h,-20)&128)!=0||GetWindow(h,4)!=IntPtr.Zero)return true;
    int p;GetWindowThreadProcessId(h,out p);if(p<=0||seen.Contains(p))return true;
    int hidden;if(DwmGetWindowAttribute(h,14,out hidden,4)==0&&hidden!=0)return true;
    Rect frame;if(!IsIconic(h)&&GetWindowRect(h,out frame)&&(frame.r-frame.l<16||frame.b-frame.t<16))return true;
    using(var app=Process.GetProcessById(p)){string n=app.ProcessName;if(!apps.ContainsKey(n))apps[n]=h;}
    seen.Add(p);
   }catch{}return true;
  },IntPtr.Zero);
  return apps;
 }
 public static bool ShowApp(IntPtr h){
  if(!IsWindow(h))return false;
  if(IsIconic(h))ShowWindowAsync(h,9);
  return SetForegroundWindow(h);
 }
 public static void Start(string file,string args=null){
  ProcessStartInfo si=new ProcessStartInfo(file,args??"");si.UseShellExecute=true;
  if(Path.IsPathRooted(file)&&File.Exists(file))si.WorkingDirectory=Path.GetDirectoryName(file);
  using(var p=Process.Start(si)){}
 }
 public static void DesktopFolder(){Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"shell:desktop");}
 public static void Explorer(string path){Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),path);}
 const string Run="Software\\Microsoft\\Windows\\CurrentVersion\\Run";
 const string Entry="MistLakeDesktop";
 static string Command {get{return "\""+Application.ExecutablePath+"\" --login";}}
 public static bool AutoStart {
  get{using(var k=Registry.CurrentUser.OpenSubKey(Run))return k!=null&&String.Equals(Convert.ToString(k.GetValue(Entry)),Command,StringComparison.OrdinalIgnoreCase);}
  set{
   using(var k=Registry.CurrentUser.CreateSubKey(Run)){
    string old=Convert.ToString(k.GetValue(Entry));
    if(!String.IsNullOrEmpty(old)&&!String.Equals(old,Command,StringComparison.OrdinalIgnoreCase))throw new Exception("名称已被其他程序占用");
    if(value)k.SetValue(Entry,Command,RegistryValueKind.String);else k.DeleteValue(Entry,false);
   }
  }
 }
 public static void RestoreBar(){
  string path=Store.FileIn("data","taskbar.original");
  if(!File.Exists(path))return;
  var text=File.ReadAllText(path).Trim();if(text!="0"&&text!="1")return;
  if(AutoHide(text=="1"))File.Delete(path);
 }
 public static void ApplyBar(bool auto){
  if(!auto){RestoreBar();return;}
  var path=Store.FileIn("data","taskbar.original");
  if((BarState()&1)!=0)return;
  if(!File.Exists(path))File.WriteAllText(path,"0");
  if(!AutoHide(true))Store.Log("Windows did not accept auto-hide, native taskbar is available.");
 }
}
internal sealed class Commands : NativeWindow, IDisposable {
 public bool registered,quick;public Action Toggle,Search;
 public bool Bind(int key){
  if(quick)Native.UnregisterHotKey(Handle,19);
  quick=key>=65&&key<=90&&Native.RegisterHotKey(Handle,19,0x4003,(uint)key);
  return quick;
 }
 public Commands(){
  var cp=new CreateParams();cp.Caption="MistLakeDesktop.Controller";cp.ExStyle=0x80;cp.Style=0;
  CreateHandle(cp);
  registered=Native.RegisterHotKey(Handle,18,0x4003,0x7A);
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x0312&&m.WParam.ToInt32()==19){if(Search!=null)Search();return;}
  if(m.Msg==0x0312&&m.WParam.ToInt32()==18){if(Toggle!=null)Toggle();return;}
  base.WndProc(ref m);
 }
 public void Dispose(){Bind(0);if(registered)Native.UnregisterHotKey(Handle,18);DestroyHandle();}
}
}
