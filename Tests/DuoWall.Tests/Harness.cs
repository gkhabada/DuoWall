using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Controls;

namespace Duo {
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
  void Effects520(){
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
    foreach(Transition kind in Enum.GetValues(typeof(Transition))){
     var radio=Radio("Effect"+(int)kind);
     radio.IsChecked=true;window.UpdateLayout();
     Assert(opt.Motion==kind&&radio.IsChecked==true&&radio.ActualWidth>0&&radio.ToolTip!=null,"effect "+kind+" got "+opt.Motion+" width "+radio.ActualWidth);
     var restored=new Options();restored.Read(config);
     Assert(restored.Motion==kind,"effect setting not persisted");
     if(kind!=Transition.Random)Assert(picker.Pick(kind)==kind,"fixed effect");
    }
    Get<ScrollViewer>("Prefs").ScrollToHome();Capture("effects-"+lang);
    Assert(Radio("Theme0").ActualWidth>(lang==2?112:60),"clipped theme text after language switch");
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
   SetLayout(new List<MonitorInfo>{b});ReloadLayout();Wait();
   Assert(lib.Slots.Length==1&&tiles.Count==1&&watchers.Count==1,"unplug");
   var rotated=M("alpha",0,0,true);
   SetLayout(new List<MonitorInfo>{rotated,b});ReloadLayout();Wait();
   Assert(lib.Find(rotated).Folder==shared,"folder lost after rotation");
   OverrideFolder(rotated,null);Wait();
   Assert(lib.Find(rotated).Folder==tall&&!ReadOverrides(OverrideFile,out damaged).ContainsKey(a.Key),"auto orientation");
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
   opt.Shuffle=false;opt.Daylight=false;opt.Colors=false;opt.Quiet=false;Radio("Effect4").IsChecked=true;opt.Minutes=15;
   ApplyFolder("Wide",wide);Wait();
   Assert(!NeedsSetup&&lib.Complete&&opt.Wide==wide&&opt.Tall==wide&&!running,"single shared folder");
   ApplyFolder("Tall",tall);Wait();
   Assert(lib.Complete&&lib.Slots[1].Folder==tall&&!desktop.Captured,"separate folders");
   Assert(!UsableFolder(@"\\invalid\test"),"reject nonlocal import path");
   var export=Path.Combine(profile,"export.txt");
   Local.Write(export,new[]{SettingsHeader}.Concat(opt.Lines()));
   Assert(ReadSettings(export).Lines().SequenceEqual(opt.Lines()),"export round trip");
   var old=opt.Lines().Take(opt.Lines().Length-2);
   var legacy=Path.Combine(profile,"legacy.txt");
   Local.Write(legacy,new[]{"DvaVida v4"}.Concat(old));
   Assert(ReadSettings(legacy).Wide==wide,"legacy import");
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
   window.Height=925;ShowSettings(true);window.UpdateLayout();Get<ScrollViewer>("Prefs").ScrollToEnd();Capture("settings");
   ShowSettings(false);OverrideFolder(layout[1],null);Wait();
   LayoutShot("vertical",860,940,1,new[]{M("a",0,0,true)},1);
   LayoutShot("reverse",1080,795,2,new[]{M("b",0,0),M("a",-1080,-420,true)},2,4);
   LayoutShot("four",1300,875,2,new[]{M("b",0,0),M("a",0,-1080),M("c",1920,-1080),M("d",1920,0)},2,6,3,14);
   ShowSettings(false);
  }
  void FinishTest(){
   quit=true;timer.Stop();StopWatch();countdown.Stop();StopMotion();window.Close();icon.Dispose();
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

   CheckStartupCleanup();CheckBadOverrides(dir);
   var p=new Program(dir,true);app.MainWindow=p.window;p.FirstRun();p.Pictures();p.Effects520();p.Exercise();
   p.FinishTest();Console.WriteLine("PASS "+checks);return 0;
  }
 }
 class Check{[STAThread] static int Main(string[] args){try{return Program.RunTest(args);}catch(Exception e){Console.WriteLine(e);return 1;}}}
}
