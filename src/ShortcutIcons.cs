using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
namespace MistLake {
[ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IIconFactory {
 [PreserveSig] int GetImage(Size size, int flags, out IntPtr image);
}
// Read shortcut icons in memory, never embed a specific desktop in the UI source.
internal sealed class ShortcutIcons {
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid iid, [MarshalAs(UnmanagedType.Interface)]out IIconFactory item);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
 static string Icon(IIconFactory f,int pixels) {
  IntPtr h=IntPtr.Zero;
  if(f==null || f.GetImage(new Size(pixels,pixels),4,out h)!=0 || h==IntPtr.Zero)return "";
  try {
   using (Bitmap bm=Bitmap.FromHbitmap(h)) {
    Rectangle rect = new Rectangle(0,0,bm.Width,bm.Height);
    BitmapData data=bm.LockBits(rect, ImageLockMode.ReadOnly, bm.PixelFormat);
    try {
     using(Bitmap argb=new Bitmap(bm.Width,bm.Height,data.Stride, PixelFormat.Format32bppPArgb,data.Scan0))
     using(MemoryStream m=new MemoryStream()) {
      argb.Save(m,ImageFormat.Png);
      return Convert.ToBase64String(m.ToArray());
     }
    }finally{bm.UnlockBits(data);}
   }
  }finally{DeleteObject(h);}
 }
 static string GetExtra(string path) {
  Guid iid=typeof(IIconFactory).GUID; IIconFactory f;
  if(SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out f)==0){
   try{return Icon(f,96);}finally{if(f!=null&&Marshal.IsComObject(f))Marshal.ReleaseComObject(f);}
  }
  return "";
 }

 readonly Dictionary<string,string> cache=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 void Add(Dictionary<string,string> output,string name,string path,ref int left){
  if(left<1024||String.IsNullOrEmpty(path))return;
  try{
   string encoded;
   if(!cache.TryGetValue(path,out encoded)){
    string text=GetExtra(path);
    if(String.IsNullOrEmpty(text)||text.Length>160000)return;
    encoded="data:image/png;base64,"+text;
    if(cache.Count>300)cache.Clear();
    cache[path]=encoded;
   }
   if(encoded.Length<=left){output[name]=encoded;left-=encoded.Length;}
  }catch{ /* Missing or stale links get a text icon. */ }
 }
 public Dictionary<string,string> Get(Dictionary<string,string> links){
  var output=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  int left=2500000;
  Add(output,"文件资源管理器",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),ref left);
  Add(output,"回收站","::{645FF040-5081-101B-9F08-00AA002F954E}",ref left);
  Add(output,"此电脑","::{20D04FE0-3AEA-1069-A2D8-08002B30309D}",ref left);
  Add(output,"桌面文件",Environment.GetFolderPath(Environment.SpecialFolder.Windows),ref left);
  foreach(var pair in links)if(!output.ContainsKey(pair.Key))Add(output,pair.Key,pair.Value,ref left);
  return output;
 }
}
}
