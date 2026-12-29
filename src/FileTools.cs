using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
namespace MistLake {
internal partial class Controller {
 static readonly Color Ink=Color.FromArgb(33,54,68),Fog=Color.FromArgb(48,74,89),Gold=Color.FromArgb(255,219,166);
 static Form ToolForm(string title,int w,int h,Screen screen){
  screen=screen??Screen.FromPoint(Cursor.Position);
  var a=screen.WorkingArea;
  var f=new Form{Text="雾湖　·　"+title,Icon=TrayIcon(),Font=new Font("Microsoft YaHei UI",11),AutoScaleMode=AutoScaleMode.None,
   BackColor=Ink,ForeColor=Color.White,FormBorderStyle=FormBorderStyle.FixedSingle,StartPosition=FormStartPosition.Manual,
   ClientSize=new Size(w,h),MaximizeBox=false,KeyPreview=true};
  f.Location=new Point(a.Left+(a.Width-f.Width)/2,a.Top+Math.Max(0,(a.Height-f.Height)/2));
  f.KeyDown+=(o,e)=>{if(e.KeyCode==Keys.Escape){f.Close();e.SuppressKeyPress=true;}};
  return f;
 }
 static Label LabelText(string text,int x,int y,int w,int h){
  return new Label{Text=text,Bounds=new Rectangle(x,y,w,h),ForeColor=Gold,UseMnemonic=false,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
 }
 static Button ToolButton(string text,int x,int y,int w,Action act){
  var b=new Button{Text=text,Bounds=new Rectangle(x,y,w,40),FlatStyle=FlatStyle.Flat,ForeColor=Color.White,BackColor=Fog};
  b.FlatAppearance.BorderSize=0;
  b.Click+=(o,e)=>{try{act();}catch{MessageBox.Show("无法完成该操作，请检查文件或窗口是否仍可用。","雾湖");}};
  return b;
 }
 static ListBox Results(int x,int y,int w,int h){
  return new ListBox{Bounds=new Rectangle(x,y,w,h),BackColor=Ink,ForeColor=Color.White,IntegralHeight=false,BorderStyle=BorderStyle.None,ItemHeight=36,DrawMode=DrawMode.OwnerDrawFixed};
 }
 static void PaintRows(ListBox box){
  box.DrawItem+=(o,e)=>{
   if(e.Index<0||e.Index>=box.Items.Count)return;
   bool on=(e.State&DrawItemState.Selected)!=0;
   using(var brush=new SolidBrush(on?Fog:Ink))e.Graphics.FillRectangle(brush,e.Bounds);
   var rect=Rectangle.Inflate(e.Bounds,-9,0);
   TextRenderer.DrawText(e.Graphics,box.Items[e.Index].ToString(),box.Font,rect,on?Gold:Color.White,TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
  };
 }
 internal sealed class Result {
  public string name,kind,path,hints,tool;
  public WindowPicker.Item item;
  public override string ToString(){return kind+"　　"+name;}
  public bool Matches(string q){
   return name.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||(hints??"").IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
  }
 }
 // Only the Start menu is cached. Titles and pinned folders always come from this invocation.
 Task<List<Result>> startScan;
 long scanAt;
 Task<List<Result>> StartIndex(){
  if(startScan==null||startScan.IsFaulted||startScan.IsCanceled||
     (startScan.IsCompleted&&(Store.Now-scanAt>=90000||Store.Now<scanAt))){
   scanAt=Store.Now;startScan=Task.Run(()=>StartItems());
  }
  return startScan;
 }
 internal static IEnumerable<Result> SearchRows(IEnumerable<Result> data,string raw,bool all){
  string search=raw.Trim();
  if(all&&search.StartsWith("+"))return new[]{new Result{name=search.Substring(1).Trim(),kind="待办"}};
  bool toolsOnly=all&&(search.StartsWith(">")||search.StartsWith("＞"));
  if(toolsOnly)search=search.Substring(1).TrimStart();
  if(all&&!toolsOnly&&search.Length==0)return data.Where(x=>x.tool==null).Take(600);
  return data.Where(x=>(!toolsOnly||x.tool!=null)&&x.Matches(search))
   .OrderBy(x=>search.Length==0?0:x.name.Equals(search,StringComparison.OrdinalIgnoreCase)?0:x.name.StartsWith(search,StringComparison.OrdinalIgnoreCase)?1:2)
   .Take(600);
 }
 Form quickView,basket;
 ListBox basketList;
 readonly List<string> stagedFiles=new List<string>();
 static IEnumerable<string> Shortcuts(string dir,int depth){
  var result=new List<string>();
  try{
   foreach(string file in Directory.EnumerateFiles(dir,"*.lnk")){
    if((File.GetAttributes(file)&FileAttributes.Hidden)==0&&file.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))result.Add(file);
   }
   if(depth>0)foreach(string d in Directory.EnumerateDirectories(dir)){
    if((File.GetAttributes(d)&(FileAttributes.Hidden|FileAttributes.ReparsePoint))==0)result.AddRange(Shortcuts(d,depth-1));
    if(result.Count>1800)break;
   }
  }catch{}
  return result;
 }
 static List<Result> StartItems(){
  return new[]{Environment.SpecialFolder.StartMenu,Environment.SpecialFolder.CommonStartMenu}
   .SelectMany(f=>Shortcuts(Environment.GetFolderPath(f),5)).Distinct(StringComparer.OrdinalIgnoreCase).Take(1800)
   .Select(f=>new Result{kind="开始",name=Path.GetFileNameWithoutExtension(f),path=f,hints=Phonetic.Keys(Path.GetFileNameWithoutExtension(f))}).ToList();
 }
 static bool AcceptPath(string p){
  try{return !String.IsNullOrEmpty(p)&&p.Length<260&&p.Length>=3&&p[1]==':'&&p[2]=='\\'&&Path.IsPathRooted(p)&&File.Exists(p);}
  catch{return false;}
 }
 static TextBox TextField(int top,int width){
  return new TextBox{Bounds=new Rectangle(20,top,width,35),Font=new Font("Microsoft YaHei UI",14),BackColor=Fog,ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle,MaxLength=150};
 }
 void Quick(Surface s){
  if(quickView!=null&&!quickView.IsDisposed&&quickView.ContainsFocus&&quickView.Tag as string=="quick"){quickView.Close();return;}
  OpenList(s,null);
 }
 void Browse(Surface s,string path){OpenList(s,path);}
 async void OpenList(Surface s,string folder){
  if(quickView!=null&&!quickView.IsDisposed)quickView.Close();
  var screen=s==null?Screen.FromPoint(Cursor.Position):s.monitor;
  bool all=folder==null;
  var f=quickView=ToolForm(all?"快捷搜索":FolderLabel(folder),674,508,screen);
  if(all)f.Tag="quick";
  var q=TextField(20,632);var list=Results(20,72,632,354);PaintRows(list);
  var hint=LabelText(all?"应用、窗口、文件　·　+ 记事　·　> 工具与目录":"按最近修改排列　·　空格预览　·　Ctrl + D 暂存",20,443,455,45);
  var data=new List<Result>();
  Action filter=()=>{
   if(f.IsDisposed)return;
   list.BeginUpdate();list.Items.Clear();
   foreach(var item in SearchRows(data,q.Text,all))list.Items.Add(item);
   if(list.Items.Count>0)list.SelectedIndex=0;list.EndUpdate();
   if(all)hint.Text=list.Items.Count==0?"没有匹配项，输入 > 查看工具与目录":"应用、窗口、文件　·　+ 记事　·　> 工具与目录";
  };
  Action accept=async ()=>{
   var row=list.SelectedItem as Result;if(row==null)return;
   try{
    if(row.tool!=null){
     var target=screens.FirstOrDefault(w=>w.monitor.DeviceName==screen.DeviceName);
     if(row.tool=="folder"&&!Directory.Exists(row.path)){hint.Text="该固定目录暂不可用";return;}
     f.Close();
     if(row.tool=="folder")Browse(target,row.path);
     else if(row.tool=="work")Workspace(target);
     else if(row.tool=="shelf")ShowShelf(target,null);
     return;
    }
    if(row.kind=="待办"){if(AddQuickTask(row.name))f.Close();return;}
    if(row.item!=null){if(row.item.StillHere()){f.Close();Native.ShowApp(row.item.Window);}return;}
    if(row.kind=="应用"){
     var view=screens.FirstOrDefault(w=>w.monitor.DeviceName==screen.DeviceName);
     var name=catalog.ProcessFor(row.name);
     var picks=await WindowPicker.Options(name,WindowPicker.Find(name,row.name));
     if(f.IsDisposed)return;
     if(picks.Count>1&&view!=null){
      using(var chooser=ToolForm("选择窗口或标签页",644,408,screen)){
       var select=Results(15,16,610,378);PaintRows(select);chooser.Controls.Add(select);
       foreach(var pick in picks)select.Items.Add(pick.Screen+"　·　"+pick.Caption);
       select.SelectedIndex=0;
       select.KeyDown+=(o,e)=>{if(e.KeyCode==Keys.Enter)chooser.DialogResult=DialogResult.OK;};
       select.Click+=(o,e)=>{if(select.SelectedIndex>=0)chooser.DialogResult=DialogResult.OK;};
       if(chooser.ShowDialog(f)!=DialogResult.OK)return;
       var chosen=picks[select.SelectedIndex];f.Close();await WindowPicker.Activate(view,chosen,true);
      }
     }else{f.Close();catalog.Open(row.name,false);}
     return;
    }
    if(row.kind=="桌面")catalog.OpenFile(row.name,false);
    else if(row.kind=="开始")Native.Start(row.path);
    else if(Directory.Exists(row.path))Native.Explorer("\""+row.path+"\"");
    else FilePreview.Launch(row.path);
    f.Close();
   }catch{if(!f.IsDisposed)hint.Text="项目已变化，请重新搜索";}
  };
  q.TextChanged+=(o,e)=>filter();list.DoubleClick+=(o,e)=>accept();
  f.KeyDown+=(o,e)=>{
   if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up){
    if(list.Items.Count>0)list.SelectedIndex=(list.SelectedIndex+(e.KeyCode==Keys.Down?1:list.Items.Count-1))%list.Items.Count;
   }else if(e.KeyCode==Keys.Enter)accept();
   else if((e.KeyCode==Keys.Space&&(!q.Focused||q.Text.Length==0||e.Control))||(e.Control&&e.KeyCode==Keys.D)){
    var row=list.SelectedItem as Result;
    if(row!=null&&AcceptPath(row.path)){
     if(e.KeyCode==Keys.D)ShowShelf(s,new[]{row.path});
     else FilePreview.Open(row.path,screen);
    }
   }else return;
   e.SuppressKeyPress=true;
  };
  f.Controls.AddRange(new Control[]{q,list,hint,ToolButton(all?"文件暂存":"打开文件夹",492,445,160,()=>{
   if(all)ShowShelf(s,null);else Native.Explorer("\""+folder+"\"");
  })});
  f.FormClosed+=(o,e)=>{if(quickView==f)quickView=null;};
  if(all){
   data.Add(new Result{kind="工具",name="文件暂存区",hints="暂存 zc zcq wjzcq wenjian zancunqu",tool="shelf"});
   data.Add(new Result{kind="工具",name="窗口工作区",hints="窗口 gzq ckgzq gongzuoqu chuangkou",tool="work"});
   foreach(string dir in extras.folders){
    string title=FolderLabel(dir);
    data.Add(new Result{kind="固定目录",name=title,tool="folder",path=dir,hints="目录 文件夹 "+Phonetic.Keys(title)});
   }
   foreach(string k in catalog.links.Keys)data.Add(new Result{name=k,hints=Phonetic.Keys(k),kind="应用"});
   foreach(var d in catalog.docs)data.Add(new Result{name=d.Key,path=d.Value,hints=Phonetic.Keys(d.Key),kind="桌面"});
   foreach(var win in WindowsList())data.Add(new Result{kind="窗口",name=win.Caption,item=win,hints=win.Screen+" "+Phonetic.Keys(win.Caption)});
  }
  filter();f.Show();f.Activate();q.Focus();
  try{
   if(all){
    var begin=await StartIndex();
    if(f.IsDisposed)return;
    data.AddRange(begin.Where(x=>!catalog.links.ContainsKey(x.name)));
   }else{
    hint.Text="正在读取本层文件…";
    var entries=await Task.Run(()=>new DirectoryInfo(folder).EnumerateFileSystemInfos()
     .Where(x=>(x.Attributes&(FileAttributes.Hidden|FileAttributes.System))==0).OrderByDescending(x=>x.LastWriteTimeUtc).Take(2500)
     .Select(x=>new Result{name=x.Name,kind=x is DirectoryInfo?"目录":"文件",path=x.FullName,hints=Phonetic.Keys(x.Name)}).ToArray());
    if(f.IsDisposed)return;
    data.AddRange(entries);hint.Text="最近修改　·　空格预览　·　Ctrl + D 暂存";
   }
   var last=list.SelectedItem;
   filter();int pos=last==null?-1:list.Items.IndexOf(last);if(pos>=0)list.SelectedIndex=pos;
  }catch{if(!f.IsDisposed)hint.Text="目录暂不可用，请检查连接或权限";}
 }
 static string ChooseFolder(string label){
  using(var dlg=new FolderBrowserDialog{Description=label,ShowNewFolderButton=false}){
   return dlg.ShowDialog()==DialogResult.OK?dlg.SelectedPath:null;
  }
 }
 void PinFolder(Surface s){
  if(extras.folders.Length>=4){s.Send("notice","最多固定 4 个常用目录");return;}
  var path=ChooseFolder("固定常用目录到 Dock");if(path==null)return;
  extras.folders=extras.folders.Concat(new[]{path}).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();ShareTools();
 }
 internal static bool SafeName(string name){
  return !String.IsNullOrWhiteSpace(name)&&name.Length<=70&&name.Trim()==name&&!name.EndsWith(".")&&name.IndexOfAny(Path.GetInvalidFileNameChars())<0&&
   !Regex.IsMatch(name,@"^(com\d|lpt\d|con|nul|prn|aux)(\.|$)",RegexOptions.IgnoreCase);
 }
 void ChooseProject(Surface s){
  string folder=ChooseFolder("选择项目存放目录");if(folder==null)return;
  var f=ToolForm("新建项目目录",565,280,s.monitor);
  var name=TextField(60,520);name.Text=DateTime.Now.ToString("yyyy-MM-dd")+" 新项目";
  var type=new ComboBox{Bounds=new Rectangle(20,111,520,39),DropDownStyle=ComboBoxStyle.DropDownList};
  type.Items.AddRange(new[]{"视频项目　 /　素材、工程、导出","写作项目　 /　资料、草稿、成稿","设计项目　 /　参考、源文件、交付"});type.SelectedIndex=0;
  var info=LabelText(folder,20,10,520,43);
  f.Controls.AddRange(new Control[]{info,name,type,ToolButton("创建空目录",350,205,189,()=>{
   if(!SafeName(name.Text)){info.Text="请修改项目名称";return;}
   string dest=Path.Combine(folder,name.Text);
   if(!CreateDirectory(dest,IntPtr.Zero)){info.Text="目录已存在或不可写，请改名或换位置";return;}
   foreach(var sub in new[]{"素材|工程|导出","资料|草稿|成稿","参考|源文件|交付"}[type.SelectedIndex].Split('|'))Directory.CreateDirectory(Path.Combine(dest,sub));
   f.Close();Native.Explorer("\""+dest+"\"");
  })});f.Show();name.SelectAll();name.Focus();
 }
 [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern bool CreateDirectory(string path,IntPtr security);
 void ShowShelf(Surface s,string[] files){
  if(testing)return;
  if(basket==null||basket.IsDisposed){
   var f=basket=ToolForm("文件暂存　·　只保留引用",584,410,s==null?null:s.monitor);
   f.AllowDrop=true;f.TopMost=true;
   var list=basketList=Results(16,63,550,248);PaintRows(list);
   var label=LabelText("拖入文件添加　·　从列表拖出全部　·　Del 移除选中",16,10,550,42);
   list.MouseDown+=(o,e)=>list.Tag=e.Location;
   list.MouseMove+=(o,e)=>{
    if(e.Button!=MouseButtons.Left||!(list.Tag is Point))return;
    var pt=(Point)list.Tag;if(Math.Abs(pt.X-e.X)+Math.Abs(pt.Y-e.Y)<9)return;
    list.Tag=null;var paths=stagedFiles.Where(AcceptPath).ToArray();
    if(paths.Length>0)list.DoDragDrop(new DataObject(DataFormats.FileDrop,paths),DragDropEffects.Copy);
    RefreshBasket();
   };
   f.DragEnter+=(o,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
   f.DragDrop+=(o,e)=>ShowShelf(null,e.Data.GetData(DataFormats.FileDrop) as string[]);
   f.KeyDown+=(o,e)=>{if(e.KeyCode==Keys.Delete&&list.SelectedIndex>=0){stagedFiles.RemoveAt(list.SelectedIndex);RefreshBasket();}};
   f.Controls.AddRange(new Control[]{list,label,
    ToolButton("选择文件",16,345,155,()=>{using(var d=new OpenFileDialog{Multiselect=true,CheckFileExists=true})if(d.ShowDialog(f)==DialogResult.OK)ShowShelf(null,d.FileNames);}),
    ToolButton("移除选中",196,345,155,()=>{if(list.SelectedIndex>=0){stagedFiles.RemoveAt(list.SelectedIndex);RefreshBasket();}}),
    ToolButton("清空引用",376,345,186,()=>{stagedFiles.Clear();RefreshBasket();})});
   f.FormClosed+=(o,e)=>{basket=null;basketList=null;};
   f.Show();
  }
  if(files!=null)foreach(string p in files.Take(80))if(stagedFiles.Count<80&&AcceptPath(p)&&!stagedFiles.Contains(p,StringComparer.OrdinalIgnoreCase))stagedFiles.Add(p);
  RefreshBasket();basket.WindowState=FormWindowState.Normal;basket.Activate();
 }
 void RefreshBasket(){
  if(basketList==null||basketList.IsDisposed)return;
  basketList.Items.Clear();
  foreach(var f in stagedFiles)basketList.Items.Add((File.Exists(f)?"":"[失效] ")+Path.GetFileName(f)+"　·　"+Path.GetDirectoryName(f));
  basket.Text="雾湖　·　文件暂存　"+stagedFiles.Count+" / 80　·　退出应用时清空";
 }
}
internal static class FilePreview {
 static bool IsPicture(string ext){return new[]{".jpg",".jpeg",".png",".gif",".bmp"}.Contains(ext);}
 static bool IsText(string ext){return new[]{".txt",".csv",".md",".log",".json"}.Contains(ext);}
 public static void Launch(string path){
  var ext=Path.GetExtension(path).ToLowerInvariant();
  if(IsPicture(ext)||IsText(ext)||new[]{".pdf",".pptx",".docx",".xlsx",".mp4",".mp3",".webp"}.Contains(ext))Native.Start(path);
  else Native.Explorer("/select,\""+path+"\"");
 }
 public static void Open(string path,Screen screen){
  if(!File.Exists(path))return;
  var w=Math.Min(screen.WorkingArea.Width-80,950);var h=Math.Min(screen.WorkingArea.Height-100,760);
  var f=new Form{StartPosition=FormStartPosition.Manual,Size=new Size(w,h),BackColor=Color.FromArgb(22,39,49),KeyPreview=true};
  f.Location=new Point(screen.WorkingArea.Left+(screen.WorkingArea.Width-w)/2,screen.WorkingArea.Top+(screen.WorkingArea.Height-h)/2);
  var pic=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom};
  var text=new TextBox{Multiline=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical,ReadOnly=true,Font=new Font("Microsoft YaHei UI",13),BackColor=f.BackColor,ForeColor=Color.White};
  f.Controls.AddRange(new Control[]{pic,text});
  string[] paths=new[]{path};
  try{paths=Directory.EnumerateFiles(Path.GetDirectoryName(path)).Where(p=>p==path||IsPicture(Path.GetExtension(p).ToLowerInvariant())||IsText(Path.GetExtension(p).ToLowerInvariant())).Take(1000).ToArray();}catch{}
  int index=Array.IndexOf(paths,path);if(index<0){paths=new[]{path};index=0;}
  Action refresh=()=>{
   if(pic.Image!=null){pic.Image.Dispose();pic.Image=null;}
   pic.Visible=false;text.Visible=true;
   try{
    var file=new FileInfo(paths[index]);string ext=file.Extension.ToLowerInvariant();
    f.Text=String.Format("{0}　·　{1:N0} KB　·　{2:g}　　← → 浏览　Enter 打开　空格关闭",file.Name,file.Length/1024d,file.LastWriteTime);
    text.Text="当前格式或大小不支持预览。按 Enter 打开或在文件夹中定位。";
    if(IsPicture(ext)&&file.Length<=24000000)using(var stream=file.OpenRead())using(var img=Image.FromStream(stream)){
     if((long)img.Width*img.Height>42000000)return;
     pic.Image=new Bitmap(img);text.Visible=false;pic.Visible=true;
    }
    if(IsText(ext)&&file.Length<=524288)text.Text=File.ReadAllText(file.FullName);
   }catch{text.Text="文件已移动或无法显示";}
  };
  f.KeyDown+=(o,e)=>{
   if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Escape)f.Close();
   else if(e.KeyCode==Keys.Enter){try{Launch(paths[index]);f.Close();}catch{text.Text="文件无法打开";}}
   else if(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right){index=(index+(e.KeyCode==Keys.Right?1:paths.Length-1))%paths.Length;refresh();}
   else return;
   e.SuppressKeyPress=true;
  };
  f.FormClosed+=(o,e)=>{if(pic.Image!=null)pic.Image.Dispose();};
  refresh();f.Show();f.Activate();
 }
}
}
