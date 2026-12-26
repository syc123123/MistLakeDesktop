using System;

namespace MistLake {
 internal sealed class Location {
  public string name {get;set;}
  public double? latitude {get;set;}
  public double? longitude {get;set;}
  public bool Valid(){
   return !String.IsNullOrWhiteSpace(name)&&name.Length<=40&&latitude.HasValue&&longitude.HasValue&&
          Math.Abs(latitude.Value)<=90&&Math.Abs(longitude.Value)<=180;
  }
 }
 internal sealed class LocalProfile {
  public Location place {get;set;}
  public object launcher {get;set;}
  public static readonly LocalProfile Current=Store.Read<LocalProfile>("preferences.json",null)??new LocalProfile();
  public static bool HasPlace {get{return Current.place!=null&&Current.place.Valid();}}
  public static string City {get{return HasPlace?Current.place.name.Trim():"";}}
 }
}
