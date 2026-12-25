using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

[assembly: AssemblyTitle("DuoWall")]
[assembly: AssemblyProduct("DuoWall")]
[assembly: AssemblyDescription("Offline wallpapers for multiple displays")]
[assembly: AssemblyVersion("4.0.0.0")]
[assembly: AssemblyFileVersion("6.4.3.0")]
[assembly: System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]

namespace Duo {
 partial class Program {
  Program(string userDir,bool check){
   System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(System.Windows.Threading.Dispatcher.CurrentDispatcher));
   testing=check;desktop=new Desktop(check);
   profile=Local.Folder(userDir);
   ReadLanguage();
   config=Path.Combine(profile,"preferences-v4.txt");
   desktop.Journal=Path.Combine(profile,"desktop-v4.txt");
   string former=Path.Combine(profile,"preferences.txt");
   if(File.Exists(Path.Combine(profile,"preferences-v3.txt")))former=Path.Combine(profile,"preferences-v3.txt");
   bool fresh=!File.Exists(config);
   string warning=null;
   try{if(!fresh||File.Exists(former))opt.Read(!fresh?config:former);}
   catch(Exception){warning=L.T("Не удалось прочитать параметры. Используются исходные настройки.","Could not read settings. Using defaults.");}
   if(fresh)opt.Daylight=true;
   using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
    window=(Window)XamlReader.Load(stream);
   SetupLanguage();SetupWidgets();
   Click("StartFolder",()=>Pick("Wide"));
   window.MaxHeight=Math.Max(530,SystemParameters.WorkArea.Height);
   window.MaxWidth=Math.Max(815,SystemParameters.WorkArea.Width);
   SetupSettingsNavigation();
   Click("SkippedInfo",ShowSkippedList);
   Click("DemoZoom",()=>{
    StopDemo();demoLarge=!demoLarge;
    var box=Get<Border>("DemoBox");
    DockPanel.SetDock(box,demoLarge?Dock.Top:Dock.Left);
    box.HorizontalAlignment=HorizontalAlignment.Left;
    Get<StackPanel>("DemoActions").Margin=demoLarge?new Thickness(0,12,0,0):new Thickness(16,0,0,0);
    box.Width=demoLarge?336:208;box.Height=box.Width*9/16;
    RefreshDemo();
   });
   Click("SettingsButton",()=>{
    ShowSettings(!SettingsOpen);
    if(SettingsOpen)Radio("Nav"+settingsSection).Focus();
   });
   foreach(int t in new[]{0,1,2}){
    var radio=Radio("Theme"+t);radio.IsChecked=opt.Theme==t;
    radio.Checked+=(s,e)=>Guard(()=>{opt.Theme=t;Theme();opt.Save(config);});
   }
   rescan.Tick+=RescanTick;
   InitDisplays();FillPaths(opt);
   foreach(string screen in new[]{"Wide","Tall"}){
    BindFolderInput(screen);
    Click("Pick"+screen,()=>Pick(screen));
    Click("Open"+screen,()=>Open(screen));
   }
   Click("Remix",Remix);Click("Export",ExportSettings);Click("Import",ImportSettings);
   Click("Next",()=>Step(false));
   Click("Start",Play);Click("Restore",ConfirmRestore);
   SetupPlayback();SetupTransitions();
   Toggle("Shuffle",opt.Shuffle,b=>{opt.Shuffle=b;if(lib!=null){lib.Rebase();lib.Save();Update();}});
   Toggle("Daylight",opt.Daylight,b=>opt.Daylight=b);
   Toggle("Colors",opt.Colors,b=>opt.Colors=b);
   Toggle("Quiet",opt.Quiet,b=>opt.Quiet=b);
   Toggle("Battery",opt.Battery,b=>opt.Battery=b);
   SetupKeys();
   ShowSettings(false);
   Toggle("Fit",opt.Fit,b=>{
    opt.Fit=b;ShowFitSample();UpdateMatte();Update();foreach(var t in tiles)PositionWidgets(t);
    if(running)Preview(true);
   });
   if(check){Theme();return;}
   using(var reg=Registry.CurrentUser.OpenSubKey(RunKey))
    Toggle("Auto",reg!=null&&String.Equals(reg.GetValue(KeyName) as string,"\""+Exe+"\" /auto",StringComparison.OrdinalIgnoreCase),SetStartup);
   var menuToggle=Box("MenuNext");
   menuToggle.IsChecked=DesktopMenu.Enabled(Exe);
   menuToggle.Click+=(s,e)=>{
    try{
     bool on=menuToggle.IsChecked==true;
     if(!(on?DesktopMenu.Enable(Exe,L.T("Следующий фон DuoWall","Next DuoWall wallpaper")):DesktopMenu.Remove(Exe)))
      Status(L.T("Команда принадлежит другой копии DuoWall.","Another DuoWall copy owns this command."),true);
    }catch(Exception){Status(L.T("Не удалось изменить меню рабочего стола.","Could not change the desktop menu."),true);}
    finally{menuToggle.IsChecked=DesktopMenu.Enabled(Exe);}
   };
   handle=new WindowInteropHelper(window).EnsureHandle();
   HwndSource.FromHwnd(handle).AddHook(OnMessage);
   Theme();RegisterKeys();
   ObserveSession();
   timer.Tick+=(s,e)=>Guard(OnDue);
   var menu=trayMenu=new Forms.ContextMenuStrip();
   tray=new Forms.NotifyIcon{Icon=icon,Text="DuoWall",ContextMenuStrip=menu,Visible=true};
   tray.DoubleClick+=(s,e)=>Guard(Show);
   window.Closing+=(s,e)=>{
    if(quit)return;
    e.Cancel=true;Hide();
   };
   window.StateChanged+=(s,e)=>{
    if(window.WindowState==WindowState.Minimized){
     Unload();
    }else if(!loading&&window.IsVisible&&displayed==null){Preview(false);}
   };
   window.Closed+=(s,e)=>{
    topology.Stop();StopDemo();ReleaseWidgets();StopMotion();countdown.Stop();StopWatch();EndSessionWatch();ReleaseKeys();
    tray.Dispose();menu.Dispose();icon.Dispose();Application.Current.Shutdown();
   };
   topology.Tick+=CheckDisplays;
   Displays();Update();
   if(warning!=null)Status(warning,true);
  }
  readonly System.Windows.Threading.DispatcherTimer topology=new System.Windows.Threading.DispatcherTimer();
  int displayRetries;
  void DisplayChanged(){
   topology.Stop();displayRetries=3;
   topology.Interval=TimeSpan.FromMilliseconds(350);topology.Start();
  }
  void CheckDisplays(object sender,EventArgs args){
   topology.Stop();if(quit)return;
   try{if(Displays()){Update();ReloadLayout();}}
   catch(Exception e){
    if(displayRetries-->0){topology.Interval=TimeSpan.FromSeconds(1);topology.Start();}
    else Status(e.GetBaseException().Message,true);
   }
  }
  IntPtr OnMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
   if(msg==0x1E)TickWidgets();
   if(msg==0x218||msg==0x2b1)Guard(()=>SessionMessage(msg,wp,lp));
   if(msg==0x312&&wp.ToInt64()>=Hotkey&&wp.ToInt64()<Hotkey+5){Guard(()=>HandleKey(wp.ToInt32()-Hotkey));handled=true;}
   if(msg==0x1A||msg==0x31A||msg==0x7E)ScheduleThemeRefresh();
   if(msg==0x7E||msg==0x219||msg==0x218&&(wp.ToInt64()==18||wp.ToInt64()==7))DisplayChanged();
   if(msg==0x8002&&!testing&&Box("MenuNext").IsChecked==true)Guard(MenuAdvance);
   if(msg==0x8001)window.Dispatcher.BeginInvoke(new Action(()=>Guard(Show)));
   return IntPtr.Zero;
  }
  [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr w,IntPtr l);
  [STAThread] static int Main(string[] args){
   SetProcessDPIAware();
   try{
    bool owner;
    // Share instance signals and the profile with earlier versions during an upgrade.
    using(var mutex=new System.Threading.Mutex(true,@"Local\DvaVidaDesktopWallpaper",out owner)){
     bool next=args.Length==1&&args[0]=="/next";
     if(!owner){
      if(next){
       using(var evt=System.Threading.EventWaitHandle.OpenExisting(DesktopMenu.Signal,System.Security.AccessControl.EventWaitHandleRights.Modify))evt.Set();
       return 0;
      }
      using(var signal=System.Threading.EventWaitHandle.OpenExisting(@"Local\DvaVidaShowWindow"))signal.Set();
      return 0;
     }
     var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
     string local=Local.Folder(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
     string legacy=Path.Combine(local,"DvaVida");
     var dir=Path.Combine(local,"DuoWall");
     if(!Directory.Exists(dir)&&Directory.Exists(legacy)){
      Local.Folder(legacy);
      if(File.Exists(Path.Combine(legacy,"preferences-v4.txt"))||File.Exists(Path.Combine(legacy,"preferences-v3.txt"))||File.Exists(Path.Combine(legacy,"preferences.txt")))dir=legacy;
     }
     Directory.CreateDirectory(dir);
     var program=new Program(dir,false);app.MainWindow=program.window;
     using(var change=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,DesktopMenu.Signal))
     using(var signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\DvaVidaShowWindow")){
      var advance=System.Threading.ThreadPool.RegisterWaitForSingleObject(change,(state,timeout)=>PostMessage(program.handle,0x8002,IntPtr.Zero,IntPtr.Zero),null,-1,false);
      var wait=System.Threading.ThreadPool.RegisterWaitForSingleObject(signal,(state,timeout)=>PostMessage(program.handle,0x8001,IntPtr.Zero,IntPtr.Zero),null,-1,false);
      app.SessionEnding+=(s,e)=>{program.ReleaseWidgets();program.StopMotion();program.quit=true;program.ticket++;try{program.desktop.Restore();}catch{}};
      bool auto=args.Length==1&&args[0]=="/auto";
      try{program.desktop.Recover(auto);}
      catch(Exception){auto=false;MessageBox.Show(L.T("Не удалось вернуть предыдущий фон. Проверьте параметры фона Windows перед запуском показа.","Could not restore the previous wallpaper. Check Windows background settings before starting."),"DuoWall");}
      if(!auto)program.Show();
      program.Change(!File.Exists(program.config),auto,true);
      app.Run();advance.Unregister(null);wait.Unregister(null);
     }
    }
    return 0;
   }catch(System.Threading.WaitHandleCannotBeOpenedException){MessageBox.Show(L.T("Откройте запущенную копию через значок в трее.","Open the running instance from the system tray."),"DuoWall");return 0;}
   catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"DuoWall");return 1;}
  }
 }
}
