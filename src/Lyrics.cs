using System;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Linq;
namespace MistLake {
// Mirror only the local player's own synchronized line. No lyric lookup, files, history or audio.
internal sealed class Lyrics : IDisposable {
 [DllImport("user32.dll")]static extern bool PrintWindow(IntPtr window,IntPtr target,uint flags);
 internal static IntPtr Find(int pid){
  if(pid<=0)return IntPtr.Zero;
  IntPtr h=IntPtr.Zero;
  while((h=Native.FindWindowEx(IntPtr.Zero,h,"DesktopLyrics",null))!=IntPtr.Zero){
   int got;Native.GetWindowThreadProcessId(h,out got);
   if(got==pid&&Native.IsWindowVisible(h))return h;
  }
  return IntPtr.Zero;
 }
 internal static Bitmap Render(IntPtr h,int pid,uint flags=2){
  int got;Native.Rect r;
  if(h==IntPtr.Zero||pid<=0||!Native.GetWindowRect(h,out r))return null;
  Native.GetWindowThreadProcessId(h,out got);
  int width=r.r-r.l,height=r.b-r.t;
  if(got!=pid||width<32||width>4096||height<18||height>520||width<height)return null;
  var bmp=new Bitmap(width,height,PixelFormat.Format32bppArgb);
  try{
   using(var g=Graphics.FromImage(bmp)){
    g.Clear(Color.Transparent);
    var dc=g.GetHdc();bool ok;
    try{ok=PrintWindow(h,dc,flags);}finally{g.ReleaseHdc(dc);}
    if(!ok){bmp.Dispose();return null;}
   }
   return bmp;
  }catch{bmp.Dispose();return null;}
 }
 // The lyric window is a per-pixel layered surface. PW_RENDERFULLCONTENT gives
 // antialiased text on black. Map white and highlighted text to the two skin colors.
 internal static string Line(Bitmap image,ref int previous,out bool same,int accent=0xffd2a4){
  same=false;
  int w=image.Width,h=image.Height;
  if(w>2500||h>420)return null;
  var lockInfo=image.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  int stride=lockInfo.Stride;
  byte[] pixels=new byte[stride*h];
  try{Marshal.Copy(lockInfo.Scan0,pixels,0,pixels.Length);}finally{image.UnlockBits(lockInfo);}
  int x0=w,x1=-1,y0=h,y1=-1,count=0,hash=13;
  for(int y=0;y<h;y++){
   for(int x=0;x<w;x++){
    int i=y*stride+4*x;
    int level=Math.Max(pixels[i],Math.Max(pixels[i+1],pixels[i+2]));
    if(level<40)continue;
    x0=Math.Min(x,x0);x1=Math.Max(x,x1);y0=Math.Min(y,y0);y1=Math.Max(y,y1);count++;
    hash=unchecked(hash*31+pixels[i+2]+(pixels[i+1]<<8)+i);
   }
  }
  if(count<36||count>(w*h)*.58||y1<y0||x1<x0){previous=0;return null;}
  if(previous==hash){same=true;return null;}
  previous=hash;
  x0=Math.Max(0,x0-3);x1=Math.Min(w-1,x1+3);
  y0=Math.Max(0,y0-4);y1=Math.Min(h-1,y1+4);
  int width=x1-x0+1,height=y1-y0+1;
  var output=new byte[width*height*4];
  int ar=(accent>>16)&255,ag=(accent>>8)&255,ab=accent&255;
  for(int y=0;y<height;y++)for(int x=0;x<width;x++){
   int p=(y+y0)*stride+(x+x0)*4,d=(y*width+x)*4;
   int red=pixels[p+2],green=pixels[p+1],blue=pixels[p];
   int level=Math.Max(red,Math.Max(green,blue));
   if(level<12)continue;
   int warm=Math.Max(0,Math.Min(255,(red-green)*600/level));
   output[d]=(byte)(253+(ab-253)*warm/255);output[d+1]=(byte)(239+(ag-239)*warm/255);
   output[d+2]=(byte)(221+(ar-221)*warm/255);output[d+3]=(byte)(level*(216+39*warm/255)/255);
  }
  using(var png=new Bitmap(width,height,PixelFormat.Format32bppArgb)){
   var bits=png.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
   try{Marshal.Copy(output,0,bits.Scan0,output.Length);}finally{png.UnlockBits(bits);}
   using(var stream=new MemoryStream()){
    png.Save(stream,ImageFormat.Png);
    return "data:image/png;base64,"+Convert.ToBase64String(stream.GetBuffer(),0,(int)stream.Length);
   }
  }
 }
 public class Placement {
  public long window; public int pid; public long birth;
  public int x,y,hiddenX,hiddenY;
 }
 static string Marker{get{return Store.FileIn("data","lyric-placement.json");}}
 static bool SameSource(Placement saved){
  if(saved==null)return false;
  IntPtr h=new IntPtr(saved.window);int id;
  if(!Native.IsWindow(h))return false;
  Native.GetWindowThreadProcessId(h,out id);
  if(id!=saved.pid)return false;
  try{using(var p=Process.GetProcessById(id))return p.ProcessName.Equals("cloudmusic",StringComparison.OrdinalIgnoreCase)&&p.StartTime.Ticks==saved.birth;}catch{return false;}
 }
 static bool OnDisplay(Rectangle rect){
  return Screen.AllScreens.Any(s=>s.Bounds.IntersectsWith(rect));
 }
 internal static void Restore(){
  try{
   if(!File.Exists(Marker))return;
   var saved=Store.Json().Deserialize<Placement>(File.ReadAllText(Marker));
   if(SameSource(saved)){
    IntPtr h=new IntPtr(saved.window);Native.Rect r;
    if(Native.GetWindowRect(h,out r)&&((r.l==saved.hiddenX&&r.t==saved.hiddenY)||!OnDisplay(Rectangle.FromLTRB(r.l,r.t,r.r,r.b)))){
     if(!Native.SetWindowPos(h,IntPtr.Zero,saved.x,saved.y,0,0,0x0015))return;
    }
   }
   File.Delete(Marker);
  }catch{}
 }
 // Keep the original player's line alive, outside the two display rectangles.
 // Its original position is journalled before moving and restored on every exit.
 bool Park(IntPtr h,int pid){
  Native.Rect r;
  if(!Native.GetWindowRect(h,out r))return false;
  int width=r.r-r.l,height=r.b-r.t;
  var bounds=Screen.PrimaryScreen.Bounds;
  Point at=new Point(bounds.Left+Math.Max(0,(bounds.Width-width)/2),bounds.Bottom);
  if(OnDisplay(new Rectangle(at,new Size(width,height))))at=new Point(SystemInformation.VirtualScreen.Left-width-48,SystemInformation.VirtualScreen.Top+80);
  bool visible=OnDisplay(new Rectangle(r.l,r.t,width,height));
  var save=new Placement{window=h.ToInt64(),pid=pid,x=visible?r.l:bounds.Left+(bounds.Width-width)/2,y=visible?r.t:bounds.Top+150,hiddenX=at.X,hiddenY=at.Y};
  using(var p=Process.GetProcessById(pid))save.birth=p.StartTime.Ticks;
  File.WriteAllText(Marker,Store.Str(save),new UTF8Encoding(false));
  if(!Native.SetWindowPos(h,IntPtr.Zero,at.X,at.Y,0,0,0x0015))return false;
  Native.Rect target;
  if(!Native.GetWindowRect(h,out target))return false;
  if(at.X!=target.l||at.Y!=target.t){
   save.hiddenX=target.l;save.hiddenY=target.t;
   File.WriteAllText(Marker,Store.Str(save),new UTF8Encoding(false));
  }
  if(OnDisplay(Rectangle.FromLTRB(target.l,target.t,target.r,target.b)))return false;
  return true;
 }
 public Action<string> Publish;
 public int Changes{get;private set;}
 public bool Live{get{return frame!=null;}}
 public string Current{get{return frame;}}
 int tint=0xffd2a4;
 public void SetTint(string color){
  int next=Convert.ToInt32(color.TrimStart('#'),16);
  if(next==tint)return;
  tint=next;version++;lastHash=0;
 }
 public bool Linked{get{return parked;}}
 IntPtr current;
 int lastHash,version,missed;
 long retry;
 bool disposed,busy,parked;
 string frame;
 public void Reset(){
  if(current==IntPtr.Zero&&!parked&&frame==null)return;
  version++;current=IntPtr.Zero;lastHash=0;missed=0;retry=0;
  if(parked||File.Exists(Marker))Restore();
  parked=false;
  if(frame!=null){frame=null;if(Publish!=null)Publish(null);}
 }
 public async void Update(int owner){
  if(disposed||busy||Store.Now<retry)return;
  if(owner<=0){Reset();return;}
  IntPtr h=Find(owner);
  if(h==IntPtr.Zero){Reset();retry=Store.Now+700;return;}
  if(current!=h){Reset();current=h;}
  int generation=version,hash=lastHash,color=tint;bool same=false;
  busy=true;
  try{
   string result=await Task.Run(()=>{
    using(var bmp=Render(h,owner)){
     return bmp==null?null:Line(bmp,ref hash,out same,color);
    }
   });
   if(disposed||generation!=version||current!=h)return;
   if(same){missed=0;return;}
   lastHash=hash;
   if(result!=null){
    missed=0;
    if(!parked){
     parked=Park(h,owner);
     if(!parked){Restore();retry=Store.Now+3500;lastHash=0;return;}
    }
    frame=result;Changes++;if(Publish!=null)Publish(result);
   }else if(++missed>=4&&frame!=null){
    frame=null;lastHash=0;if(Publish!=null)Publish(null);
   }
  }catch(Exception ex){Reset();retry=Store.Now+4000;Store.Log("Line "+ex.GetType().Name);}
  finally{busy=false;}
 }
 public void Dispose(){disposed=true;Publish=null;Reset();Restore();}
}
}
