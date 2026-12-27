using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace MistLake {
// A single user click grants one short-lived view of a browser's tab strip.
// Do not enumerate page content, address bars, history, cookies or network data.
internal sealed class BrowserTab {
 internal string Caption;
 internal bool Selected;
 readonly AutomationElement item,parent;
 readonly int[] identity;
 readonly SelectionItemPattern select;
 readonly InvokePattern invoke;
 readonly int owner;
 BrowserTab(AutomationElement element,AutomationElement strip,int pid,SelectionItemPattern selection,InvokePattern activation){
  item=element;parent=strip;owner=pid;select=selection;invoke=activation;
  identity=item.GetRuntimeId();
  Caption=WindowPicker.Title(item.Current.Name,"新标签页");
  Selected=select!=null&&select.Current.IsSelected;
 }
 // A peer can keep answering UI Automation calls even after its tab closed.
 // Verify membership and label as well as the runtime ID to reject a reused slot.
 internal bool StillInStrip(){
  try{
   if(identity==null||identity.Length==0||item.Current.ProcessId!=owner)return false;
   var condition=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.TabItem);
   foreach(AutomationElement live in parent.FindAll(TreeScope.Children,condition)){
    if(!Automation.Compare(identity,live.GetRuntimeId()))continue;
    return live.Current.ProcessId==owner&&WindowPicker.Title(live.Current.Name,"新标签页")==Caption;
   }
  }catch{}
  return false;
 }
 internal bool Activate(){
  try{
   if(!StillInStrip()||!item.Current.IsEnabled)return false;
   if(select!=null){
    select.Select();
    for(int i=0;i<5;i++){
     if(select.Current.IsSelected)return true;
     Thread.Sleep(25);
    }
    return false;
   }
   if(invoke!=null){invoke.Invoke();return true;}
  }catch{}
  return false;
 }

 static void Collect(AutomationElement strip,int pid,List<BrowserTab> result,int depth,Stopwatch watch){
  if(depth>5||watch.ElapsedMilliseconds>1300)return;
  // Some browsers use virtual groups under the Tab control.
  foreach(AutomationElement element in strip.FindAll(TreeScope.Children,Condition.TrueCondition)){
   if(watch.ElapsedMilliseconds>1300||result.Count>=256)break;
   try{
    var type=element.Cached.ControlType;
    if(type==ControlType.TabItem){
     if(element.Cached.ProcessId!=pid)continue;
     object pattern;
     var s=element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out pattern)?pattern as SelectionItemPattern:null;
     var a=s==null&&element.TryGetCurrentPattern(InvokePattern.Pattern,out pattern)?pattern as InvokePattern:null;
     if(s!=null||a!=null)result.Add(new BrowserTab(element,strip,pid,s,a));
    }else if(type==ControlType.Group||type==ControlType.Pane||type==ControlType.Custom||type==ControlType.Tab){
     Collect(element,pid,result,depth+1,watch);
    }
   }catch{}
  }
 }
 static List<BrowserTab> Read(IntPtr hwnd,int pid){
  var found=new List<BrowserTab>();
  try{
   var watch=Stopwatch.StartNew();
   var cache=new CacheRequest();
   cache.Add(AutomationElement.ControlTypeProperty);
   cache.Add(AutomationElement.ProcessIdProperty);
   using(cache.Activate()){
    var root=AutomationElement.FromHandle(hwnd);
    if(root==null||root.Current.ProcessId!=pid)return found;
    var next=new Queue<Tuple<AutomationElement,int>>();
    next.Enqueue(Tuple.Create(root,0));
    int visited=0;
    while(next.Count>0&&visited++<135&&watch.ElapsedMilliseconds<1300){
     var entry=next.Dequeue();
     if(entry.Item2>14)continue;
     AutomationElementCollection children;
     try{children=entry.Item1.FindAll(TreeScope.Children,Condition.TrueCondition);}catch{continue;}
     foreach(AutomationElement e in children){
      var type=e.Cached.ControlType;
      // Explicit allowlist: Document, Edit, Text and links are never walked.
      if(type==ControlType.Tab&&e.Cached.ProcessId==pid){
       Collect(e,pid,found,0,watch);
       if(found.Count!=0)return found;
      }else if(type==ControlType.Pane||type==ControlType.Group||type==ControlType.Custom||type==ControlType.Window||type==ControlType.ToolBar){
       next.Enqueue(Tuple.Create(e,entry.Item2+1));
      }
     }
    }
   }
  }catch{}
  return found;
 }
 static readonly SemaphoreSlim Slots=new SemaphoreSlim(3,3);
 internal static async Task<List<BrowserTab>> Get(IntPtr hwnd,int pid){
  if(!await Slots.WaitAsync(550))return null;
  var work=Task.Run(()=>{
   try{
    var elapsed=Stopwatch.StartNew();
    var result=Read(hwnd,pid);
    // A newly initialized accessibility provider can return an empty strip once.
    if(result.Count==0&&elapsed.ElapsedMilliseconds<550){
     Thread.Sleep(110);
     result=Read(hwnd,pid);
    }
    return result;
   }finally{Slots.Release();}
  });
  if(await Task.WhenAny(work,Task.Delay(1550))!=work)return null;
  return await work;
 }
}
}
