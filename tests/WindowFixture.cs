using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing;
using MistLake;
class QuietTestForm: Form{
 protected override bool ShowWithoutActivation {get{return true;}}
 public QuietTestForm(string title){
  Text=title;StartPosition=FormStartPosition.Manual;
  Location=new Point(-24500,-24500); Size=new Size(400,240);
 }
}
class WindowFixture{
 static int result=1;
 static void Check(string name,bool ok){
  if(!ok)throw new Exception(name);
  Console.WriteLine("ok "+name);
 }
 [STAThread] public static int Main(){
  Application.EnableVisualStyles();
  using(var a=new QuietTestForm("Window fixture A"))
  using(var b=new QuietTestForm("Window fixture B")){
   var t=new TabControl(){Dock=DockStyle.Fill};
   t.TabPages.Add("Example One"); t.TabPages.Add("Example Two"); t.TabPages.Add("Example Three"); a.Controls.Add(t);
   a.Shown+=async delegate{
    try{
     b.Show();await Task.Delay(150);
     var proc=Process.GetCurrentProcess();
     var all=WindowPicker.Find(proc.ProcessName,"Example");
     Check("two windows in one process",all.Count==2&&all.All(x=>x.Pid==proc.Id));
     var second=all.Single(w=>w.Window==b.Handle);
     Check("live before close",second.StillHere());
     b.Close();await Task.Delay(70);
     Check("reject closed handle",!second.StillHere());
     Check("one remaining window",WindowPicker.Find(proc.ProcessName,"Example").Count==1);
     var tabs=await BrowserTab.Get(a.Handle,proc.Id);
     Check("three local tabs",tabs!=null&&tabs.Count==3);
     Check("selection state",tabs.Count(v=>v.Selected)==1&&tabs[0].Selected);
     Check("tab three selectable",await Task.Run(()=>tabs[2].Activate()));await Task.Delay(80);
     Check("tab three is active",t.SelectedIndex==2);
     t.TabPages.RemoveAt(2);
     Check("deleted tab rejected",!await Task.Run(()=>tabs[2].Activate()));
     int before=t.SelectedIndex;
     t.TabPages.Add("Replacement page");
     Check("reused slot rejected",!await Task.Run(()=>tabs[2].Activate()));
     Check("no arbitrary tabs selected",t.SelectedIndex==before);
     Check("other pid rejected",(await BrowserTab.Get(a.Handle,proc.Id+10)).Count==0);
     result=0;
    }catch(Exception e){Console.WriteLine("FAILED "+e.GetType().Name+": "+e.Message);}
    finally{a.Close();}
   };
   Application.Run(a);
  }
  return result;
 }
}
