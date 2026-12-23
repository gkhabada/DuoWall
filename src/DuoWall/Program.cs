using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace Duo {
 partial class Program {
  const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run",KeyName="DuoWall";
  static readonly string Exe=Assembly.GetExecutingAssembly().Location;
  static readonly string Home=AppDomain.CurrentDomain.BaseDirectory;
  readonly string profile,config;
  readonly Desktop desktop;
  readonly Options opt=new Options();
  readonly Window window;
  readonly DispatcherTimer timer=new DispatcherTimer();
  readonly SemaphoreSlim decoder=new SemaphoreSlim(1);
  ScreenBoard lib;
  Forms.NotifyIcon tray;
  bool running,quit,loading,folderBusy,testing;
  int ticket;
  DateTime due;
  IntPtr handle;
  const int Hotkey=27114;
  [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint key);
  [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
  [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
  [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int size);
  T Get<T>(string name){return (T)window.FindName(name);}
  Button Btn(string name){return Get<Button>(name);}
  CheckBox Box(string name){return Get<CheckBox>(name);}
  TextBlock Txt(string name){return Get<TextBlock>(name);}
  TextBox Input(string name){return Get<TextBox>(name);}
  RadioButton Radio(string name){return Get<RadioButton>(name);}
  void Status(string text,bool error=false){
   Txt("Status").SetResourceReference(TextBlock.ForegroundProperty,error?"Warning":"Muted");
   Txt("Status").Visibility=string.IsNullOrEmpty(text)?Visibility.Collapsed:Visibility.Visible;
   Txt("Status").Text=text;Txt("Status").ToolTip=text;
  }
  void Fail(Exception e){
   StopMotion();timer.Stop();running=false;++ticket;loading=false;
   Update();Status(L.T("Показ остановлен. ","Slideshow stopped. ")+e.GetBaseException().Message,true);
   if(!window.IsVisible&&!testing&&tray!=null)tray.ShowBalloonTip(4500,"DuoWall",L.T("Откройте настройки, чтобы проверить папки и изображения.","Open settings to check the folders and photos."),Forms.ToolTipIcon.Warning);
  }
  void Guard(Action fn){try{fn();}catch(Exception e){Fail(e);}}
  void Click(string name,Action fn){Btn(name).Click+=(s,e)=>Guard(fn);}
  void Toggle(string name,bool value,Action<bool> fn){
   var c=Box(name);c.IsChecked=value;
   c.Click+=(s,e)=>Guard(()=>{bool b=c.IsChecked==true;try{fn(b);opt.Save(config);}catch{c.IsChecked=!b;throw;}});
  }
  bool? appliedDark;
  void Theme(){
   bool appsDark=DarkPreference("AppsUseLightTheme",false);
   bool dark=opt.Theme==2||opt.Theme==0&&appsDark;
   ApplyBrand(dark,DarkPreference("SystemUsesLightTheme",appsDark));
   if(appliedDark==dark)return;
   appliedDark=dark;
   string[] keys={"Base","Surface","Ink","Muted","Control","Rule","Accent","OnAccent","Tint","Warning","Active","Paused","Outline"};
   string[] colors=dark?
    new[]{"151B20","202930","F4F7F9","B6C5CE","303D46","52636F","8FE0CE","0C302C","203F40","FFB7A7","5BDFB6","FFC66E","43515A"}:
    new[]{"F8FAFC","E9EFF3","15272F","49606E","FFFFFF","9AACB6","00685D","FFFFFF","D5EFE9","A02D16","008563","BC6508","C6D3DA"};
   for(int i=0;i<keys.Length;i++){
    var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+colors[i]));brush.Freeze();window.Resources[keys[i]]=brush;
   }
   if(handle!=IntPtr.Zero){int value=dark?1:0;DwmSetWindowAttribute(handle,20,ref value,4);}
  }
  bool Visible{get{return window.IsVisible&&window.WindowState!=WindowState.Minimized;}}
  bool SettingsOpen{get{return Get<Grid>("Viewer").Visibility!=Visibility.Visible;}}
  void ShowSettings(bool open){
   captureKey=-1;KeyLabels();
   if(!open&&lib!=null&&!folderBusy)FillPaths(opt);
   Get<Grid>("Viewer").Visibility=open?Visibility.Collapsed:Visibility.Visible;
   Get<ScrollViewer>("Prefs").Visibility=open?Visibility.Visible:Visibility.Collapsed;
   Get<ScrollViewer>("KeysPane").Visibility=Visibility.Collapsed;
   var button=Btn("SettingsButton");
   Txt("SettingsIcon").Text=open?"\uE711":"\uE713";
   string label=open?L.T("Закрыть настройки","Close settings"):L.T("Настройки","Settings");
   button.ToolTip=open?label+" (Esc)":label;
   System.Windows.Automation.AutomationProperties.SetName(button,label);
   if(open&&Input("Minutes").Text==opt.Minutes.ToString())IntervalHint(false);
   if(lib!=null)DefaultStatus();
  }
  void Show(){
   bool hidden=!Visible;
   window.Show();window.WindowState=WindowState.Normal;window.Activate();
   if(hidden){Update();if(lib!=null&&!loading)Preview(false);}
  }
  void Unload(){
   displayed=null;
   foreach(var tile in tiles)tile.Image.Source=null;
  }
  int hideGeneration;
  void Hide(){
   IntervalPopup.IsOpen=false;window.Hide();Unload();
   ReleaseImages(++hideGeneration);
  }
  async void ReleaseImages(int generation){
   await Task.Delay(3500);
   if(!quit&&!Visible&&generation==hideGeneration)
    GC.Collect(2,GCCollectionMode.Optimized,false);
  }
  bool NeedsSetup{get{return lib==null&&string.IsNullOrWhiteSpace(opt.Wide)&&string.IsNullOrWhiteSpace(opt.Tall);}}
  void Update(){
   Get<Border>("Welcome").Visibility=NeedsSetup?Visibility.Visible:Visibility.Collapsed;
   for(int i=0;i<3;i++)Radio("Lang"+i).IsEnabled=!loading&&!folderBusy&&!importing;
   Btn("StartFolder").IsEnabled=!folderBusy&&!picking;
   if(tray!=null){
    var caption="DuoWall — "+(running?hold!=null?hold:L.T("показ включён","slideshow on"):desktop.Captured?L.T("пауза","paused"):L.T("предпросмотр","preview"));
    if(tray.Text!=caption)tray.Text=caption;
    if(!Visible)return;
   }
   if(SettingsOpen&&Input("Minutes").Text==opt.Minutes.ToString())IntervalHint(false);
   Btn("Start").IsEnabled=!PlaybackBlocked&&lib!=null&&(lib.Complete||running);
   Btn("Next").IsEnabled=lib!=null&&lib.Complete&&!PlaybackBlocked;
   Btn("Remix").IsEnabled=Btn("Next").IsEnabled;Btn("Import").IsEnabled=!folderBusy&&!importing;
   Btn("Restore").IsEnabled=desktop.Captured;
   Txt("PlayText").Text=running?L.T("Пауза","Pause"):desktop.Captured?L.T("Продолжить","Resume"):L.T("Запустить","Start");
   Txt("PlayIcon").Text=running?"\uE769":"\uE768";
   System.Windows.Automation.AutomationProperties.SetName(Btn("Start"),Txt("PlayText").Text);
   Btn("Start").ToolTip=running?L.T("Приостановить автосмену","Pause the slideshow"):L.T("Установить выбранные обои и включить автосмену","Apply the preview and start the slideshow");
   PlaybackStatus();

   UpdateTiles();
  }
  void DefaultStatus(){
   if(!Visible)return;
   PlaybackStatus();
   if(!SettingsOpen&&lib!=null&&!lib.Complete){
    Status(L.T("Недостаточно разных фото для всех экранов. Добавьте снимки или выберите другую папку.","Not enough different photos for all displays. Add photos or choose another folder."),true);return;
   }
   if(!SettingsOpen&&lib!=null&&opt.Alternate&&lib.Movable==0&&tiles.Count>1){
    Status(L.T("Для смены по очереди нужно свободное фото. Добавьте снимок или выберите одновременную смену.","One-at-a-time mode needs a spare photo. Add a photo or switch all displays at once."));return;
   }
   if(!SettingsOpen&&(lib==null||!lib.Any)){
    Status(L.T("Выберите папку или перетащите фото на нужный экран.","Choose a folder or drop photos onto a display."));return;
   }
   Status("");
  }
  void Schedule(){
   timer.Stop();
   hold=null;waitingApply=false;
   if(running&&Asleep){due=DateTime.Now.AddMinutes(opt.Minutes);Defer(false);return;}
   if(running){timer.Interval=TimeSpan.FromMinutes(opt.Minutes);due=DateTime.Now+timer.Interval;timer.Start();}
  }
  sealed class PhotoError:IOException{
   public readonly string FileName;
   public PhotoError(string file,Exception e):base(e.Message,e){FileName=file;}
  }
  static System.Windows.Media.Imaging.BitmapSource LoadPhoto(string file,int width){
   if(file==null)return null;
   try{return Local.Preview(file,width);}
   catch(Exception e){
    if(e is IOException||e is UnauthorizedAccessException||e is FormatException||e is NotSupportedException||e is ArgumentException||e is COMException)
     throw new PhotoError(file,e);
    throw;
   }
  }
  readonly TransitionPicker transitions=new TransitionPicker();
  WallpaperMotion motion;
  Selection displayed;
  void StopMotion(){
   if(motion!=null){motion.Dispose();motion=null;}
  }
  void SetupTransitions(){
   Radio("Effect"+(int)opt.Motion).IsChecked=true;
   foreach(Transition choice in Enum.GetValues(typeof(Transition))){
    Radio("Effect"+(int)choice).Checked+=(s,e)=>{
     if(opt.Motion==choice)return;
     var old=opt.Motion;
     opt.Motion=choice;StopMotion();
     try{opt.Save(config);}
     catch(Exception error){
      opt.Motion=old;Radio("Effect"+(int)old).IsChecked=true;
      Status(L.T("Не удалось сохранить переход. ","Could not save the transition. ")+error.Message,true);
     }
    };
   }
  }
  async void Preview(bool apply,bool animate=true){
   if(lib==null||quit||layoutMismatch)return;
   var p=lib.Current;int version=++ticket;
   var targets=tiles.ToArray();
   if(apply||!running)StopMotion();
   loading=true;
   try{
    Update();
    if(!Visible&&!apply){loading=false;return;}
    if(apply){
     timer.Stop();
     if(Visible&&!Asleep){
      countdown.Stop();
      Txt("Playback").Text=L.T("Смена обоев…","Changing wallpaper…");
      Txt("Playback").ToolTip=Txt("Playback").Text;
     }
    }
    await decoder.WaitAsync();
    try{
     if(version!=ticket||quit)return;
     bool visible=window.IsVisible&&window.WindowState!=WindowState.Minimized;
     var mode=opt.Motion;
     WallpaperMotion fx=null;
     if(animate&&mode!=Transition.Off&&(apply||(!running&&visible&&displayed!=null&&!displayed.Same(p)))&&
        !Asleep&&WallpaperMotion.Allowed()){
      fx=new WallpaperMotion(transitions.Pick(mode),opt.Fit);
      if(apply&&running&&!testing&&PauseReason()==null)fx.Plan(desktop,p);
     }
     var widths=targets.Select(t=>!visible?0:t.Monitor.Tall?420:targets.Length==1?1150:850).ToArray();
     var images=await Task.Run(()=>{
      var result=targets.Select((t,i)=>LoadPhoto(p.At(t.Monitor),widths[i])).ToArray();
      if(fx!=null)fx.Decode();
      return result;
     });
     if(version!=ticket||quit)return;
     if(opt.Motion!=mode||Asleep)fx=null;
     if(fx!=null){
      motion=fx;
      if(apply&&running&&PauseReason()==null){
       fx.ShowDesktop();
       // Let the old frame reach the compositor before the shell switches.
       if(fx.Screens!=0)await Task.Delay(65);
       if(version!=ticket||quit){fx.Dispose();return;}
       if(motion!=fx)fx=null;
      }
     }
     if(apply&&running){
      string reason=PauseReason();
      if(reason!=null){Defer(true,reason);fx=null;}
      else{if(lib.Complete&&!testing)desktop.Apply(p,opt.Fit);Schedule();}
     }
     bool nowVisible=Visible;
     if(visible&&nowVisible){
      for(int i=0;i<targets.Length;i++){
       var t=targets[i];
       if(fx!=null&&!SettingsOpen&&displayed!=null&&displayed.At(t.Monitor)!=p.At(t.Monitor))
        fx.Preview(t.Photo,t.Image.Source,images[i]);
       t.Image.Source=images[i];
      }
      displayed=p;
     }
     if(fx!=null)fx.Play();
     loading=false;Update();DefaultStatus();
     if(!visible&&nowVisible)Preview(false);
    }finally{decoder.Release();}
   }catch(Exception e){
    if(version==ticket&&!quit){
     StopMotion();var problem=e as PhotoError;
     string bad=problem!=null?problem.FileName:p.Missing();
     if(bad!=null&&invalid.Add(bad)){
      loading=false;Schedule();rescan.Start();
      Status(L.T("Файл недоступен. Обновляю список обоев…","File unavailable. Refreshing wallpapers…"),true);return;
     }
     foreach(var tile in tiles)tile.Image.Source=null;
     Fail(new IOException(L.T("Проверьте файлы или выберите другие обои. ","Check the files or choose other wallpapers. ")+e.Message));
    }
   }
  }
  void Step(bool prev){
   if(lib==null||PlaybackBlocked||!lib.Complete)return;
   var before=lib.Current;lib.Step(prev,requireBoth:!prev);
   if(lib.Current==before){lib.Save();Schedule();Update();DefaultStatus();return;}
   CommitSelection();
  }
  void Play(){
   if(lib==null||PlaybackBlocked)return;
   if(!running&&!lib.Complete){DefaultStatus();return;}
   running=!running;hold=null;waitingApply=false;
   if(!running){timer.Stop();Preview(false);}
   else if(refreshing){selectionPending=true;Update();}
   else Preview(true);
  }
  void Restore(){
   selectionPending=false;
   StopMotion();bool pending=loading;
   ++ticket;loading=false;timer.Stop();running=false;hold=null;waitingApply=false;desktop.Restore();Update();DefaultStatus();
   if(pending&&window.IsVisible)Preview(false);
  }
  void Exit(){
   Restore();quit=true;StopWatch();window.Close();
  }
  void Single(bool tall){
   var monitor=layout.FirstOrDefault(m=>m.Tall==tall);
   if(monitor!=null)Single(monitor);
  }
  void Single(MonitorInfo monitor){
   if(lib==null||PlaybackBlocked||!lib.Complete)return;
   var previous=lib.Current;lib.Single(monitor);
   if(lib.Current!=previous)CommitSelection();
  }
  void SetStartup(bool enable){
   using(var reg=Registry.CurrentUser.CreateSubKey(RunKey)){
    string cmd="\""+Exe+"\" /auto";
    var saved=reg.GetValue(KeyName);
    if(saved!=null&&!String.Equals(saved.ToString(),cmd,StringComparison.OrdinalIgnoreCase))throw new IOException(L.T("Запись автозапуска принадлежит другой копии программы.","Another copy of DuoWall owns the startup entry."));
    if(enable)reg.SetValue(KeyName,cmd);else reg.DeleteValue(KeyName,false);
   }
  }
  void FillPaths(Options options){
   Input("PathWide").Text=options.Wide;Input("PathTall").Text=options.Tall;
  }
  string SavedFolder(string screen){return screen=="Wide"?opt.Wide:opt.Tall;}
  void BindFolderInput(string screen){
   var field=Input("Path"+screen);
   Action commit=()=>{
    if(quit||folderBusy||picking||!SettingsOpen||field.Text==SavedFolder(screen))return;
    if(importing){field.Text=SavedFolder(screen);return;}
    ApplyFolder(screen,field.Text.Trim().Trim('"'));
   };
   field.KeyDown+=(s,e)=>{
    if(e.Key!=System.Windows.Input.Key.Enter)return;
    e.Handled=true;Guard(commit);
   };
   field.LostKeyboardFocus+=(s,e)=>{
    if(e.NewFocus==null)return;
    if(e.NewFocus==Btn("Pick"+screen)){
     if(lib!=null&&!folderBusy)field.Text=SavedFolder(screen);
     return;
    }
    Guard(commit);
   };
  }
  void ApplyFolder(string screen,string path){
   if(folderBusy||importing||quit)return;
   // At startup both saved folders may be missing. Keep the first correction
   // available while the user chooses the second folder.
   if(lib!=null)FillPaths(opt);
   Input("Path"+screen).Text=path;
   if(NeedsSetup){
    var other=Input(screen=="Wide"?"PathTall":"PathWide");
    if(string.IsNullOrWhiteSpace(other.Text))other.Text=path;
   }
   Change(false,false);
  }
  void Pick(string screen){
   if(folderBusy||importing||picking)return;
   using(var dialog=new Forms.FolderBrowserDialog()){
    dialog.Description=screen=="Wide"?L.T("Горизонтальные обои","Landscape wallpapers"):L.T("Вертикальные обои","Portrait wallpapers");dialog.ShowNewFolderButton=false;
    try{dialog.SelectedPath=Local.Folder(SavedFolder(screen));}catch(IOException){}catch(UnauthorizedAccessException){}
    picking=true;
    try{if(dialog.ShowDialog()!=Forms.DialogResult.OK)return;}finally{picking=false;if(pendingLayout)ReloadLayout();}
    ApplyFolder(screen,dialog.SelectedPath);
   }
  }
  void Open(string screen){
   string dir;
   try{dir=Local.Folder(Input("Path"+screen).Text);}
   catch(IOException e){Status(e.Message,true);return;}
   catch(UnauthorizedAccessException){Status(L.T("Нет доступа к папке.","Folder access denied."),true);return;}
   var explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
   using(System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(explorer,"\""+dir.TrimEnd('\\')+"\\.\""){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory})){}
  }
 }
}
