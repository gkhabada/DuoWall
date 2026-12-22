using System;
using System.IO;
using System.Reflection;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace Duo {
 partial class Program {
  System.Drawing.Icon icon;
  bool trayDark,refreshPending;
  readonly BitmapFrame[] brandFrames=new BitmapFrame[2];


  // Only maintain a link deliberately created with this description and icon source.
  const string ManagedCaption="DuoWall — обои для двух экранов";
  static void SyncShortcut(string folder,bool dark){
   object shell=null,shortcut=null;
   try{
    if(string.IsNullOrEmpty(folder))return;
    string file=Path.Combine(Local.Folder(folder),"DuoWall.lnk");
    if(!File.Exists(file)||!Local.Ordinary(file)||new FileInfo(file).Length>65536)return;
    string light=Path.Combine(Home,"Duo.ico"),night=Path.Combine(Home,"DuoDark.ico");
    string next=dark?night:light,former=dark?light:night;
    if(!File.Exists(next)||!Local.Ordinary(next))return;
    shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
    shortcut=((dynamic)shell).CreateShortcut(file);
    dynamic link=shortcut;
    if((string)link.Description!=ManagedCaption||!string.IsNullOrEmpty((string)link.Arguments)||
       !string.Equals((string)link.TargetPath,Exe,StringComparison.OrdinalIgnoreCase))return;
    string source=link.IconLocation;
    if(!string.Equals(source,former+",0",StringComparison.OrdinalIgnoreCase)&&
       !string.Equals(source,former+", 0",StringComparison.OrdinalIgnoreCase))return;
    link.IconLocation=next+",0";
    link.Save();
   }catch(Exception){
    // Shortcut changes are optional. A read-only desktop must never stop playback.
   }finally{
    if(shortcut!=null)System.Runtime.InteropServices.Marshal.ReleaseComObject(shortcut);
    if(shell!=null)System.Runtime.InteropServices.Marshal.ReleaseComObject(shell);
   }
  }

  static bool DarkPreference(string name,bool fallback){
   try{
    object value=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",name,null);
    if(value is int)return (int)value==0;
   }catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}catch(IOException){}
   return fallback;
  }

  static Stream BrandStream(bool dark){
   return Assembly.GetExecutingAssembly().GetManifestResourceStream(dark?"DuoDark.ico":"Duo.ico");
  }

  BitmapFrame BrandFrame(bool dark){
   int index=dark?1:0;
   if(brandFrames[index]==null){
    using(var stream=BrandStream(dark)){
     var decoder=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
     // Keep the ICO decoder attached for WPF's native small/large window icons.
     foreach(var frame in decoder.Frames)if(frame.PixelWidth==64){
      frame.Freeze();brandFrames[index]=frame;break;
     }
    }
   }
   return brandFrames[index];
  }

  void ApplyBrand(bool dark,bool shellDark){
   var frame=BrandFrame(dark);
   if(window.Icon!=frame){
    window.Icon=frame;
    Get<Image>("Brand").Source=frame;
   }
   int edge=Forms.SystemInformation.SmallIconSize.Width;
   if(icon!=null&&trayDark==shellDark&&icon.Width==edge)return;
   System.Drawing.Icon replacement;
   using(var stream=BrandStream(shellDark))
    replacement=new System.Drawing.Icon(stream,edge,edge);
   var old=icon;
   try{if(tray!=null)tray.Icon=replacement;}
   catch{replacement.Dispose();throw;}
   icon=replacement;trayDark=shellDark;
   if(old!=null)old.Dispose();
   if(!testing)SyncShortcut(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolderOption.DoNotVerify),shellDark);
  }

  // Windows broadcasts several settings changes in a row, also while hidden.
  void ScheduleThemeRefresh(){
   if(quit||refreshPending)return;
   refreshPending=true;
   window.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
    refreshPending=false;
    if(!quit)Guard(Theme);
   }));
  }
 }
}
