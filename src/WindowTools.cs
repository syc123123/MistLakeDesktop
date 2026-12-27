using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading.Tasks;
namespace MistLake {
internal partial class Controller {
 [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int cmd);
 static List<WindowPicker.Item> WindowsList(){return WindowPicker.Find(null,"",true);}
 static string ProcessName(WindowPicker.Item w){try{using(var p=Process.GetProcessById(w.Pid))return p.ProcessName;}catch{return "";}}
 internal sealed class Slot {
  public string program,device;
  public double x,y,w,h;
  public bool max;
  public Rectangle In(Rectangle area){
   int width=Math.Min(area.Width,Math.Max(160,(int)Math.Round(w*area.Width)));
   int height=Math.Min(area.Height,Math.Max(100,(int)Math.Round(h*area.Height)));
   return new Rectangle(area.Left+Math.Max(0,Math.Min(area.Width-width,(int)Math.Round(x*area.Width))),
    area.Top+Math.Max(0,Math.Min(area.Height-height,(int)Math.Round(y*area.Height))),width,height);
  }
  public static Slot Read(WindowPicker.Item item){
   if(!item.StillHere())return null;
   var screen=Screen.FromHandle(item.Window);var a=screen.WorkingArea;Native.Rect r;
   if(!Native.GetWindowRect(item.Window,out r))return null;
   bool max=IsZoomed(item.Window);
   if(Native.IsIconic(item.Window)||max){
    Placement old=new Placement{size=Marshal.SizeOf(typeof(Placement))};
    if(!GetWindowPlacement(item.Window,ref old))return null;
    r=old.normal;
    r.l+=a.Left-screen.Bounds.Left;r.r+=a.Left-screen.Bounds.Left;
    r.t+=a.Top-screen.Bounds.Top;r.b+=a.Top-screen.Bounds.Top;
    if((old.flags&2)!=0)max=true;
   }
   return new Slot{program=ProcessName(item),device=Displays.Id(screen),max=max,x=(r.l-a.X)/(double)a.Width,y=(r.t-a.Y)/(double)a.Height,w=(r.r-r.l)/(double)a.Width,h=(r.b-r.t)/(double)a.Height};
  }
 }
 [StructLayout(LayoutKind.Sequential)]struct Placement{public int size,flags,show;public Point min,max;public Native.Rect normal;}
 [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h,ref Placement placement);
 sealed class Change{
  public WindowPicker.Item item;public Slot original;public bool minimized;
 }
 readonly List<Change> history=new List<Change>();
 bool Move(WindowPicker.Item item,Slot slot,Screen target,bool remember){
  if(target==null||slot==null||!item.StillHere()||IsHungAppWindow(item.Window))return false;
  var original=Slot.Read(item);if(original==null)return false;
  bool minimized=Native.IsIconic(item.Window);
  if(minimized||IsZoomed(item.Window))ShowWindow(item.Window,9);
  var r=slot.In(target.WorkingArea);
  bool ok=Native.SetWindowPos(item.Window,IntPtr.Zero,r.X,r.Y,r.Width,r.Height,0x0014);
  if(ok&&remember)history.Add(new Change{item=item,original=original,minimized=minimized});
  if((ok&&slot.max)||(!ok&&original.max))ShowWindow(item.Window,3);
  if(!ok&&minimized)Native.ShowWindowAsync(item.Window,6);
  return ok;
 }
 void MoveHere(WindowPicker.Item item,Surface s){
  history.Clear();
  if(Move(item,Slot.Read(item),s.monitor,true)){
   s.windows.Cancel();s.Send("moved",true);Native.ShowApp(item.Window);
  }else s.Send("notice","此窗口无法移动");
 }
 void Undo(Surface s){
  int count=0;
  foreach(var entry in history){
   var dest=Screen.AllScreens.FirstOrDefault(a=>Displays.Id(a)==entry.original.device)??Screen.PrimaryScreen;
   if(Move(entry.item,entry.original,dest,false)){
    count++;if(entry.minimized)Native.ShowWindowAsync(entry.item.Window,6);
   }
  }
  history.Clear();
  string status=count>0?"已撤回 "+count+" 个窗口的位置":"暂无可撤回的窗口";
  if(s!=null)s.Send("notice",status);else tray.ShowBalloonTip(2000,"雾湖",status,ToolTipIcon.Info);
 }
 Form workView;
 void Workspace(Surface s){
  if(workView!=null&&!workView.IsDisposed){workView.Activate();return;}
  var where=s==null?Screen.FromPoint(Cursor.Position):s.monitor;
  var f=workView=ToolForm("窗口工作区",744,519,where);
  var names=new ComboBox{Bounds=new Rectangle(20,17,430,38),DropDownStyle=ComboBoxStyle.DropDown,MaxLength=32};
  var profiles=Store.Read("workspaces.json",new Dictionary<string,Slot[]>());
  names.Items.AddRange(profiles.Keys.Cast<object>().ToArray());names.Text=profiles.Keys.FirstOrDefault()??"我的工作区";
  var tip=LabelText("勾选要记住的窗口。只保存应用名、屏幕与位置，不保存标题。",20,68,700,35);
  var checks=new CheckedListBox{Bounds=new Rectangle(20,115,704,307),ForeColor=Color.White,BackColor=Ink,BorderStyle=BorderStyle.None,CheckOnClick=true,HorizontalScrollbar=true};
  var windows=WindowsList();
  foreach(var item in windows)checks.Items.Add(item.Screen+"　·　"+item.Caption);
  Action save=()=>{
   string name=names.Text.Trim();
   var entries=checks.CheckedIndices.Cast<int>().Select(i=>Slot.Read(windows[i])).Where(x=>x!=null&&x.program.Length>0).ToArray();
   if(entries.Length==0||name.Length<1||name.Length>32){tip.Text="输入工作区名称并勾选至少一个窗口";return;}
   if(profiles.ContainsKey(name)&&!Confirm("更新工作区","替换这个工作区已保存的位置？"))return;
   profiles[name]=entries;Store.Save("workspaces.json",profiles);
   if(!names.Items.Contains(name))names.Items.Add(name);tip.Text="已保存 "+entries.Length+" 个窗口位置";
  };
  Action restore=()=>{
   Slot[] profile;if(!profiles.TryGetValue(names.Text.Trim(),out profile)){tip.Text="请先选择已保存的工作区";return;}
   var active=WindowsList();var plan=new Dictionary<WindowPicker.Item,Slot>();var report=new List<string>();
   foreach(var slot in profile){
    var dest=Screen.AllScreens.FirstOrDefault(a=>Displays.Id(a)==slot.device);
    var choices=active.Where(w=>ProcessName(w)==slot.program).ToList();
    if(dest==null||choices.Count==0){report.Add(slot.program+"　·　"+(dest==null?"屏幕未连接":"应用没有可用窗口"));continue;}
    int pick=0;
    if(choices.Count>1)using(var chooser=ToolForm("为 "+slot.program+" 选择窗口",626,380,where)){
     var drop=Results(16,17,589,305);PaintRows(drop);foreach(var v in choices)drop.Items.Add(v.Caption);
     drop.SelectedIndex=0;chooser.Controls.Add(drop);
     chooser.Controls.Add(ToolButton("使用选中项",409,325,190,()=>chooser.DialogResult=DialogResult.OK));
     if(chooser.ShowDialog(f)!=DialogResult.OK)return;
     pick=drop.SelectedIndex;
    }
    var win=choices[pick];active.Remove(win);plan.Add(win,slot);
    var r=slot.In(dest.WorkingArea);
    report.Add(win.Caption.Substring(0,Math.Min(32,win.Caption.Length))+" → "+(dest.Primary?"主屏":"副屏")+" "+(slot.max?"最大化":r.Width+" × "+r.Height));
   }
   if(plan.Count==0){tip.Text="未找到对应窗口或显示器，请先打开相应应用";return;}
   if(!Confirm("恢复前预览 · 仅移动已有窗口",String.Join("\n",report.Take(14))+(report.Count>14?"\n共 "+report.Count+" 项":"")))return;
   history.Clear();int moved=0;
   foreach(var p in plan)if(Move(p.Key,p.Value,Screen.AllScreens.FirstOrDefault(a=>Displays.Id(a)==p.Value.device),true))moved++;
   tip.Text="已移动 "+moved+" 个窗口，跳过 "+(profile.Length-moved)+" 项。可撤回本次调整。";
  };
  f.Controls.AddRange(new Control[]{names,tip,checks,ToolButton("保存勾选",485,15,235,save),ToolButton("预览并恢复",20,447,160,restore),
   ToolButton("撤回移动",195,447,157,()=>{Undo(s);tip.Text="已处理撤回请求";}),
   ToolButton("移除方案",547,447,172,()=>{var key=names.Text;if(profiles.ContainsKey(key)&&Confirm("移除方案","只移除保存的工作区，保留窗口和文件。")){profiles.Remove(key);Store.Save("workspaces.json",profiles);names.Items.Remove(key);names.Text="";}})});
  f.Show();f.Activate();
 }
 [StructLayout(LayoutKind.Sequential)]struct ThumbProps{
  public uint flags;public Native.Rect dest,src;public byte opacity;public int visible,client;
 }
 [DllImport("dwmapi.dll")]static extern int DwmRegisterThumbnail(IntPtr dest,IntPtr src,out IntPtr id);
 [DllImport("dwmapi.dll")]static extern int DwmUnregisterThumbnail(IntPtr id);
 [DllImport("dwmapi.dll")]static extern int DwmQueryThumbnailSourceSize(IntPtr id,out Size size);
 [DllImport("dwmapi.dll")]static extern int DwmUpdateThumbnailProperties(IntPtr id,ref ThumbProps p);
 sealed class Peek : Form {protected override bool ShowWithoutActivation{get{return true;}}}
 Form peek,mini;
 void ClosePreview(){if(peek!=null){peek.Close();peek=null;}}
 void Preview(WindowPicker.Item row,Screen screen,bool keep){
  ClosePreview();if(keep&&mini!=null)mini.Close();
  var f=new Peek{TopMost=true,ShowInTaskbar=false,BackColor=Ink,StartPosition=FormStartPosition.Manual,
   FormBorderStyle=keep?FormBorderStyle.SizableToolWindow:FormBorderStyle.None,Text="雾湖　·　拖选区域放大，双击还原"};
  if(keep)mini=f;else peek=f;
  f.ClientSize=keep?new Size(470,274):new Size(320,193);
  var a=screen.WorkingArea;var m=Cursor.Position;
  f.Location=keep?new Point(a.Right-f.Width-30,a.Bottom-f.Height-134):new Point(m.X-a.Left>f.Width+185?m.X-f.Width-154:Math.Min(a.Right-f.Width-8,m.X+145),Math.Max(a.Top,Math.Min(m.Y-90,a.Bottom-f.Height-12)));
  IntPtr thumb;
  if(DwmRegisterThumbnail(f.Handle,row.Window,out thumb)!=0){f.Dispose();return;}
  var timer=new System.Windows.Forms.Timer{Interval=700};
  var crop=Rectangle.Empty;var area=Rectangle.Empty;var full=Rectangle.Empty;var start=Point.Empty;
  Action layout=()=>{
   Size sz;
   if(!row.StillHere()||DwmQueryThumbnailSourceSize(thumb,out sz)!=0||sz.Width<1||sz.Height<1){f.Close();return;}
   full=crop.IsEmpty?new Rectangle(Point.Empty,sz):Rectangle.Intersect(crop,new Rectangle(Point.Empty,sz));
   if(full.Width<1||full.Height<1){crop=Rectangle.Empty;return;}
   double zoom=Math.Min(f.ClientSize.Width/(double)full.Width,f.ClientSize.Height/(double)full.Height);
   int w=(int)(zoom*full.Width),h=(int)(zoom*full.Height);
   area=new Rectangle((f.ClientSize.Width-w)/2,(f.ClientSize.Height-h)/2,w,h);
   var p=new ThumbProps{flags=15,visible=1,opacity=255,dest=new Native.Rect{l=area.Left,t=area.Top,r=area.Right,b=area.Bottom},src=new Native.Rect{l=full.Left,t=full.Top,r=full.Right,b=full.Bottom}};
   if(DwmUpdateThumbnailProperties(thumb,ref p)!=0)f.Close();
  };
  f.MouseDown+=(o,e)=>start=e.Location;
  f.MouseUp+=(o,e)=>{
   if(!keep||!area.Contains(start)||!area.Contains(e.Location)||Math.Abs(start.X-e.X)<14||Math.Abs(start.Y-e.Y)<14)return;
   crop=new Rectangle(full.X+(Math.Min(start.X,e.X)-area.X)*full.Width/area.Width,full.Y+(Math.Min(start.Y,e.Y)-area.Y)*full.Height/area.Height,
     Math.Abs(e.X-start.X)*full.Width/area.Width,Math.Abs(e.Y-start.Y)*full.Height/area.Height);
   layout();
  };
  f.DoubleClick+=(o,e)=>{crop=Rectangle.Empty;layout();};
  f.Resize+=(o,e)=>layout();timer.Tick+=(o,e)=>layout();
  f.FormClosed+=(o,e)=>{timer.Dispose();DwmUnregisterThumbnail(thumb);if(peek==f)peek=null;if(mini==f)mini=null;};
  f.Show();timer.Start();layout();
 }
}
internal static class Displays {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Device {
  public int size;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string name;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string description;public int flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string id;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string key;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool EnumDisplayDevices(string name,int index,ref Device device,int flags);
 public static string Id(Screen s){
  Device d=new Device{size=Marshal.SizeOf(typeof(Device))};string key=s.DeviceName;
  if(EnumDisplayDevices(key,0,ref d,1)&&!String.IsNullOrEmpty(d.id))key=d.id;
  using(var hash=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(key)),0,8).Replace("-","");
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Monitor{
  public IntPtr handle;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string title;
 }
 [DllImport("user32.dll")]static extern IntPtr MonitorFromPoint(Point p,int flags);
 [DllImport("dxva2.dll")]static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m,out uint n);
 [DllImport("dxva2.dll")]static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m,uint count,[Out] Monitor[] monitors);
 [DllImport("dxva2.dll")]static extern bool DestroyPhysicalMonitors(uint n,Monitor[] monitors);
 [DllImport("dxva2.dll")]static extern bool GetMonitorBrightness(IntPtr h,out uint low,out uint now,out uint high);
 [DllImport("dxva2.dll")]static extern bool SetMonitorBrightness(IntPtr h,uint value);
 internal static async Task Adjust(Surface view){
  var id=view.device;var screen=view.monitor;
  view.Send("notice","正在检查本屏亮度控制…");
  int[] info=await Task.Run(()=>Brightness(screen,id,-1));
  if(view.stopped)return;
  if(info==null){view.Send("notice","本屏未提供亮度控制，请使用显示器按键");return;}
  using(var f=new Form{Text="当前屏幕亮度",StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(420,158),Font=new Font("Microsoft YaHei UI",11),MaximizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog}){
   var bar=new TrackBar{Minimum=info[0],Maximum=info[2],Value=info[1],Bounds=new Rectangle(15,40,390,45),TickStyle=TickStyle.None};
   var label=new Label{Bounds=new Rectangle(20,8,375,28),Text="屏幕 "+view.no+"　·　原亮度 "+info[1]};
   bar.ValueChanged+=(o,e)=>label.Text="屏幕 "+view.no+"　·　"+bar.Value+" / "+bar.Maximum;
   var cancel=new Button{DialogResult=DialogResult.Cancel,Text="取消",Bounds=new Rectangle(120,99,120,39)};
   f.CancelButton=cancel;f.Controls.AddRange(new Control[]{bar,label,cancel,new Button{DialogResult=DialogResult.OK,Text="应用到本屏",Bounds=new Rectangle(253,99,145,39)}});
   if(f.ShowDialog()!=DialogResult.OK||view.stopped||bar.Value==info[1])return;
   int value=bar.Value;
   var result=await Task.Run(()=>Brightness(screen,id,value));
   view.Send("notice",result==null?"显示器未接受调整":"已设置当前屏幕亮度");
  }
 }
 static int[] Brightness(Screen screen,string id,int value){
  try{
   var s=Screen.AllScreens.FirstOrDefault(q=>Id(q)==id&&q.Bounds==screen.Bounds);
   if(s==null)return null;
   IntPtr h=MonitorFromPoint(new Point(s.Bounds.Left+15,s.Bounds.Top+15),0);
   uint n;if(h==IntPtr.Zero||!GetNumberOfPhysicalMonitorsFromHMONITOR(h,out n)||n!=1)return null;
   var arr=new Monitor[n];if(!GetPhysicalMonitorsFromHMONITOR(h,n,arr))return null;
   try{
    uint min,cur,max;
    if(!GetMonitorBrightness(arr[0].handle,out min,out cur,out max)||max<=min||max>10000||cur<min||cur>max)return null;
    if(value>=0&&(value<min||value>max||!SetMonitorBrightness(arr[0].handle,(uint)value)))return null;
    return new[]{(int)min,(int)cur,(int)max};
   }finally{DestroyPhysicalMonitors(n,arr);}
  }catch{return null;}
 }
}
}
