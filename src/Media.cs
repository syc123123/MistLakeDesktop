using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Windows.Foundation;
namespace MistLake {
internal class Media {
 GlobalSystemMediaTransportControlsSessionManager manager;
 GlobalSystemMediaTransportControlsSession selected;
 PlayerBridge windowPlayer;
 public int LocalPlayerId{get{return windowPlayer==null?0:windowPlayer.owner;}}
 public bool LocalPlaying{get{return windowPlayer!=null&&windowPlayer.audio!=0;}}
 bool sending;
 public bool CloudOnly;
 long tryWindowsAt,quietSince;
 bool busy;string key="";string cover="";string title="";string artist="";long update;long last=0;
 public object state;
 public bool active;
 public Action<object> Publish;
 static async Task<T> WaitFor<T>(IAsyncOperation<T> op){
  if(op==null)return default(T);
  var info=(IAsyncInfo)op;
  int count=0;
  while(info.Status==AsyncStatus.Started&&count++<80)await Task.Delay(50);
  if(info.Status==AsyncStatus.Started){info.Cancel();throw new TimeoutException();}
  return op.GetResults();
 }
 // Bound image traffic to the web views. Keep small JPEG/PNGs lossless as supplied.
 internal static string Album(byte[] data){
  if(data==null||data.Length<12||data.Length>5242880)return "";
  string mime=data[0]==137&&data[1]==80?"png":data[0]==255&&data[1]==216?"jpeg":data[0]==82&&data[1]==73&&data[8]==87&&data[9]==69&&data[10]==66&&data[11]==80?"webp":null;
  if(mime==null)return "";
  if(mime=="webp")return data.Length>600000?"":"data:image/webp;base64,"+Convert.ToBase64String(data);
  try{
   using(var input=new MemoryStream(data,false))
   using(var original=System.Drawing.Image.FromStream(input,false,false)){
    int edge=Math.Max(original.Width,original.Height);
    if(edge>8192||edge<1)return "";
    if(edge<=640&&data.Length<=180000)return "data:image/"+mime+";base64,"+Convert.ToBase64String(data);
    double scale=Math.Min(1,512.0/edge);
    using(var tile=new System.Drawing.Bitmap(Math.Max(1,(int)Math.Round(original.Width*scale)),Math.Max(1,(int)Math.Round(original.Height*scale))))
    using(var g=System.Drawing.Graphics.FromImage(tile))
    using(var jpeg=new MemoryStream()){
     g.Clear(System.Drawing.Color.FromArgb(26,42,61));
     g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
     g.DrawImage(original,0,0,tile.Width,tile.Height);
     tile.Save(jpeg,System.Drawing.Imaging.ImageFormat.Jpeg);
     return "data:image/jpeg;base64,"+Convert.ToBase64String(jpeg.ToArray());
    }
   }
  }catch{return "";}
 }
 async Task<string> Art(IRandomAccessStreamReference image){
  if(image==null)return "";
  try{
   using(var stream=await WaitFor(image.OpenReadAsync())){
    if(stream==null||stream.Size==0||stream.Size>5242880)return "";
    using(var reader=new DataReader(stream.GetInputStreamAt(0))){
     uint len=await WaitFor<uint>(reader.LoadAsync((uint)stream.Size));byte[] data=new byte[len];reader.ReadBytes(data);
     if(len==stream.Size)return await Task.Run(()=>Album(data));
    }
   }
  }catch{}return "";
 }
 void Clear(){
  selected=null;windowPlayer=null;
  if(active){state=null;active=false;key="";cover="";title="";artist="";if(Publish!=null)Publish(null);}
 }
 static bool NetEase(string name){
  return !String.IsNullOrEmpty(name)&&(name.IndexOf("cloudmusic",StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("netease",StringComparison.OrdinalIgnoreCase)>=0||name.Contains("网易云音乐"));
 }
 void ShowWindowTrack(PlayerBridge player){
  if(player==null){Clear();return;}
  bool different=selected!=null||windowPlayer==null||windowPlayer.title!=player.title||windowPlayer.artist!=player.artist||windowPlayer.audio!=player.audio;
  windowPlayer=player;selected=null;
  if(!different)return;
  key="";title=player.title;artist=player.artist;cover="";
  state=new{engine="netease",title,artist,cover,playing=player.audio==1,known=player.audio>=0,total=0,pos=0,at=Store.Now,canNext=true,canPrev=true,canSeek=false,canPlay=true};
  active=true;if(Publish!=null)Publish(state);
 }
 GlobalSystemMediaTransportControlsSession Choose(PlayerBridge player){
  var best=CloudOnly?null:manager.GetCurrentSession();
  int score=-1;
  foreach(var item in manager.GetSessions()){
   try{
    var info=item.GetPlaybackInfo();
    if(info==null)continue;
    bool running=info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
    if(!running&&info.PlaybackStatus!=GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused)continue;
    bool cloud=NetEase(item.SourceAppUserModelId);
    if(CloudOnly&&!cloud)continue;
    int priority=(running?10:0)+(cloud?4:0)+(best!=null&&item.SourceAppUserModelId==best.SourceAppUserModelId?1:0);
    if(priority>score){score=priority;best=item;}
   }catch{}
  }
  if(player!=null&&player.audio==1&&best!=null&&!NetEase(best.SourceAppUserModelId))return null;
  return best;
 }
 public async Task Poll(bool force=false){
  if(busy||(!force&&Store.Now-last<(windowPlayer!=null?1500:active?2700:1900)))return;
  busy=true;last=Store.Now;
  PlayerBridge fallback=null;
  try{
   fallback=await Task.Run(()=>PlayerBridge.Read());
   // One quiet instant (e.g. breathing space in a song) should not flip the control.
   if(fallback!=null&&fallback.quiet&&!sending&&windowPlayer!=null&&windowPlayer.audio==1&&fallback.owner==windowPlayer.owner){
    if(quietSince==0)quietSince=Store.Now;
    if(Store.Now-quietSince<1150)fallback.audio=1;
   }else quietSince=0;
   if(Store.Now<tryWindowsAt){ShowWindowTrack(fallback);return;}
   if(manager==null)manager=await WaitFor(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
   var session=manager==null?null:Choose(fallback);
   if(session==null){ShowWindowTrack(fallback);return;}
   var now=session.GetPlaybackInfo();
   if(now==null||now.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed||now.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped){ShowWindowTrack(fallback);return;}
   bool playing=now.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
   if(!playing&&fallback!=null&&fallback.audio==1){ShowWindowTrack(fallback);return;}
   var meta=await WaitFor(session.TryGetMediaPropertiesAsync());
   if(meta==null||String.IsNullOrWhiteSpace(meta.Title)){ShowWindowTrack(fallback);return;}
   // Keep native lyrics and precise app controls when the client also exposes a timeline.
   // In the short gap during a track change, never join artwork to a different title.
   bool paired=fallback!=null&&NetEase(session.SourceAppUserModelId);
   if(paired&&!String.Equals(fallback.title.Trim(),meta.Title.Trim(),StringComparison.OrdinalIgnoreCase)){ShowWindowTrack(fallback);return;}
   string nextKey=(session.SourceAppUserModelId??"")+"|"+meta.Title+"|"+meta.Artist;
   bool newTrack=key!=nextKey;
   if(newTrack||(cover==""&&Store.Now-update>8000)){
    key=nextKey;title=meta.Title;artist=meta.Artist??"";
    if(paired&&String.IsNullOrWhiteSpace(artist))artist=fallback.artist;
    cover=await Art(meta.Thumbnail);update=Store.Now;
   }
   if(CloudOnly&&!NetEase(session.SourceAppUserModelId)){ShowWindowTrack(fallback);return;}
   selected=session;windowPlayer=paired?fallback:null;
   var tl=session.GetTimelineProperties();double total=0,pos=0;
   if(tl!=null){
    total=Math.Max(0,(tl.EndTime-tl.StartTime).TotalSeconds);pos=Math.Max(0,(tl.Position-tl.StartTime).TotalSeconds);
    double d=(DateTimeOffset.Now-tl.LastUpdatedTime).TotalSeconds;
    if(playing&&d>0&&d<3600)pos+=d;
    if(total>0)pos=Math.Min(total,pos);
   }
   var c=now.Controls;state=new {engine=paired?"netease":"smtc",title,artist,cover,playing,total,pos,at=Store.Now,canNext=paired||c.IsNextEnabled,canPrev=paired||c.IsPreviousEnabled,canSeek=c.IsPlaybackPositionEnabled&&total>0,canPlay=paired||c.IsPlayPauseToggleEnabled||c.IsPlayEnabled||c.IsPauseEnabled};
   active=true;if(Publish!=null)Publish(state);
  }catch(Exception ex){ShowWindowTrack(fallback);manager=null;tryWindowsAt=Store.Now+15000;Store.Log("Media "+ex.GetType().Name);}
  finally{busy=false;}
 }
 public async Task<bool> Control(string input,int position){
  var target=windowPlayer;
  if(target!=null&&input!="seek"){
   if(sending)return true;
   sending=true;
   try{
    if(!target.Control(input))return false;
    if(input=="lyrics")return true;
    for(int i=0;i<6;i++){
     await Task.Delay(i==0?240:380);
     await Poll(true);
     var current=windowPlayer;
     if(current==null||current.title!=target.title||current.artist!=target.artist)return true;
     if(input=="play"&&current.audio!=target.audio)return true;
    }
    return false;
   }finally{sending=false;}
  }
  var s=selected;if(s==null||(CloudOnly&&!NetEase(s.SourceAppUserModelId)))return false;
  bool ok=false;
  if(input=="play"){
   var info=s.GetPlaybackInfo();
   if(info.Controls.IsPlayPauseToggleEnabled)ok=await WaitFor(s.TryTogglePlayPauseAsync());
   else if(info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)ok=await WaitFor(s.TryPauseAsync());
   else ok=await WaitFor(s.TryPlayAsync());
  }else if(input=="back")ok=await WaitFor(s.TrySkipPreviousAsync());
  else if(input=="next")ok=await WaitFor(s.TrySkipNextAsync());
  else if(input=="seek"&&position>=0&&position<1000000&&s.GetPlaybackInfo().Controls.IsPlaybackPositionEnabled){
   var tl=s.GetTimelineProperties();var t=tl.StartTime+TimeSpan.FromSeconds(position);
   if(t<=tl.EndTime)ok=await WaitFor(s.TryChangePlaybackPositionAsync(t.Ticks));
  }
  if(ok){await Task.Delay(240);await Poll(true);}
  return ok;
 }
}
}
