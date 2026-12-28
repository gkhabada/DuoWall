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
using System.Windows.Media.Animation;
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
   ReleaseWidgets();StopMotion();timer.Stop();running=false;++ticket;loading=false;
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
   string[] keys={"Base","Surface","Ink","Muted","Control","Rule","Accent","OnAccent","Tint","Warning","Active","Paused","Outline","Paper","Well","Edge","SwitchOn"};
   string[] colors=dark?
    new[]{"151B20","202930","F4F7F9","B6C5CE","303D46","52636F","8FE0CE","0C302C","203F40","FFB7A7","5BDFB6","FFC66E","43515A","1E2931","283842","344650","00766B"}:
    new[]{"F8FAFC","E9EFF3","15272F","49606E","FFFFFF","9AACB6","00685D","FFFFFF","D5EFE9","A02D16","008563","BC6508","C6D3DA","FFFFFF","E8EFF4","DAE5EB","00766B"};
   for(int i=0;i<keys.Length;i++){
    var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+colors[i]));brush.Freeze();window.Resources[keys[i]]=brush;
   }
   if(handle!=IntPtr.Zero){int value=dark?1:0;DwmSetWindowAttribute(handle,20,ref value,4);}
  }
  bool Visible{get{return window.IsVisible&&window.WindowState!=WindowState.Minimized;}}
  bool SettingsOpen{get{return Get<Grid>("Viewer").Visibility!=Visibility.Visible;}}
  // Session-only selection. Keep the original controls and their edit handlers alive.
  int settingsSection=-1;
  void SetupSettingsNavigation(){
   var nav=Get<StackPanel>("SettingsNav");
   for(int i=0;i<nav.Children.Count;i++){
    int index=i;
    Radio("Nav"+i).Checked+=(s,e)=>Guard(()=>SelectSection(index));
   }
   // System stays selected while its shortcuts subpage is open.
   Radio("Nav4").Click+=(s,e)=>{
    if(Get<ScrollViewer>("KeysPane").IsVisible)Guard(BackFromKeys);
   };
   nav.PreviewKeyDown+=(s,e)=>{
    var key=e.Key;
    if(key!=System.Windows.Input.Key.Up&&key!=System.Windows.Input.Key.Down)return;
    int delta=key==System.Windows.Input.Key.Up?-1:1;
    var link=Radio("Nav"+((settingsSection+delta+nav.Children.Count)%nav.Children.Count));
    e.Handled=true;
    if(link.Focus())link.IsChecked=true;
   };
   Radio("Nav0").IsChecked=true;
  }
  void SelectSection(int index){
   StopDemo();
   if(settingsSection>=0)Get<Border>("Group"+settingsSection).Visibility=Visibility.Collapsed;
   settingsSection=index;
   Get<Border>("Group"+index).Visibility=Visibility.Visible;
   if(!SettingsOpen)return;
   if(Get<ScrollViewer>("KeysPane").IsVisible)ShowSettings(true);
   else RefreshSettingsSection();
   Get<ScrollViewer>("Prefs").ScrollToHome();
   FadeSettings();
  }
  void RefreshSettingsSection(){
   if(settingsSection==0)ShowFitSample();
   if(settingsSection==1&&Input("Minutes").Text==opt.Minutes.ToString())IntervalHint(false);
   if(settingsSection==2)RefreshDemo();
  }
  void FadeSettings(){
   var content=Get<Grid>("SettingsContent");
   content.BeginAnimation(UIElement.OpacityProperty,null);
   if(!content.IsVisible||Asleep||!WallpaperMotion.Allowed())return;
   content.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.72,1,TimeSpan.FromMilliseconds(140)){
    FillBehavior=FillBehavior.Stop,EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}
   });
  }
  bool demoLarge;
  void ShowFitSample(){
   var sample=Get<Image>("FitSample");
   if(sample.Source==null)sample.Source=SampleScene(true);
   sample.Stretch=opt.Fit?Stretch.Uniform:Stretch.UniformToFill;
   Txt("FitCaption").Text=opt.Fit?L.T("Вписать · возможны поля","Fit · may show margins"):L.T("Заполнить · края обрезаются","Fill · edges may be cropped");
  }
  void ShowSettings(bool open){
   if(open&&editing)EditWidgets(false);
   StopDemo();
   Txt("BrandTitle").Text=open?L.T("Настройки","Settings"):"DuoWall";
   captureKey=-1;KeyLabels();
   if(!open&&lib!=null&&!folderBusy)FillPaths(opt);
   Get<Grid>("Viewer").Visibility=open?Visibility.Collapsed:Visibility.Visible;
   Get<Grid>("SettingsContent").BeginAnimation(UIElement.OpacityProperty,null);
   Get<Grid>("SettingsPage").Visibility=VisibleIf(open);
   Get<ScrollViewer>("Prefs").Visibility=VisibleIf(open);
   Get<ScrollViewer>("KeysPane").Visibility=Visibility.Collapsed;
   var button=Btn("SettingsButton");
   Txt("SettingsIcon").Text=open?"\uE711":"\uE713";
   string label=open?L.T("Закрыть настройки","Close settings"):L.T("Настройки","Settings");
   button.ToolTip=open?label+" (Esc)":label;
   System.Windows.Automation.AutomationProperties.SetName(button,label);
   Btn("WidgetsButton").Visibility=open?Visibility.Collapsed:Visibility.Visible;
   TickWidgets();
   if(open)RefreshSettingsSection();
   if(lib!=null)DefaultStatus();
  }
  void Show(){
   bool hidden=!Visible;
   window.Show();window.WindowState=WindowState.Normal;window.Activate();
   if(hidden){Update();if(lib!=null&&!loading)Preview(false);}
  }
  void Unload(){
   displayed=null;
   if(showStyles)Styles(false);
   StopDemo();TickWidgets();
   foreach(var tile in tiles)tile.Image.Source=null;
   if(editing)UpdateWidgetArt();
  }
  int hideGeneration;
  void Hide(){
   CloseTown();IntervalPopup.IsOpen=false;window.Hide();Unload();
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
   Btn("WidgetsButton").IsEnabled=!NeedsSetup&&tiles.Count>0;
   Btn("StartFolder").IsEnabled=!folderBusy&&!picking;
   if(tray!=null){
    SyncTrayLabels();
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
   if(!SettingsOpen&&WidgetWarning())return;
   if(widgets.Damaged){Status(WidgetReadError,true);return;}
   if(widgets.Partial||widgets.Restored){
    Status(widgets.Partial?L.T("Часть записей виджетов повреждена. Проверьте раскладку экранов.","Some widget entries are damaged. Check your displays."):
     L.T("Виджеты загружены из резервной копии. Проверьте раскладку.","Widgets loaded from backup. Check your layout."),true);return;
   }
   if(widgets.Changed||widgets.BackupWarning){
    Status(widgets.Changed?L.T("Настройки отличаются от копии до обновления. Проверьте их.","Settings differ from the pre-update copy. Review them."):
     L.T("Проверьте доступ к резервной копии настроек.","Check access to the settings backup."),true);return;
   }
   if(widgets.Ambiguous){
    Status(L.T("Несколько похожих мониторов. Проверьте виджеты нового экрана.","Similar displays detected. Check widgets on the new display."),true);return;
   }
   if(!SettingsOpen&&!editing&&!running&&!NeedsSetup&&lib!=null&&lib.Complete){
    Status(desktop.Captured?L.T("Выбранные фото появятся на рабочем столе после нажатия «Продолжить».","Click Resume to put the selected photos on your desktop."):
     L.T("Чтобы установить выбранные обои и включить автосмену, нажмите «Запустить».","Click Start to apply these wallpapers and start the slideshow."));return;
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
   CancelShortcut();
   EndWidgetTones();
   if(motion!=null){motion.Dispose();motion=null;}
  }
  Transition lastEffect=Transition.Random;
  void SetupTransitions(){
   var toggle=Box("EditorTransition");
   toggle.IsChecked=opt.Motion!=Transition.Off;
   toggle.Click+=(s,e)=>Radio("Effect"+(int)(toggle.IsChecked==true?lastEffect:Transition.Off)).IsChecked=true;
   Radio("Effect"+(int)opt.Motion).IsChecked=true;
   foreach(Transition choice in Enum.GetValues(typeof(Transition))){
    Radio("Effect"+(int)choice).Checked+=(s,e)=>{
     if(opt.Motion==choice){toggle.IsChecked=choice!=Transition.Off;return;}
     var old=opt.Motion;
     opt.Motion=choice;StopMotion();StopDemo();RefreshDemo();
     try{opt.Save(config);if(choice==Transition.Off)lastEffect=old;}
     catch(Exception error){
      opt.Motion=old;Radio("Effect"+(int)old).IsChecked=true;
      Status(L.T("Не удалось сохранить переход. ","Could not save the transition. ")+error.Message,true);
     }
     toggle.IsChecked=opt.Motion!=Transition.Off;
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
        !Asleep&&(testing||WallpaperMotion.Allowed())){
      fx=new WallpaperMotion(transitions.Pick(mode),opt.Fit);
      if(apply&&running&&!testing&&PauseReason()==null)fx.Plan(desktop,p);
     }
     UpdateMatte();
     var sample=targets.Select(t=>visible?(t.Options.Any||editing):
      t.Options.Any&&(appliedPhotos==null||appliedPhotos.At(t.Monitor)!=p.At(t.Monitor)||!shellLights.ContainsKey(t.Monitor.Id))).ToArray();
     var lights=new WidgetLight[targets.Length];
     var depth=targets.Select(t=>t.Options.Clock&&t.Options.Depth).ToArray();
     var widths=targets.Select((t,i)=>!visible?(sample[i]?(depth[i]?384:80):0):t.Monitor.Tall?420:targets.Length==1?1150:850).ToArray();
     var images=await Task.Run(()=>{
      var result=targets.Select((t,i)=>LoadPhoto(p.At(t.Monitor),widths[i])).ToArray();
      for(int i=0;i<result.Length;i++)if(sample[i]&&result[i]!=null)lights[i]=SampleLight(result[i],depth[i]);
      if(fx!=null)fx.Decode();
      return result;
     });
     if(version!=ticket||quit)return;
     if(opt.Motion!=mode||Asleep)fx=null;
     bool revealing=false;
     bool previewChange=visible&&Visible&&!SettingsOpen&&displayed!=null;
     if(fx!=null){
      motion=fx;
      if(apply&&running&&lib.Complete&&PauseReason()==null)fx.ShowDesktop();
      if(previewChange){
       for(int i=0;i<targets.Length;i++){
        var t=targets[i];
        if(displayed.At(t.Monitor)!=p.At(t.Monitor))fx.Preview(t.Photo,t.Image.Source,images[i]);
       }
      }
      if(fx.Screens!=0){
       try{
        StartWidgetTones(fx,targets,lights,p,true,true,previewChange);
        revealing=await fx.RevealDesktop();
       }finally{EndWidgetTones();}
       if(version!=ticket||quit){fx.Dispose();return;}
       if(motion!=fx||!revealing)fx=null;
      }
     }
     if(apply&&running){
      string reason=PauseReason();
      if(reason!=null){Defer(true,reason);if(fx!=null)fx.Dispose();fx=null;}
      else{
       if(lib.Complete&&!testing){
        if(desktop.Apply(p,opt.Fit,layout)){
         StartWidgetTones(fx,targets,lights,p,false,true,false);
         Applied(p,targets,lights);
        }else{StopMotion();fx=null;ReleaseWidgets();DisplayChanged();}
       }
       Schedule();
      }
     }
     bool nowVisible=Visible;
     if(visible&&nowVisible){
      if(!revealing&&previewChange)StartWidgetTones(fx,targets,lights,p,false,false,true);
      for(int i=0;i<targets.Length;i++){
       var t=targets[i];
       t.Image.Source=images[i];
       t.Light=lights[i];PositionWidgets(t);
      }
      displayed=p;
     }
     if(fx!=null){fx.Finished+=RunPendingShortcut;fx.Play();}
     if(editing&&visible&&nowVisible)UpdateWidgetArt();
     if(SettingsOpen&&nowVisible)RefreshDemo();
     TickWidgets();loading=false;Update();DefaultStatus();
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
   if(!running){CancelShortcut();timer.Stop();Preview(false);}
   else if(refreshing){selectionPending=true;Update();}
   else Preview(true);
  }
  void Restore(){
   selectionPending=false;
   StopMotion();bool pending=loading;
   ++ticket;loading=false;timer.Stop();running=false;hold=null;waitingApply=false;ReleaseWidgets();desktop.Restore();Update();DefaultStatus();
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
