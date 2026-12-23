using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Collections.Generic;
using Microsoft.Win32;

namespace Duo {
 partial class Program {
  readonly List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
  readonly DispatcherTimer rescan=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(850)};
  readonly HashSet<string> invalid=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  int pending,retries;
  bool importing,rewatch,picking;
  bool refreshing,selectionPending;
  bool PlaybackBlocked{get{return layoutMismatch||folderBusy&&!refreshing;}}
  // The dispatcher owns the current selection while the worker only reads files.
  // Start(old) merges the latest choice. Decode the final selection just once.
  void CommitSelection(){
   if(refreshing){selectionPending=true;return;}
   lib.Save();Preview(running);
  }
  void StopWatch(){
   rescan.Stop();
   foreach(var w in watchers)w.Dispose();
   watchers.Clear();
  }
  void RequestScan(){
   if(quit||Interlocked.Exchange(ref pending,1)!=0)return;
   window.Dispatcher.BeginInvoke(new Action(()=>{
    Interlocked.Exchange(ref pending,0);
    if(quit)return;
    invalid.Clear();retries=2;rescan.Stop();rescan.Start();
   }));
  }
  void Watch(){
   StopWatch();rewatch=false;
   foreach(string path in lib.Index.Files.Keys){
    var w=new FileSystemWatcher(path){NotifyFilter=NotifyFilters.FileName|NotifyFilters.Size|NotifyFilters.LastWrite,IncludeSubdirectories=false};
    FileSystemEventHandler changed=(o,e)=>{if(Library.Extension(e.FullPath))RequestScan();};
    w.Changed+=changed;w.Created+=changed;w.Deleted+=changed;
    w.Renamed+=(o,e)=>{if(Library.Extension(e.FullPath)||Library.Extension(e.OldFullPath))RequestScan();};
    w.Error+=(o,e)=>{rewatch=true;RequestScan();};
    watchers.Add(w);w.EnableRaisingEvents=true;
   }
  }
  void RescanTick(object sender,EventArgs args){
   if(folderBusy||importing||loading||picking)return;
   rescan.Stop();
   if(lib!=null&&!quit)Change(false,false,false,true);
  }
  async void Change(bool fresh,bool auto,bool startup=false,bool background=false,Options incoming=null,Dictionary<string,string> custom=null){
   if(folderBusy||quit)return;
   // On a fresh profile there is no directory to scan until the first choice.
   if(startup&&NeedsSetup&&incoming==null&&custom==null){
    if(auto&&desktop.Captured)Guard(Restore);
    if(!Visible&&!testing)Show();
    ShowSettings(false);Update();return;
   }
   if(!background)invalid.Clear();
   folderBusy=true;refreshing=background;
   int revision=layoutRevision;
   bool rebuilt=layoutMismatch;
   bool layoutChange=rebuilt&&!Desktop.SameLayout(layout,lib.Slots.Select(s=>s.Monitor).ToList());
   var screens=layout;
   var routes=custom??overrides;
   string a=background?opt.Wide:Input("PathWide").Text.Trim();
   string b=background?opt.Tall:Input("PathTall").Text.Trim();
   try{
    if(!background){
     Get<StackPanel>("FolderSettings").IsEnabled=false;
     Update();Status(L.T("Читаю папки…","Reading folders…"));
    }
    var blocked=new HashSet<string>(invalid,StringComparer.OrdinalIgnoreCase);
    if(!background&&!startup){
     if(a!=opt.Wide)a=Local.Folder(a);
     if(b!=opt.Tall)b=Local.Folder(b);
    }
    var next=await Task.Run(()=>new ScreenBoard(screens,a,b,routes,profile,opt,blocked));
    if(quit)return;
    if(revision!=layoutRevision){
     pendingLayout=false;
     SynchronizationContext.Current.Post(_=>Change(fresh,auto,startup,background,incoming,custom),null);
     return;
    }
    var old=lib;
    next.Start(old);
    if(incoming!=null){
     AcceptSettings(incoming);
     ++ticket;loading=false;running=false;timer.Stop();waitingApply=false;hold=null;
     next.Rebase();
    }else if(custom!=null){SaveOverrides(custom);}
    else if(!startup&&!background){
     var oldWide=opt.Wide;var oldTall=opt.Tall;
     opt.Wide=a;opt.Tall=b;
     try{opt.Save(config);}catch{opt.Wide=oldWide;opt.Tall=oldTall;throw;}
    }
    bool changed=old==null||!next.Current.Same(old.Current);
    lib=next;loadedLayoutRevision=revision;
    if(fresh)opt.Save(config);
    if(!background||rewatch||layoutChange||old==null||watchers.Count!=next.Index.Files.Count||
       watchers.Any(w=>!next.Index.Files.ContainsKey(w.Path)))Watch();
    if(!background){
     FillPaths(opt);
     if(incoming!=null&&SettingsOpen)ShowSettings(false);
    }
    if(startup&&auto&&!next.Any&&desktop.Captured)desktop.Restore();
    if(auto)running=true;
    lib.Save();
    if(changed||startup||layoutChange||incoming!=null||selectionPending)Preview(running,!layoutChange);
    // The scan may return to the same selection with entirely new tiles.
    // Resume an interrupted apply, otherwise preserve the existing deadline.
    else if(rebuilt&&running&&!timer.IsEnabled&&hold==null)Preview(true,false);
    else if(Visible&&(rebuilt||!running))Preview(false,false);
    else DefaultStatus();
    selectionPending=false;
    if(next.Skipped>0&&retries>0){retries--;rescan.Start();}
   }catch(Exception e){
    if(quit)return;
    if(background){
     if(rebuilt&&retries<=0){Fail(e);return;}
     if(retries>0){retries--;rescan.Start();}
     Status(L.T("Не удалось обновить список. ","Could not refresh the list. ")+e.GetBaseException().Message,true);
    }else{
     if(startup&&auto&&desktop.Captured)Guard(Restore);
     if(lib!=null||incoming!=null)FillPaths(opt);
     if(!Visible&&!testing)Show();
     Radio("Nav3").IsChecked=true;
     ShowSettings(true);
     Get<ScrollViewer>("Prefs").ScrollToHome();
     Status(e.GetBaseException().Message+(lib!=null?L.T(" Текущая коллекция сохранена."," Your current collection was kept."):""),true);
    }
   }finally{
    folderBusy=false;refreshing=false;
    if(selectionPending){
     selectionPending=false;
     if(!quit)Guard(CommitSelection);
    }
    if(!quit){
     Get<StackPanel>("FolderSettings").IsEnabled=true;Update();
     if(pendingLayout)ReloadLayout();
    }
   }
  }
  public static bool CopyPhoto(string source,string destination){
   if(!Library.Extension(source))return false;
   Local.Folder(Path.GetDirectoryName(source));
   if(!Local.Ordinary(source)||new FileInfo(source).Length>67108864)return false;
   string dir=Local.Folder(destination),name=Path.GetFileName(source);
   string target=Path.Combine(dir,name);
   if(target.Length>=260||File.Exists(target)||name.IndexOf(':')>=0)return false;
   string temp=Path.Combine(dir,".duo-"+Guid.NewGuid().ToString("N")+".tmp");
   if(temp.Length>=260)return false;
   Local.Decode(source,0);
   using(var src=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read)){
    if(src.Length>67108864)return false;
    using(var dst=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     try{src.CopyTo(dst);}catch{dst.Dispose();File.Delete(temp);throw;}
    }
   }
   try{File.Move(temp,target);return true;}
   finally{if(File.Exists(temp))File.Delete(temp);}
  }
  async void Import(string[] files,MonitorInfo m){
   if(importing||folderBusy||lib==null||files==null)return;
   if(files.Length>100){Status(L.T("Добавляйте не более 100 файлов за раз.","Add up to 100 files at a time."),true);return;}
   importing=true;Update();
   var slot=lib.Find(m);
   if(slot==null){importing=false;Update();return;}
   string dest=slot.Folder;
   Status(L.T("Копирую фотографии…","Copying photos…"));
   try{
    int count=await Task.Run(()=>{
     int copied=0;
     foreach(var file in files){
      try{if(CopyPhoto(file,dest))copied++;}
      catch(IOException){}catch(FormatException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(NotSupportedException){}catch(System.Runtime.InteropServices.COMException){}
     }
     return copied;
    });
    Status(L.T("Добавлено ","Added ")+count+L.T(". Пропущено ",". Skipped ")+(files.Length-count)+L.T(". Существующие файлы не заменены.",". Existing files are unchanged."));
    if(count>0)RequestScan();
   }catch(Exception e){Status(e.GetBaseException().Message,true);}
   finally{importing=false;Update();if(pendingLayout)ReloadLayout();}
  }
  void DropZone(Grid area,MonitorInfo m){
   area.PreviewDragOver+=(s,e)=>{
    e.Effects=lib!=null&&!folderBusy&&!importing&&e.Data.GetDataPresent(DataFormats.FileDrop,false)?DragDropEffects.Copy:DragDropEffects.None;
    e.Handled=true;
   };
   area.PreviewDrop+=(s,e)=>{e.Handled=true;Guard(()=>Import(e.Data.GetData(DataFormats.FileDrop,false) as string[],m));};
  }
  void BrowseFiles(MonitorInfo m){
   var dialog=new OpenFileDialog{Title=L.T("Добавить обои","Add wallpapers"),Multiselect=true,Filter=L.T("Фотографии|*.jpg;*.jpeg;*.png;*.bmp","Photos|*.jpg;*.jpeg;*.png;*.bmp")};
   if(dialog.ShowDialog(window)==true)Import(dialog.FileNames,m);
  }
 }
}
