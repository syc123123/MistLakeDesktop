using System;
using System.Collections.Generic;
using System.Linq;
namespace MistLake {
// One restrained lighting palette per matching landscape / portrait pair.
// name, active text & controls, glass tint, deep glass & shadow
internal static class Scenes {
 public static readonly string[][] Colors={
  new[]{"雾白","#ffd2a4","#acc8e1","#0a1b30"},
  new[]{"晨杏","#ffd8aa","#acc5df","#0f223c"},
  new[]{"浅霞","#ffcca1","#e4c3b6","#1e283e"},
  new[]{"青岚","#a6e3da","#98c9c6","#09282f"},
  new[]{"雪霁","#d2d8ff","#b3bde4","#17223f"},
  new[]{"琥珀","#ffc083","#e4b998","#292337"},
  new[]{"晚霞","#ffba9c","#dfb7b5","#1e2441"},
  new[]{"银蓝","#badcff","#a4bfe6","#091d38"},
  null,null,null,
  new[]{"香槟金","#ffe0a8","#f1d8b0","#1e2e40"},
  new[]{"松金","#ffdb8f","#d8ca9e","#152e37"},
  new[]{"山茶","#ffdaa9","#dec5a5","#213040"},
  new[]{"浅棕","#ffdbb8","#cabdae","#1f303d"},
  new[]{"芦金","#f7e6c9","#d4d3c4","#182d37"}
 };
 public static string Accent(int id,bool enabled){
  return Colors[enabled&&id>0&&id<Colors.Length&&Colors[id]!=null?id:0][1];
 }
 // Restrict automatic choices to the selected gallery. Manual navigation always
 // follows the gallery's own order, independent of the time of day.
 static readonly int[][] FavoritesByTime={
  new[]{1,11,2,13,15},
  new[]{3,12,5,14,2,15},
  new[]{6,14,5,12,2},
  new[]{7,4,1}
 };
 public static int Phase(int hour){return hour>=5&&hour<10?0:hour>=10&&hour<16?1:hour>=16&&hour<19?2:3;}
 public static int Pick(IList<int> allowed,int now,int hour){
  if(allowed==null||allowed.Count==0)return now;
  int block=Phase(hour);
  var list=FavoritesByTime[block].Where(allowed.Contains).ToList();
  if(list.Count==0)list=new List<int>(allowed);
  if(list.Count==1&&list[0]==now&&allowed.Count>1){
   // A restrictive selection still rotates, without ever leaving it.
   int[] choices=(block==3?new[]{6,3,14,15,13,12,11}:new[]{1,2,3,5,6,4,7,11,12,15,14,13});
   foreach(int id in choices)if(id!=now&&allowed.Contains(id))return id;
  }
  return list[(list.IndexOf(now)+1)%list.Count];
 }
}
}
