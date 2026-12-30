using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
namespace Duo {
 [ComImport,Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ShellArray {
  void BindToHandler();void GetPropertyStore();void GetPropertyDescriptionList();void GetAttributes();
  void GetCount(out uint count);
  void GetItemAt(uint index,out ShellEntry item);
 }
 [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ShellEntry {
  void BindToHandler();void GetParent();
  void GetDisplayName(uint kind,out IntPtr name);
 }
 partial class Desktop {
  [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
  static extern int SHParseDisplayName(string name,IntPtr ctx,out IntPtr pidl,uint attr,IntPtr output);
  [DllImport("shell32.dll")]
  static extern int SHCreateShellItemArrayFromIDLists(uint count,IntPtr[] list,out IntPtr items);
  public string Journal;
  string[] originals;
  // Explorer can still report a deleted picture. Only a missing previous
  // static image is optional. New selections and slides keep strict checks.
  static string StaticWallpaper(string path,bool decode=true){
   try{return SafePath(path??"",false,decode);}
   catch(FileNotFoundException){return "";}
   catch(DirectoryNotFoundException){return "";}
  }
  static string SafePath(string path,bool folderAllowed,bool decode=true){
   if(path.Length==0&&!folderAllowed)return path;
   if(path.Length>=260||path.IndexOf(':',2)>=0||path.IndexOfAny(new[]{'\r','\n'})>=0)throw new IOException(L.T("Недопустимый путь фона.","Invalid wallpaper path."));
   Local.Folder(Path.GetDirectoryName(path)??path);
   if(folderAllowed&&Directory.Exists(path))return Local.Folder(path);
   if(!Library.Extension(path)||!Local.Ordinary(path))throw new IOException(L.T("Фон недоступен.","Wallpaper unavailable."));
   if(decode)Local.Decode(path,0);
   return path;
  }
  string[] Snapshot(){
   var lines=new List<string>{"DvaVida4",position.ToString()};
   if(slides!=IntPtr.Zero){
    lines.Add("slides");lines.Add(interval.ToString());lines.Add(options.ToString());
    var array=(ShellArray)Marshal.GetObjectForIUnknown(slides);
    try{
     uint count;array.GetCount(out count);
     if(count==0||count>4000)throw new IOException(L.T("Не удалось сохранить список обоев Windows.","Could not save the Windows wallpaper list."));
     for(uint i=0;i<count;i++){
      ShellEntry entry;array.GetItemAt(i,out entry);
      try{
       IntPtr text;entry.GetDisplayName(0x80058000,out text);
       try{lines.Add(SafePath(Marshal.PtrToStringUni(text),true));}
       finally{Marshal.FreeCoTaskMem(text);}
      }finally{Marshal.ReleaseComObject(entry);}
     }
    }finally{Marshal.ReleaseComObject(array);}
   }else{
    lines.Add("static");
    foreach(var m in original){
     m.Wallpaper=StaticWallpaper(m.Wallpaper);
     lines.Add(m.Id);lines.Add(m.Wallpaper);
    }
   }
   return lines.ToArray();
  }
  void Checkpoint(Selection target,List<MonitorInfo> monitors){
   if(Journal==null)return;
   if(originals==null)originals=Snapshot();
   var rows=new List<string>{"DuoWall5",monitors.Count.ToString()};
   foreach(var m in monitors){rows.Add(m.Key);rows.Add(target.At(m));}
   Local.Write(Journal,rows.Concat(originals));
  }
  static IntPtr Recreate(string[] paths){
   var ids=new IntPtr[paths.Length];
   try{
    for(int i=0;i<paths.Length;i++){
     var path=SafePath(paths[i],true);
     Marshal.ThrowExceptionForHR(SHParseDisplayName(path,IntPtr.Zero,out ids[i],0,IntPtr.Zero));
    }
    IntPtr result;
    Marshal.ThrowExceptionForHR(SHCreateShellItemArrayFromIDLists((uint)ids.Length,ids,out result));
    if(result==IntPtr.Zero)throw new IOException(L.T("Нельзя восстановить слайд-шоу.","Could not restore the slideshow."));
    return result;
   }finally{foreach(var ptr in ids)if(ptr!=IntPtr.Zero)Marshal.FreeCoTaskMem(ptr);}
  }
  public bool Recover(bool resume=false){
   if(Journal==null||!File.Exists(Journal)||Captured)return false;
   var lines=Local.Lines(Journal);int pos;
   var byId=new Dictionary<string,string>();
   if(lines.Length>2&&lines[0]=="DuoWall5"){
    int count;
    if(!int.TryParse(lines[1],out count)||count<1||count>128||lines.Length<7+count*2)return false;
    for(int i=0;i<count;i++)byId[lines[2+2*i]]=lines[3+2*i];
    lines=lines.Skip(count*2).ToArray();
   }
   if(lines.Length<7||lines[2]!="DvaVida4"||!int.TryParse(lines[3],out pos)||pos<0||pos>5)return false;
   var current=Read();
   // Respect wallpapers changed outside the program after it stopped.
   Func<MonitorInfo,string> expected=m=>{
    if(byId.Count==0)return lines[m.Tall?1:0];
    string value;return byId.TryGetValue(m.Key,out value)?value:"";
   };
   if((api.GetStatus()&2)!=0||!current.Any(m=>expected(m).Length>0)||
      current.Any(m=>expected(m).Length>0&&!string.Equals(m.Wallpaper,expected(m),StringComparison.OrdinalIgnoreCase))){
    ClearJournal();return false;
   }
   if(lines[4]=="slides"){
    uint ms,flags;
    if(lines.Length<8||lines.Length>4007||!uint.TryParse(lines[5],out ms)||ms<1000||!uint.TryParse(lines[6],out flags)||flags>1)return false;
    slides=Recreate(lines.Skip(7).ToArray());interval=ms;options=flags;original=current;
   }else if(lines[4]=="static"&&lines.Length<=69&&lines.Length%2==1){
    var saved=new List<MonitorInfo>();
    for(int i=5;i<lines.Length;i+=2)saved.Add(new MonitorInfo{Id=lines[i],Wallpaper=StaticWallpaper(lines[i+1])});
    original=saved;
   }else return false;
   position=pos;originals=lines.Skip(2).ToArray();
   // During /auto the existing pair stays active. Starting the old Windows
   // slideshow here would race the first Apply, since the shell restores it
   // asynchronously. Keep the original snapshot for the eventual normal exit.
   if(!resume)Restore();
   return true;
  }
  void ClearJournal(){
   if(Journal!=null&&File.Exists(Journal)&&Local.Ordinary(Journal))File.Delete(Journal);
  }
 }
}
