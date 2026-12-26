using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
[assembly:AssemblyCompany("MistLake Desktop")]
[assembly:AssemblyProduct("雾湖桌面")]
[assembly:AssemblyVersion("1.0.0.0")]
#if RESTORE
[assembly:AssemblyTitle("恢复原桌面")]
#else
[assembly:AssemblyTitle("启用雾湖桌面")]
#endif
internal static class Shortcut {
 [STAThread] public static void Main(){
  try {
   string home=AppDomain.CurrentDomain.BaseDirectory;
   string exe=Path.Combine(home,"MistLake.exe");
#if RESTORE
   string args="--restore";
#else
   string args="--apply";
#endif
   if(!File.Exists(exe))throw new FileNotFoundException("请将此入口与 MistLake.exe 放在同一个文件夹中。");
   using(var p=Process.Start(new ProcessStartInfo(exe,args){WorkingDirectory=home,UseShellExecute=true,WindowStyle=ProcessWindowStyle.Hidden})){}
  } catch(Exception e){
   MessageBox.Show(e.Message,"雾湖桌面",MessageBoxButtons.OK,MessageBoxIcon.Warning);
  }
 }
}
