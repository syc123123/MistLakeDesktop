using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Drawing;
using MistLake;

internal class SourceChecks {
 static int n;
 static void Check(bool condition,string label){
  if(!condition)throw new Exception(label);
  n++;
 }
 static void Main(string[] args){
  Store.Home=args[1];
  var entries=new[]{
   new Controller.Result{name="工作区",tool="work",hints="gzq"},
   new Controller.Result{name="工作区.txt",kind="桌面"},
   new Controller.Result{name="参考资料",tool="folder",hints="ckzl"}
  };
  Check(Controller.SearchRows(entries,"",true).Single().kind=="桌面","empty search preserves previous results");
  Check(Controller.SearchRows(entries,">",true).Count()==2,"tools exclude unrelated documents");
  Check(Controller.SearchRows(entries,"＞ GZQ",true).Single().tool=="work","full width prefix and initials");
  Check(Controller.SearchRows(entries,"参考",true).Single().tool=="folder","pinned folder");
  Check(Controller.SearchRows(entries,"+",false).Count()==0,"plain folder search");
  Check(Controller.SearchRows(entries,"+ 记一件事",true).Single().kind=="待办","quick note stays separate");
  string sample="明早9点交稿";bool timed;
  var when=Controller.ParseMoment(ref sample,new DateTime(2026,12,31,18,0,0),out timed);
  Check(timed&&sample=="交稿"&&when==new DateTime(2027,1,1,9,0,0),"tomorrow morning");
  sample="周一 下午3:30 评审";
  when=Controller.ParseMoment(ref sample,new DateTime(2026,12,27),out timed);
  Check(timed&&sample=="评审"&&when==new DateTime(2026,12,28,15,30,0),"weekday reminder");
  Check(Controller.SafeName("新项目")&&!Controller.SafeName("..")&&!Controller.SafeName("A/B")&&!Controller.SafeName("NUL"),"safe project folder");
  var bounds=new Rectangle(-1200,120,1200,1880);
  var monitor=new Rectangle(0,0,2560,1440);
  var tray=new Native.Rect{l=0,t=1438,r=2560,b=1486};
  Check(Native.BottomInset(monitor,tray,false)==0&&Native.BottomInset(monitor,tray,true)==0,"ignore activation strip");
  tray.t=1435;tray.b=1483;
  Check(Native.BottomInset(monitor,tray,false)==0&&Native.BottomInset(monitor,tray,true)==48,"edge hysteresis");
  tray.t=1422;tray.b=1470;
  Check(Native.BottomInset(monitor,tray,false)==48,"sliding tray reserves full height");
  tray.t=1392;tray.b=1440;
  Check(Native.BottomInset(monitor,tray,true)==48,"pinned tray");
  Check(Native.BottomInset(bounds,tray,true)==0,"unrelated monitor");
  Check(Native.BottomInset(bounds,new Native.Rect{l=-1200,t=1928,r=0,b=2000},false)==72,"scaled left-hand display");
  Check(Native.BottomInset(monitor,new Native.Rect{l=12,t=1240,r=400,b=1440},true)==0,"ignore small popup");
  Check(bounds.Contains(new Controller.Slot{x=-1,y=.5,w=1.4,h=1}.In(bounds)),"window stays visible");
  Check(Phonetic.Keys("浏览器").Contains("llq")&&Phonetic.Keys("浏览器").Contains("liulanqi"),"ICU search");
  Check(WindowPicker.Title(null,"Empty")=="Empty","blank window title");
  Check(WindowPicker.Title("A\u202eB\nC","")=="A B C","control characters");
  Check(WindowPicker.Title(new String('a',239)+"\ud83d\ude42","").Length==239,"surrogate boundary");
  Check(WindowPicker.Title(new String('x',255),"").Length==240,"limit title");
  Check(WindowPicker.Target("sample.url")==null,"ignore Internet shortcuts");
  Check(WindowPicker.Find("cmd","Example").Count==0,"ignore command wrappers");
  Check(WindowPicker.Find(null,"Example").Count==0,"ignore missing targets");
  Check(WindowPicker.Find("explorer","Example").Count==0,"exclude shell links");
  Check(!LocalProfile.HasPlace&&LocalProfile.City=="","offline default");
  Check(!new Options().weather&&!new Location{name="invalid",latitude=91,longitude=0}.Valid(),"reject invalid coordinates");
  Check(new Location{name="sample",latitude=0,longitude=0}.Valid(),"explicit city");
  Store.Home=args[0];
  var opt=Store.Json().Deserialize<Options>(@"{""minutes"":30,""current"":1,""group"":""mist""}");
  Check(opt.air&&opt.ambient&&opt.saver&&opt.byTime,"legacy settings");
  Check(opt.Available().Count==12,"complete pairs");
  foreach(var id in Options.Index){
   foreach(string side in new[]{"main","side"}){
    var stem=id.ToString("00")+"-"+side;
    using(var bmp=Image.FromFile(Store.FileIn("web","hd",stem+".png"))){
     Check(bmp.Width==(side=="main"?3840:2160)&&bmp.Height==(side=="main"?2160:3840),"4K geometry");
    }
    byte[] image=File.ReadAllBytes(Store.FileIn("web","thumb",stem+".jpg"));
    Check(Media.Album(image).StartsWith("data:image/jpeg;base64,"),"thumbnail");
   }
   Check(Scenes.Accent(id,true).Length==7,"accent");
  }
  foreach(var group in new[]{"all","mist","light","fav"}){
   opt.group=group;
   opt.favorites=new List<int>{4,5,12};
   var pool=opt.Pool();
   var visited=new HashSet<int>();
   foreach(var h in Enumerable.Range(0,24))foreach(var current in pool){
    int next=Scenes.Pick(pool,current,h);
    Check(next!=current&&pool.Contains(next),"rotation stays in filter");
    visited.Add(next);
   }
   Check(pool.All(visited.Contains),"all scenes reachable");
  }
  opt.group="all";opt.playlists=new[]{new[]{1},new[]{11},new[]{15},new[]{7}};opt.Advance(12);Check(opt.current==11,"timed playlist");
  opt.hold=Store.Now+120000;opt.Advance(22);Check(opt.current==11,"timed hold");opt.hold=0;
  opt.minutes=0;opt.Schedule();int before=opt.current;opt.Advance(12);
  Check(before==opt.current&&opt.next==0,"pause");
  Check(Media.Album(null)==""&&Media.Album(new byte[]{0,1})=="","invalid cover");
  Console.WriteLine("Passed "+n+" native checks");
 }
}
