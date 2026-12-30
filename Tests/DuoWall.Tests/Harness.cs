using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Controls;

namespace Duo {
 partial class Desktop {
  internal Desktop(IDesktopWallpaper shell,string journal){api=shell;Journal=journal;}
 }
 sealed class TestWallpaper:IDesktopWallpaper {
  public string[] Files;
  public int Disabled;
  public TestWallpaper(string left,string right){Files=new[]{left,right};}
  public void SetWallpaper(string id,string path){
   if(String.IsNullOrEmpty(path)||!File.Exists(path))throw new IOException("Invalid restore path");
   Files[id=="left"?0:1]=path;
  }
  public string GetWallpaper(string id){return Files[id=="left"?0:1];}
  public string GetMonitorDevicePathAt(uint i){return i==0?"left":"right";}
  public uint GetMonitorDevicePathCount(){return 2;}
  public RectNative GetMonitorRECT(string id){
   int x=id=="left"?0:1920;
   return new RectNative{Left=x,Right=x+1920,Bottom=1080};
  }
  public void SetBackgroundColor(uint color){throw new NotSupportedException();}
  public uint GetBackgroundColor(){return 0x135724;}
  public void SetPosition(int pos){}
  public int GetPosition(){return 4;}
  public uint GetStatus(){return 0;}
  public void Enable(bool enabled){
   if(enabled)throw new NotSupportedException();
   Disabled++;Files=new[]{"",""};
  }
  public void SetSlideshow(IntPtr items){throw new NotSupportedException();}
  public IntPtr GetSlideshow(){throw new NotSupportedException();}
  public void SetSlideshowOptions(uint options,uint ms){throw new NotSupportedException();}
  public void GetSlideshowOptions(out uint options,out uint ms){throw new NotSupportedException();}
  public void AdvanceSlideshow(string id,int dir){throw new NotSupportedException();}
 }
 partial class Program {
  static void CheckRestore655(string root){
   string dir=Fixtures(root,"restore-655",1,3);
   string photo=Path.Combine(dir,"photo1.bmp"),left=Path.Combine(dir,"photo2.bmp"),right=Path.Combine(dir,"photo3.bmp");
   string missing=Path.Combine(dir,"gone.bmp");
   foreach(string old in new[]{missing,"",photo}){
    var shell=new TestWallpaper(old,old);
    var file=Path.Combine(dir,"journal-"+Guid.NewGuid().ToString("N"));
    var desk=new Desktop(shell,file);
    var layout=desk.Read();
    var next=new Selection(layout,m=>m.Id=="left"?left:right);
    Assert(desk.Apply(next,false,layout)&&shell.Files.SequenceEqual(new[]{left,right}),"first apply");
    var saved=File.ReadAllLines(file);
    Assert(!saved.Contains(missing)&&saved.Last()==(old==photo?photo:""),"safe baseline");
    shell.Enable(false);
    Assert(desk.Apply(next,false,layout)&&shell.Files.SequenceEqual(new[]{left,right}),"solid mid-show");
    desk.Journal=null;desk.Restore();
    Assert(shell.Files.All(f=>f==(old==photo?photo:""))&&shell.Disabled==(old==photo?1:2),"restore mode");
    shell.Files=new[]{left,right};
    var resume=new Desktop(shell,file);
    Assert(resume.Recover(true),"resume journal");
    resume.Journal=null;resume.Restore();
    Assert(shell.Files.All(f=>f==(old==photo?photo:"")),"restore after resume");
   }
   var mixed=new TestWallpaper(photo,missing);
   var journal=Path.Combine(dir,"mixed.txt");
   var controller=new Desktop(mixed,journal);
   var screens=controller.Read();
   var pair=new Selection(screens,m=>m.Id=="left"?left:right);
   Assert(controller.Apply(pair,false,screens),"mixed baseline");
   controller.Journal=null;controller.Restore();
   Assert(mixed.Files.SequenceEqual(new[]{photo,right})&&mixed.Disabled==0,"keep valid original");
   var stale=File.ReadAllLines(journal);
   stale[stale.Length-3]=missing;
   File.WriteAllLines(Path.Combine(dir,"stale.txt"),stale);
   mixed.Files=new[]{left,right};
   controller=new Desktop(mixed,Path.Combine(dir,"stale.txt"));
   Assert(controller.Recover(true),"old journal with missing original");
   controller.Journal=null;controller.Restore();
   Assert(mixed.Disabled==1,"old journal solid fallback");
   mixed.Files=new[]{photo,photo};
   var invalid=new Selection(screens,m=>missing);
   bool rejected=false;
   try{controller.Apply(invalid,false,screens);}catch(IOException){rejected=true;}
   Assert(rejected&&!controller.Captured&&mixed.Files.All(f=>f==photo),"missing new file still rejected");
   // Only the old picture may be missing. Do not ignore a blocked path or a failed journal write.
   controller=new Desktop(mixed,Path.Combine(dir,"blocked.txt"));
   mixed.Files=new[]{photo+":stream",photo};
   rejected=false;
   try{controller.Apply(pair,false,screens);}catch(IOException){rejected=true;}
   Assert(rejected&&!controller.Captured&&mixed.Files[0]==photo+":stream","blocked path rejected");
   mixed.Files=new[]{missing,missing};
   controller.Journal=Path.Combine(dir,"absent","journal.txt");
   rejected=false;
   try{controller.Apply(pair,false,screens);}catch(IOException){rejected=true;}
   Assert(rejected&&mixed.Files.All(f=>f==missing),"journal errors still block changes");
   Console.WriteLine("6.5.5: photo, solid, external change, stale original, mixed restore and recovery OK");
  }
 }
 sealed partial class WidgetFace {
  // Test-only access. The production build does not include this file.
  internal ClockGroup DigitTimelineForTest{get{return digits.Group;}}
  internal AnimationClock[] ToneClocksForTest{get{return new[]{outgoing,incoming};}}
 }
 partial class Program {
  static int checks;
  static void Assert(bool b,string tag){checks++;if(!b)throw new Exception(tag);}
  static void Pump(int ms){
   var f=new DispatcherFrame();var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
   t.Tick+=(s,e)=>{t.Stop();f.Continue=false;};t.Start();Dispatcher.PushFrame(f);
  }
  void Wait(){
   var start=Stopwatch.StartNew();
   do{Pump(20);}while((folderBusy||loading||decoder.CurrentCount==0)&&start.ElapsedMilliseconds<90000);
   Assert(!folderBusy&&!loading&&lib!=null,"timeout "+Txt("Status").Text);
  }
  static MonitorInfo M(string id,int x,int y,bool tall=false){
   return new MonitorInfo{Id=id,X=x,Y=y,W=tall?1080:1920,H=tall?1920:1080};
  }
  void Capture(string name){
   Pump(120);window.UpdateLayout();
   var root=(FrameworkElement)window.Content;
   var bmp=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
   bmp.Render(root);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
   using(var file=File.Open(Path.Combine(profile,name+".png"),FileMode.CreateNew))png.Save(file);
   Console.WriteLine(name+" "+bmp.PixelWidth+"x"+bmp.PixelHeight);
  }
  void LayoutShot(string name,int width,int height,int theme,MonitorInfo[] screens,params int[] wanted){
   lib=null;window.Width=width;window.Height=height;
   Radio("Theme"+theme).IsChecked=true;
   SetLayout(screens.ToList());Update();
   Change(false,false,true);Wait();
   Assert(lib.Complete&&tiles.Count==screens.Length,"incomplete "+name+" "+Txt("Status").Text);
   for(int i=0;i<tiles.Count;i++){
    var s=lib.Find(tiles[i].Monitor);
    for(int k=0;k<100&&!Path.GetFileName(s.File).StartsWith(wanted[i].ToString("000")+" ");k++)lib.Single(tiles[i].Monitor);
   }
   Preview(false,false);Wait();
   Assert(tiles.All(t=>t.Image.Source!=null),"loaded previews");
   Capture(name);
   Assert(tiles.All(t=>t.Frame.ActualWidth>0&&Math.Abs(t.Frame.Width/t.Frame.Height-t.Monitor.W/(double)t.Monitor.H)<.001),"preview ratio");
   Assert(tiles.All(t=>t.Change.IsVisible==(screens.Length>1)),"individual actions");
   Assert((string)Btn("Next").Content==AllLabel,"group button");
  }
  static string Fixtures(string root,string name,int start,int count){
   var dir=Directory.CreateDirectory(Path.Combine(root,name)).FullName;
   for(int i=start;i<start+count;i++){
    var pixels=Enumerable.Repeat(0xff000000u+(uint)i*123937u,32*20).ToArray();
    var bmp=BitmapSource.Create(32,20,96,96,PixelFormats.Bgra32,null,pixels,32*4);
    var encoder=new BmpBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
    using(var file=File.Open(Path.Combine(dir,"photo"+i+".bmp"),FileMode.CreateNew))encoder.Save(file);
   }
   return dir;
  }
  static void Distinct(ScreenBoard board){
   var ids=board.Slots.Select(s=>board.Index.Key(s.File)).ToArray();
   Assert(board.Complete,"incomplete set");Assert(ids.Distinct().Count()==ids.Length,"duplicate");
  }
  void Regression501(string root,string wide,string tall,string one,string two){
   var a=M("left",0,0);var b=M("right",1920,0);var v=M("vertical",1920,-480,true);
   var o=new Options{Shuffle=false,Daylight=false,Colors=false,Alternate=false};
   var routes=new Dictionary<string,string>();
   var queue=Directory.CreateDirectory(Path.Combine(root,"rejoin")).FullName;
   Func<MonitorInfo[],ScreenBoard,ScreenBoard> load=(set,old)=>{
    var board=new ScreenBoard(set.ToList(),wide,wide,routes,queue,o,new HashSet<string>());
    board.Start(old);board.Save();Distinct(board);return board;
   };
   foreach(var right in new[]{b,v}){
    var both=new[]{a,right};
    var first=load(both,null);
    var alone=load(new[]{right},first);
    alone.Single(right);alone.Save();
    Assert(alone.Current.At(right)==first.Current.At(a),"reconnect collision precondition");
    var back=load(both,alone);
    Assert(back.Current.At(right)==alone.Current.At(right),"reconnect displaced active monitor");
    var saved=load(both,null);
    Assert(saved.Current.Same(back.Current),"reconnect not persisted");
    var before=saved.Current;
    saved.Single(a);saved.Step(true);
    Assert(saved.Current.Same(before),"undo single");
    saved.Step(false);Distinct(saved);
    Assert(both.All(m=>saved.Current.At(m)!=before.At(m)),"partial redo for group");
    var group=saved.Current;
    saved.Step(true);saved.Step(false);
    Assert(saved.Current.Same(group),"complete redo lost");
    saved.Single(right);saved.Step(true);saved.AdvanceTimer();Distinct(saved);
    Assert(both.All(m=>saved.Current.At(m)!=group.At(m)),"partial redo on timer");
   }
   routes[a.Key]=one;routes[b.Key]=two;
   var fixedOnly=load(new[]{b},null);
   var forced=load(new[]{a,b},fixedOnly);
   Assert(forced.Current.At(b)!=fixedOnly.Current.At(b)&&forced.Current.At(b).EndsWith("2.bmp"),"required reassignment");
   // A returning screen can take a different photo from another returning
   // screen without disturbing the live monitor, even across cloned files.
   var live=M("live",3840,0);
   var other=M("other",1920,0);
   routes.Clear();
   routes[a.Key]=Fixtures(root,"two-three",2,2);
   routes[other.Key]=two;
   var onlyLive=load(new[]{live},null);
   var triple=load(new[]{a,other,live},onlyLive);
   Assert(triple.Current.At(live)==onlyLive.Current.At(live)&&triple.Current.At(a).EndsWith("3.bmp"),"unnecessary displacement");
   // Local-only validation must still reject non-local syntax and bogus images.
   bool rejected=false;
   try{Local.Folder(@"\\invalid\wallpapers");}catch(IOException){rejected=true;}
   Assert(rejected,"network path accepted");
   var bad=Fixtures(root,"invalid-images",40,1);
   File.WriteAllBytes(Path.Combine(bad,"wrong.jpg"),new byte[200]);
   var index=new PhotoIndex(new[]{bad},root,new HashSet<string>());
   Assert(index.Skipped==1&&index.Files[bad].Length==1,"invalid image accepted");
   routes.Clear();
   opt.Wide=wide;opt.Tall=tall;FillPaths(opt);lib=null;
   var original=new List<MonitorInfo>{a,v};
   SetLayout(original);ReloadLayout();Wait();
   Play();Wait();
   foreach(var temporary in new[]{new List<MonitorInfo>{a},new List<MonitorInfo>{a,v,M("extra",3000,0)}}){
    var prior=lib.Current;var deadline=due;
    SetLayout(temporary);ReloadLayout();
    Assert(folderBusy,"expected scan in progress");
    SetLayout(original);ReloadLayout();Pump(100);Wait();
    Assert(!layoutMismatch&&lib.Current.Same(prior)&&tiles.Count==2,"return to existing layout");
    Assert(tiles.All(t=>t.Image.Source!=null),"blank after interrupted scan");
    Assert(running&&timer.IsEnabled&&deadline==due,"countdown reset on interrupted scan");
   }
   // An interrupted apply stops the timer while decoding. Reload must resume it.
   Assert(decoder.Wait(0),"decoder already busy");
   try{
    Step(false);
    Assert(loading&&!timer.IsEnabled,"expected pending apply");
    SetLayout(new List<MonitorInfo>{a});ReloadLayout();SetLayout(original);ReloadLayout();
   }finally{decoder.Release();}
   Pump(100);Wait();
   Assert(running&&timer.IsEnabled&&tiles.All(t=>t.Image.Source!=null),"interrupted apply");
   Hide();
   SetLayout(new List<MonitorInfo>{a});ReloadLayout();SetLayout(original);ReloadLayout();Pump(100);Wait();
   Assert(!Visible&&running&&timer.IsEnabled&&tiles.All(t=>t.Image.Source==null),"background reload");
   window.Show();Update();Preview(false);Wait();
   Assert(tiles.All(t=>t.Image.Source!=null),"reopen previews");
   Play();Wait();Assert(!running,"pause before layout change");
   SetLayout(new List<MonitorInfo>{a});ReloadLayout();SetLayout(original);ReloadLayout();Pump(100);Wait();
   Assert(!running&&!timer.IsEnabled&&tiles.All(t=>t.Image.Source!=null),"paused reconnect");
   Console.WriteLine("5.0.1: overlapping scans, history, timer, reconnect and constrained folders OK");
  }
  static BitmapSource Swatch(uint color){
   return BitmapSource.Create(1,1,96,96,PixelFormats.Bgra32,null,new[]{0xff000000u|color},4);
  }
  static void CheckPalette(){
   var grey=PhotoTone.Sample(Swatch(0x828282));
   var near=PhotoTone.Sample(Swatch(0x868183));
   var white=PhotoTone.Sample(Swatch(0xfafafa));
   var red=PhotoTone.Sample(Swatch(0xff0010));
   var blue=PhotoTone.Sample(Swatch(0x1010ff));
   var orange=PhotoTone.Sample(Swatch(0xfe4000));
   var pale=PhotoTone.Sample(Swatch(0x805050));
   Assert(grey.Similarity(near)>grey.Similarity(white),"neutral brightness");
   Assert(red.Similarity(orange)>red.Similarity(blue),"warmth and hue wrap");
   Assert(red.Similarity(orange)>red.Similarity(pale),"saturation");
   foreach(var a in new[]{grey,near,white,red,blue,orange,pale}){
    var copy=PhotoTone.Parse(a.Encode());
    Assert(copy!=null&&copy.Similarity(a)==100,"cache round trip");
    Assert(a.Similarity(red)==red.Similarity(a),"asymmetric affinity");
   }
   Assert(PhotoTone.Parse(new string('!',28))==null,"bad palette entry");
  }
  static void Queues520(string root,string wide,string tall){
   var a=M("queue-a",0,0);var b=M("queue-b",1920,0,true);var c=M("queue-c",3000,0);
   var o=new Options{Shuffle=true,Daylight=true,Colors=true};
   var routes=new Dictionary<string,string>();
   Func<MonitorInfo[],ScreenBoard> make=set=>new ScreenBoard(set.ToList(),wide,tall,routes,root,o,new HashSet<string>());
   foreach(var set in new[]{new[]{a},new[]{a,b}}){
    var board=make(set);board.Start(null);
    var seen=set.Select(m=>new HashSet<string>{board.Current.At(m)}).ToArray();
    int samples=board.Index.Colors.Samples;
    for(int k=0;k<600;k++){
     var before=board.Current;
     o.Alternate=k%3==0;
     if(k%3==1)board.Single(set[k%set.Length]);
     else board.AdvanceTimer();
     Distinct(board);
     Assert(!board.Current.Same(before),"unchanged at cycle boundary");
     for(int i=0;i<set.Length;i++){
      var m=set[i];var file=board.Current.At(m);
      if(file==before.At(m)){
       Assert(k%3!=2,"partial group change");continue;
      }
      if(seen[i].Count==board.Find(m).Deck.Length)seen[i].Clear();
      Assert(seen[i].Add(file),"early repeat after mixed actions or restart");
     }
     Assert(board.Index.Colors.Samples==samples,"decoded while selecting");
     if(k==16||k==201){
      board.Save();var again=make(set);again.Start(null);
      Assert(board.Current.Same(again.Current),"restore mixed queues");
      board=again;samples=board.Index.Colors.Samples;
     }
    }
   }
   // A landscape + portrait pair uses the legacy queue format. Switching
   // formats must not lose the round on a display that remains connected.
   var h=M("stay",0,0);var v=M("plug",1920,0,true);
   var plugHome=Directory.CreateDirectory(Path.Combine(root,"hotplug-round")).FullName;
   Func<MonitorInfo[],ScreenBoard> plug=set=>new ScreenBoard(set.ToList(),wide,tall,routes,plugHome,o,new HashSet<string>());
   var duo=plug(new[]{h,v});duo.Start(null);
   var used=new HashSet<string>{duo.Current.At(h)};
   for(int k=0;k<4;k++){duo.Single(h);used.Add(duo.Current.At(h));}
   duo.Save();
   var solo=plug(new[]{h});solo.Start(duo);
   Assert(solo.Find(h).Used.SetEquals(used),"round lost on unplug");
   solo.Single(h);
   Assert(used.Add(solo.Current.At(h)),"repeat while unplugged");
   var back=plug(new[]{h,v});back.Start(solo);
   Assert(back.Current.At(h)==solo.Current.At(h),"current lost on replug");
   back.Save();var resumed=plug(new[]{h,v});resumed.Start(null);
   while(used.Count<9){
    resumed.Single(h);
    Assert(used.Add(resumed.Current.At(h)),"repeat after replug and restart");
   }
   var pairHome=Directory.CreateDirectory(Path.Combine(root,"changed-partner")).FullName;
   var priorPair=new Library(wide,tall,pairHome,o,new HashSet<string>());
   priorPair.Start(null);
   priorPair.Single(false);priorPair.Single(false);
   var otherChanged=new Library(wide,tall,pairHome,o,new HashSet<string>{priorPair.Current.Tall});
   otherChanged.Start(priorPair);
   Assert(otherChanged.Current.Wide==priorPair.Current.Wide&&otherChanged.Current.Tall!=priorPair.Current.Tall,
    "rescan replaced the wrong display");
   Assert(otherChanged.Shown(false).SetEquals(priorPair.Shown(false))&&otherChanged.Shown(false).Count==3,
    "partner folder change lost an unchanged queue");
   // The two blue displays should outweigh the first red display.
   var group=make(new[]{a,b,c,M("queue-d",4920,0,true)});
   group.Start(null);
   var colors=group.Index.Colors;
   var target=group.Find(a);
   foreach(var f in target.Deck)colors.Add(f,null,Swatch(0xff0000));
   var candidate=target.Deck.Last(f=>group.Slots.All(s=>s.File!=f));
   colors.Add(candidate,null,Swatch(0x0000ff));
   foreach(var s in group.Slots.Skip(1))colors.Add(s.File,null,Swatch(s.Monitor==b?0xff0000u:0x0000ffu));
   o.Daylight=false;o.Shuffle=false;
   group.Single(a);
   Assert(target.File==candidate,"only the first display considered");
   o.Colors=false;o.Shuffle=true;
   var triple=make(new[]{a,c,M("extra-queue",4000,0)});triple.Start(null);
   var pool=triple.Slots[0].Deck.Where(f=>triple.Slots.All(s=>s.File!=f)).Take(3).ToArray();
   foreach(var slot in triple.Slots)
    slot.Used=new HashSet<string>(slot.Deck.Except(new[]{pool[0],slot==triple.Slots[0]?pool[1]:pool[2]}));
   triple.Step(false);Distinct(triple);
   Assert(triple.Current.At(a)==pool[1]&&triple.Slots.All(s=>pool.Contains(s.File)),"avoidable repeat in shared folder");
   var shared=make(new[]{a,c});shared.Start(null);
   var left=shared.Find(a);var right=shared.Find(c);
   string blocked=right.File;
   left.Used=new HashSet<string>(left.Deck.Where(f=>f!=blocked));
   shared.Single(a);
   Assert(left.Deferred.Contains(blocked),"blocked image forgotten");
   shared.Save();shared=make(new[]{a,c});shared.Start(null);
   shared.Single(c);shared.Single(a);
   Assert(shared.Current.At(a)==blocked,"missed deferred image after restart");
   var hidden=new HashSet<string>{shared.Current.At(a)};
   var reduced=new ScreenBoard(new List<MonitorInfo>{a,c},wide,tall,routes,root,o,hidden);
   reduced.Start(shared);Distinct(reduced);
   Assert(!hidden.Contains(reduced.Current.At(a))&&reduced.Find(a).Deck.Length==8,"removed photo reused");
   var restored=make(new[]{a,c});restored.Start(reduced);Distinct(restored);
   Assert(restored.Find(a).Deck.Length==9,"restored file missing");
   // A saved queue must never treat an old index as a trusted path.
   string changed=Fixtures(root,"replacement",101,3);
   routes[a.Key]=changed;
   var prior=make(new[]{a});prior.Start(null);prior.Save();
   var original=prior.Current.At(a);
   // Simulate a rename by substituting an exact copy in the scan.
   var renamed=Path.Combine(changed,"replacement.bmp");
   File.Copy(original,renamed);
   var refreshed=new ScreenBoard(new List<MonitorInfo>{a},wide,tall,routes,root,o,new HashSet<string>{original});
   refreshed.Start(prior);
   var shown=new HashSet<string>();
   for(int k=0;k<3;k++){
    Assert(refreshed.Current.At(a)!=original&&shown.Add(refreshed.Current.At(a)),"stale path after rename");
    refreshed.Step(false);
   }
   Assert(shown.Contains(renamed),"renamed file not in rotation");
   Console.WriteLine("5.2: palette, shared, deferred and mixed display queues OK");
  }
  void SendShortcut(int index){
   bool handled=false;
   activeKeys[index]=true;
   OnMessage(IntPtr.Zero,0x312,new IntPtr(Hotkey+index),IntPtr.Zero,ref handled);
   Assert(handled,"WM_HOTKEY ignored");
  }
  void WidgetSafetyChecks(WidgetLight white,WidgetLight black){
   var margin=new Rect(0,0,10,5);
   Assert(black.Bright(margin,100,1000,true,WidgetLight.Matte(0xffffff)),"white Windows margin");
   Assert(!white.Bright(margin,100,1000,true,WidgetLight.Matte(0)),"black Windows margin");
   Assert(!FitsWidget(2400,2200)&&FitsWidget(1000,2200),"widget size limit");
   string dir=Directory.CreateDirectory(Path.Combine(profile,"widget-read")).FullName;
   var file=Path.Combine(dir,"widgets-v64.txt");
   var a=M("saved-a",0,0);var b=M("saved-b",1920,0);
   var store=new WidgetStore(dir);
   store.Save(a,new WidgetOptions{Clock=true,Style=4});
   store.Save(b,new WidgetOptions{Calendar=true,Format=2});
   var original=File.ReadAllText(file);
   using(var lockedFile=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None)){
    store=new WidgetStore(dir);Assert(store.Damaged,"locked profile");
   }
   bool rejected=false;
   try{store.Save(a,new WidgetOptions());}catch(IOException){rejected=true;}
   Assert(rejected&&original==File.ReadAllText(file),"unreadable file overwritten");
   Assert(store.Recover()&&store.Get(a).Style==4,"settings not recovered");
   store.Save(a,new WidgetOptions{Style=3});
   Assert(new WidgetStore(dir).Get(b).Calendar,"second display lost");
   var malformed=Directory.CreateDirectory(Path.Combine(profile,"invalid-widgets")).FullName;
   var invalidFile=Path.Combine(malformed,"widgets-v6.txt");
   File.WriteAllText(invalidFile,original+"invalid");
   store=new WidgetStore(malformed);rejected=false;
   try{store.Recover();}catch(IOException){rejected=true;}
   Assert(store.Damaged&&rejected&&File.ReadAllText(invalidFile)==original+"invalid","damaged profile overwritten");
  }
  void WidgetUpgrade651(){
   var root=Directory.CreateDirectory(Path.Combine(profile,"upgrade651")).FullName;
   var dir=Directory.CreateDirectory(Path.Combine(root,"DvaVida")).FullName;
   Directory.CreateDirectory(Path.Combine(root,"DuoWall"));
   string file=Path.Combine(dir,"widgets-v64.txt");
   var a=M(@"\\?\DISPLAY#DEL4098#old",0,0);
   var b=M(@"\\?\DISPLAY#GSM1234#other",1920,0,true);
   var fresh=M(@"\\?\DISPLAY#DEL4098#new",1000,0,true);
   var x=new WidgetOptions{Style=17,Clock=false,Calendar=true,Sun=true,Prayers=true,DigitEffect=3};
   x.Styles[1]=10;x.Scale[1]=25;x.BackgroundOpacity[2]=43;x.Position[0]=new Point(.75,.11);
   var y=new WidgetOptions{Style=4,Clock=true,Calendar=false,Analog=true};
   string first=a.Key+"|"+x.Encode(),second=b.Key+"|"+y.Encode();
   File.WriteAllLines(file,new[]{first,second});
   File.WriteAllText(Path.Combine(dir,"preferences-v4.txt"),"before");
   File.WriteAllText(Path.Combine(dir,"other.txt"),"not a setting");
   // An older version's snapshot and verification marker must not suppress the new backup.
   string previous=Path.Combine(dir,"settings-before-6.5.1.bin");
   File.WriteAllBytes(previous,new byte[]{42});
   File.WriteAllBytes(Path.Combine(dir,"settings-checked-6.5.1.txt"),new byte[]{1});
   Assert(WidgetSnapshot.Profile(root)==dir,"empty directory shadowed legacy profile");
   WidgetSnapshot.Prepare(dir);
   var snap=WidgetSnapshot.Load(dir);
   Assert(File.ReadAllBytes(previous).SequenceEqual(new byte[]{42}),"previous snapshot changed");
   Assert(snap.Count==2&&snap["widgets-v64.txt"].SequenceEqual(File.ReadAllBytes(file)),"bounded upgrade snapshot");
   File.WriteAllText(Path.Combine(dir,"preferences-v4.txt"),"after");
   File.WriteAllText(file,first+"\r\n"+b.Key+"|v4:1");
   WidgetSnapshot.Prepare(dir);
   var store=new WidgetStore(dir);
   Assert(store.Changed&&store.Partial&&store.Restored&&!store.Damaged&&
    store.Get(a).Encode()==x.Encode()&&store.Get(b).Encode()==y.Encode(),"snapshot restore one display");
   Assert(File.ReadAllText(Path.Combine(dir,"preferences-v4.txt"))=="after"&&File.ReadAllText(file).EndsWith("v4:1"),"startup wrote user settings");
   store.Bind(new[]{a,b});
   y.Style=16;store.Save(b,y);
   Assert(File.ReadAllText(Path.Combine(dir,"widgets-rejected-v64.txt")).EndsWith("v4:1"),"preserve rejected source");
   File.WriteAllText(file,first);
   store=new WidgetStore(dir);
   Assert(!store.Changed&&store.Restored&&store.Get(b).Encode()==y.Encode(),"newest mirror wins over upgrade snapshot");
   store.Bind(new[]{b,fresh});
   Assert(store.Get(fresh).Encode()==x.Encode()&&!store.Ambiguous,"display id changed after rotation");
   x.Styles[0]=12;store.Save(fresh,x);
   store=new WidgetStore(dir);store.Bind(new[]{a,b});
   Assert(store.Get(a).Encode()==x.Encode()&&store.Get(b).Encode()==y.Encode(),"reconnected original display");
   store.Bind(new[]{a,fresh});
   Assert(store.Ambiguous&&store.Get(fresh).Style!=12&&store.Get(a).Style==12,"ambiguous active display");
   store.Save(fresh,new WidgetOptions{Clock=true,Style=8});
   var third=M(@"\\?\DISPLAY#DEL4098#third",0,0);
   store=new WidgetStore(dir);store.Bind(new[]{third});
   Assert(store.Ambiguous&&store.Get(third).Style!=12&&store.Get(third).Style!=8,"ambiguous historical displays");
   store.Bind(new[]{fresh,a});
   Assert(store.Get(a).Style==12&&store.Get(fresh).Style==8,"exact match beats model");
   var bytes=File.ReadAllBytes(file);
   File.WriteAllText(file,"");
   store=new WidgetStore(dir);
   Assert(store.Restored&&store.Get(a).Encode()==x.Encode()&&store.Get(b).Encode()==y.Encode(),"empty profile restored");
   string missing=Directory.CreateDirectory(Path.Combine(root,"missing")).FullName;
   File.WriteAllBytes(Path.Combine(missing,"widgets-good-v1.txt"),bytes);
   store=new WidgetStore(missing);
   Assert(store.Restored&&store.Get(a).Encode()==x.Encode()&&!store.Damaged,"missing primary");
   string partial=Directory.CreateDirectory(Path.Combine(root,"partial")).FullName;
   string path=Path.Combine(partial,"widgets-v64.txt");
   File.WriteAllBytes(path,System.Text.Encoding.UTF8.GetBytes(first+"\r\n"+second+"\r\n"+second+"\r\n").Concat(new byte[]{255}).ToArray());
   store=new WidgetStore(partial);
   Assert(!store.Damaged&&store.Partial&&store.Get(a).Style==17&&store.Get(b).Style!=4,"duplicate and invalid UTF8 isolation");
   File.WriteAllText(path,first+"\r\n"+b.Key+"|v7:newer");
   bool blocked=false;
   try{store.Save(a,x);}catch(IOException){blocked=true;}
   Assert(blocked&&store.Damaged&&File.ReadAllText(path).EndsWith("newer"),"external edit protection");
   store=new WidgetStore(partial);
   Assert(store.Damaged&&store.Get(a).Style==17,"unknown format must be read only");
   string archive=Path.Combine(dir,WidgetSnapshot.Name);
   var invalid=File.ReadAllBytes(archive);invalid[invalid.Length-1]^=1;
   File.WriteAllBytes(archive,invalid);
   blocked=false;try{WidgetSnapshot.Load(dir);}catch(IOException){blocked=true;}
   Assert(blocked,"snapshot integrity");
   string fallback=Directory.CreateDirectory(Path.Combine(root,"fallback")).FullName;
   var source=Path.Combine(fallback,"widgets-v64.txt");
   File.WriteAllLines(source,new[]{first,second});
   WidgetSnapshot.Prepare(fallback);
   File.WriteAllText(source,first);
   File.WriteAllText(Path.Combine(fallback,"widgets-good-v1.txt"),"invalid");
   var recovery=new WidgetStore(fallback);
   Assert(recovery.BackupWarning&&recovery.Restored&&recovery.Get(b).Style==4&&recovery.Get(a).Style==17,"snapshot fallback after corrupt mirror");
   string clean=Directory.CreateDirectory(Path.Combine(root,"clean")).FullName;
   Assert(WidgetSnapshot.Profile(clean)==Path.Combine(clean,"DuoWall"),"clean profile path");
   var empty=new WidgetStore(clean);
   Assert(!empty.BackupWarning&&!empty.Damaged&&!empty.Restored&&!File.Exists(Path.Combine(clean,WidgetSnapshot.Name)),"clean install");
   string noWrite=Directory.CreateDirectory(Path.Combine(root,"protected")).FullName;
   var blockedFile=Path.Combine(noWrite,"widgets-v64.txt");
   File.WriteAllText(blockedFile,first+"\r\ncorrupt");
   File.WriteAllText(Path.Combine(noWrite,"widgets-rejected-v64.txt"),"original");
   var protectedStore=new WidgetStore(noWrite);
   blocked=false;
   try{protectedStore.Save(a,y);}catch(IOException){blocked=true;}
   Assert(blocked&&File.ReadAllText(blockedFile)==first+"\r\ncorrupt","never overwrite a different rescue copy");
   var timer=Stopwatch.StartNew();
   for(int i=0;i<10000;i++)store.Get(a);
   Console.WriteLine("6.5.1: upgrade, per-display recovery, conflict handling and 10000 lookups in {0} ms OK",timer.ElapsedMilliseconds);
  }
  void Cities630(){
   var speed=Stopwatch.StartNew();
   for(int i=0;i<100;i++)DayTimes.Search(i%2==0?"mos":"каз",false,new int[0]).ToArray();
   Console.WriteLine("6.3: 100 city searches in {0} ms",speed.ElapsedMilliseconds);
   var start=new DateTime(2026,1,1);
   int locations=0,years=0,night=0,flagged=0;
   var empty=new int[0];
   var moscow=DayTimes.Search("МОСКВА",true,empty).First();
   var kazan=DayTimes.Search("kazan",true,empty).First();
   var ufa=DayTimes.Search("ufa",false,empty).First();
   Assert(moscow.Id==635&&kazan.Id==386&&ufa.Id==1051,"stable location codes");
   Assert(moscow.Prayer(start,0)==397&&moscow.Prayer(start,3)==969&&moscow.Prayer(start,4)==1102,"Moscow source");
   Assert(kazan.Prayer(start.AddYears(1),0)==403&&kazan.Prayer(start.AddYears(1),3)==921,"Tatarstan mosque times");
   Assert(DayTimes.Get(679).Prayer(start,1)==750,"Nizhny Novgorod noon");
   Assert(!DayTimes.Search("Сочи",true,empty).Any()&&!DayTimes.Get(935).HasPrayers&&DayTimes.Get(935).Prayer(start,0)<0,"no borrowed schedule");
   Assert(ufa.Prayer(start,0)==458&&ufa.Prayer(start.AddYears(1),0)==458&&ufa.Prayer(start.AddYears(1),2)==912,"Ufa Fajr, not suhur");
   Assert(DayTimes.Search("Башкортостан",true,empty).Count()==21,"Bashkortostan");
   Assert(DayTimes.Search("Благовещенск",true,empty).Single().Offset==5,"do not mix with Amur");
   Assert(DayTimes.Search("st. petersburg",true,empty).First().Id==861&&DayTimes.Search("СПб",true,empty).First().Id==861,"Petersburg");
   Assert(DayTimes.Search("хунзах",true,empty).First().Id==0&&DayTimes.Search("Tatarstan",true,empty).Count()==44,"region");
   Assert(DayTimes.Search("Киров",true,empty).First().Id==442,"same city name, different region");
   var stamp=new DateTime(2026,12,31,20,30,0,DateTimeKind.Utc);
   Assert(moscow.Local(stamp).Day==31&&ufa.Local(stamp).Day==1&&ufa.Local(stamp).Hour==1,"location day");
   int wait;
   Assert(moscow.Next(start.AddYears(1).AddMinutes(-1),out wait)<0&&!moscow.Covers(start.AddYears(1)),"expired table");
   Assert(kazan.Next(start.AddYears(1).AddMinutes(-1),out wait)==5&&wait==404,"year rollover");
   Assert(!kazan.Covers(start.AddYears(2))&&kazan.Prayer(start.AddYears(2),0)<0,"Tatarstan expiry");
   int rise,set;
   for(int id=0;id<DayTimes.Count;id++){
    var city=DayTimes.Get(id);
    Assert(city.Id==id&&city.Offset>=2&&city.Offset<=12,"zone");
    for(int i=0;i<366;i++){
     city.Solar(new DateTime(2028,1,1).AddDays(i),out rise,out set);
     Assert(rise>=-180&&set<=1620&&rise<=set&&set-rise<=1440,"solar boundary");
    }
    if(!city.HasPrayers)continue;
    locations++;
    if(id<27)continue;
    for(int y=0;y<2;y++){
     if(!city.Covers(start.AddYears(y)))continue;
     years++;
     for(int i=0;i<365;i++){
      var day=start.AddYears(y).AddDays(i);
      int prior=-1;
      for(int k=0;k<5;k++){
       int value=city.Prayer(day,k);
       if(value<0){Assert(k==1&&city.Next(day.AddHours(11),out wait)<0,"do not guess Dhuhr");flagged++;continue;}
       Assert(value>prior&&value<(k==4?1560:1440),"prayer chronology");
       prior=value;
      }
      if(prior>=1440){
       night++;
       Assert(city.Next(day.AddMinutes(1439),out wait)==4&&wait==prior-1439,"before midnight");
       Assert(city.Next(day.AddMinutes(prior-1),out wait)==4&&wait==1,"after midnight");
       Assert(city.Next(day.AddMinutes(prior),out wait)==0&&wait>0,"night to dawn");
      }
     }
    }
   }
   Assert(flagged==781&&DayTimes.Get(737).Prayer(new DateTime(2027,2,1),1)==-1,"zenith conflict");
   Assert(kazan.Prayer(start.AddYears(1),1)==720,"annual DUM RT source");
   Assert(DayTimes.Count==1155&&locations==110&&years==148&&night>0,"catalog coverage");
   var polar=DayTimes.Get(639);
   polar.Solar(new DateTime(2026,6,21),out rise,out set);Assert(set-rise==1440,"midnight sun");
   polar.Solar(new DateTime(2026,12,21),out rise,out set);Assert(set==rise,"polar night");
   var home=Directory.CreateDirectory(Path.Combine(profile,"cities630")).FullName;
   var mon=M("oldcity",0,0);
   var migration=Directory.CreateDirectory(Path.Combine(profile,"widget-profile-63")).FullName;
   var priorFile=Path.Combine(migration,"widgets-v63.txt");
   var screen=M("profile-63",0,0);
   const string sample="11,2,0,1,1,0,0,1,0,1,9000,1100,9000,3200,1,1,2,2,0,0,4,5,9000,5500,9000,7700,0,0";
   File.WriteAllText(priorFile,screen.Key+"|"+sample);
   var migrated=new WidgetStore(migration);var user=migrated.Get(screen).Copy();
   Assert(!migrated.Damaged&&user.Styles.All(id=>id==11)&&user.Scale.Select(i=>WidgetOptions.Sizes[i]).SequenceEqual(new[]{60,75,115,130}),"6.3 sizes");
   user.Styles[1]=2;user.Colors[2]=4;migrated.Save(screen,user);
   Assert(new WidgetStore(migration).Get(screen).Encode()==user.Encode()&&File.ReadAllText(priorFile)==screen.Key+"|"+sample,"6.3 safe upgrade");
   var prev=Path.Combine(home,"widgets-v61.txt");
   var legacy=new WidgetOptions{City=10,Sun=true,Prayers=true};
   string old=mon.Key+"|2,1,4,0,0,0,0,1,0,7,5000,2700,5000,5900,1,1,0,0,"+legacy.City+",0,3,6,5000,8300,7800,7400";
   File.WriteAllText(prev,old);
   var store=new WidgetStore(home);var options=store.Get(mon).Copy();
   Assert(!store.Damaged&&options.City==10&&options.SunCity==10,"6.2 city migration");
   Assert(options.Analog&&options.Styles.All(id=>id==2)&&options.Colors.All(id=>id==4),"legacy widget styles");
   Assert(options.Scale.Select(i=>WidgetOptions.Sizes[i]).SequenceEqual(new[]{60,150,100,150}),"legacy size migration");
   foreach(int id in new[]{0,2,3,6,7,5,7,ufa.Id})options.ChooseCity(id,false);
   options.ChooseCity(moscow.Id,true);store.Save(mon,options);
   var loaded=new WidgetStore(home).Get(mon);
   Assert(File.ReadAllText(prev)==old&&loaded.City==635&&loaded.SunCity==1051&&loaded.Recent.SequenceEqual(new[]{635,1051,7,5,6}),"migration and recents");
   Assert(DayTimes.Search("",true,loaded.Recent).Take(2).Select(x=>x.Id).SequenceEqual(new[]{635,1051}),"recent filtering");
   var corrupt=loaded.Encode().Split(',');
   corrupt[18]="935";Assert(WidgetOptions.Parse(string.Join(",",corrupt))==null,"invalid prayer city");
   corrupt[18]="635";corrupt[26]="99999";Assert(WidgetOptions.Parse(string.Join(",",corrupt))==null,"invalid sun city");
   corrupt[26]="0";corrupt[28]=corrupt[29];Assert(WidgetOptions.Parse(string.Join(",",corrupt))==null,"duplicate history");
   Console.WriteLine("6.3: {0} places, {1} schedules, {2} dated years, {3} after-midnight cases OK",DayTimes.Count,locations,years,night);
  }
  void CheckPlacePicker(int city){
   var picker=Btn("PlacePicker");picker.UpdateLayout();
   var name=Txt("PlaceName");var arrow=Txt("PlaceArrow");
   double left=name.TranslatePoint(new Point(),picker).X;
   double right=picker.ActualWidth-arrow.TranslatePoint(new Point(arrow.ActualWidth,0),picker).X;
   Assert(name.Text==DayTimes.Get(city).Name&&name.TextAlignment==TextAlignment.Left,"city name left aligned");
   Assert(left>=10&&left<=15&&Math.Abs(left-right)<=1&&arrow.ActualWidth>0,"city picker balanced insets");
   Assert(name.ActualWidth>0&&name.TranslatePoint(new Point(name.ActualWidth,0),arrow).X<=-6,"city and arrow separated");
  }
  void Picker630(){
   var before=selected.Options.Copy();
   CheckPlacePicker(before.City);
   Assert(Txt("PlaceDetail").Text==L.T("Муфтият РД","Dagestan Muftiate"),"prayer caption shows only the source");
   ChooseTown();var query=Get<TextBox>("TownQuery");var list=Get<ListBox>("TownList");
   Pump(30);Assert(list.Items.Count==110,"prayer list");
   query.Text="Moscow";Pump(30);Assert(list.Items.Count==1,"English search");
   UseTown(list.SelectedItem as TownRow);
   Assert(townTile==null&&selected.Options.City==635&&selected.Options.SunCity==before.SunCity,"prayer choice");
   Assert(Txt("PlaceDetail").Text==L.T("ЦДУМ России","Central DUM of Russia"),"source caption follows city");
   CheckPlacePicker(635);
   ChooseTown();query.Text="Татарстан";Pump(60);Capture("prayer-cities-630");
   query.Text="Сочи";Assert(list.Items.Count==0,"missing city");
   BackFromWidgets();Assert(editing&&townTile==null,"escape location only");
   Choose(selected,2,true);ChooseTown();Pump(60);
   Assert(list.Items.Count==DayTimes.Count&&list.ItemContainerGenerator.ContainerFromIndex(500)==null,"virtual city list");
   Capture("solar-cities-630");
   query.Text="камчат";Pump(30);Assert(list.Items.Count>0,"region search");
   query.Text="Екатеринбург";Pump(30);Assert(((TownRow)list.SelectedItem).Place.Id==310,"keyboard selection");
   query.Text="Уфа";Pump(30);UseTown(list.SelectedItem as TownRow);
   CheckPlacePicker(1051);
   var persisted=new WidgetStore(profile).Get(selected.Monitor);
   Assert(persisted.City==635&&persisted.SunCity==1051&&persisted.Recent.SequenceEqual(new[]{1051,635}),"two widgets saved independently");
   Modify(o=>{o.City=before.City;o.SunCity=before.SunCity;o.Recent=before.Recent;});
   Choose(selected,3);
  }
  void Widgets610(){
   Cities630();
   var start=new DateTime(2026,1,1);
   int missing=0;
   for(int city=0;city<DayTimes.LegacyCount;city++){
    var place=DayTimes.Get(city);
    for(int i=0;i<365;i++){
     var day=start.AddDays(i);
     int rise,set;
     place.Solar(day,out rise,out set);
     Assert(rise>180&&rise<500&&set>920&&set<1300&&rise<set,"solar range "+i);
     int prev=-1;
     for(int k=0;k<5;k++){
      int at=place.Prayer(day,k);
      if(at<0){missing++;Assert(city!=0,"missing Khunzakh");continue;}
      Assert(at>prev&&at<1440,"prayer order "+city);
      prev=at;
      Assert(place.Prayer(new DateTime(2028,day.Month,day.Day),k)==at,"leap shift");
     }
    }
   }
   var town=DayTimes.Get(0);
   int wait;
   Assert(missing>0&&town.Prayer(new DateTime(2028,2,29),0)==-1&&town.Next(new DateTime(2028,2,28,23,59,0),out wait)<0,"missing date");
   Assert(town.Prayer(new DateTime(2026,12,21),3)==987&&town.Prayer(start,0)==344,"Hunzah data");
   Assert(town.Next(start.AddMinutes(343),out wait)==0&&wait==1,"one minute to dawn");
   Assert(town.Next(start.AddMinutes(344),out wait)==1,"sunrise counted as prayer");
   Assert(town.Next(start.AddMinutes(-1),out wait)==5&&wait==345,"year boundary");
   Assert(DayTimes.Get(1).Next(new DateTime(2026,4,1),out wait)==-1,"suspicious dawn shown");
   var old=WidgetOptions.Parse("1,1,1,0,0,1,1,1,3,1,0,0,0,0");
   Assert(old!=null&&!old.Sun&&!old.Depth&&!old.Prayers&&old.Scale.Length==4,"legacy widget parser");
   var home=Directory.CreateDirectory(Path.Combine(profile,"legacy-widget")).FullName;
   var legacy=Path.Combine(home,"widgets-v6.txt");var mon=M("old",0,0);
   string line=mon.Key+"|1,1,1,1,0,1,1,1,3,1,0,0,0,0";
   File.WriteAllText(legacy,line);
   var store=new WidgetStore(home);
   var saved=store.Get(mon);Assert(saved.Clock&&saved.Twelve&&!store.Damaged,"legacy migration");
   saved.Sun=saved.Prayers=saved.Depth=true;saved.City=26;store.Save(mon,saved);
   Assert(File.ReadAllText(legacy)==line&&new WidgetStore(home).Get(mon).Encode()==saved.Encode(),"migration changed original");
   Assert(WidgetOptions.Parse(saved.Encode()+",0")==null,"unknown widget fields");
   var gray=new byte[320*180];int viable=0;
   for(int x=0;x<320;x++)for(int y=0;y<180;y++)gray[y*320+x]=(byte)(y<80+Math.Abs(x-160)*.15?224:50);
   var ridge=Horizon.Detect(BitmapSource.Create(320,180,96,96,PixelFormats.Gray8,null,gray,320));
   Assert(ridge!=null&&Horizon.Detect(Swatch(0xffffff))==null,"ridge classification");
   for(int y=0;y<120;y++)if(ridge.Mask(new Rect(60,y,200,64),new Size(224,108),320,180,false)!=null)viable++;
   Assert(viable>0&&viable<20,"unreadable clock allowed");
   var landscape=BitmapSource.Create(320,180,96,96,PixelFormats.Gray8,null,gray,320);
   var sample=new WidgetLight(landscape,true);
   var depth=new WidgetOptions{Clock=true,Depth=true,Sun=true};
   var box=depth.Bounds(0,320,180,sample,false);
   var effect=new WidgetFace();
   effect.Configure(depth,0,sample,box,320,180,false,0);
   Assert(!effect.Hidden&&box.Top>0&&depth.Bounds(2,320,180,sample,false).Top>=box.Bottom,"skyline snap");
   effect.Configure(depth,0,null,box,320,180,false,0);
   Assert(effect.Hidden,"unusable skyline showed clock");
   new Random(331).NextBytes(gray);
   Assert(Horizon.Detect(BitmapSource.Create(320,180,96,96,PixelFormats.Gray8,null,gray,320))==null,"noise detected as skyline");
   Array.Clear(gray,0,gray.Length);
   Assert(Horizon.Detect(BitmapSource.Create(320,180,96,96,PixelFormats.Gray8,null,gray,320))==null,"flat photo");
   const string exe=@"C:\Test User\DuoWall.exe";
   var kind=Microsoft.Win32.RegistryValueKind.String;
   Assert(DesktopMenu.Matches("\""+exe+"\" /next",kind,exe)&&!DesktopMenu.Matches(exe+" /next",kind,exe)&&!DesktopMenu.Matches(DesktopMenu.Command(exe)+" /extra",kind,exe),"menu ownership");
   bool invalid=false;try{DesktopMenu.Command("%TEMP%\\DuoWall.exe");}catch(IOException){invalid=true;}
   Assert(invalid,"shell expansion");
   for(int id=1;id<=WidgetOptions.StyleCount;id++)foreach(bool portrait in new[]{true,false})for(int mode=0;mode<3;mode++){
    var opts=new WidgetOptions{Sun=true,Prayers=true,Clock=true,SunMode=mode,PrayerMode=mode};
    opts.Preset(id,portrait);
    for(int i=2;i<4;i++){
     var face=new WidgetFace();
     var sz=opts.Natural(i);
     face.Set(opts,i,portrait,new DateTime(2026,12,21,12,48,0,DateTimeKind.Utc));
     face.Measure(sz);face.Arrange(new Rect(sz));
     var image=new RenderTargetBitmap((int)sz.Width,(int)sz.Height,96,96,PixelFormats.Pbgra32);
     image.Render(face);
     Assert(WidgetOptions.Parse(opts.Encode()).Encode()==opts.Encode(),"new option round trip");
     for(int size=0;size<8;size++){
      opts.Scale[i]=size;
      double w=portrait?300:640,h=portrait?640:300;
      Assert(new Rect(0,0,w,h).Contains(opts.Bounds(i,w,h)),"new widget outside");
     }
    }
   }
   Console.WriteLine("6.1: all 27 calendars, sunrise, leap dates, depth, migration and "+WidgetOptions.StyleCount+" styles OK. Flagged prayer entries: "+missing);
  }
  // Optional contact sheets use the real faces and geometry on a synthetic backdrop.
  static void ThemeSheet(string dir,bool tall){
   int w=tall?480:960,h=tall?854:540,cols=4;
   var sheet=new Canvas{Width=w*cols,Height=h*((WidgetOptions.StyleCount+cols-1)/cols),Background=Brushes.Black};
   for(int id=1;id<=WidgetOptions.StyleCount;id++){
    var tile=new Canvas{Width=w-3,Height=h-3,ClipToBounds=true,
     Background=new LinearGradientBrush(Color.FromRgb(65,84,108),Color.FromRgb(14,32,45),90)};
    Canvas.SetLeft(tile,w*((id-1)%cols));Canvas.SetTop(tile,h*((id-1)/cols));sheet.Children.Add(tile);
    var all=new WidgetOptions{Clock=true,Calendar=true,Sun=true,Prayers=true,Style=id,Format=2,SunMode=2,PrayerMode=2};
    var plan=ThemeLayouts.Preview(all,id,w,h,null,false);
    var name=new TextBlock{Text=id.ToString("00")+"  "+WidgetOptions.Name(id),FontSize=17,Foreground=Brushes.White,Margin=new Thickness(9,5,0,0)};
    tile.Children.Add(name);
    for(int i=0;i<4;i++){
     var r=plan.Bounds(i,w,h);
     var face=new WidgetFace{Width=r.Width,Height=r.Height};
     face.Set(plan,i,false,new DateTime(2026,12,23,15,48,0));
     Canvas.SetLeft(face,r.Left);Canvas.SetTop(face,r.Top);tile.Children.Add(face);
    }
   }
   sheet.Measure(new Size(sheet.Width,sheet.Height));sheet.Arrange(new Rect(0,0,sheet.Width,sheet.Height));
   var bmp=new RenderTargetBitmap((int)sheet.Width/2,(int)sheet.Height/2,48,48,PixelFormats.Pbgra32);
   bmp.Render(sheet);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
   using(var output=File.Open(Path.Combine(dir,tall?"themes-tall.png":"themes-wide.png"),FileMode.CreateNew))png.Save(output);
  }
  static void CheckMonthCards(){
   foreach(int id in new[]{5,6,7,15,16})foreach(bool light in new[]{true,false}){
    var o=new WidgetOptions{Calendar=true,Format=2,Style=id};
    var sz=o.Natural(1);
    var face=new WidgetFace();
    // Monday through Sunday, with the 31st in the sixth row.
    face.Set(o,1,light,new DateTime(2026,8,31));
    face.Measure(sz);face.Arrange(new Rect(sz));
    var image=new RenderTargetBitmap((int)sz.Width,(int)sz.Height,96,96,PixelFormats.Pbgra32);
    image.Render(face);
    var pixel=new byte[4];
    foreach(int x in new[]{25,199})foreach(int y in new[]{19,179}){
     image.CopyPixels(new Int32Rect(x,y,1,1),pixel,4,0);
     Assert(pixel[3]>160,"missing month card corner "+id);
    }
   }
  }
  static DrawingGroup RenderWidget(WidgetOptions o,int part,bool light,DateTime at){
   var face=new WidgetFace();
   var sz=o.Natural(part);
   face.Set(o,part,light,at);
   face.Measure(sz);face.Arrange(new Rect(sz));
   return VisualTreeHelper.GetDrawing(face);
  }
  static double CardRadius(WidgetOptions o,int part,bool light){
   Drawing first=RenderWidget(o,part,light,new DateTime(2026,8,31));
   while(first is DrawingGroup)first=((DrawingGroup)first).Children[0];
   var card=((GeometryDrawing)first).Geometry as RectangleGeometry;
   Assert(card!=null&&card.RadiusX>0&&card.RadiusX==card.RadiusY,"card corners "+o.Style+"/"+part);
   return card.RadiusX;
  }
  static byte[] DigitFrame(WidgetFace face,Size size){
   face.Measure(size);face.Arrange(new Rect(size));
   var bmp=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);
   bmp.Render(face);
   var pixels=new byte[bmp.PixelWidth*bmp.PixelHeight*4];
   bmp.CopyPixels(pixels,bmp.PixelWidth*4,0);
   return pixels;
  }
  static void CheckDigitEffects(){
   var at=new DateTime(2026,12,24);
   for(int style=1;style<=WidgetOptions.StyleCount;style++)
   for(int mode=0;mode<=3;mode++)foreach(bool seconds in new[]{false,true})foreach(bool twelve in new[]{false,true}){
    var o=new WidgetOptions{Style=style,Clock=true,Seconds=seconds,Twelve=twelve,DigitEffect=mode};
    var saved=WidgetOptions.Parse(o.Encode());
    Assert(saved!=null&&saved.DigitEffect==mode&&saved.Encode()==o.Encode(),"clock effect setting");
    var f=new WidgetFace();var sz=o.Natural(0);
    var previous=at.AddSeconds(seconds?-1:-60);
    f.Set(o,0,true,at);f.StartDigits(previous,true);
    Assert(f.ChangingDigits==(mode!=0),"digital transition "+style);
    Assert(DigitFrame(f,sz).Any(x=>x!=0),"blank digits "+style);
    f.Set(o,0,false,at);
    Assert(!f.ChangingDigits,"stale animation after reconfigure");
    f.StartDigits(previous,false);
    Assert(!f.ChangingDigits,"reduced motion ignored");
    f.StartDigits(at.AddMinutes(-60),true);
    Assert(!f.ChangingDigits,"animating after clock reset");
    o.Analog=true;f.StartDigits(previous,true);
    Assert(!f.ChangingDigits,"analog motion");
   }
   var fields=new WidgetOptions().Encode().Split(',');
   fields[7]="4";
   Assert(WidgetOptions.Parse(string.Join(",",fields))==null,"invalid animation accepted");
   foreach(int effect in new[]{1,2,3}){
    var o=new WidgetOptions{Clock=true,Style=10,DigitEffect=effect};
    var face=new WidgetFace();var sz=o.Natural(0);
    var t=at.AddHours(19).AddMinutes(1);
    face.Set(o,0,true,t);var first=DigitFrame(face,sz);
    face.Set(o,0,true,t.AddMinutes(1));var last=DigitFrame(face,sz);
    Assert(!first.SequenceEqual(last),"minute did not change");
    face.StartDigits(t,true);
    // Sample a known frame even when the dispatcher is busy during the full suite.
    var clock=face.DigitTimelineForTest;
    var duration=clock.Children[0].Timeline.Duration.TimeSpan;
    Assert(duration>TimeSpan.Zero,"digit duration "+effect);
    clock.Controller.Pause();
    clock.Controller.SeekAlignedToLastTick(TimeSpan.FromTicks(duration.Ticks/2),TimeSeekOrigin.BeginTime);
    var frame=DigitFrame(face,sz);
    Assert(!frame.SequenceEqual(first)&&!frame.SequenceEqual(last),"digit midpoint "+effect);
    // At 100% in Poster only the last minute cell can move (19:01 -> 19:02).
    // Check both sides of the digit and the areas above and below its clip.
    var cell=new Rect(164,22,45,98);
    Assert(sz==new Size(224,142),"poster clock frame");
    for(int y=0;y<sz.Height;y++)for(int x=0;x<sz.Width;x++){
     if(cell.Contains(x+.5,y+.5))continue;
     int offset=(y*(int)sz.Width+x)*4;
     for(int channel=0;channel<4;channel++,offset++)
      if(frame[offset]!=first[offset]||last[offset]!=first[offset])
       throw new Exception("unchanged digits moved "+effect+" at "+x+","+y);
    }
    clock.Controller.Resume();
    var watch=Stopwatch.StartNew();
    while(watch.ElapsedMilliseconds<1800&&face.ChangingDigits)Pump(20);
    Assert(!face.ChangingDigits,"digit timeline did not finish "+effect);
    Assert(last.SequenceEqual(DigitFrame(face,sz)),"wrong final digit frame "+effect);
   }
   Console.WriteLine("6.4: digit motion, rollover, stable geometry and cleanup OK");
  }
  static void CheckMatchingCards(){
   var o=new WidgetOptions{Calendar=true,Prayers=true,Sun=true,Format=2,PrayerMode=2,SunMode=2};
   for(int id=1;id<=WidgetOptions.StyleCount;id++){
    o.Style=id;
    foreach(bool light in new[]{true,false}){
     double radius=CardRadius(o,1,light);
     Assert(radius==CardRadius(o,3,light),"month and prayer list corners "+id);
     if(id==6||id==7||id==8||id==9||id==10||id==11||id==12||id==13||id==14||id==15||id==16||id==17)
      Assert(radius==(id==6?22:id==7?26:id==8?20:id==9?23:id==10?16:id==11?14:id==12?18:id==13?26:id==14?17:id==15?30:id==17?28:19)&&CardRadius(o,0,light)==radius,"panel clock corners "+id);
     if(id==2||id==3||id==4||id==5||id==6||id==7||id==16||id==8||id==9||id==10||id==11||id==12||id==13||id==14||id==15||id==17)
      Assert(radius==CardRadius(o,2,light),"month and sun corners "+id);
    }
   }
   o.Style=7;
   var place=DayTimes.Get(o.SunCity);
   var date=new DateTime(2026,8,31,0,0,0,DateTimeKind.Utc);
   int rise,set;
   place.Solar(date,out rise,out set);
   foreach(int minute in new[]{rise,(rise+set)/2,set}){
    var bounds=RenderWidget(o,2,false,date.AddMinutes(minute).AddHours(-place.Offset)).Bounds;
    Assert(new Rect(o.Natural(2)).Contains(bounds),"golden hour sun overflow "+bounds);
   }
  }
  static IEnumerable<Rect> TextExtents(Drawing drawing,Matrix transform){
   var group=drawing as DrawingGroup;
   if(group!=null){
    if(group.Transform!=null)transform.Prepend(group.Transform.Value);
    foreach(var child in group.Children)
     foreach(var bounds in TextExtents(child,transform))yield return bounds;
   }
   var text=drawing as GlyphRunDrawing;
   if(text==null)yield break;
   var run=text.GlyphRun;
   var left=run.BaselineOrigin;
   var right=new Point(left.X+run.AdvanceWidths.Sum(),left.Y);
   yield return new Rect(transform.Transform(left),transform.Transform(right));
  }
  static void CheckPrayerColumns(){
   var o=new WidgetOptions{Prayers=true,PrayerMode=2,City=0};
   var at=new DateTime(2026,12,23,5,36,0,DateTimeKind.Utc);
   for(int id=1;id<=WidgetOptions.StyleCount;id++){
    o.Style=id;
    var text=TextExtents(RenderWidget(o,3,true,at),Matrix.Identity).ToArray();
    // Five names and five times, including the highlighted row. Allow for glyph rounding.
    double center=o.Natural(3).Width/2,edge=74;
    double left=id==8||id==12||id==16?27:id==6||id==7||id==9||id==10||id==11||id==13||id==14||id==15||id==17?20:id==1||id==5?18:id==2||id==4?27:id==3?16:center-edge;
    double right=id==6||id==7||id==8||id==9||id==10||id==11||id==12||id==13||id==14||id==15||id==16||id==17?204:id==1||id==4||id==5?206:id<=5?208:center+edge;
    Assert(text.Count(r=>Math.Abs(r.Left-left)<.5)>=5,"prayer names "+id);
    Assert(text.Count(r=>Math.Abs(r.Right-right)<.5)>=5,"prayer times "+id);
   }
   Console.WriteLine("6.5.0: prayer columns in all "+WidgetOptions.StyleCount+" styles OK");
  }
  static void CheckOpacity(){
   var o=new WidgetOptions{Clock=true,Calendar=true,Sun=true,Prayers=true,Format=2,SunMode=2,PrayerMode=2};
   var legacy=o.Encode();
   Assert(legacy.StartsWith("v4:")&&WidgetOptions.Parse(legacy).Opacity.All(n=>n==100),"opacity default");
   var copy=o.Copy();copy.Opacity[0]=20;
   Assert(o.Opacity[0]==100,"opacity copied by reference");
   copy.Opacity=new[]{20,47,83,100};
   var encoded=copy.Encode();
   Assert(encoded.StartsWith("v5:")&&WidgetOptions.Parse(encoded).Encode()==encoded,"opacity round trip");
   foreach(string invalid in new[]{"19","101","-1","1.5","","99999999999999"})
    Assert(WidgetOptions.Parse(encoded.Substring(0,encoded.LastIndexOf(',')+1)+invalid)==null,"invalid opacity "+invalid);
   Assert(WidgetOptions.Parse(encoded+",20")==null&&WidgetOptions.Parse(encoded.Substring(0,encoded.LastIndexOf(',')))==null,"opacity field count");
   copy.BackgroundOpacity[2]=0;
   var upgraded=WidgetOptions.Parse(copy.Encode());
   Assert(upgraded.BackgroundOpacity.SequenceEqual(new[]{100,100,0,100})&&upgraded.Opacity.SequenceEqual(copy.Opacity),"v5 background migration");
   copy.BackgroundOpacity=new[]{0,1,55,100};
   var mixed=copy.Encode();
   Assert(mixed.StartsWith("v6:")&&WidgetOptions.Parse(mixed).Encode()==mixed,"mixed opacity round trip");
   var changed=copy.Copy();changed.BackgroundOpacity[2]=33;
   Assert(copy.BackgroundOpacity[2]==55,"background copied by reference");
   foreach(string invalid in new[]{"101","-1","1.5","","99999999999999"})
    Assert(WidgetOptions.Parse(mixed.Replace(",0,1,55,100,",",0,1,"+invalid+",100,"))==null,"invalid background "+invalid);
   Assert(WidgetOptions.Parse(mixed+",0")==null&&WidgetOptions.Parse(mixed.Substring(0,mixed.LastIndexOf(',')))==null,"background field count");
   var face=new WidgetFace();
   var at=new DateTime(2026,12,28,8,49,0);
   for(int id=1;id<=WidgetOptions.StyleCount;id++)for(int i=0;i<WidgetOptions.Parts;i++){
    o.Style=id;
    foreach(bool plate in new[]{true,false}){
     o.BackgroundOpacity[i]=plate?100:0;
     var bounds=o.Bounds(i,1920,1080);
     o.Opacity[i]=20;
     face.Set(o,i,true,at);
     Assert(face.Opacity==.2&&bounds==o.Bounds(i,1920,1080),"opacity changed layout "+id+"/"+i);
     var pixels=DigitFrame(face,o.Natural(i));
     int alpha=0;
     for(int j=3;j<pixels.Length;j+=4)alpha=Math.Max(alpha,pixels[j]);
     Assert(alpha>0&&alpha<=52,"opacity pixels "+id+"/"+i+" plate="+plate+" alpha="+alpha);
     o.Opacity[i]=100;face.Set(o,i,true,at);
     Assert(face.Opacity==1,"reused widget opacity");
    }
   }
   // Compare the actual composited alpha, including analog dials and flip tiles.
   for(int id=1;id<=WidgetOptions.StyleCount;id++)for(int i=0;i<WidgetOptions.Parts;i++)
   for(int mode=0;mode<(i==0?2:3);mode++){
    o.Style=id;o.Analog=i==0&&mode==1;
    if(i!=0)o.Format=o.SunMode=o.PrayerMode=mode;
    o.BackgroundOpacity[i]=100;face.Set(o,i,true,at);
    var full=DigitFrame(face,o.Natural(i));
    o.BackgroundOpacity[i]=40;face.Set(o,i,true,at);
    var faded=DigitFrame(face,o.Natural(i));
    int dimmed=0,ink=0;
    for(int j=3;j<full.Length;j+=4){
     if(full[j]>120&&Math.Abs(faded[j]-full[j]*.4)<4)dimmed++;
     if(faded[j]>=220)ink++;
    }
    Assert(dimmed>100&&ink>5,"background alpha "+id+"/"+i+"/"+mode+" pixels="+dimmed+" ink="+ink);
   }
   Console.WriteLine("Opacity: 17 styles, 187 modes, independent backgrounds, legacy and invalid profiles OK");
  }
  static void CheckPanelThemes(){
   CheckOpacity();
   var source=new WidgetOptions{Clock=true,Sun=true,Calendar=true,Prayers=true};
   string encoded=source.Encode();
   var v2="v2:"+encoded.Substring(3,encoded.Length-11);
   Assert(WidgetOptions.Parse(v2).BackgroundOpacity.All(x=>x==100),"old profile plate defaults");
   var v3="v3:"+v2.Substring(3)+",0";
   Assert(WidgetOptions.Parse(v3).BackgroundOpacity.SequenceEqual(new[]{0,100,100,100}),"old clock background");
   Assert(WidgetOptions.Parse(v3+",1")==null,"extra old field");
   for(int mask=0;mask<16;mask++){
    var combo=source.Copy();
    for(int i=0;i<4;i++)combo.BackgroundOpacity[i]=(mask&(1<<i))!=0?100:0;
    var read=WidgetOptions.Parse(combo.Encode());
    Assert(read!=null&&read.BackgroundOpacity.SequenceEqual(combo.BackgroundOpacity)&&source.BackgroundOpacity.All(x=>x==100),"independent backgrounds");
   }
   for(int i=1;i<=4;i++){
    var bad=encoded.Split(',');bad[bad.Length-i]="2";
    Assert(WidgetOptions.Parse(string.Join(",",bad))==null,"invalid background "+i);
   }
   var mixed=source.Copy();
   mixed.Styles=new[]{16,7,15,16};
   Assert(WidgetOptions.Parse(mixed.Encode()).Styles.SequenceEqual(mixed.Styles),"sunset and legacy IDs");
   mixed.Styles=new[]{17,14,15,16};
   Assert(WidgetOptions.Parse(mixed.Encode()).Styles.SequenceEqual(mixed.Styles)&&WidgetOptions.DefaultFormat(17)==2,"Surf and previous theme IDs");
   mixed.Styles[0]=WidgetOptions.StyleCount+1;
   Assert(WidgetOptions.Parse(mixed.Encode())==null,"invalid clock theme");
   mixed.Styles[0]=7;mixed.Styles[3]=WidgetOptions.StyleCount+1;
   Assert(WidgetOptions.Parse(mixed.Encode())==null,"invalid prayer theme");
   var hidden=source.Copy();hidden.BackgroundOpacity[0]=0;
   source.RestoreEdit(hidden);
   Assert(!WidgetOptions.Parse(source.Encode()).HasBackground(0),"clock plate restore and round trip");
   int count=0;
   for(int style=1;style<=WidgetOptions.StyleCount;style++)foreach(bool tall in new[]{true,false})
   for(int mode=0;mode<6;mode++)for(int fmt=0;fmt<3;fmt++)
   for(int sun=0;sun<3;sun++)for(int prayer=0;prayer<3;prayer++){
    int w=tall?1080:1920,h=tall?1920:1080;
    var o=new WidgetOptions{Clock=true,Calendar=true,Sun=true,Prayers=true,Style=style,
     Format=fmt,SunMode=sun,PrayerMode=prayer,Analog=mode%3==2,Seconds=mode>=3,Twelve=mode%3==1};
    var plan=o.Balanced(w,h,null,false);
    Assert(plan!=null&&plan.Scale.All(x=>x==WidgetOptions.Normal),"panel layout at 100%");
    var stored=WidgetOptions.Parse(plan.Encode());
    Assert(stored.Conflicts(w,h,null,false)==0,"overlap "+style);
    var bounds=Enumerable.Range(0,4).Select(i=>stored.Bounds(i,w,h)).ToArray();
    stored.BackgroundOpacity=new int[4];
    for(int i=0;i<4;i++){
     Assert(Math.Abs(bounds[i].Width-224*1080.0/410)<.01,"panel width "+style);
     Assert(stored.Bounds(i,w,h)==bounds[i],"plate moved widget "+style);
     Assert(new Rect(0,0,w,h).Contains(bounds[i]),"clipped panel "+style);
    }
    count++;
   }
   for(int style=1;style<=WidgetOptions.StyleCount;style++)foreach(bool analog in new[]{false,true}){
    var o=new WidgetOptions{Style=style,Clock=true,Analog=analog};o.BackgroundOpacity[0]=0;
    var time=new DateTime(2026,3,7,23,59,59);
    var frame=RenderWidget(o,0,true,time);
    o.BackgroundOpacity[0]=100;
    Assert(!frame.Bounds.IsEmpty&&frame.Bounds!=RenderWidget(o,0,true,time).Bounds,"clock plate "+style);
   }
   for(int style=1;style<=WidgetOptions.StyleCount;style++)foreach(bool light in new[]{false,true})
   for(int mode=0;mode<3;mode++)for(int part=1;part<4;part++){
    var o=new WidgetOptions{Style=style,Calendar=true,Sun=true,Prayers=true,Format=mode,SunMode=mode,PrayerMode=mode};
    var at=new DateTime(2026,12,28,8,49,0);
    var sz=o.Natural(part);
    var framed=RenderWidget(o,part,light,at);
    o.BackgroundOpacity[part]=0;
    var bare=RenderWidget(o,part,light,at);
    Assert(o.Natural(part)==sz&&!bare.Bounds.IsEmpty&&bare.Bounds.Width<framed.Bounds.Width,"floating content "+style+"/"+part+"/"+mode);
   }
   Console.WriteLine("Panel themes: {0} layouts, floating clocks and profile compatibility OK",count);
  }
  static void CheckThemeLayouts(){
   CheckPanelThemes();
   CheckDigitEffects();
   CheckPrayerColumns();
   CheckMatchingCards();
   CheckMonthCards();
   var source=new WidgetOptions{Clock=true,Calendar=true,Sun=true,Prayers=true,Seconds=true,Twelve=true};
   source.Styles=new[]{2,5,11,14};
   var original=source.Encode();
   var solar=source.Copy();solar.Style=11;
   Assert(ThemeLayouts.Preview(solar,11,1920,1080,null,false)!=null,"Solar Path preview");
   Assert(solar.Natural(0)==new Size(224,142),"solar digital size");
   solar.Analog=true;
   Assert(solar.Natural(0)==new Size(224,150),"solar analog size");
   for(int mode=0;mode<3;mode++){
    solar.Format=solar.SunMode=solar.PrayerMode=mode;
    Assert(solar.Natural(1)==new Size(224,new[]{76,94,190}[mode])&&
     solar.Natural(2)==new Size(224,new[]{52,76,108}[mode])&&
     solar.Natural(3)==new Size(224,new[]{76,94,190}[mode]),"solar sizes "+mode);
   }
   for(int id=1;id<=WidgetOptions.StyleCount;id++)foreach(bool tall in new[]{true,false}){
    int w=tall?1080:1920,h=tall?1920:1080;
    var plan=ThemeLayouts.Preview(source,id,w,h,null,false);
    Assert(source.Encode()==original&&plan!=null&&plan.Styles.All(x=>x==id),"theme preview "+id);
    Assert(plan.Clock&&plan.Calendar&&plan.Sun&&plan.Prayers&&plan.Twelve&&plan.Seconds,"options lost");
    var saved=WidgetOptions.Parse(plan.Encode());
    Assert(saved!=null&&saved.Encode()==plan.Encode()&&saved.Conflicts(w,h,null,false)==0,"composition "+id);
    if(id==9){
     var free=saved.Copy();free.Format=0;
     var before=free.Bounds(0,w,h);
     free.Position[1]=new Point(.75,.56);
     Assert(before==free.Bounds(0,w,h),"moving Mihrab date moved clock");
     free.Position[1]=free.Position[0];
     Assert((free.Conflicts(w,h,null,false)&3)==3,"Mihrab clock/date collision ignored");
    }
    if(id==7||id==8||id==9||id==10||id==11||id==12||id==13||id==14||id==15||id==16||id==17){
     Assert(saved.Bounds(2,w,h).Width==saved.Bounds(0,w,h).Width,"landscape panels have different widths");
     var bad=saved.Copy();bad.Position[0]=bad.Position[2];
     Assert((bad.Conflicts(w,h,null,false)&5)==5,"arc obscured by clock");
    }
    Assert(saved.Analog==(id==2||id==8||id==13||id==14),"clock composition "+id);
    for(int i=0;i<WidgetOptions.Parts;i++){
     var face=new WidgetFace();
     var sz=plan.Natural(i);
     face.Set(plan,i,tall,new DateTime(2026,12,23,15,48,36));
     face.Measure(sz);face.Arrange(new Rect(sz));
     var image=new RenderTargetBitmap((int)sz.Width,(int)sz.Height,96,96,PixelFormats.Pbgra32);
     image.Render(face);
     var pixels=new int[image.PixelWidth*image.PixelHeight];
     image.CopyPixels(pixels,image.PixelWidth*4,0);
     Assert(pixels.Any(p=>p!=0),"empty theme "+id+" widget "+i);
    }
   }
  }
  void CheckLayout620(){
   CheckThemeLayouts();
   int checkedSets=0;
   foreach(bool tall in new[]{true,false})for(int id=1;id<=WidgetOptions.StyleCount;id++)
   foreach(int sun in new[]{0,1,2})foreach(int prayer in new[]{0,1,2}){
    var o=new WidgetOptions{Clock=true,Calendar=true,Sun=true,Prayers=true,SunMode=sun,PrayerMode=prayer};
    int w=tall?1080:1920,h=tall?1920:1080;
    o.Preset(id,tall);
    if(tall)o.Position[3]=new Point(.5,.84);
    var original=o.Encode();
    var result=o.Balanced(w,h,null,false);
    Assert(result!=null&&original==o.Encode(),"invalid layout preview");
    var saved=WidgetOptions.Parse(result.Encode());
    Assert(saved!=null&&saved.Conflicts(w,h,null,false)==0,"overlap "+id+" "+tall+" "+sun+" "+prayer);
    for(int i=0;i<4;i++){
     Rect rect=saved.Bounds(i,w,h);Assert(new Rect(0,0,w,h).Contains(rect),"off screen");
     for(int j=0;j<i;j++)Assert(!rect.IntersectsWith(saved.Bounds(j,w,h)),"pair collision");
    }
    checkedSets++;
   }
   var single=new WidgetOptions{Clock=true,Calendar=true};
   single.Position[1]=single.Position[0];
   var fixedClock=single.Position[0];
   single.FindFree(1,1920,1080,null,false);
   Assert(single.Position[0]==fixedClock&&single.Conflicts(1920,1080,null,false)==0,"free slot moved existing clock");
   Console.WriteLine("6.2: "+checkedSets+" four-widget layouts OK");
  }
  void CheckWidgetAccordion(){
   var saved=selected.Options.Encode();
   var controls=Get<StackPanel>("PartControls");
   var rows=Get<StackPanel>("PartRows");
   Action<int> click=i=>parts[i].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Action<int> check=index=>{
    Assert(controls.Visibility==VisibleIf(index>=0),"widget panel visibility "+index);
    if(index>=0)Assert(part==index&&rows.Children.IndexOf(controls)==index+1,"widget panel location "+index);
    for(int i=0;i<WidgetOptions.Parts;i++){
     Assert(rowStyles[i].Visibility==VisibleIf(i!=index),"widget subtitle "+i);
     Assert(chevrons[i].Text==(i==index?"\uE70D":"\uE76C"),"widget arrow "+i);
    }
   };
   check(-1);
   for(int i=0;i<WidgetOptions.Parts;i++){
    click(i);check(i);click(i);check(-1);
   }
   click(0);click(1);check(1);
   click(1);check(-1);
   foreach(var key in new[]{"PositionButton","PositionPanel","Placement","ColorButton","ColorPanel","ColorChoices"})
    Assert(window.FindName(key)==null,"obsolete widget control "+key);
   Styles(true);BackFromWidgets();check(-1);
   click(3);EditWidgets(false);EditWidgets(true);check(-1);
   Assert(selected.Options.Encode()==saved,"opening widget settings changed options");
  }
  void CheckStyleLayout(){
   var t=selected;var m=t.Monitor;var initial=t.Options.Copy();
   Action<Button> press=button=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Action<int> inspect=id=>{
    press(Btn("StylesButton"));
    var cards=Get<System.Windows.Controls.Primitives.UniformGrid>("StyleCards");
    Assert(showStyles&&cards.Children.Count==WidgetOptions.StyleCount&&Txt("GalleryTitle").Text==StyleTitle(),"style name opens widget gallery");
    press((Button)cards.Children[id-1]);
   };
   Func<int> visible=()=>((Canvas)Get<Viewbox>("StylePreview").Child).Children.OfType<WidgetFace>().Count(f=>!f.Hidden);
   for(int i=0;i<4;i++){
    Modify(o=>{o.Clock=i!=0;o.Calendar=i!=1;o.Sun=i!=2;o.Prayers=i!=3;o.Depth=false;});
    var saved=t.Options.Encode();
    press(parts[i]);inspect(2);
    Assert(visible()==4,"preview of disabled widget");
    press(Btn("BeforeStyle"));
    Assert(visible()==3,"current shows disabled widget "+i);
    press(Btn("AfterStyle"));press(Btn("UseStyle"));
    Assert(!t.Options.Enabled(i)&&t.Options.Styles[i]==2,"style changed visibility");
    UndoPlacement();Assert(t.Options.Encode()==saved,"undo disabled widget style");
   }
   Modify(o=>{o.Preset(1,false);o.Clock=o.Calendar=true;o.Sun=o.Prayers=false;});
   press(parts[0]);Get<Slider>("WidgetSize").Value=25;
   var old=t.Options.Copy();
   Assert(old.Conflicts(m.W,m.H,t.Light,opt.Fit)==0,"clear initial layout");
   Assert(!Btn("ThemeLayout").IsVisible&&Btn("Arrange").IsEnabled,"single layout entry");
   press(Btn("Arrange"));
   Assert(arranging&&!themePreview&&Btn("ThemeLayout").IsVisible&&candidate.Styles.SequenceEqual(old.Styles),"auto opens first");
   string automatic=candidate.Encode();
   press(Btn("BeforeStyle"));
   Assert(comparing&&!Btn("UseStyle").IsEnabled,"disallow apply on current layout");
   press(Btn("UseStyle"));
   Assert(arranging&&old.Encode()==t.Options.Encode(),"current layout was committed");
   press(Btn("ThemeLayout"));
   Assert(themePreview&&arranging&&visible()==2&&old.Encode()==t.Options.Encode(),"layout preview changed options");
   BackFromWidgets();
   Assert(!themePreview&&!showStyles&&old.Encode()==t.Options.Encode(),"cancel layout");
   press(Btn("Arrange"));
   press(Btn("ThemeLayout"));press(Btn("AfterStyle"));
   Assert(!themePreview&&!comparing&&Btn("UseStyle").IsEnabled&&candidate.Encode()==automatic,"auto inherited theme changes");
   press(Btn("ThemeLayout"));
   Assert(themePreview&&Txt("StyleHint").Text.Contains(WidgetOptions.Name(old.Styles[0])),"layout name");
   var layoutPreview=candidate.Encode();
   press(Btn("UseStyle"));
   Assert(t.Options.Encode()==layoutPreview&&!t.Options.Prayers&&!t.Options.Sun,"apply layout");
   UndoPlacement();Assert(t.Options.Encode()==old.Encode(),"undo theme layout");
   inspect(6);
   var planned=candidate.Encode();
   Capture("rings-layout");
   Assert(candidate.Conflicts(m.W,m.H,t.Light,opt.Fit)!=0&&Txt("StyleHint").Text.Contains("пересекаются"),"missing collision warning for Rings");
   Assert(candidate.Position.SequenceEqual(old.Position)&&candidate.Scale.SequenceEqual(old.Scale),"style moved or resized a widget");
   press(Btn("BeforeStyle"));press(Btn("AfterStyle"));
   Assert(new WidgetStore(profile).Get(m).Encode()==old.Encode(),"comparison wrote profile");
   press(Btn("UseStyle"));
   Assert(t.Options.Encode()==planned&&new WidgetStore(profile).Get(m).Encode()==planned,"preview differs from saved layout");
   UndoPlacement();Assert(t.Options.Encode()==old.Encode(),"undo moved clock");
   ShiftStyle(5);Assert(t.Options.Encode()==planned&&Txt("DragHint").Text.Contains("пересекаются"),"quick style collision");UndoPlacement();
   var analog=(Button)Get<System.Windows.Controls.Primitives.UniformGrid>("ClockModes").Children[1];
   var modes=Get<Grid>("DigitModes");
   Assert(Get<StackPanel>("DigitPanel").Visibility==Visibility.Visible&&modes.Children.Count==4,"missing digit modes");
   press((Button)modes.Children[3]);
   Assert(t.Options.DigitEffect==3&&new WidgetStore(profile).Get(m).DigitEffect==3,"digit effect persistence");
   UndoPlacement();Assert(t.Options.Encode()==old.Encode(),"undo digit effect");
   press(analog);
   Assert(Get<StackPanel>("DigitPanel").Visibility==Visibility.Collapsed,"digit modes on analog clock");
   Assert(t.Options.Analog&&t.Options.Position.SequenceEqual(old.Position),"clock mode moved a widget");
   UndoPlacement();
   // A disabled clock can have a saved position inside another widget.
   // Enabling it, editing the effect and disabling it again must not save a new position.
   Modify(o=>{o.Clock=false;o.Calendar=true;o.Position[0]=o.Position[1];o.Depth=false;});
   var off=t.Options.Copy();
   TogglePart(0,true);
   Assert(t.Options.Position.SequenceEqual(off.Position)&&t.Options.Conflicts(m.W,m.H,t.Light,opt.Fit)!=0,
    "clock toggle silently changed saved position");
   UndoPlacement();Assert(t.Options.Encode()==off.Encode(),"undo clock toggle");
   TogglePart(0,true);
   press((Button)modes.Children[2]);
   TogglePart(0,false);
   var reread=new WidgetStore(profile).Get(m);
   Assert(!reread.Clock&&reread.DigitEffect==2&&reread.Position.SequenceEqual(off.Position)
    &&reread.Scale.SequenceEqual(off.Scale),"clock round-trip changed saved position");
   Modify(o=>o.RestoreEdit(old));
   Modify(o=>o.Styles[1]=6);Choose(t,1);press(Btn("SameStyle"));
   Assert(t.Options.Styles.All(id=>id==6)&&t.Options.Position.SequenceEqual(old.Position),"style all moved a widget");
   Modify(o=>{o.Preset(1,false);o.Calendar=true;o.Position[1]=o.Position[0];});
   Choose(t,0);var manual=t.Options.Copy();
   inspect(5);
   Assert(candidate.Position.SequenceEqual(manual.Position)&&Txt("StyleHint").Text.Contains("пересекаются"),"manual overlap or missing warning");
   BackFromWidgets();BackFromWidgets();
   Modify(o=>{o.Preset(1,false);o.Calendar=false;o.Sun=true;o.SunMode=0;});
   Choose(t,0);
   foreach(double y in new[]{.74,.75,.76}){
    Modify(o=>o.Position[0]=new Point(.5,y));
    var sun=t.Options.Bounds(2,m.W,m.H,t.Light,opt.Fit);
    Assert(Math.Abs(Canvas.GetTop(t.Handles[2])/t.Frame.Height-sun.Top/m.H)<.00001,"docked sun preview "+y);
   }
   var tall=tiles[1];var originalTall=tall.Options.Copy();Choose(tall,0,true);
   Modify(o=>{o.Clock=o.Sun=true;o.SunMode=0;o.Position[0]=new Point(.5,.75);});
   var vertical=tall.Options.Bounds(2,tall.Monitor.W,tall.Monitor.H,tall.Light,opt.Fit);
   Assert(Math.Abs(Canvas.GetTop(tall.Handles[2])/tall.Frame.Height-vertical.Top/tall.Monitor.H)<.00001,"portrait docked sun");
   Modify(o=>o.RestoreEdit(originalTall));Choose(t,0);
   Modify(o=>o.RestoreEdit(initial));Choose(t,0);
   Console.WriteLine("6.4: current vs preview, clock collision, undo, style all and docked sun OK");
  }
  void CheckPartStyles(){
   var t=selected;var prev=t.Options.Copy();var other=tiles[1].Options.Encode();
   var slider=Get<Slider>("WidgetSize");
   var transition=Box("EditorTransition");
   var savedEffect=opt.Motion;
   Radio("Effect3").IsChecked=true;
   Assert(transition.IsChecked==true,"effect checkbox out of sync");
   transition.IsChecked=false;transition.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
   Assert(opt.Motion==Transition.Off,"editor effect off");
   transition.IsChecked=true;transition.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
   Assert(opt.Motion==Transition.Zoom,"restore previous effect");
   Radio("Effect"+(int)savedEffect).IsChecked=true;
   for(int i=0;i<4;i++){
    Choose(t,i,true);var baseline=t.Options.Copy();
    for(int id=1;id<=WidgetOptions.StyleCount;id++){
     var current=StyleChoice(id);var expected=baseline.Copy();expected.Styles[i]=id;
     Assert(current.Position.SequenceEqual(baseline.Position),"style moved a widget "+i+"/"+id);
     Assert(current.Encode()==expected.Encode()&&t.Options.Encode()==baseline.Encode(),"style isolation");
     Assert(WidgetOptions.Parse(current.Encode()).Encode()==current.Encode(),"style round trip");
    }
    var picker=Btn("StylesButton");
    var panel=Get<StackPanel>("PartControls");
    window.UpdateLayout();
    Assert(picker.IsVisible&&picker.TranslatePoint(new Point(),panel).Y>=slider.TranslatePoint(new Point(0,slider.ActualHeight),panel).Y&&
     picker.TranslatePoint(new Point(0,picker.ActualHeight),panel).Y<=Btn("SameStyle").TranslatePoint(new Point(),panel).Y,"style picker placement "+i);
    Assert(Btn("SameStyle").IsVisible&&Math.Abs(Btn("SameStyle").ActualWidth-panel.ActualWidth)<2,"full-width style action "+i);
    Assert(baseline.Styles[i]==1&&Txt("StyleName").Text==WidgetOptions.Name(1),"initial style name "+i);
    Btn("PrevSkin").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Assert(t.Options.Styles[i]==WidgetOptions.StyleCount&&Txt("StyleName").Text==WidgetOptions.Name(WidgetOptions.StyleCount),"previous wraps "+i);
    Btn("NextSkin").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Assert(t.Options.Encode()==baseline.Encode()&&Txt("StyleName").Text==WidgetOptions.Name(1),"next wraps without changing other widgets "+i);
    ShiftStyle(i+1);
    slider.Value=slider.Minimum;Assert(WidgetOptions.Sizes[t.Options.Scale[i]]==25,"min size");
    slider.Value=slider.Maximum;Assert(WidgetOptions.Sizes[t.Options.Scale[i]]==150,"max size");
    Btn("ResetSize").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Assert(t.Options.Scale[i]==WidgetOptions.Normal,"reset size");
   }
   var mixed=t.Options.Encode();
   var invalid=mixed.Split(',');
   invalid[invalid.Length-5]="2";Assert(WidgetOptions.Parse(string.Join(",",invalid))==null,"invalid clock type");
   invalid=mixed.Split(',');invalid[invalid.Length-6]="6";Assert(WidgetOptions.Parse(string.Join(",",invalid))==null,"invalid color");
   invalid=mixed.Split(',');invalid[invalid.Length-10]="0";Assert(WidgetOptions.Parse(string.Join(",",invalid))==null,"invalid calendar theme");
   invalid=mixed.Split(',');invalid[8]="26";Assert(WidgetOptions.Parse(string.Join(",",invalid))==null,"invalid clock scale");
   Btn("SameStyle").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(t.Options.Styles.All(x=>x==5)&&tiles[1].Options.Encode()==other,"apply to display");
   UndoPlacement();Assert(t.Options.Encode()==mixed,"undo style");
   Choose(t,0);
   ((Button)Get<System.Windows.Controls.Primitives.UniformGrid>("ClockModes").Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(t.Options.Analog,"clock type");
   // An existing manual colour survives style changes even without a palette.
   Modify(o=>o.Colors[0]=3);
   var position=t.Options.Position[0];
   ShiftStyle(1);
   Assert(t.Options.Position[0]==position&&t.Options.Colors.SequenceEqual(new[]{3,0,0,0}),"legacy position and color");
   var fromDisk=new WidgetStore(profile).Get(t.Monitor);
   Assert(fromDisk.Analog&&fromDisk.Encode()==t.Options.Encode(),"individual settings saved");
   Styles(true);Capture("analog-gallery");BackFromWidgets();
   Modify(o=>{o.RestoreEdit(prev);o.Format=2;o.Styles[1]=2;o.Prayers=true;o.City=0;o.Position[0]=new Point(.29,.32);o.Position[1]=new Point(.72,.5);o.Position[3]=new Point(.29,.61);o.Scale=new[]{11,12,10,11};});
   Choose(t,1);Capture("mixed-editor");Styles(true);Capture("calendar-gallery");BackFromWidgets();
   CheckEditorHeader();
   Radio("Theme1").IsChecked=true;Capture("mixed-light");Radio("Theme2").IsChecked=true;
   Choose(t,0);Modify(o=>o.RestoreEdit(prev));
   Console.WriteLine("Independent styles, 25-150%, reset and undo OK");
  }
  void CheckStyleGallery(){
   var gallery=Get<Grid>("Gallery");
   var list=Get<ScrollViewer>("StyleList");
   var cards=Get<System.Windows.Controls.Primitives.UniformGrid>("StyleCards");
   Assert(gallery.IsVisible&&list.IsVisible&&cards.IsVisible&&cards.Children.Count==WidgetOptions.StyleCount,"style gallery contents");
   // Windows can cap the window size on a small desktop. Check the actual
   // layout first, then exercise all three sizes without resizing the desktop.
   Action<int> check=expected=>{
    Assert(list.ActualWidth>0&&cards.Columns==expected&&
     cards.Children[expected-1].TranslatePoint(new Point(),cards).Y<cards.Children[expected].TranslatePoint(new Point(),cards).Y,
     "style gallery width "+list.ActualWidth+": expected "+expected+" columns, got "+cards.Columns);
   };
   check(list.ActualWidth>=940?5:list.ActualWidth>=748?4:3);
   double saved=gallery.Width;
   Action<int,int> resize=(width,columns)=>{
    gallery.Width=width;
    window.UpdateLayout();
    check(columns);
   };
   try{
    resize(820,3);
    resize(1028,4);
    resize(1120,5);
   }finally{gallery.Width=saved;window.UpdateLayout();}
  }
  static void CheckGapLabels(){
   // A 616 DIP preview of a 1920 px desktop had 142 px gaps, just too narrow for captions.
   foreach(double gap in new[]{142*616.0/1920,45.99,46.0,52.0}){
    var boxes=new[]{new Rect(200,100,80,60),new Rect(120-gap,100,80,60),new Rect(280+gap,100,80,60)};
    var g=WidgetGuides.Find(boxes,3,false,480,260,new Guide(),1920.0/616);
    int pixels=(int)Math.Round(gap*1920/616);
    Assert(g.Exact&&g.Spacing&&!g.HideMarks&&g.First==pixels&&g.Second==pixels,"gap measurement "+gap);
    Assert(g.Labels==(gap>=46),"caption threshold "+gap+" DIP, labels="+g.Labels);
   }
  }
  static void GuideMath(){
   CheckGapLabels();
   var empty=new Guide();
   var boxes=new Rect[4];
   Assert(!WidgetGuides.Magnetic(GuideMode.Lines,false)&&WidgetGuides.Magnetic(GuideMode.Lines,true)&&
    WidgetGuides.Magnetic(GuideMode.Snap,false)&&!WidgetGuides.Magnetic(GuideMode.Snap,true)&&
    !WidgetGuides.Magnetic(GuideMode.Off,true),"guide modifiers");
   Assert(new Options().Guides==GuideMode.Lines,"default guides");
   foreach(bool vertical in new[]{false,true}){
    Func<double,double,double,double,Rect> rect=(p,q,w,h)=>vertical?new Rect(q,p,h,w):new Rect(p,q,w,h);
    Func<int,Guide> find=n=>WidgetGuides.Find(boxes,n,vertical,640,420,empty);
    boxes[0]=rect(272,20,100,100);
    var hold=find(1);
    Assert(hold.Found&&!hold.Exact&&hold.Delta==-2,"preview center");
    boxes[0]=rect(274,20,100,100);
    Assert(!find(1).Found&&WidgetGuides.Find(boxes,1,vertical,640,420,hold).Delta==-4,"hysteresis");
    boxes[0]=rect(276,20,100,100);
    Assert(!WidgetGuides.Find(boxes,1,vertical,640,420,hold).Found,"release outside threshold");
    boxes[0]=rect(1,20,100,100);Assert(find(1).Delta==-1,"leading screen edge");
    boxes[0]=rect(538,20,100,100);Assert(find(1).Delta==2,"trailing screen edge");
    boxes[1]=rect(100,270,120,100);
    foreach(double anchor in new[]{100.0,130,160}){
     boxes[0]=rect(anchor-2,20,60,100);Assert(find(2).Delta==2,"display edge or center alignment");
    }
    var set=new[]{rect(20,40,70,120),rect(116,70,90,60),rect(232,50,80,100)};
    for(int i=0;i<3;i++){
     boxes[0]=set[i];boxes[1]=set[(i+1)%3];boxes[2]=set[(i+2)%3];
     boxes[0].Offset(vertical?0:2,vertical?2:0);
     var gap=find(3);
     Assert(gap.Spacing&&gap.Delta==-2&&!gap.Exact,"unequal sizes, all gap positions");
     boxes[0]=set[i];gap=find(3);
     Assert(gap.Spacing&&gap.Exact&&gap.GapTo-gap.GapFrom==26&&gap.Gap2To-gap.Gap2From==26,"exact interval ticks");
    }
    boxes[3]=rect(95,50,12,100);Assert(!find(4).Spacing,"intervening widget");
    boxes[0]=rect(232,190,80,100);Assert(!find(3).Spacing,"another row");
    boxes[0]=rect(232,40,80,30);boxes[1]=rect(20,40,70,120);boxes[2]=rect(116,40,90,60);
    Assert(find(3).Spacing,"same top edge");
    boxes[0]=rect(232,130,80,30);boxes[2]=rect(116,100,90,60);
    Assert(find(3).Spacing,"same bottom edge");
    boxes[0]=rect(202,290,80,40);boxes[1]=rect(203,30,74,40);boxes[2]=rect(180,150,120,40);
    Assert(find(3).Shared&&find(3).Delta==-2,"prefer shared center over single edge");
    boxes[0]=rect(100.2,40,30,60);boxes[1]=rect(30,40,30,60);boxes[2]=rect(170,40,30,60);
    var portrait=WidgetGuides.Find(boxes,3,vertical,250,140,empty,1920.0/250);
    Assert(portrait.Spacing&&!portrait.Exact&&portrait.First==309&&portrait.Second==306,"small preview false positive");
    boxes[0]=rect(100,40,30,60);
    portrait=WidgetGuides.Find(boxes,3,vertical,250,140,empty,1920.0/250);
    Assert(portrait.Exact&&portrait.First==307&&portrait.Second==307,"rounded monitor gaps");
    double unit=708.0/1920,width=460*unit;
    double left=96*unit,middle=left+width+100.5*unit,right=middle+width+100.5*unit;
    boxes[0]=rect(middle,90,width,60);boxes[1]=rect(left,90,width,60);boxes[2]=rect(right,90,width,60);
    var half=WidgetGuides.Find(boxes,3,vertical,708,400,empty,1/unit);
    Assert(half.Spacing&&half.Exact&&half.First==101&&half.Second==101,"symmetric half-pixel gaps");
    boxes[0]=rect(40.2,40,60,30);
    var center=WidgetGuides.Find(boxes,1,vertical,140,250,empty,1080.0/140);
    Assert(center.Found&&!center.Exact,"center precision");
    boxes[0]=rect(160,100,80,60);boxes[1]=rect(40,100,80,60);boxes[2]=rect(280,100,80,60);
    boxes[3]=rect(100,35,80,60);
    var side=WidgetGuides.Find(boxes,4,vertical,420,237,empty);
    Assert(side.Spacing&&!side.HideMarks&&side.Start>160,"fourth widget covering ticks");
    var hidden=WidgetGuides.Find(boxes,4,vertical,420,168,empty);
    Assert(hidden.Spacing&&hidden.HideMarks&&!hidden.Labels,"both sides obstructed");
    boxes[0]=rect(160,100.3,80,60);boxes[2]=rect(280,100.6,80,60);
    var row=find(3);
    Assert(row.Spacing&&row.Exact&&row.First==40&&row.Second==40,"hand-aligned row");
    boxes[0]=rect(180,100,80,60);boxes[2]=rect(320,100,80,60);boxes[3]=rect(125,40,50,40);
    var caption=find(4);
    Assert(caption.Labels&&caption.Start>160&&!caption.LabelA.IntersectsWith(boxes[3]),"fourth widget covering label");
   }
   var timer=Stopwatch.StartNew();
   for(int i=0;i<10000;i++){
    WidgetGuides.Find(boxes,4,false,640,420,empty);WidgetGuides.Find(boxes,4,true,420,640,empty);
   }
   Console.WriteLine("6.5.1: 10000 two-axis guide calculations for four boxes in {0} ms",timer.ElapsedMilliseconds);
  }
  static bool SameGroup(Rect expected,Rect actual){
   // The union of scaled boxes and a scaled union can differ by a rounding bit.
   return Math.Abs(expected.Left-actual.Left)<.00001&&Math.Abs(expected.Right-actual.Right)<.00001&&
    Math.Abs(expected.Top-actual.Top)<.00001&&Math.Abs(expected.Bottom-actual.Bottom)<.00001;
  }
  void CheckGuides(){
   GuideMath();
   var t=selected;var m=t.Monitor;var saved=t.Options.Encode();
   var old=t.Undo;int previousPart=part;
   var bar=Get<Grid>("GuideModes");
   Action<int> set=i=>((Button)bar.Children[i]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(bar.IsVisible&&bar.Children.Count==3&&opt.Guides==GuideMode.Lines,"guide control");
   Choose(t,0);
   set(2);
   var settings=new Options();settings.Read(config);
   Assert(settings.Guides==GuideMode.Snap,"guide setting not saved");
   set(0);
   int count=t.Frame.Children.Count;
   BeginDrag(t,0,new Vector());
   double w=t.Frame.Width,h=t.Frame.Height;
   drag.Raw=new Point(w/2+2,h/2+2);drag.Moved=true;MoveDrag(true);
   Assert(Math.Abs(t.Options.Position[0].X*w-w/2-2)<.01&&count==t.Frame.Children.Count,"off disables old center magnet");
   CancelDrag();set(1);
   BeginDrag(t,0,new Vector());var layer=drag.Layer;
   Assert(!layer.IsHitTestVisible&&t.Frame.Children.Contains(layer),"guide overlay");
   var o=t.Options;
   o.Clock=o.Calendar=o.Sun=true;o.Prayers=false;o.SunMode=2;o.Depth=false;
   o.Style=1;o.Format=1;o.Analog=false;
   // Leave room for captions even at the minimum editor width. Test tight spacing separately.
   o.Scale=new[]{9,9,9,9};
   o.Position[1]=new Point(.15,.44);o.Position[2]=new Point(.85,.44);
   Controls();PositionWidgets(t);
   drag.Raw=new Point(w/2+2,h*.44+2);drag.Moved=true;MoveDrag(false);
   Assert(Math.Abs(o.Position[0].X*w-w/2-2)<.01&&Math.Abs(o.Position[0].Y*h-h*.44-2)<.01,"guides moved widget");
   Assert(layer.X.Spacing&&layer.Y.Found&&!layer.Y.Exact,"near row and gaps "+layer.X.Spacing+" "+layer.Y.Found+" "+layer.Y.Delta);
   Capture("guides-near");
   MoveDrag(true);
   Assert(layer.X.Exact&&layer.Y.Exact&&layer.X.Spacing&&Math.Abs(o.Position[0].X-.5)<.0001&&Math.Abs(o.Position[0].Y-.44)<.0001,"Ctrl snap "+o.Position[0]+" "+layer.X.Spacing+" "+layer.Y.Delta);
   Assert(o.Position[1]==new Point(.15,.44)&&o.Position[2]==new Point(.85,.44),"neighbours moved");
   Assert(layer.X.Labels&&layer.X.First==layer.X.Second&&!Txt("DragHint").Text.Contains("Интервалы"),"inline gap measurements, preview="+w+" gap="+(layer.X.GapTo-layer.X.GapFrom));
   Assert(((WidgetHandle)t.Handles[0]).Dragging&&t.Handles[0].CornerRadius.TopLeft>5,"drag outline");
   Capture("guides-row");
   o.Position[1]=new Point(.25,.44);o.Position[2]=new Point(.75,.44);
   PositionWidgets(t);MoveDrag(true);
   Assert(layer.X.Exact&&layer.X.Spacing&&!layer.X.Labels&&layer.X.First==layer.X.Second&&
    Txt("DragHint").Text=="Интервалы "+layer.X.First+" · "+layer.X.Second+" пкс","tight gaps in footer, preview="+w+" hint="+Txt("DragHint").Text);
   Capture("guides-tight");
   o.Position[1]=new Point(.15,.44);o.Position[2]=new Point(.85,.44);
   PositionWidgets(t);MoveDrag(true);
   MoveDrag(false);Assert(!layer.Y.Exact,"Ctrl release");
   o.SunMode=0;MoveDrag(false);
   Assert(GuideBoxes(drag)==2&&SameGroup(GroupBox(t,0),drag.Boxes[0]),"docked sun as a group "+GroupBox(t,0)+" vs "+drag.Boxes[0]);
   drag.Raw=new Point(w/2,h);MoveDrag(false);
   Assert(PreviewBox(t,2).Top<PreviewBox(t,0).Top&&GuideBoxes(drag)==2&&SameGroup(GroupBox(t,0),drag.Boxes[0]),"sun above clock");
   BackFromWidgets();
   Assert(!((WidgetHandle)t.Handles[0]).Dragging,"clear drag outline");
   Assert(editing&&drag==null&&!t.Frame.Children.Contains(layer)&&t.Options.Encode()==saved&&t.Undo==old,"escape cancels drag");
   set(2);BeginDrag(t,0,new Vector());drag.Moved=true;drag.Raw=new Point(w/2+2,h*.32);MoveDrag(false);
   Assert(Math.Abs(t.Options.Position[0].X-.5)<.0001,"soft snap");
   MoveDrag(true);Assert(Math.Abs(t.Options.Position[0].X-.5)>.0001,"Ctrl bypass");
   Assert(new WidgetStore(profile).Get(m).Encode()==saved,"drag wrote early");
   FinishDrag(true);Assert(t.Options.Encode()!=saved&&drag==null&&t.Frame.Children.Count==count,"drop did not commit");
   UndoPlacement();Assert(t.Options.Encode()==saved,"undo after snap");
   t.Undo=old;set(1);Choose(t,previousPart);
   var other=tiles[1];string second=other.Options.Encode();
   Choose(other,0,true,false);Pump(50);
   BeginDrag(other,0,new Vector());
   var column=other.Options;
   column.Clock=column.Calendar=column.Sun=true;column.Prayers=false;column.SunMode=2;column.Depth=false;
   column.Style=1;column.Format=1;column.Analog=false;column.Scale=new[]{9,9,9,9};
   column.Position[1]=new Point(.5,.2);column.Position[2]=new Point(.5,.8);
   Controls();PositionWidgets(other);
   var top=PreviewBox(other,1);var bottom=PreviewBox(other,2);
   drag.Raw=new Point(other.Frame.Width/2+1,(top.Bottom+bottom.Top)/2+1);
   drag.Moved=true;MoveDrag(true);
   Assert(drag.Layer.Y.Spacing&&drag.Layer.Y.Exact&&drag.Layer.X.Exact&&drag.Layer.Y.Labels,"column guides");
   Radio("Theme2").IsChecked=true;Capture("guides-column");Radio("Theme1").IsChecked=true;
   CancelDrag();Assert(other.Options.Encode()==second&&t.Options.Encode()==saved,"guide display isolation");
   Choose(t,previousPart);Pump(40);
  }
  void CheckEditorHeader(){
   var saved=selected.Options.Encode();var width=window.Width;var height=window.Height;
   var motionBefore=opt.Motion;
   var maxW=window.MaxWidth;var maxH=window.MaxHeight;
   window.MaxWidth=Math.Max(maxW,1136);window.MaxHeight=Math.Max(maxH,727);
   Radio("Effect1").IsChecked=true;
   window.Width=1136;window.Height=727;
   var tabs=Get<StackPanel>("ScreenTabs");
   var root=Get<Grid>("Root");
   Action<string> click=id=>Btn(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Pump(60);
   Assert(Get<Image>("Brand").IsVisible&&tabs.Children.Count==2&&Txt("WidgetCount").Text=="Включено 3 из 4","editor header");
   Assert(Math.Abs(tabs.TranslatePoint(new Point(tabs.ActualWidth/2,0),root).X-root.ActualWidth/2)<2,"centered display switch");
   Assert(tabs.TranslatePoint(new Point(),root).Y<Btn("EditorWall").TranslatePoint(new Point(),root).Y,"editor toolbar");
   var paths=tabs.Children.Cast<Button>().Select(b=>((System.Windows.Shapes.Path)((StackPanel)b.Content).Children[0]).Data.Bounds).ToArray();
   Assert(paths[0].Width>paths[0].Height&&paths[1].Width<paths[1].Height,"orientation icons");
   click("ExpandEditor");Pump(30);
   Assert(!Get<Border>("Inspector").IsVisible&&Btn("EditorWall").IsVisible&&tabs.IsVisible,"expanded editor");
   BackFromWidgets();Pump(30);
   Assert(editing&&Get<Border>("Inspector").IsVisible,"restore editor");
   ((Button)tabs.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump(30);
   Assert(selected==tiles[1]&&Txt("WidgetCount").Text=="Включено 0 из 4","display-specific count");
   ((Button)tabs.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Choose(tiles[0],1);
   Assert(selected.Options.Encode()==saved,"editor controls changed profile");
   Radio("Theme1").IsChecked=true;Capture("editor-light");
   click("Arrange");Capture("layout-auto");
   Btn("ThemeLayout").Focus();click("ThemeLayout");Capture("layout-theme");
   click("BeforeStyle");click("AfterStyle");BackFromWidgets();
   Assert(selected.Options.Encode()==saved&&!Btn("ThemeLayout").IsVisible,"layout comparison must be read only");
   CheckGuides();
   click("StylesButton");Capture("editor-styles");
   CheckStyleGallery();
   click("GalleryClose");Assert(!showStyles&&Get<Grid>("Viewer").IsEnabled,"return from gallery");
   Radio("Theme2").IsChecked=true;
   Choose(tiles[0],3);Modify(o=>{o.Styles[3]=9;o.PrayerMode=2;o.Opacity[3]=65;o.BackgroundOpacity[3]=40;o.Position[3]=new Point(.29,.69);});Capture("editor-dark");
   Assert(Get<ScrollViewer>("InspectorScroll").ScrollableHeight<1,"room for all four widget rows, overflow="+Get<ScrollViewer>("InspectorScroll").ScrollableHeight);
   UndoPlacement();Assert(selected.Options.Encode()==saved,"restore after dark preview");
   Radio("Effect"+(int)motionBefore).IsChecked=true;
   window.MaxWidth=maxW;window.MaxHeight=maxH;window.Width=width;window.Height=height;Choose(tiles[0],1);Pump(50);
  }
  void CheckEditor620(){
   var t=selected;var m=t.Monitor;var old=t.Options.Copy();
   parts[3].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(!t.Options.Prayers&&part==3,"inspection toggled widget");
   TogglePart(3,true);TogglePart(2,true);
   Modify(o=>{o.SunMode=2;o.PrayerMode=2;o.Format=2;o.Position[3]=o.Position[2]=new Point(.5,.82);});
   var stored=t.Options.Encode();
   Assert(t.Options.Conflicts(m.W,m.H,t.Light,opt.Fit)!=0,"collision fixture");
   ShowArrangement(false);
   Assert(candidate!=null&&candidate.Conflicts(m.W,m.H,t.Light,opt.Fit)==0,"arrange preview");
   BackFromWidgets();
   Assert(!showStyles&&new WidgetStore(profile).Get(m).Encode()==stored,"cancel layout saved");
   ShowArrangement(false);AcceptStyle();
   Assert(selected==t&&t.Options.Conflicts(m.W,m.H,t.Light,opt.Fit)==0,"arrange not applied");
   Capture("layout-620");
   Choose(t,3);ZoomWidget();Assert(zooming&&candidate!=null&&!Btn("ThemeLayout").IsVisible&&Btn("UseStyle").IsEnabled,"detail preview");Capture("zoom-620");AcceptStyle();
   UndoPlacement();Assert(t.Options.Encode()==stored&&t.Undo==null,"undo after zoom");
   Styles(true);InspectStyle(2);
   Assert(candidate.Position.SequenceEqual(t.Options.Position)&&candidate.Scale.SequenceEqual(t.Options.Scale),"style changed geometry");
   BackFromWidgets();BackFromWidgets();
   Modify(o=>{o.CopyGeometry(old);o.Sun=old.Sun;o.Prayers=old.Prayers;o.PrayerMode=old.PrayerMode;o.SunMode=old.SunMode;o.Format=old.Format;});
   Choose(t,0);
   Assert(old.Encode()==t.Options.Encode(),"fixture restore");
  }
  void Editor610(){
   var before=selected.Options.Copy();
   TogglePart(3,true);Choose(selected,3);Modify(o=>{o.PrayerMode=2;o.Calendar=false;o.City=0;o.Position[3]=new Point(.5,.64);});
   Capture("prayer-61");Picker630();
   Assert(part==3&&selected.Options.Prayers,"prayer toggle");
   TogglePart(2,true);Choose(selected,2);Modify(o=>{o.SunMode=2;o.Prayers=false;o.Position[2]=new Point(.5,.59);});
   Capture("solar-61");
   Assert(part==2&&selected.Options.Sun&&tiles[0].Options.Sun==false,"independent sun");
   var modes=Get<System.Windows.Controls.Primitives.UniformGrid>("SunModes");
   for(int i=0;i<3;i++){
    ((Button)modes.Children[i]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Assert(selected.Options.SunMode==i&&selected.Options.Docked==(i==0),"sun modes");
   }
   Assert(new WidgetStore(profile).Get(selected.Monitor).SunMode==2,"persist sun");
   TogglePart(3,true);TogglePart(0,false);TogglePart(2,false);
   Assert(selected.Options.Any&&selected.Options.First==3&&selected.Handles[3].IsVisible,"standalone prayers");
   TogglePart(0,true);
   Choose(selected,0);Modify(o=>o.Depth=true);Pump(30);
   Assert(selected.Light.Checked,"skyline not analyzed");
   Modify(o=>{o.Depth=false;o.Sun=false;o.Prayers=false;o.Calendar=before.Calendar;o.Position=before.Position;});
  }
  void Menu610(){
   var before=lib.Current;
   MenuAdvance();Assert(lib.Current.Same(before),"menu changed while stopped");
   bool save=opt.Alternate;
   opt.Alternate=false;running=true;
   locked=true;MenuAdvance();locked=false;Assert(lib.Current.Same(before),"locked menu");
   MenuAdvance();Wait();
   Assert(!opt.Alternate&&layout.Count(m=>lib.Current.At(m)!=before.At(m))==1,"menu failed to change one");
   var middle=lib.Current;opt.Alternate=true;
   var target=lib.NextScreen();
   Assert(target!=null&&middle.At(target)==before.At(target),"wrong timer continuation");
   MenuAdvance();Wait();
   Assert(lib.Current.At(target)!=middle.At(target)&&layout.Count(m=>lib.Current.At(m)!=middle.At(m))==1,"menu second");
   opt.Alternate=save;running=false;timer.Stop();StopMotion();
  }
  void Widgets600(){
   Widgets610();
   var white=new WidgetLight(Swatch(0xffffff));var black=new WidgetLight(Swatch(0x000000));
   var area=new Rect(5,5,50,50);
   Assert(white.Bright(area,100,100,false)&&!black.Bright(area,100,100,false),"automatic contrast");
   Assert(WidgetOptions.Parse("0,0,0,0,0,0,0,0,0,0,0,0,0,0")==null,"invalid style");
   Assert(WidgetOptions.Parse("1,1,1,0,0,1,1,1,8,1,0,0,0,0")==null,"invalid size");
   string bad=Directory.CreateDirectory(Path.Combine(profile,"bad-widgets")).FullName;
   File.WriteAllText(Path.Combine(bad,"widgets-v6.txt"),new string('X',33000));
   Assert(new WidgetStore(bad).Damaged,"oversize");
   WidgetSafetyChecks(white,black);WidgetUpgrade651();
   foreach(bool tall in new[]{true,false})for(int id=1;id<=WidgetOptions.StyleCount;id++)for(int format=0;format<3;format++){
    var o=new WidgetOptions{Clock=true,Calendar=true,Seconds=true,Twelve=true};
    o.Preset(id,tall);o.Format=format;
    double w=tall?240:456,h=tall?456:240;
    for(int p=0;p<2;p++){
     double prior=0;
     for(int size=0;size<8;size++){
      o.Scale[p]=size;
      var r=o.Bounds(p,w,h);
      Assert(r.Width>prior&&new Rect(0,0,w,h).Contains(r),"widget bounds "+id);
      prior=r.Width;
      var pos=WidgetOptions.Center(-200,2000,w,h,r.Size);
      Assert(pos.X>0&&pos.Y<1,"drag clamp");
      o.Position[p]=pos;
      Assert(WidgetOptions.Parse(o.Encode()).Encode()==o.Encode(),"settings");
     }
     var face=new WidgetFace();
     foreach(var day in new[]{new DateTime(2024,2,29,23,59,59),new DateTime(2026,3,31),new DateTime(2027,1,1)}){
      face.Set(o,p,tall,day);face.Measure(o.Natural(p));face.Arrange(new Rect(o.Natural(p)));
      face.Tick(day.AddSeconds(1));face.UpdateLayout();
     }
    }
   }
   Radio("Lang2").IsChecked=true;ShowSettings(false);
   LayoutShot("empty-widgets",1280,865,2,new[]{M("widget-left",0,0),M("widget-right",1920,-420,true)},4,1);
   Assert(!widgetTimer.IsEnabled&&!tiles.Any(t=>t.Options.Any),"widgets opt-in");
   Btn("WidgetsButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(editing&&!showStyles,"open editor");
   Capture("widgets-start");CheckWidgetAccordion();CheckLayout620();
   parts[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(Get<StackPanel>("PartControls").Visibility==Visibility.Visible,"options when disabled");
   Btn("StylesButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   var cards=Get<System.Windows.Controls.Primitives.UniformGrid>("StyleCards");
   ((Button)cards.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(showStyles&&candidate!=null&&!selected.Options.Any,"style preview saved prematurely");
   Btn("UseStyle").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(!showStyles&&!tiles[0].Options.Any,"style enabled hidden widgets");
   TogglePart(1,true);
   Assert(part==0&&Get<StackPanel>("PartControls").IsVisible,"switch moved open settings");
   parts[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));TogglePart(0,true);
   Assert(Get<StackPanel>("PartControls").Visibility==Visibility.Collapsed&&tiles[0].Options.Clock,"switch opened settings");
   CheckStyleLayout();CheckPartStyles();
   Pump(60);var previousToggle=enabledParts[0];
   var slider=Get<Slider>("WidgetSize");
   slider.Value=5;
   Assert(slider==Get<Slider>("WidgetSize")&&previousToggle==enabledParts[0]&&previousToggle.IsLoaded,"controls rebuilt");
   Assert(tiles[0].Options.Scale[0]==5&&tiles[0].Options.Scale[1]==WidgetOptions.Normal,"independent sizes");
   Modify(o=>{o.Position[0]=new Point(.68,.27);o.Format=0;});
   var stored=selected.Options.Encode();
   Styles(true);InspectStyle(1);AcceptStyle();
   Assert(selected.Options.Encode()==stored,"same style lost settings");
   Styles(true);InspectStyle(2);Compare(true);Compare(false);Capture("widgets-compare");
   BackFromWidgets();BackFromWidgets();
   Assert(!showStyles&&new WidgetStore(profile).Get(selected.Monitor).Encode()==stored,"cancel comparison wrote settings");
   Modify(o=>{o.Scale[0]=WidgetOptions.Normal;o.Position[0]=new Point(.68,.27);});
   var right=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
    PresentationSource.FromVisual(window),Environment.TickCount,System.Windows.Input.Key.Right){RoutedEvent=UIElement.PreviewKeyDownEvent};
   parts[0].RaiseEvent(right);
   Assert(right.Handled&&Math.Abs(tiles[0].Options.Position[0].X-.69)<.001,"keyboard placement");
   UndoPlacement();
   Assert(tiles[0].Options.Position[0].X==.68,"keyboard placement undo");
   var toggle=enabledParts[0];
   toggle.IsChecked=false;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(!tiles[0].Options.Clock&&tiles[0].Options.Calendar,"calendar only");
   var calendarOnly=selected.Options.Encode();
   Assert(Btn("Arrange").IsEnabled,"arrange a single widget");
   Btn("Arrange").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Btn("ThemeLayout").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(arranging&&themePreview&&!candidate.Clock,"disabled clock in theme preview");
   BackFromWidgets();
   Assert(selected.Options.Encode()==calendarOnly,"layout cancel changed single widget");
   Modify(o=>{o.Clock=true;o.Preset(1,false);});
   Choose(tiles[1],1);Modify(o=>{o.Clock=o.Calendar=true;o.Preset(15,true);o.Seconds=true;});
   Choose(tiles[0],0);Capture("widgets-clock");
   var plate=Get<Slider>("BackgroundOpacity");
   var priorPlate=tiles[0].Options.Encode();
   var opacity=Get<Slider>("WidgetOpacity");
   Assert(opacity.Minimum==20&&opacity.Maximum==100&&opacity.Value==100,"opacity range");
   for(int i=0;i<WidgetOptions.Parts;i++){
    Choose(tiles[0],i,!tiles[0].Options.Enabled(i));
    int value=20+17*i;
    opacity.Value=value;
    var state=new WidgetStore(profile);
    var expected=WidgetOptions.Parse(priorPlate);
    expected.Opacity[i]=value;
    Assert(opacity.IsVisible&&Txt("OpacityValue").Text==value+" %"&&tiles[0].Faces[i].Opacity==value/100.0,"preview opacity "+i);
    Assert(state.Get(layout[0]).Encode()==expected.Encode()&&state.Get(layout[1]).Opacity.All(n=>n==100),"per-monitor opacity "+i);
    Btn("ResetOpacity").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Assert(tiles[0].Options.Encode()==priorPlate&&opacity.Value==100,"opacity reset "+i);
    UndoPlacement();
    Assert(tiles[0].Options.Encode()==expected.Encode()&&opacity.Value==value,"opacity undo "+i);
    opacity.Value=100;
   }
   for(int i=0;i<4;i++){
    Choose(tiles[0],i,!tiles[0].Options.Enabled(i));
    Assert(plate.IsVisible&&plate.Minimum==0&&plate.Maximum==100&&plate.Value==100,"background control "+i);
    plate.Value=0;
    var saved=new WidgetStore(profile).Get(layout[0]);
    Assert(!saved.HasBackground(i)&&saved.BackgroundOpacity.Count(x=>x==100)==3,"hidden background "+i);
    UndoPlacement();
    Assert(tiles[0].Options.Encode()==priorPlate&&plate.Value==100,"background undo "+i);
    opacity.Value=65;
    plate.Value=37;
    var state=new WidgetStore(profile);
    var expected=WidgetOptions.Parse(priorPlate);
    expected.Opacity[i]=65;expected.BackgroundOpacity[i]=37;
    Assert(state.Get(layout[0]).Encode()==expected.Encode()&&state.Get(layout[1]).BackgroundOpacity.All(x=>x==100),"per-monitor background "+i);
    Assert(Txt("BackgroundValue").Text=="37 %"&&tiles[0].Faces[i].Opacity==.65,"independent opacity "+i);
    Btn("ResetBackground").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Assert(plate.Value==100&&opacity.Value==65,"independent background reset "+i);
    UndoPlacement();
    Assert(tiles[0].Options.Encode()==expected.Encode()&&plate.Value==37,"undo background reset "+i);
    plate.Value=100;opacity.Value=100;
    Assert(tiles[0].Options.Encode()==priorPlate,"restore original profile "+i);
   }
   Choose(tiles[0],0);
   Styles(true);Capture("widgets-gallery");
   Assert(Get<System.Windows.Controls.Primitives.UniformGrid>("StyleCards").Children.Count==WidgetOptions.StyleCount,"gallery");
   Styles(false);Choose(tiles[1],1);
   Assert(part==1,"lost calendar on screen change");
   Assert(widgetTimer.IsEnabled&&widgetTimer.Interval.TotalMilliseconds<=1015,"seconds");
   Assert(new WidgetStore(profile).Get(layout[0]).Style==1&&new WidgetStore(profile).Get(layout[1]).Style==15,"independent styles");
   Modify(o=>{o.Seconds=false;o.DigitEffect=0;o.Scale[1]=1;});
   Radio("Theme1").IsChecked=true;Capture("widgets-date");Editor610();
   window.Width=845;window.Height=565;Capture("widgets-small");CheckEditor620();
   Assert(Get<Border>("GuideSymbol").IsVisible&&Get<Border>("GuideSymbol").ToolTip!=null,"compact guide icon");
   Btn("WidgetsButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(!editing&&!showStyles&&Get<System.Windows.Controls.Primitives.UniformGrid>("StyleCards").Children.Count==0,"close editor");
   window.Width=1180;window.Height=820;
   locked=true;TickWidgets();Assert(!widgetTimer.IsEnabled,"locked clock");locked=false;TickWidgets();
   Radio("Effect1").IsChecked=true;opt.Quiet=opt.Battery=false;
   var priorPair=lib.Current;
   SendShortcut(0);Wait();
   Assert(!lib.Current.Same(priorPair)&&motion!=null&&motion.Active,"hotkey did not animate");
   var current=lib.Current;
   // The desktop layer can already be visible while Preview is awaiting the hand-off.
   loading=true;
   SendShortcut(3);
   Assert(lib.Current.Same(current)&&pendingShortcut==3,"shortcut cut off the desktop transition during loading");
   running=true;MenuAdvance();
   Assert(lib.Current.Same(current)&&pendingShortcut==5,"menu did not wait for desktop hand-off");
   running=false;loading=false;
   SendShortcut(1);
   Assert(lib.Current.Same(current)&&pendingShortcut==1,"repeated shortcut interrupted fade");
   Pump(1420);Wait();
   Assert(lib.Current.Same(priorPair)&&pendingShortcut<0,"previous shortcut");
   StopMotion();SendShortcut(2);Wait();
   Assert(motion.Active&&lib.Current.At(layout[1])==priorPair.At(layout[1]),"landscape hotkey");
   StopMotion();SendShortcut(3);Wait();Assert(motion.Active,"portrait hotkey");
   Radio("Effect4").IsChecked=true;SendShortcut(0);Wait();Assert(motion==null,"disabled motion");Menu610();
   window.Hide();Unload();running=true;Radio("Effect1").IsChecked=true;
   SendShortcut(0);Wait();
   Assert(motion!=null&&!motion.Active&&displayed==null&&!widgetTimer.IsEnabled,"hidden hotkey skipped transition planning or leaked preview");
   running=false;timer.Stop();StopMotion();Array.Clear(activeKeys,0,5);
   window.Show();Preview(false,false);Wait();
   Assert(widgetTimer.IsEnabled,"visible after hide");
   ShowSettings(true);Radio("Lang1").IsChecked=true;ShowSettings(false);
   Assert(Btn("WidgetsButton").Content.ToString()=="Widgets","English widgets");
   EditWidgets(true);Styles(true);Capture("widgets-en");
   Btn("WidgetBack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(editing&&!showStyles,"back from gallery");
   EditWidgets(false);
   CheckEditorScreens();
   Console.WriteLine("6.0: sizes, dates, rendering, settings, display isolation, hotkeys and cleanup OK");
  }
  void CheckEditorScreens(){
   Radio("Lang2").IsChecked=true;ShowSettings(false);
   var a=M("ux1",0,0);var b=M("ux2",1920,0);var c=M("ux3",3840,-420,true);
   LayoutShot("ux-three",845,565,1,new[]{a,b,c},1,2,4);
   EditWidgets(true);Choose(tiles[1],0);Modify(o=>o.Clock=true);Pump(50);
   Assert(tiles.Count(t=>t.Frame.IsVisible)==1&&selected.Frame.IsVisible,"editor zoom");
   Assert(selected.Badge!=null&&!selected.Badge.IsHitTestVisible&&!selected.Badge.IsVisible,"badge intercept");
   Box("Fit").IsChecked=true;Box("Fit").RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
   Styles(true);InspectStyle(3);
   var preview=(Canvas)Get<Viewbox>("StylePreview").Child;
   var picture=(Image)preview.Children[0];
   Assert(picture.Source==tiles[1].Image.Source&&picture.Source!=tiles[0].Image.Source&&picture.Stretch==Stretch.Uniform,"wrong preview");
   BackFromWidgets();BackFromWidgets();
   Choose(tiles[2],1);Modify(o=>{o.Calendar=true;o.Format=0;o.Scale[1]=0;});
   for(int i=0;i<9;i++){
    var center=new Point(.2+.3*(i%3),.2+.3*(i/3));
    Modify(o=>o.Position[1]=center);
    Pump(15);
    Assert((selected.Options.Position[1]-center).Length<.002,"saved position "+i);
    var box=selected.Handles[1];var pt=box.TranslatePoint(new Point(box.ActualWidth/2,box.ActualHeight/2),selected.Frame);
    var hit=selected.Frame.InputHitTest(pt) as DependencyObject;
    Assert(hit==box||(hit!=null&&box.IsAncestorOf(hit)),"drag target "+i);
   }
   Capture("widgets-three");
   Assert(Get<StackPanel>("ScreenTabs").Children.Count==3,"missing third display");
   var toolbar=Get<DockPanel>("ScreenBar");
   Assert(Btn("UndoPlace").TranslatePoint(new Point(),toolbar).X>=Box("EditorTransition").TranslatePoint(new Point(Box("EditorTransition").ActualWidth,0),toolbar).X,"compact editor toolbar overlap");
   Btn("StylesButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump(40);
   Assert(Get<ScrollViewer>("StyleList").IsVisible&&Get<ScrollViewer>("StyleList").ViewportHeight>120,"small style picker");
   BackFromWidgets();
   string original=selected.Options.Encode();
   for(int id=1;id<=WidgetOptions.StyleCount;id++){
    Styles(true);InspectStyle(id);Compare(true);Compare(false);
    BackFromWidgets();BackFromWidgets();
    Assert(!showStyles&&candidate==null&&selected.Options.Encode()==original&&part==1,"preview changed settings "+id);
    Assert(Get<System.Windows.Controls.Primitives.UniformGrid>("StyleCards").Children.Count==0&&Get<Viewbox>("StylePreview").Child==null,"preview retained "+id);
   }
   EditWidgets(false);Pump(60);
   Assert(tiles.All(t=>t.Frame.IsVisible),"main map lost");
   Box("Fit").IsChecked=false;Box("Fit").RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
   ShowSettings(true);Radio("Nav2").IsChecked=true;Radio("Effect1").IsChecked=true;
   window.Width=1020;window.Height=878;
   Get<ScrollViewer>("Prefs").ScrollToHome();Pump(50);
   var prior=lib.Current;PlayDemo();Assert(demo!=null&&demo.Active&&demo.Screens==0&&lib.Current.Same(prior),"live transition side effects");
   Pump(60);
   Capture("widgets-settings");
   Assert(tiles.Count==3&&tiles.All(t=>Txt("Summary").Text.Contains(
    Label(t.Monitor)+" — "+PhotoCount(lib.Find(t.Monitor).Deck.Length))),"folder counts per display");
   Radio("Nav3").IsChecked=true;Pump(160);Capture("folder-counts");
   Assert(demo==null&&Get<Image>("DemoImage").Source==null,"hidden transition preview retained");
   PlayDemo();Assert(demo==null,"hidden preview restarted");
   var details=Get<StackPanel>("DisplayFolderDetails");
   var byDisplay=Get<System.Windows.Controls.Primitives.ToggleButton>("DisplayFolders");
   Assert(!details.IsVisible&&byDisplay.IsChecked==false,"per-display settings should start collapsed");
   byDisplay.IsChecked=true;Pump(80);
   Assert(details.IsVisible&&tiles.All(t=>t.PathLabel.Text==(t.Monitor.Tall?"По вертикали":"По горизонтали")&&
    (string)t.PathLabel.ToolTip==lib.Find(t.Monitor).Folder),"automatic paths repeated or mismatched");
   Capture("folder-details");
   byDisplay.IsChecked=false;Pump(50);
   Assert(!details.IsVisible,"per-display settings did not collapse");
   Assert(Txt("Delay").Text.IndexOf("3 экран",StringComparison.Ordinal)<0||layout.Count==3,"stale display count");
   Capture("folders-620");
   Radio("Nav5").IsChecked=true;Pump(160);
   Assert(Txt("AboutVersion").IsVisible&&!Get<StackPanel>("FolderSettings").IsVisible,"about page");
   var version=FileVersionInfo.GetVersionInfo(typeof(Program).Assembly.Location).FileVersion;
   Assert(Txt("AboutVersion").Text.StartsWith("DuoWall "+new Version(version).ToString(3)+" ",StringComparison.Ordinal),"about version");
   Radio("Nav2").IsChecked=true;Pump(160);
   Btn("DemoZoom").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Capture("demo-620");
   Btn("DemoZoom").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Radio("Nav4").IsChecked=true;
   Btn("Hot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(Get<ScrollViewer>("KeysPane").IsVisible&&Radio("Nav4").IsVisible,"shortcut page unavailable");
   Btn("KeysBack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(Btn("Hot").IsVisible&&Radio("Nav4").IsChecked==true,"return to system settings");
   Btn("Hot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Radio("Nav4").RaiseEvent(new RoutedEventArgs(RadioButton.ClickEvent));
   Assert(Btn("Hot").IsVisible&&!Get<ScrollViewer>("KeysPane").IsVisible,"system link returns from shortcuts");
   Btn("Hot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Radio("Nav1").IsChecked=true;
   Assert(!Get<ScrollViewer>("KeysPane").IsVisible&&Input("Minutes").IsVisible,"navigation from shortcuts");
   ShowSettings(false);
   Assert(demo==null&&Get<Image>("DemoImage").Source==null,"demo leak");
   appliedPhotos=lib.Current;shellLights[b.Id]=new WidgetLight(Swatch(0xffffff));
   running=false;SetLayout(new List<MonitorInfo>{M("ux2",0,0,true),M("new",1080,0)});
   Assert(appliedPhotos!=null&&appliedPhotos.At(layout[0])==prior.At(b)&&appliedPhotos.At(layout[1])==null,"paused layout lost");
   Assert(shellLights.Count==1&&shellLights.ContainsKey(b.Id),"lost matte");
   ReleaseWidgets();Radio("Lang1").IsChecked=true;ShowSettings(false);
  }
  static byte LayerAlpha(Grid layer){
   layer.Measure(new Size(160,90));layer.Arrange(new Rect(0,0,160,90));layer.UpdateLayout();
   var bitmap=new RenderTargetBitmap(160,90,96,96,PixelFormats.Pbgra32);
   bitmap.Render(layer);
   var pixels=new byte[160*90*4];bitmap.CopyPixels(pixels,640,0);
   long sum=0;
   for(int i=3;i<pixels.Length;i+=4)sum+=pixels[i];
   return (byte)(sum/(160*90));
  }
  static int CardTone(WidgetFace face){
   var size=new Size(224,198);
   face.Measure(size);face.Arrange(new Rect(size));face.UpdateLayout();
   var image=new RenderTargetBitmap(224,198,96,96,PixelFormats.Pbgra32);
   image.Render(face);
   var p=new byte[4];
   image.CopyPixels(new Int32Rect(20,30,1,1),p,4,0);
   Assert(p[3]>120,"widget disappeared while changing colour");
   return p[2]*255/p[3];
  }
  static void CheckWidgetTones(){
   using(var fx=new WallpaperMotion(Transition.Fade,false))
   using(var wave=new WallpaperMotion(Transition.Wave,false))
   using(var bloom=new WallpaperMotion(Transition.Bloom,false)){
    for(int id=2;id<=4;id++)for(int part=0;part<WidgetOptions.Parts;part++){
     var options=new WidgetOptions{Clock=true,Calendar=true,Sun=true,Prayers=true,Style=id};
     var probe=new WidgetFace();
     probe.Set(options,part,false,DateTime.Today);
     probe.BlendTo(true,fx,.5,.5,false);
     Assert(!probe.Blending,"fixed plate palette "+id+"/"+part);
     var floating=options.Copy();floating.BackgroundOpacity[part]=0;
     probe.Set(floating,part,false,DateTime.Today);
     probe.BlendTo(true,fx,.5,.5,false);
     Assert(probe.Blending,"automatic floating palette "+id+"/"+part);
     probe.Set(options,part,true,DateTime.Today);
     Assert(!probe.Blending,"stale floating palette");
    }
    var meadow=new WidgetOptions{Clock=true,Calendar=true,Sun=true,Prayers=true,Style=ThemeLayouts.Herbarium};
    for(int part=0;part<WidgetOptions.Parts;part++){
     var plant=new WidgetFace();
     plant.Set(meadow,part,false,new DateTime(2026,12,28,8,49,36));
     plant.BlendTo(true,fx,.5,.5,false);
     Assert(plant.Blending,"Herbarium tone "+part);
     plant.EndTone();
    }
    var o=new WidgetOptions{Calendar=true,Format=2,Style=10};
    var now=new DateTime(2026,12,23,10,1,0);
    var face=new WidgetFace();var native=new WidgetFace();
    face.Set(o,1,false,now);native.Set(o,1,false,now);
    int dark=CardTone(face);
    Assert(dark<80,"initial calendar tone");
    face.BlendTo(false,fx,.5,.5,false);
    Assert(!face.Blending,"same tone animated");
    o.Colors[1]=2;face.BlendTo(true,fx,.5,.5,false);
    Assert(!face.Blending,"manual colour animated");
    o.Colors[1]=0;
    Assert(wave.Tone(.1,.5,false).BeginTime<wave.Tone(.9,.5,false).BeginTime,"wave direction");
    Assert(bloom.Tone(.5,.5,false).BeginTime<bloom.Tone(.9,.9,false).BeginTime,"bloom direction");
    face.BlendTo(true,fx,.5,.5,false);
    native.BlendTo(true,fx,.5,.5,true);
    native.Set(o,1,true,now);
    Assert(face.Blending&&native.Blending,"missing colour clocks");
    // Sample both real opacity clocks at a known frame. A busy dispatcher can
    // advance past the entire fade between two reads of a rendered pixel.
    var reveal=face.ToneClocksForTest;
    var shell=native.ToneClocksForTest;
    foreach(var clock in shell)Assert(clock.Timeline.BeginTime==TimeSpan.FromMilliseconds(550),"Explorer delay");
    Assert(Math.Abs(CardTone(native)-dark)<4,"colour ahead of Explorer");
    foreach(var clock in reveal.Concat(shell)){
     var duration=clock.Timeline.Duration.TimeSpan;
     Assert(duration>TimeSpan.Zero,"missing tone duration");
     clock.Controller.Pause();
     clock.Controller.SeekAlignedToLastTick(TimeSpan.FromTicks(duration.Ticks/2),TimeSeekOrigin.BeginTime);
    }
    int mid=CardTone(face),shellMid=CardTone(native);
    Assert(mid>dark+12&&mid<205&&shellMid>dark+12&&shellMid<205,"abrupt widget colour change "+mid+"/"+shellMid);
    foreach(var clock in reveal.Concat(shell))clock.Controller.Resume();
    var watch=Stopwatch.StartNew();
    while(watch.ElapsedMilliseconds<3000&&(native.Blending||reveal[1].CurrentState!=ClockState.Filling))Pump(20);
    Assert(!native.Blending&&CardTone(native)>215,"native final colour or clock cleanup");
    Assert(reveal[1].CurrentState==ClockState.Filling&&CardTone(face)>215,"reveal lost final tone before hand-off");
    face.EndTone();Assert(CardTone(face)==dark,"cancelled reveal changed widget");
    face.BlendTo(true,fx,.5,.5,false);face.Set(o,1,true,now);face.EndTone();
    Assert(!face.Blending&&CardTone(face)>215,"interrupted transition lost committed tone");
   }
  }
  // Drive the real WPF timelines to known positions. A busy dispatcher can
  // skip the entire visible part of a moving mask between two screen reads.
  static void CheckRevealFrames(Transition mode){
   var layer=new Grid();
   var incoming=new Border{Background=Brushes.White,Opacity=0};
   layer.Children.Add(incoming);
   var clocks=new List<AnimationClock>();
   WallpaperMotion.ConfigureReveal(incoming,mode,(target,property,animation)=>{
    var clock=animation.CreateClock();
    clocks.Add(clock);
    target.ApplyAnimationClock(property,clock);
    clock.Controller.Pause();
   });
   try{
    if(mode==Transition.Wave)Assert(incoming.OpacityMask is LinearGradientBrush,"missing wave mask");
    if(mode==Transition.Bloom)Assert(incoming.OpacityMask is RadialGradientBrush,"missing bloom mask");
    var duration=clocks.First().Timeline.Duration.TimeSpan;
    Assert(duration>TimeSpan.Zero&&clocks.All(c=>c.Timeline.Duration.TimeSpan==duration),"reveal timing "+mode);
    int previous=-1;
    foreach(int percent in new[]{0,35,50,65,100}){
     var time=TimeSpan.FromTicks(duration.Ticks*percent/100);
     foreach(var clock in clocks)clock.Controller.SeekAlignedToLastTick(time,TimeSeekOrigin.BeginTime);
     int alpha=LayerAlpha(layer);
     Assert(alpha>previous&&(percent!=0||alpha==0)&&(percent!=50||alpha>5&&alpha<250)&&(percent!=100||alpha>=254),
      "reveal "+mode+" at "+percent+"%: alpha "+alpha+", previous "+previous);
     previous=alpha;
    }
   }finally{foreach(var clock in clocks)clock.Controller.Remove();}
  }
  void DesktopTransitions(){
   CheckWidgetTones();
   string dir=Fixtures(profile,"motion",1,3);
   var first=M("deleted",-1920,0);first.Wallpaper=Path.Combine(dir,"gone.bmp");
   var second=M("blocked",0,0,true);second.Wallpaper=null;
   var third=M("cache",1080,0);third.Wallpaper=Path.Combine(profile,"old","cache.bmp");
   var same=M("same",3000,0);same.Wallpaper=Path.Combine(dir,"photo1.bmp");
   var all=new[]{first,second,third,same};
   var selection=new Selection(all,m=>m==third?Path.Combine(dir,"photo3.bmp"):same.Wallpaper);
   var area=new RectNative{Left=-1920,Right=4920,Bottom=1920};
   var effects=new List<WallpaperMotion>();
   var tasks=new List<System.Threading.Tasks.Task<bool>>();
   var layers=new List<Grid>();
   var other=new List<Grid>();
   try{
    foreach(var mode in new[]{Transition.Fade,Transition.Zoom,Transition.Drift,Transition.Wave,Transition.Bloom}){
     CheckRevealFrames(mode);
     var fx=new WallpaperMotion(mode,mode==Transition.Drift);effects.Add(fx);
     fx.Prepare(all,selection,0,area);fx.Decode();
     var seen=new List<string>();
     fx.AttachFrames((m,layer)=>{
      seen.Add(m.Id);
      if(m==second)throw new InvalidOperationException("test: surface unavailable");
      if(m==first)layers.Add(layer);
      if(m==third)other.Add(layer);
     });
     Assert(seen.SequenceEqual(new[]{"deleted","blocked","cache"})&&fx.Active,"old wallpaper or failed display blocked transition");
     Assert(fx.Reveals(first)&&fx.Reveals(third)&&!fx.Reveals(second)&&!fx.Reveals(same),"wrong widget transition display");
     Assert(layers.Last().Children.Count==1&&LayerAlpha(layers.Last())==0,"incoming layer obscured old desktop");
    }
    foreach(var fx in effects)tasks.Add(fx.RevealDesktop());
    // Also exercise real-time completion, hand-off and cancellation.
    var elapsed=Stopwatch.StartNew();
    while(elapsed.ElapsedMilliseconds<2000&&tasks.Any(t=>!t.IsCompleted))Pump(30);
    var finished=new int[effects.Count];
    for(int i=0;i<effects.Count;i++){
     int slot=i;
     effects[i].Finished+=()=>finished[slot]++;
     Assert(tasks[i].IsCompleted&&tasks[i].Result&&effects[i].Active&&LayerAlpha(layers[i])>=254,"incomplete hand-off "+i);
     effects[i].Play();
    }
    // The shell can be cross-fading behind the new frame even after SetWallpaper returns.
    // Once revealed, neither monitor may show any part of the old desktop again.
    var handoff=Stopwatch.StartNew();
    while(handoff.ElapsedMilliseconds<1450){
     Pump(75);
     if(handoff.ElapsedMilliseconds>=1550)break;
     for(int i=0;i<effects.Count;i++){
      Assert(finished[i]==0&&effects[i].Active&&LayerAlpha(layers[i])>=254&&LayerAlpha(other[i])>=254,
       "old wallpaper leaked through completed transition "+i);
     }
    }
    Pump(400);
    Assert(effects.All(x=>!x.Active),"desktop layer cleanup");
    foreach(var fx in effects)fx.Dispose();
    Assert(finished.All(n=>n==1),"queued transition signalled more or less than once");
   }finally{foreach(var fx in effects)fx.Dispose();}
   using(var fx=new WallpaperMotion(Transition.Wave,false)){
    fx.Prepare(all,selection,0,area);fx.Decode();fx.AttachFrames((m,layer)=>{});
    var pending=fx.RevealDesktop();
    fx.Dispose();
    Assert(!fx.Active&&pending.IsCompleted&&!pending.Result,"cancelled reveal blocked the decoder");
   }
   Console.WriteLine("Desktop transitions: five effects sampled at fixed times, hand-off, cancellation, display isolation OK");
  }
  static void CheckChoice(RadioButton radio){
   var border=(Border)radio.Template.FindName("sel",radio);
   var text=border.Child as ContentPresenter;
   Assert(text!=null&&text.ActualWidth>0&&Math.Abs(text.TranslatePoint(new Point(),border).X*2+text.ActualWidth-border.ActualWidth)<=2,
    "choice label not centered "+radio.Name);
   if(radio.IsChecked==true)Assert(border.Background==radio.FindResource("Tint")&&radio.FontWeight==FontWeights.SemiBold,
    "choice lost selection highlight "+radio.Name);
  }
  void CheckSettingsPages(){
   Assert(Get<StackPanel>("SettingsNav").Children.Count==6,"settings navigation count");
   double height=window.Height;
   int savedTheme=opt.Theme;
   window.Height=565;
   string lang=L.T("ru","en");
   Radio(lang=="ru"?"Theme2":"Theme1").IsChecked=true;
   for(int i=0;i<6;i++){
    Radio("Nav"+i).IsChecked=true;
    window.UpdateLayout();
    for(int j=0;j<6;j++){
     var nav=Radio("Nav"+j);
     Assert(nav.IsVisible&&nav.IsChecked==(i==j)&&Get<Border>("Group"+j).IsVisible==(i==j),"wrong settings page "+i+"/"+j);
     Assert(nav.Content!=null&&nav.Tag is Geometry&&nav.Tag.ToString()==Get<ContentControl>("Section"+j).Tag.ToString(),"missing navigation label or icon");
    }
    Pump(165);
    Capture("nav-"+lang+"-"+i);
    if(i==1)Assert(Input("Minutes").Text==opt.Minutes.ToString(),"different selected and custom intervals");
    if(i==4){
     var info=Btn("MenuInfo");var tip=(ToolTip)info.ToolTip;
     var state=Box("MenuNext").IsChecked;
     Assert(info.IsVisible&&info.TranslatePoint(new Point(info.ActualWidth,0),Get<Border>("Group4")).X<=Get<Border>("Group4").ActualWidth,"menu help clipped");
     info.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     Pump(40);
     Assert(tip.IsOpen&&Box("MenuNext").IsChecked==state&&((TextBlock)tip.Content).Text.Contains("Windows 11"),"desktop menu help changed setting");
     var escape=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
      PresentationSource.FromVisual(window),Environment.TickCount,System.Windows.Input.Key.Escape){
       RoutedEvent=UIElement.PreviewKeyDownEvent
     };
     info.RaiseEvent(escape);
     Assert(escape.Handled&&!tip.IsOpen&&SettingsOpen&&info.IsVisible,"help escape closed settings");
     info.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
   }
   Assert(!((ToolTip)Btn("MenuInfo").ToolTip).IsOpen,"tooltip left open after navigation");
   Radio("Theme"+savedTheme).IsChecked=true;
   window.Height=height;
   Radio("Nav3").IsChecked=true;Radio("Nav0").IsChecked=true;Radio("Nav1").IsChecked=true;
   Pump(200);
   Assert(Get<Grid>("SettingsContent").Opacity==1&&Get<ScrollViewer>("Prefs").VerticalOffset<2,"settings fade or scroll stuck");
   int minutes=opt.Minutes;
   Input("Minutes").Text=minutes==23?"24":"23";
   Radio("Nav0").IsChecked=true;
   Assert(opt.Minutes==(minutes==23?24:23),"interval lost on navigation");
   SetInterval(minutes);
  }
  void Effects520(){
   DesktopTransitions();
   var picker=new TransitionPicker();
   var last=Transition.Off;
   var seen=new HashSet<Transition>();
   for(int i=0;i<1000;i++){
    var pick=picker.Pick(Transition.Random);
    Assert(pick!=last&&pick!=Transition.Off&&pick!=Transition.Random,"random effect");
    seen.Add(pick);last=pick;
   }
   Assert(seen.Count==5,"missing random effect");
   var legacy=new Options();
   Assert(!legacy.Colors,"color match should be opt-in");
   legacy.Parse(new[]{"E4","C1","E-1","E7","E9999999"});
   Assert(legacy.Motion==Transition.Off&&legacy.Colors,"legacy preferences");
   ShowSettings(true);
   foreach(int lang in new[]{2,1}){
    Radio("Lang"+lang).IsChecked=true;
    window.Width=845;window.UpdateLayout();
    Assert(PhotoCount(0)==(lang==2?"0\u00A0фото":"0\u00A0photos")&&
     PhotoCount(1)==(lang==2?"1\u00A0фото":"1\u00A0photo")&&
     PhotoCount(784)==(lang==2?"784\u00A0фото":"784\u00A0photos"),"localized photo counts");
    Assert(Txt("Summary").Text.Contains(Label(layout[1])+" — "+PhotoCount(0)),"new display without a scanned folder");
    CheckSettingsPages();
    window.UpdateLayout();
    foreach(var key in new[]{"Theme0","Theme1","Theme2","Lang0","Lang1","Lang2"})CheckChoice(Radio(key));
    Assert(Radio("Theme0").ActualWidth>(lang==2?112:60),"clipped theme text after language switch");
    Radio("Nav1").IsChecked=true;window.UpdateLayout();
    foreach(var key in new[]{"Together","Alternate"})CheckChoice(Radio(key));
    var toggle=Btn("SettingsButton");
    var label=lang==2?"Закрыть настройки":"Close settings";
    Assert(toggle.ActualWidth==40&&Txt("SettingsIcon").Text=="\uE711"&&
     Txt("SettingsIcon").FontFamily.Source=="Segoe MDL2 Assets"&&
     (string)toggle.ToolTip==label+" (Esc)"&&System.Windows.Automation.AutomationProperties.GetName(toggle)==label,"settings close icon");
    toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Assert(!SettingsOpen&&Txt("SettingsIcon").Text=="\uE713","settings close returns to main");
    toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Assert(SettingsOpen&&Txt("SettingsIcon").Text=="\uE711"&&Radio("Nav1").IsChecked==true&&Input("Minutes").IsVisible,"settings reopen last section");
    Radio("Nav2").IsChecked=true;
    foreach(Transition kind in Enum.GetValues(typeof(Transition))){
     var radio=Radio("Effect"+(int)kind);
     radio.IsChecked=true;window.UpdateLayout();
     Assert(opt.Motion==kind&&radio.IsChecked==true&&radio.ActualWidth>0&&radio.ToolTip!=null,"effect "+kind+" got "+opt.Motion+" width "+radio.ActualWidth);
     CheckChoice(radio);
     var restored=new Options();restored.Read(config);
     Assert(restored.Motion==kind,"effect setting not persisted");
     if(kind!=Transition.Random)Assert(picker.Pick(kind)==kind,"fixed effect");
    }
    Radio("Nav5").IsChecked=true;Pump(160);Capture("about-"+lang);
    Assert(Txt("AboutAuthor").Text==(lang==2?"Автор — gkhabada":"Author — gkhabada"),"author localization");
    Assert(Txt("AboutVersion").Text.Contains("© 2026 DuoWall contributors"),"copyright notice");
    Assert(Input("AboutSite").IsReadOnly&&Input("AboutSite").Text=="gkhabada.ru","author website");
    Assert(Input("AboutGitHub").IsReadOnly&&Input("AboutGitHub").Text=="github.com/gkhabada","author GitHub");
    Radio("Nav2").IsChecked=true;Pump(160);Capture("effects-"+lang);
   }
   var host=new Grid{Width=160,Height=90,Background=Brushes.Black};
   var old=Swatch(0xff0000);var next=Swatch(0x0000ff);
   foreach(var kind in new[]{Transition.Drift,Transition.Bloom,Transition.Off}){
    using(var fx=new WallpaperMotion(kind,false)){
     fx.Preview(host,old,next);fx.Play();
     if(kind==Transition.Off){Assert(!fx.Active&&host.Children.Count==0,"Off cleanup");continue;}
     Assert(fx.Active&&fx.Screens==0,"preview opened a shell window");
     var pair=(Grid)host.Children[0];var top=pair.Children[1];
     Assert(kind==Transition.Bloom?top.OpacityMask is RadialGradientBrush:top.RenderTransform is ScaleTransform,"transition setup");
     Pump(520);
     var gradient=top.OpacityMask as RadialGradientBrush;
     Assert(gradient!=null?gradient.GradientStops[0].HasAnimatedProperties:top.HasAnimatedProperties,"no animation");
     Pump(930);
     Assert(!fx.Active&&host.Children.Count==0,"transition not released");
    }
   }
   motion=new WallpaperMotion(Transition.Drift,true);motion.Preview(host,old,next);motion.Play();
   SetLayout(new List<MonitorInfo>{M("disconnected",0,0)});
   Assert(motion==null&&host.Children.Count==0,"hot unplug during effect");
   motion=new WallpaperMotion(Transition.Bloom,false);motion.Preview(host,old,next);motion.Play();
   var current=lib.Current;
   Defer(false,"full screen");
   Assert(motion==null&&host.Children.Count==0&&lib.Current==current&&timer.Interval.TotalSeconds==30,"fullscreen deferral");
   timer.Stop();hold=null;
   using(var fallback=new WallpaperMotion(Transition.Bloom,false)){
    fallback.Decode();fallback.ShowDesktop();fallback.Play();
    Assert(!fallback.Active&&fallback.Screens==0,"no desktop fallback");
   }
   Radio("Effect4").IsChecked=true;ShowSettings(false);
   Console.WriteLine("5.2: preferences, random effects, cleanup, deferral and fallback OK");
  }
  void Exercise(){
   var root=Directory.CreateDirectory(Path.Combine(profile,"Fixtures")).FullName;
   string wide=Fixtures(root,"H",1,9),tall=Fixtures(root,"V",21,6),shared=Fixtures(root,"mix",4,6);
   string empty=Fixtures(root,"empty",0,0),one=Fixtures(root,"one",1,1),two=Fixtures(root,"two",1,2);
   File.Copy(Path.Combine(one,"photo1.bmp"),Path.Combine(one,"renamed.bmp"));
   CheckPalette();Queues520(root,wide,tall);
   Regression501(root,wide,tall,one,two);
   var custom=new Dictionary<string,string>();
   var a=M("alpha",0,0);var b=M("beta",1920,0);var c=M("gamma",-1080,-420,true);var d=M("delta",3840,-420,true);
   var o=new Options{Shuffle=true,Daylight=true,Colors=true};
   Func<MonitorInfo[],string,string,ScreenBoard> make=(set,h,v)=>new ScreenBoard(set.ToList(),h,v,custom,root,o,new HashSet<string>());
   foreach(var set in new[]{new[]{a},new[]{c},new[]{a,b},new[]{a,c},new[]{c,d},new[]{a,b,c},new[]{c,a,b,d}}){
    foreach(var dir in new[]{tall,wide,shared}){
     var board=make(set,wide,dir);board.Start(null);Distinct(board);
     for(int i=0;i<200;i++){
      o.Alternate=i<100;
      var from=board.Current;var target=board.NextScreen();
      board.AdvanceTimer();Distinct(board);
      if(o.Alternate){
       Assert(target!=null&&set.All(m=>(from.At(m)!=board.Current.At(m))==(target.Id==m.Id)),"wrong timer screen");
       Assert(set.Length==1||board.NextScreen().Id!=target.Id,"turn stuck");
      }
      if(i%20==0){
       from=board.Current;var screen=set[i%set.Length];
       board.Single(screen);Distinct(board);
       Assert(set.All(m=>(from.At(m)!=board.Current.At(m))==(m.Id==screen.Id)),"manual affected other displays");
       board.Step(true);Assert(board.Current.Same(from),"history");
       board.Step(false);Distinct(board);
       Assert(set.All(m=>board.Current.At(m)!=from.At(m)),"group after undo");
      }
     }
     board.Save();var again=make(set,wide,dir);again.Start(null);
     Assert(again.Current.Same(board.Current),"queue restore "+set.Length+" "+dir);
    }
   }
   foreach(var dir in new[]{empty,one,two}){
    var board=make(new[]{a,b,c},dir,dir);board.Start(null);
    Assert(!board.Complete&&board.Index.Files.Count==1,"shortage");
    Assert(board.Slots.Count(s=>s.File!=null)==(dir==empty?0:dir==one?1:2),"exact file copies");
   }
   var swap=make(new[]{a,b},two,two);swap.Start(null);var original=swap.Current;
   swap.Step(false);Distinct(swap);Assert(swap.Current.At(a)==original.At(b)&&swap.Movable==0,"swap");
   custom[b.Key]=one;
   var tight=make(new[]{a,b},two,two);tight.Start(null);Distinct(tight);
   Assert(tight.Current.At(a).EndsWith("2.bmp"),"constrained matching");
   var off=make(new[]{a},wide,tall);off.Start(null);
   var add=make(new[]{b,a},wide,tall);add.Start(off);Distinct(add);
   custom.Clear();
   opt.Wide=wide;opt.Tall=tall;FillPaths(opt);lib=null;
   SetLayout(new List<MonitorInfo>{b,a});ReloadLayout();Wait();
   Assert(layout.First()==a&&watchers.Count==1,"order or watchers");
   var before=lib.Current;
   running=true;
   SetLayout(new List<MonitorInfo>{b,a,c});ReloadLayout();
   SetLayout(new List<MonitorInfo>{c,a,b,d});ReloadLayout();Wait();Pump(100);Wait();
   Assert(tiles.Count==4&&lib.Slots.Length==4&&watchers.Count==2,"hot plug while scanning");
   Assert(before.At(a)==lib.Current.At(a)&&before.At(b)==lib.Current.At(b),"plug moved existing picks");
   OverrideFolder(a,shared);Wait();
   bool damaged;
   Assert(ReadOverrides(OverrideFile,out damaged)[a.Key]==shared&&!damaged&&lib.Find(a).Folder==shared,"folder override");
   var customTile=tiles.Single(t=>t.Monitor.Id==a.Id);
   Assert(customTile.Auto.Visibility==Visibility.Visible&&(string)customTile.PathLabel.ToolTip==shared&&
    Txt("Summary").Text.Contains(L.T("(своя папка)","(custom folder)")),"custom assignment not indicated");
   SetLayout(new List<MonitorInfo>{b});ReloadLayout();Wait();
   Assert(lib.Slots.Length==1&&tiles.Count==1&&watchers.Count==1,"unplug");
   var rotated=M("alpha",0,0,true);
   SetLayout(new List<MonitorInfo>{rotated,b});ReloadLayout();Wait();
   Assert(lib.Find(rotated).Folder==shared,"folder lost after rotation");
   OverrideFolder(rotated,null);Wait();
   Assert(lib.Find(rotated).Folder==tall&&!ReadOverrides(OverrideFile,out damaged).ContainsKey(a.Key),"auto orientation");
   Assert(!Txt("Summary").Text.Contains(L.T("(своя папка)","(custom folder)"))&&
    tiles.Single(t=>t.Monitor.Id==rotated.Id).PathLabel.Text==L.T("По вертикали","Portrait"),"orientation label after reset");
   Assert(lib.Index.Colors.Samples==0,"palette lost on rotation");
   File.Copy(Path.Combine(wide,"photo1.bmp"),Path.Combine(tall,"new.bmp"));
   for(int i=0;i<80&&lib.Find(rotated).Deck.Length==6;i++)Pump(50);
   Wait();Assert(lib.Find(rotated).Deck.Length==7,"live folder refresh");Distinct(lib);
   var unchanged=layoutRevision;
   Assert(!SetLayout(new List<MonitorInfo>{b,rotated})&&layoutRevision==unchanged,"repeat notification");
   ShowSettings(false);
   Btn("Next").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Wait();Distinct(lib);
   var picked=lib.Current;
   tiles[0].Change.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Wait();
   Assert(picked.At(b)==lib.Current.At(b)&&picked.At(rotated)!=lib.Current.At(rotated),"individual button");
   picked=lib.Current;
   Radio("Together").IsChecked=true;OnDue();Wait();
   Assert(picked.At(b)!=lib.Current.At(b)&&picked.At(rotated)!=lib.Current.At(rotated),"timer together");
   Radio("Alternate").IsChecked=true;
   picked=lib.Current;var next=lib.NextScreen();OnDue();Wait();
   Assert(layout.All(m=>(picked.At(m)!=lib.Current.At(m))==(m.Id==next.Id)),"timer alternate");
   Play();Wait();Assert(!running&&!timer.IsEnabled,"pause");
   opt.Wide=one;opt.Tall=one;FillPaths(opt);ReloadLayout();Wait();
   Assert(watchers.Count==1&&watchers[0].Path==one,"watcher swap");
   Assert(!lib.Complete&&!Btn("Start").IsEnabled&&!Btn("Next").IsEnabled,"shortage UI");
   File.Copy(Path.Combine(two,"photo2.bmp"),Path.Combine(one,"extra.bmp"));
   for(int i=0;i<80&&!lib.Complete;i++)Pump(50);
   Wait();Assert(lib.Complete,"live update after shortage");Distinct(lib);Assert(Btn("Start").IsEnabled&&Btn("Next").IsEnabled,"shortage recovery");
   running=false;timer.Stop();
   Console.WriteLine("4200 timer steps, overrides, reconnect, rotation, rescans, copies and shortage OK");
  }
  void CheckPhotoIssues(string root){
   var folder=Fixtures(root,"formats",81,1);
   var photo=Local.Preview(Path.Combine(folder,"photo81.bmp"),32);
   Action<BitmapEncoder,string> encode=(encoder,name)=>{
    encoder.Frames.Add(BitmapFrame.Create(photo));
    using(var file=File.Open(Path.Combine(folder,name),FileMode.CreateNew))encoder.Save(file);
   };
   encode(new PngBitmapEncoder(),"keys.jpg");
   encode(new JpegBitmapEncoder(),"coast.png");
   encode(new BmpBitmapEncoder(),"mountains.jpeg");
   encode(new PngBitmapEncoder(),"ignore.txt");
   encode(new JpegBitmapEncoder(),"sea.bmp");
   foreach(string name in new[]{"keys.jpg","coast.png","mountains.jpeg","sea.bmp"}){
    string file=Path.Combine(folder,name);
    var preview=Local.Preview(file,16);
    Assert(preview.IsFrozen&&preview.PixelWidth==16&&preview.PixelHeight==10,"preview "+name);
    Assert(Local.Decode(file,32,null,20).PixelWidth==32,"motion "+name);
   }
   var dest=Fixtures(root,"copied",1,0);
   Assert(CopyPhoto(Path.Combine(folder,"keys.jpg"),dest)&&
    Local.Preview(Path.Combine(dest,"keys.jpg"),32).PixelWidth==32,"import mislabeled photo");
   Assert(!CopyPhoto(Path.Combine(folder,"ignore.txt"),dest),"import outside allowlist");
   bool rejected=false;
   try{Local.Decode(Path.Combine(folder,"ignore.txt"),0);}catch(ImageProblem){rejected=true;}
   Assert(rejected,"direct preview outside allowlist");
   var tooWide=BitmapSource.Create(90,10,96,96,PixelFormats.Bgra32,null,new byte[3600],360);
   var ratio=new PngBitmapEncoder();ratio.Frames.Add(BitmapFrame.Create(tooWide));
   using(var output=File.Open(Path.Combine(folder,"banner.jpg"),FileMode.CreateNew))ratio.Save(output);
   File.WriteAllBytes(Path.Combine(folder,"empty.jpg"),new byte[0]);
   File.WriteAllBytes(Path.Combine(folder,"wrong.png"),new byte[100]);
   var fake=new byte[100];fake[0]=0x89;fake[1]=0x50;
   File.WriteAllBytes(Path.Combine(folder,"partial.bmp"),fake);
   File.WriteAllBytes(Path.Combine(folder,"unfinished.jpg"),new byte[]{137,80,78,71,13,10,26,10}.Concat(new byte[64]).ToArray());
   Local.CheckDimensions(10000,8000);
   Local.CheckDimensions(16384,2048);
   Action<int,int,SkipReason> checkLimit=(w,h,expected)=>{
    try{Local.CheckDimensions(w,h);}
    catch(ImageProblem issue){Assert(issue.Reason==expected,"incorrect image limit");return;}
    throw new Exception("image limit bypassed");
   };
   checkLimit(8268,11690,SkipReason.Pixels);
   checkLimit(16385,2049,SkipReason.Dimensions);
   checkLimit(81,10,SkipReason.Ratio);
   checkLimit(0,12,SkipReason.Damaged);
   var blocked=Path.Combine(folder,"blocked.png");
   File.WriteAllBytes(blocked,new byte[100]);
   var bad=new HashSet<string>{blocked};
   var board=new ScreenBoard(layout,folder,folder,new Dictionary<string,string>(),root,opt,bad);
   board.Start(null);
   var index=board.Index;
   Assert(index.Files.Count==1&&index.Skipped==6&&index.Issues.Count(x=>x.Reason==SkipReason.Format)==2&&
    index.Issues.Any(x=>x.Reason==SkipReason.Incomplete)&&index.Issues.Any(x=>x.Reason==SkipReason.Ratio)&&
    index.Issues.Any(x=>x.Reason==SkipReason.Blocked),"shared skips and reasons");
   Assert(index.Files[folder].Contains(Path.Combine(folder,"keys.jpg"))&&
    index.Files[folder].All(Library.Extension)&&index.Colors.Count==5,"sniffed image indexing");
   var cached=new PhotoIndex(new[]{folder},root,bad);
   Assert(cached.Colors.Samples==0&&cached.Skipped==6,"skip diagnostics on cache hit");
   var previous=lib;
   lib=board;Update();ShowSettings(true);Radio("Nav3").IsChecked=true;Pump(160);
   var info=Btn("SkippedInfo");
   var hint=(TextBlock)((ToolTip)info.ToolTip).Content;
   Assert(info.IsVisible&&window.FindName("SkippedList")==null&&hint.Text.Contains("More files: 1")&&
    hint.Text.Contains("Display 1, Display 2")&&!hint.Text.Contains(folder),"compact tooltip");
   Radio("Lang2").IsChecked=true;Radio("Theme1").IsChecked=true;Pump(120);
   var count=Txt("SkippedCount");
   var summary=Txt("Summary");
   Assert(count.Text=="     ·     Пропущено — 6"&&count.FontSize==summary.FontSize&&count.FontWeight==summary.FontWeight&&
    count.Foreground==summary.Foreground&&info.ActualHeight<=summary.ActualHeight+1,"inline skip count");
   Assert(hint.Text.Contains("Ещё 1")&&hint.Text.Contains("Экран 1, Экран 2"),"localized tooltip");
   Assert(SkippedPhoto.Describe(SkipReason.Pixels,96652920).Contains("96,7"),"megapixel details");
   Capture("skipped-ru");
   var originalY=Btn("PickWide").TranslatePoint(new Point(),window).Y;
   var dialog=CreateSkippedDialog();
   dialog.WindowStartupLocation=WindowStartupLocation.Manual;dialog.Left=-16000;dialog.Top=-16000;
   dialog.ShowActivated=false;dialog.Show();
   try{
    Pump(80);
    var list=(ListBox)LogicalTreeHelper.FindLogicalNode((FrameworkElement)dialog.Content,"SkippedList");
    Assert(dialog.Title=="Пропущено — 6"&&list.IsVisible&&list.Items.Count==6&&
     list.Items.Cast<SkipRow>().Any(r=>r.File==blocked&&r.CanReveal),"open list");
    Assert(list.Items.Cast<SkipRow>().Any(r=>r.Reason.Contains("формат")||r.Reason.Contains("распознать")),"localized skip list");
    var firstItem=(ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0);
    Assert(firstItem!=null&&firstItem.ActualWidth>300,"skipped row rendering");
    Assert(Btn("PickWide").TranslatePoint(new Point(),window).Y==originalY,"skip list must not move settings");
   }finally{dialog.Close();}
   Radio("Lang1").IsChecked=true;Radio("Theme2").IsChecked=true;Pump(120);
   Assert(count.Text=="     ·     Skipped — 6"&&hint.Text.Contains("More files: 1"),"English skip details");
   Capture("skipped-en");
   lib=previous;Update();
   Assert(!info.IsVisible&&count.Text.Length==0&&hint.Text.Length==0,"clear stale issues");
   ShowSettings(false);
   Console.WriteLine("6.4.3: mismatched image formats, limits, cache and bilingual skip details OK");
  }
  void FirstRun(){
   window.WindowStartupLocation=WindowStartupLocation.Manual;window.Left=-16000;window.Top=-16000;
   window.ShowInTaskbar=false;window.ShowActivated=false;window.Show();Pump(100);
   SetLayout(new List<MonitorInfo>{M("intro",0,0),M("intro2",1920,-420,true)});
   Update();Radio("Lang1").IsChecked=true;ShowSettings(false);
   Assert(NeedsSetup&&Get<Border>("Welcome").IsVisible&&!running&&!desktop.Captured,"first run should be a preview");
   Change(true,false,true);
   for(int i=0;i<100&&folderBusy;i++)Pump(20);
   Assert(!folderBusy&&!SettingsOpen&&NeedsSetup&&Btn("StartFolder").IsEnabled&&Get<Border>("Welcome").IsVisible,"startup must keep the welcome screen visible without folders");
   Capture("welcome");
   Scenes.Banner(profile,BrandFrame(true));
   var wide=Scenes.Make(profile,false);var tall=Scenes.Make(profile,true);
   opt.Shuffle=false;opt.Daylight=false;opt.Colors=false;opt.Quiet=false;Radio("Effect4").IsChecked=true;SetInterval(15);
   ApplyFolder("Wide",wide);Wait();
   Assert(!NeedsSetup&&lib.Complete&&opt.Wide==wide&&opt.Tall==wide&&!running,"single shared folder");
   ApplyFolder("Tall",tall);Wait();
   Assert(lib.Complete&&lib.Slots[1].Folder==tall&&!desktop.Captured,"separate folders");
   CheckPhotoIssues(Directory.CreateDirectory(Path.Combine(profile,"check643")).FullName);
   Assert(!UsableFolder(@"\\invalid\test"),"reject nonlocal import path");
   var export=Path.Combine(profile,"export.txt");
   Local.Write(export,new[]{SettingsHeader}.Concat(opt.Lines()));
   Assert(ReadSettings(export).Lines().SequenceEqual(opt.Lines()),"export round trip");
   var old=opt.Lines().Take(opt.Lines().Length-2);
   var legacy=Path.Combine(profile,"legacy.txt");
   Local.Write(legacy,new[]{"DvaVida v4"}.Concat(old));
   Assert(ReadSettings(legacy).Wide==wide,"legacy import");
   foreach(int removed in new[]{1,2,3}){
    var compat=Path.Combine(profile,"prior-"+removed+".txt");
    Local.Write(compat,new[]{SettingsHeader}.Concat(opt.Lines().Take(opt.Lines().Length-removed)));
    Assert(ReadSettings(compat).Guides==GuideMode.Lines,"legacy guide default");
   }
   var invalidGuide=Path.Combine(profile,"bad-guides.txt");
   Local.Write(invalidGuide,new[]{SettingsHeader}.Concat(opt.Lines().Select(l=>l.StartsWith("G")?"G3":l)));
   bool rejectedGuide=false;try{ReadSettings(invalidGuide);}catch(IOException){rejectedGuide=true;}
   Assert(rejectedGuide,"invalid guide import");
   Radio("Lang2").IsChecked=true;
   Assert((string)Btn("Next").Content=="Сменить оба","Russian");
   Radio("Lang1").IsChecked=true;
   Assert((string)Btn("Next").Content=="Change both"&&Local.Lines(LanguageFile).First()=="1","English");
   ShowSettings(false);
  }
  void Pictures(){
   window.WindowStartupLocation=WindowStartupLocation.Manual;window.Left=-16000;window.Top=-16000;
   window.ShowInTaskbar=false;window.ShowActivated=false;window.Show();Pump(100);
   LayoutShot("three",1220,710,1,new[]{M("a",0,0),M("b",1920,0),M("c",3840,-420,true)},1,6,3);
   Radio("Lang2").IsChecked=true;ShowSettings(false);Capture("three-ru");
   Radio("Lang1").IsChecked=true;ShowSettings(false);
   LayoutShot("stacked",1180,840,2,new[]{M("b",0,-1080),M("a",0,0),M("c",1920,-960,true)},14,18,5);
   LayoutShot("actual",1020,776,1,new[]{M("a",0,0),M("c",1920,-480,true)},4,1);
   LayoutShot("wide",1110,630,1,new[]{M("a",0,0),M("b",1920,0)},2,5);
   var first=lib.Current;
   Capture("demo0");
   lib.Single(layout[0]);Preview(false,false);Wait();Capture("demo1");
   lib.Single(layout[1]);Preview(false,false);Wait();Capture("demo2");
   lib.Step(true);lib.Step(true);
   Assert(first.Same(lib.Current),"demo history");
   lib.Single(layout[1]);Preview(false,false);Wait();Capture("demo3");
   Scenes.Demo(profile);
   LayoutShot("portrait",900,860,2,new[]{M("a",0,0,true),M("b",1080,0,true)},1,8);
   LayoutShot("single",1030,805,1,new[]{M("a",0,0)},3);
   LayoutShot("triple",1230,600,2,new[]{M("a",0,0),M("b",1920,0),M("c",3840,0)},6,8,17);
   LayoutShot("center",1090,770,1,new[]{M("a",-1080,-420,true),M("b",0,0),M("c",1920,-420,true)},5,3,8);
   OverrideFolder(layout[1],opt.Wide);Wait();
   window.Height=925;ShowSettings(true);Radio("Nav1").IsChecked=true;Pump(160);Capture("settings");
   ShowSettings(false);OverrideFolder(layout[1],null);Wait();
   LayoutShot("vertical",860,940,1,new[]{M("a",0,0,true)},1);
   LayoutShot("reverse",1080,795,2,new[]{M("b",0,0),M("a",-1080,-420,true)},2,4);
   LayoutShot("four",1300,875,2,new[]{M("b",0,0),M("a",0,-1080),M("c",1920,-1080),M("d",1920,0)},2,6,3,14);
   ShowSettings(false);
  }
  void FinishTest(){
   quit=true;ReleaseWidgets();timer.Stop();StopWatch();countdown.Stop();StopMotion();window.Close();icon.Dispose();
  }
  static void CheckStartupCleanup(){
   const string local=@"C:\Test User\Local";
   const string cmd="\"C:\\Test User\\Local\\Programs\\DuoWall\\DuoWall.exe\" /auto";
   const Microsoft.Win32.RegistryValueKind plain=Microsoft.Win32.RegistryValueKind.String;
   int count=0;
   Action remove=delegate{count++;};
   foreach(object value in new object[]{null,123,cmd+" /other",cmd.Replace("Programs","Portable"),
    cmd.Replace(" /auto",""),cmd.Replace(local,"%LOCALAPPDATA%"),cmd.Replace("Wall.exe","Wall2.exe")})
    StartupCleanup.RemoveIfOwned(local,value,plain,remove);
   StartupCleanup.RemoveIfOwned("",cmd,plain,remove);
   StartupCleanup.RemoveIfOwned(local,cmd,Microsoft.Win32.RegistryValueKind.ExpandString,remove);
   Assert(count==0,"unrelated startup removed");
   StartupCleanup.RemoveIfOwned(local,cmd,plain,remove);
   Assert(count==1,"MSI startup retained");
   StartupCleanup.RemoveIfOwned(local,cmd.ToUpperInvariant(),plain,remove);
   Assert(count==2,"startup path case sensitivity");
  }
  static void CheckBadOverrides(string root){
   var monitor=M("fresh",0,0);
   foreach(string mode in new[]{"oversize","mixed","unreadable","encoding"}){
    string dir=Directory.CreateDirectory(Path.Combine(root,"override-"+mode)).FullName;
    string data=Path.Combine(dir,"monitors-v5.txt");
    if(mode=="oversize"){
     using(var f=File.Open(data,FileMode.CreateNew))f.SetLength(4194305);
    }else if(mode=="encoding")File.WriteAllBytes(data,new byte[]{0xC3,0x28});
    else File.WriteAllLines(data,new[]{monitor.Key+"|"+dir,"bad line",M("other",0,0).Key+@"|\\invalid\share"});
    var before=new FileInfo(data).Length;
    using(var locked=mode=="unreadable"?File.Open(data,FileMode.Open,FileAccess.Read,FileShare.None):null){
     var p=new Program(dir,true);
     p.SetLayout(new List<MonitorInfo>{monitor});
     p.Change(true,false,true);
     Assert(p.NeedsSetup&&!p.running&&!p.SettingsOpen,"damaged assignments blocked startup");
     Assert(p.Txt("OverrideNotice").Visibility==Visibility.Visible,"missing assignment warning");
     Assert(p.overrides.Count==(mode=="mixed"?1:0),"invalid assignments accepted");
     Assert(ScreenBoard.Folder(monitor,"wide","tall",p.overrides)==(mode=="mixed"?dir:"wide"),"orientation fallback");
     p.FinishTest();
    }
    Assert(new FileInfo(data).Length==before,"source file changed during recovery");
   }
  }
  public static int RunTest(string[] args){
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   string dir=args.Length>0?args[0]:Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"run-"+Guid.NewGuid().ToString("N"))).FullName;

   if(args.Length==2&&args[1]=="--themes"){
    L.Select(2);ThemeSheet(dir,false);ThemeSheet(dir,true);CheckThemeLayouts();
    Console.WriteLine("Themes PASS "+checks);return 0;
   }
   CheckRestore655(dir);
   CheckStartupCleanup();CheckBadOverrides(dir);
   var p=new Program(dir,true);app.MainWindow=p.window;p.FirstRun();p.Pictures();p.Widgets600();p.Effects520();p.Exercise();
   p.FinishTest();Console.WriteLine("PASS "+checks);return 0;
  }
 }
 class Check{[STAThread] static int Main(string[] args){try{return Program.RunTest(args);}catch(Exception e){Console.WriteLine(e);return 1;}}}
}
