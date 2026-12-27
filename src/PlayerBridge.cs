using System;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Collections.Generic;
namespace MistLake {
// Windows playback metadata only. No audio samples are requested or captured.
internal static class OutputSessions {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Devices{}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IEnumerator {
  [PreserveSig] int EnumAudioEndpoints(int flow,uint flags,out ICollection endpoints);
 }
 [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ICollection {
  [PreserveSig] int GetCount(out uint count);
  [PreserveSig] int Item(uint index,out IDevice device);
 }
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IDevice {
  [PreserveSig] int Activate(ref Guid id,uint context,IntPtr args,out IManager manager);
 }
 [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IManager {
  [PreserveSig] int GetAudioSessionControl(ref Guid session,uint flags,out IntPtr result);
  [PreserveSig] int GetSimpleAudioVolume(ref Guid session,uint flags,out IntPtr result);
  [PreserveSig] int GetSessionEnumerator(out ISessions sessions);
 }
 [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ISessions {
  [PreserveSig] int GetCount(out int count);
  [PreserveSig] int GetSession(int index,out IControl control);
 }
 [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ILevel {
  [PreserveSig] int GetPeakValue(out float value);
 }
 [ComImport,Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IControl {
  [PreserveSig] int GetState(out int value);
 }
 [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IControl2 {
  [PreserveSig] int GetState(out int value);
  [PreserveSig] int GetDisplayName(out IntPtr value);
  [PreserveSig] int SetDisplayName(IntPtr value,ref Guid context);
  [PreserveSig] int GetIconPath(out IntPtr value);
  [PreserveSig] int SetIconPath(IntPtr value,ref Guid context);
  [PreserveSig] int GetGroupingParam(out Guid value);
  [PreserveSig] int SetGroupingParam(ref Guid value,ref Guid context);
  [PreserveSig] int RegisterAudioSessionNotification(IntPtr listener);
  [PreserveSig] int UnregisterAudioSessionNotification(IntPtr listener);
  [PreserveSig] int GetSessionIdentifier(out IntPtr value);
  [PreserveSig] int GetSessionInstanceIdentifier(out IntPtr value);
  [PreserveSig] int GetProcessId(out uint pid);
 }
 static void Release(object o){if(o!=null&&Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
 // Some clients keep their output session open during pause. Check only the
 // player-specific Windows level meter. No waveform, audio buffer or recording.
 public static int Playback(string player){bool quiet;return Playback(player,out quiet);}
 [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ISimpleVolume {
  [PreserveSig] int SetMasterVolume(float value,ref Guid context);
  [PreserveSig] int GetMasterVolume(out float value);
 }
 public static int Volume(string player,int step){bool quiet;return Inspect(player,out quiet,step);}
 public static int Playback(string player,out bool quiet){return Inspect(player,out quiet,0);}
 static int Inspect(string player,out bool quiet,int step){
  quiet=false;
  IEnumerator enumerator=null;ICollection ends=null;
  try{
   var pids=new HashSet<uint>();
   foreach(var p in Process.GetProcessesByName(player))using(p){pids.Add((uint)p.Id);}
   if(pids.Count==0)return step==0?0:-1;
   enumerator=(IEnumerator)new Devices();
   if(enumerator.EnumAudioEndpoints(0,1,out ends)<0||ends==null)return -1;
   uint count;if(ends.GetCount(out count)<0)return -1;
   bool checkedDevice=false;
   for(uint n=0;n<count;n++){
    IDevice device=null;IManager mgr=null;ISessions sessions=null;
    try{
     Guid id=typeof(IManager).GUID;
     int size;
     if(ends.Item(n,out device)<0||device.Activate(ref id,23,IntPtr.Zero,out mgr)<0||mgr.GetSessionEnumerator(out sessions)<0||sessions.GetCount(out size)<0)continue;
     checkedDevice=true;
     for(int i=0;i<size;i++){
      IControl control=null;
      try{
       if(sessions.GetSession(i,out control)<0||control==null)continue;
       var more=control as IControl2;uint pid;int state;
       if(more!=null&&more.GetProcessId(out pid)>=0&&pids.Contains(pid)&&control.GetState(out state)>=0&&state==1){
        if(step!=0){
         var vol=control as ISimpleVolume;float current;
         if(vol==null||vol.GetMasterVolume(out current)<0)continue;
         float next=Math.Max(0,Math.Min(1,current+Math.Sign(step)*0.04f));Guid context=Guid.Empty;
         if(vol.SetMasterVolume(next,ref context)<0)return -1;
         return (int)Math.Round(next*100);
        }
        var level=control as ILevel;
        float value;
        if(level!=null&&level.GetPeakValue(out value)>=0&&value<=0.0000001f){quiet=true;continue;}
        quiet=false;return 1;
       }
      }finally{Release(control);}
     }
    }catch(COMException){}finally{Release(sessions);Release(mgr);Release(device);}
   }
   return step==0&&checkedDevice?0:-1;
  }catch(Exception){return -1;}
  finally{Release(ends);Release(enumerator);}
 }
}
internal sealed class PlayerBridge {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
 // INPUT/KEYBDINPUT for this x64-only application.
 [StructLayout(LayoutKind.Explicit,Size=40)]
 struct Keyboard{
  [FieldOffset(0)] public uint type;
  [FieldOffset(8)] public ushort vk;
  [FieldOffset(10)] public ushort scan;
  [FieldOffset(12)] public uint flags;
  public static Keyboard Key(ushort code,bool up){
   return new Keyboard{type=1,vk=code,flags=((code==0x25||code==0x27)?1u:0u)|(up?2u:0u)};
  }
 }
 [DllImport("user32.dll",SetLastError=true)]static extern uint SendInput(uint count,Keyboard[] keys,int size);
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int code);
 [DllImport("user32.dll",SetLastError=true)]static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
 static long lastCommand;
 public string title,artist;
 public int audio;
 public bool quiet;
 public IntPtr hwnd;
 public int owner;
 public static PlayerBridge Read(){
  IntPtr h=IntPtr.Zero;
  while((h=Native.FindWindowEx(IntPtr.Zero,h,"OrpheusBrowserHost",null))!=IntPtr.Zero){
   try{
    int pid;Native.GetWindowThreadProcessId(h,out pid);
    using(var p=Process.GetProcessById(pid))if(!String.Equals(p.ProcessName,"cloudmusic",StringComparison.OrdinalIgnoreCase))continue;
    var buf=new StringBuilder(1024);if(GetWindowText(h,buf,buf.Capacity)<1)continue;
    string value=buf.ToString().Trim();
    foreach(string suffix in new[]{" - 网易云音乐"," - NetEase Cloud Music"}){
     if(value.EndsWith(suffix,StringComparison.OrdinalIgnoreCase))value=value.Substring(0,value.Length-suffix.Length).Trim();
    }
    int at=value.LastIndexOf(" - ",StringComparison.Ordinal);
    if(at<1||at+3>=value.Length)continue;
    string title=value.Substring(0,at).Trim(),artist=value.Substring(at+3).Trim();
    if(title.Length==0||artist.Length==0||title=="网易云音乐"||artist=="网易云音乐")continue;
    bool quiet;
    var audio=OutputSessions.Playback("cloudmusic",out quiet);
    return new PlayerBridge{title=title,artist=artist,hwnd=h,owner=pid,audio=audio,quiet=quiet};
   }catch(Exception){continue;}
  }
  return null;
 }
 // The installed player registers Ctrl+Alt+P / Left / Right / D. Only an explicit card action can use these.
 public bool Control(string action){
  ushort command=(ushort)(action=="next"?0x27:action=="back"?0x25:action=="play"?0x50:action=="lyrics"?0x44:0);
  if(command==0||hwnd==IntPtr.Zero||!Native.IsWindow(hwnd)||Store.Now-lastCommand<220)return false;
  int pid;Native.GetWindowThreadProcessId(hwnd,out pid);
  if(pid!=owner)return false;
  using(var p=Process.GetProcessById(pid))if(!String.Equals(p.ProcessName,"cloudmusic",StringComparison.OrdinalIgnoreCase))return false;
  foreach(int k in new int[]{16,17,18,91,92,command})if(GetAsyncKeyState(k)<0)return false;
  // A free combination would be passed to an unrelated foreground program. Leave it alone.
  if(RegisterHotKey(IntPtr.Zero,0x6812,3,command)){Native.UnregisterHotKey(IntPtr.Zero,0x6812);return false;}
  if(Marshal.GetLastWin32Error()!=1409)return false;
  var keys=new[]{Keyboard.Key(17,false),Keyboard.Key(18,false),Keyboard.Key(command,false),
                 Keyboard.Key(command,true),Keyboard.Key(18,true),Keyboard.Key(17,true)};
  lastCommand=Store.Now;
  return SendInput((uint)keys.Length,keys,Marshal.SizeOf(typeof(Keyboard)))==keys.Length;
 }
}
}
