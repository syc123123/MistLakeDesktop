using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Linq;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
namespace MistLake {
internal sealed class DesktopRoot : Panel {
 IntPtr target; bool layer;
 protected override CreateParams CreateParams{
  get{
   var p=base.CreateParams;
   if(target!=IntPtr.Zero){
    p.Parent=target;
    p.Style=unchecked((int)(0x40000000|0x02000000|0x04000000|0x10000000));
    p.ExStyle=layer?0x80000:0;
   }
   return p;
  }
 }
 public DesktopRoot(IntPtr parent,int w,int h,bool layered){
  target=parent;layer=layered;BackColor=Color.FromArgb(18,37,55);
  TabStop=false;Location=new Point(-22000,-22000);Size=new Size(w,h);AutoSize=false;
  CreateControl();
  if(Native.GetParent(Handle)!=target)Native.SetParent(Handle,target);
  if(Native.GetParent(Handle)!=target)throw new InvalidOperationException("未接入桌面视图");
  if(layer)Native.SetLayeredWindowAttributes(Handle,0,255,2);
 }
}
internal sealed class Surface : IDisposable {
 public Screen monitor;
 public string role,device;
 public Action<Surface,string[]> Drop;
 public int no;
 public bool ready,stopped,fault,shown,resting,wantsLine;
 public void Rest(bool value){
  if(resting==value||stopped||!ready)return;
  resting=value;if(value)windows.Cancel();Send("rest",value);
  if(!value){inset=-1;UpdateBar();}
 }
 public long pulse;
 public string uri;
 public IntPtr holder;
 IntPtr taskbar;
 int inset=-1;
 public void BindBar(bool follow,bool reset=false){
  var next=follow?Native.BottomTaskbar(monitor.Bounds):IntPtr.Zero;
  if(taskbar!=next||reset)inset=-1;
  taskbar=next;
  UpdateBar();
 }
 public void UpdateBar(){
  if(!ready||stopped||!shown||resting)return;
  int next=Native.TaskbarHeight(taskbar,monitor.Bounds,inset>0);
  if(inset==next)return;
  inset=next;
  Send("taskbar",new {height=inset});
 }
 public readonly WindowPicker windows=new WindowPicker();
 public DesktopRoot root;
 public WebView2 web;
 public Action<Surface,Dictionary<string,object>> Recv;
 public bool Alive{get{return !stopped&&!fault&&root!=null&&root.IsHandleCreated&&Native.IsWindow(root.Handle)&&Native.GetParent(root.Handle)==holder;}}
 public Surface(Screen screen,int number,IntPtr target,string layout=""){
  monitor=screen;no=number;holder=target;role=monitor.Bounds.Height>monitor.Bounds.Width?"side":"main";
  device=Displays.Id(screen);
  if(layout=="main"||layout=="side")role=layout;
  uri="https://mistlake.local/app.html?screen="+role+"&id="+number+"&v=121";
 }
 public async Task Build(CoreWebView2Environment env,bool layered){
  var bounds=monitor.Bounds;
  root=new DesktopRoot(holder,bounds.Width,bounds.Height,layered);
  web=new WebView2();web.Dock=DockStyle.Fill;web.BackColor=Color.FromArgb(19,40,63);web.DefaultBackgroundColor=Color.FromArgb(19,40,63);
  web.AllowExternalDrop=true;
  root.Controls.Add(web);web.CreateControl();
  await web.EnsureCoreWebView2Async(env);
  if(stopped)return;
  var c=web.CoreWebView2;var s=c.Settings;
  s.AreDefaultContextMenusEnabled=false;s.AreDevToolsEnabled=false;s.IsWebMessageEnabled=true;
  s.IsStatusBarEnabled=false;s.IsZoomControlEnabled=false;s.AreBrowserAcceleratorKeysEnabled=false;
  s.AreHostObjectsAllowed=false;s.IsGeneralAutofillEnabled=false;s.IsPasswordAutosaveEnabled=false;
  s.IsBuiltInErrorPageEnabled=false;s.IsSwipeNavigationEnabled=false;
  c.SetVirtualHostNameToFolderMapping("mistlake.local",Store.FileIn("web"),CoreWebView2HostResourceAccessKind.DenyCors);
  c.NavigationStarting+=(o,e)=>{if(e.Uri!=uri)e.Cancel=true;};
  c.NewWindowRequested+=(o,e)=>{e.Handled=true;};
  c.DownloadStarting+=(o,e)=>{e.Cancel=true;};
  c.PermissionRequested+=(o,e)=>{e.State=CoreWebView2PermissionState.Deny;};
  c.ProcessFailed+=(o,e)=>{if(stopped)return;Store.Log("WebView "+e.ProcessFailedKind);if(e.ProcessFailedKind==CoreWebView2ProcessFailedKind.BrowserProcessExited||e.ProcessFailedKind==CoreWebView2ProcessFailedKind.RenderProcessExited)fault=true;};
  c.NavigationCompleted+=(o,e)=>{if(!e.IsSuccess){Store.Log("navigation "+role+" "+e.WebErrorStatus);fault=true;}};
  c.WebMessageReceived+=(o,e)=>{
   if(stopped||e.Source!=uri||c.Source!=uri)return;
   try{
    string raw=e.WebMessageAsJson;
    if(raw.Length>310000)return;
    var payload=Store.Json().Deserialize<Dictionary<string,object>>(raw);
    if(payload!=null&&Store.Field(payload,"op")=="drop"){
     if(Drop!=null&&ready&&e.AdditionalObjects!=null)
      Drop(this,e.AdditionalObjects.OfType<CoreWebView2File>().Take(80).Select(f=>f.Path).ToArray());
     return;
    }
    if(payload!=null&&Recv!=null)Recv(this,payload);
   }catch(Exception ex){Store.Log("WebMessage "+ex.Message);}
  };
  c.Navigate(uri);
 }
 public void Send(string type,object data){
  if(stopped||web==null||web.IsDisposed||web.CoreWebView2==null)return;
  try{web.CoreWebView2.PostWebMessageAsJson(Store.Str(new{type,data}));}catch(Exception e){Store.Log("post "+e.GetType().Name);}
 }
 public void Visible(bool yes){
  if(!Alive)return;
  var r=monitor.Bounds;
  Point at=Native.LocalPoint(holder,r.Location);
  if(!Native.SetWindowPos(root.Handle,IntPtr.Zero,at.X,at.Y,r.Width,r.Height,(uint)(yes?0x0050:0x0090))){
   throw new Exception("desktop window placement "+Marshal.GetLastWin32Error());
  }
  shown=yes;if(!yes)windows.Cancel();
  inset=-1;
  if(yes){
   web.Invalidate();
   root.PerformLayout();
  }
  Send("visible",yes);
 }
 public async Task Capture(string tag){
  if(!Alive||!ready||windows.Pending)return;
  string path=Store.FileIn("work","qa",tag+"-"+role+"-"+no+".png");
  using(var f=File.Create(path))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
 }
 public async Task<string> Data(){
  if(!Alive||!ready)return "offline";
  return await web.CoreWebView2.ExecuteScriptAsync("window.deskReport ? window.deskReport() : null");
 }
 public void Dispose(){
  stopped=true;windows.Cancel();
  try{if(web!=null)web.Dispose();}catch{}
  try{if(root!=null&&!root.IsDisposed)root.Dispose();}catch{}
 }
}
}
