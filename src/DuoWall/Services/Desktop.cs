using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;

namespace Duo {
 [StructLayout(LayoutKind.Sequential)]
 struct RectNative { public int Left,Top,Right,Bottom; }
 [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IDesktopWallpaper {
  void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string id,[MarshalAs(UnmanagedType.LPWStr)]string path);
  [return:MarshalAs(UnmanagedType.LPWStr)]string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string id);
  [return:MarshalAs(UnmanagedType.LPWStr)]string GetMonitorDevicePathAt(uint i);
  uint GetMonitorDevicePathCount();
  RectNative GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)]string id);
  void SetBackgroundColor(uint color);
  uint GetBackgroundColor();
  void SetPosition(int pos);
  int GetPosition();
  void SetSlideshow(IntPtr items);
  IntPtr GetSlideshow();
  void SetSlideshowOptions(uint options,uint ms);
  void GetSlideshowOptions(out uint options,out uint ms);
  void AdvanceSlideshow([MarshalAs(UnmanagedType.LPWStr)]string id,int dir);
  uint GetStatus();
  void Enable([MarshalAs(UnmanagedType.Bool)]bool enabled);
 }
 class MonitorInfo {
  public string Id,Wallpaper;
  public int X,Y,W,H;
  public string Key{get{return Library.Digest(Id.ToUpperInvariant());}}
  public bool Tall { get{return H>W;} }
  public override string ToString(){return W+" × "+H;}
 }
 partial class Desktop {
  readonly IDesktopWallpaper api;
  internal Desktop(bool testing){
   if(!testing)api=(IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));
  }
  List<MonitorInfo> original;
  IntPtr slides;
  int position;
  uint options,interval;
  internal int WallpaperPosition{get{return api.GetPosition();}}
  internal uint Background{get{return api.GetBackgroundColor();}}
  public bool Captured {get{return original!=null;}}
  internal static bool SameLayout(List<MonitorInfo> previous,List<MonitorInfo> current){
   return previous.Count==current.Count&&current.All(m=>previous.Any(p=>
    String.Equals(p.Id,m.Id,StringComparison.OrdinalIgnoreCase)&&p.X==m.X&&p.Y==m.Y&&p.W==m.W&&p.H==m.H));
  }
  public List<MonitorInfo> Read(){
   var list=new List<MonitorInfo>();
   uint count=api.GetMonitorDevicePathCount();
   for(uint i=0;i<count;i++){
    var id=api.GetMonitorDevicePathAt(i);
    RectNative r;
    try{r=api.GetMonitorRECT(id);}catch(COMException){continue;}
    if(r.Right<=r.Left || r.Bottom<=r.Top)continue;
    list.Add(new MonitorInfo{Id=id,X=r.Left,Y=r.Top,W=r.Right-r.Left,H=r.Bottom-r.Top,Wallpaper=api.GetWallpaper(id)});
   }
   if(list.Count==0) throw new Exception(L.T("Windows не видит подключённых экранов.","Windows could not find a connected display."));
   return list;
  }
  public string Status(){return "Status "+api.GetStatus()+", position "+api.GetPosition();}
  public void Capture(){
   if(Captured)return;
   var monitors=Read();
   position=api.GetPosition();
   uint status=api.GetStatus();
   if((status&2)!=0||((status&1)!=0&&Convert.ToInt32(Microsoft.Win32.Registry.GetValue(
       @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers","BackgroundType",0))==2)){
    api.GetSlideshowOptions(out options,out interval);
    slides=api.GetSlideshow();
    if(slides==IntPtr.Zero)throw new Exception(L.T("Не удалось сохранить прежнее слайд-шоу.","Could not save your previous slideshow."));
   }
   original=monitors;
  }
  public bool Apply(Selection target,bool fit,List<MonitorInfo> expected){
   var monitors=Read();
   if(!SameLayout(expected,monitors))return false;
   foreach(var m in monitors){
    var file=target.At(m);
    if(file==null)return false; // A display notification will rebuild this selection.
    if(!File.Exists(file))throw new IOException(L.T("Файл обоев недоступен.","Wallpaper file unavailable."));
   }
   Capture();
   if(slides==IntPtr.Zero){
    foreach(var m in monitors)if(!original.Any(p=>p.Id==m.Id)){
     original.Add(m);originals=null;
    }
   }
   try{Checkpoint(target,monitors);}catch{if(originals==null)Forget();throw;}
   int desired=fit?2:4;
   try{
    if(api.GetPosition()!=desired)api.SetPosition(desired);
    foreach(var m in monitors){
     var file=target.At(m);
     if(file!=null&&!string.Equals(file,m.Wallpaper,StringComparison.OrdinalIgnoreCase))api.SetWallpaper(m.Id,file);
    }
   }catch{Restore();throw;}
   return true;
  }
  public void Restore(){
   if(!Captured)return;
   api.SetPosition(position);
   if(slides!=IntPtr.Zero){
    api.SetSlideshow(slides);
    api.SetSlideshowOptions(options,interval);
   }else{
    // Enable is desktop-wide. Never hide a valid picture on another screen
    // or change a display that was connected after the last selection.
    bool solid=true;
    foreach(var m in Read()){
     var was=original.FirstOrDefault(x=>x.Id==m.Id);
     if(was==null){solid=false;continue;}
     var path=StaticWallpaper(was.Wallpaper,false);
     if(path.Length==0)continue;
     api.SetWallpaper(m.Id,path);
     solid=false;
    }
    if(solid)api.Enable(false);
   }
   Forget();ClearJournal();
  }
  public void Forget(){
   if(slides!=IntPtr.Zero)Marshal.Release(slides);
   slides=IntPtr.Zero;
   original=null;originals=null;
  }
  public string Saved {get{return slides==IntPtr.Zero?"static":"slideshow "+interval+" ms";}}
 }
}
