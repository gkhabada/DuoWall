using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace Duo {
 // The persisted numbers are also used by the settings radio buttons.
 enum Transition { Random=0, Fade=1, Wave=2, Zoom=3, Off=4, Drift=5, Bloom=6 }

 sealed class TransitionPicker {
  readonly Random random=new Random();
  static readonly Transition[] effects={Transition.Fade,Transition.Wave,Transition.Zoom,Transition.Drift,Transition.Bloom};
  int last=-1;
  public Transition Pick(Transition mode){
   if(mode!=Transition.Random){
    last=Array.IndexOf(effects,mode);
    return mode;
   }
   int n=random.Next(effects.Length-(last>=0?1:0));
   if(last>=0&&n>=last)n++;
   last=n;return effects[n];
  }
 }

 class DesktopPlane {
  // Only use the raised desktop layout with separate icon and wallpaper planes.
  // Never create a top-level overlay, or ask Explorer to change its window tree.
  [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
  [DllImport("user32.dll")]static extern uint GetWindowLong(IntPtr hwnd,int index);
  [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr hwnd,uint command);
  [DllImport("user32.dll")]static extern IntPtr GetParent(IntPtr hwnd);
  [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out RectNative r);
  [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,int flags);
  const uint NoRedirection=0x00200000,Layered=0x00080000;
  IntPtr shell,icons,list;
  protected RectNative bounds;
  internal bool FindDesktop(){
   list=IntPtr.Zero;
   shell=GetShellWindow();
   if(shell==IntPtr.Zero||(GetWindowLong(shell,-20)&NoRedirection)==0||!GetWindowRect(shell,out bounds))return false;
   icons=FindWindowEx(shell,IntPtr.Zero,"SHELLDLL_DefView",null);
   if(icons==IntPtr.Zero||(GetWindowLong(icons,-20)&Layered)==0||
          FindWindowEx(shell,icons,"WorkerW",null)==IntPtr.Zero)return false;
   // The layered shell view can paint an opaque wallpaper over its siblings.
   // Both widget and transition surfaces must sit behind the icon list.
   {
    var child=FindWindowEx(icons,IntPtr.Zero,"SysListView32",null);
    RectNative client;
    if(child!=IntPtr.Zero&&GetWindowRect(icons,out client)&&
       client.Left==bounds.Left&&client.Top==bounds.Top&&client.Right==bounds.Right&&client.Bottom==bounds.Bottom)
     list=child;
   }
   return true;
  }
  internal bool Valid(){
   return shell!=IntPtr.Zero&&GetShellWindow()==shell&&GetParent(icons)==shell&&
    FindWindowEx(shell,icons,"WorkerW",null)!=IntPtr.Zero&&
    (list==IntPtr.Zero||FindWindowEx(icons,IntPtr.Zero,"SysListView32",null)==list);
  }
  // A layered child inside DefView is composited over the icons even when
  // its HWND is ordered behind SysListView32. Only a separate shell plane
  // can safely host a full-screen effect. Otherwise let Explorer animate.
  internal bool SeparateBackground(){return FindDesktop()&&list==IntPtr.Zero&&FindWindowEx(icons,IntPtr.Zero,"SysListView32",null)==IntPtr.Zero;}
  internal bool Owns(IntPtr handle){return Valid()&&GetParent(handle)==(list!=IntPtr.Zero?icons:shell);}
  internal HwndSource Place(int left,int top,int width,int height,Visual visual,bool background=false){
   if(!Valid()||left<bounds.Left||top<bounds.Top||width<=0||height<=0||
      left+width>bounds.Right||top+height>bounds.Bottom)throw new InvalidOperationException();
   int x=left-bounds.Left,y=top-bounds.Top;
   bool nested=list!=IntPtr.Zero;
   var parent=nested?icons:shell;
   var after=nested?list:icons;
   if(background){
    if(nested)throw new InvalidOperationException();
    var worker=FindWindowEx(shell,icons,"WorkerW",null);
    if(worker==IntPtr.Zero)throw new InvalidOperationException();
    after=GetWindow(worker,3); // previous sibling, below existing widgets
    if(after==IntPtr.Zero||GetParent(after)!=shell)throw new InvalidOperationException();
   }
   var view=new HwndSource(new HwndSourceParameters("DuoWall",width,height){
    ParentWindow=parent,PositionX=x,PositionY=y,
    WindowStyle=nested?0x48000000:0x4C000000, // a full-size list clips the whole sibling
    ExtendedWindowStyle=0x080000A0, // NOACTIVATE | TOOLWINDOW | TRANSPARENT
    UsesPerPixelTransparency=true
   });
   try{
    if(GetParent(view.Handle)!=parent||(GetWindowLong(view.Handle,-20)&Layered)==0)throw new InvalidOperationException();
    view.SizeToContent=SizeToContent.Manual;view.RootVisual=visual;
    RectNative r;
    if(!Valid()||!SetWindowPos(view.Handle,after,x,y,width,height,0x0050)||
       !GetWindowRect(view.Handle,out r)||r.Left!=left||r.Top!=top||r.Right-r.Left!=width||r.Bottom-r.Top!=height)
     throw new InvalidOperationException();
    return view;
   }catch{view.Dispose();throw;}
  }
 }

 // A short-lived composition for the screens that actually change. No desktop
 // capture, input hooks, permanent background window or shell modifications.
 sealed class WallpaperMotion : DesktopPlane, IDisposable {
  const int Duration=1080;
  const int DesktopHold=1600;
  sealed class Frame {
   internal MonitorInfo Monitor;
   internal string Next;
   internal BitmapSource After;
  }
  readonly List<Frame> frames=new List<Frame>();
  readonly List<HwndSource> windows=new List<HwndSource>();
  readonly List<Grid> layers=new List<Grid>();
  readonly HashSet<string> revealed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  internal bool Reveals(MonitorInfo monitor){return revealed.Contains(monitor.Id);}
  readonly List<Action> remove=new List<Action>();
  readonly DispatcherTimer cleanup=new DispatcherTimer();
  readonly Transition effect;
  readonly bool fit;
  Color background;
  internal int Screens{get{return windows.Count;}}
  internal bool Active{get{return layers.Count>0;}}
  internal WallpaperMotion(Transition kind,bool whole){
   effect=kind;fit=whole;
   cleanup.Tick+=(s,e)=>Dispose();
  }
  internal static bool Allowed(){
   return SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast&&!Forms.SystemInformation.TerminalServerSession;
  }

  internal void Plan(Desktop desktop,Selection target){
   try{
    if(!SeparateBackground())return;
    Prepare(desktop.Read(),target,desktop.Background,bounds);
   }catch(Exception){frames.Clear();}
  }
  internal void Prepare(IEnumerable<MonitorInfo> monitors,Selection target,uint rgb,RectNative area){
   frames.Clear();
   try{
    background=Color.FromRgb((byte)rgb,(byte)(rgb>>8),(byte)(rgb>>16));
    long budget=9000000;
    foreach(var m in monitors){
     var next=target.At(m);
     if(string.IsNullOrEmpty(next)||String.Equals(next,m.Wallpaper,StringComparison.OrdinalIgnoreCase))continue;
     if(m.W<=0||m.H<=0||m.W>4096||m.H>4096||m.X<area.Left||m.Y<area.Top||
        (long)m.X+m.W>area.Right||(long)m.Y+m.H>area.Bottom)continue;
     long pixels=(long)m.W*m.H;
     if(pixels>budget)continue;
     budget-=pixels;
     frames.Add(new Frame{Monitor=m,Next=next});
    }
   }catch(Exception){frames.Clear();}
  }
  // Explorer keeps the outgoing frame until the reveal completes. Never
  // open an old path reported by the shell, even in the same collection.
  internal void Decode(){
   foreach(var f in frames){
    try{
     f.After=Local.Decode(f.Next,f.Monitor.W,null,f.Monitor.H);
    }catch(Exception){f.After=null;}
   }
  }
  Grid Compose(ImageSource before,ImageSource after,Brush matte){
   var stretch=fit?Stretch.Uniform:Stretch.UniformToFill;
   var pair=new Grid{ClipToBounds=true,IsHitTestVisible=false};
   if(before!=null)pair.Children.Add(new Border{Background=matte,Child=new Image{Source=before,Stretch=stretch}});
   pair.Children.Add(new Border{Background=matte,Child=new Image{Source=after,Stretch=stretch},Opacity=0});
   return pair;
  }
  internal void ShowDesktop(){
   if(frames.Count==0)return;
   if(!Valid()||!SeparateBackground()){frames.Clear();return;}
   AttachFrames((m,layer)=>windows.Add(Place(m.X,m.Y,m.W,m.H,layer,true)));
  }
  internal void AttachFrames(Action<MonitorInfo,Grid> place){
   try{
    foreach(var f in frames){
     if(f.After==null)continue;
     try{
      var layer=Compose(null,f.After,new SolidColorBrush(background));
      place(f.Monitor,layer);
      revealed.Add(f.Monitor.Id);
      layers.Add(layer);
     }catch(Exception){ /* Keep successful displays if one surface is unavailable. */ }
    }
   }finally{frames.Clear();}
  }
  internal void Preview(Grid host,ImageSource before,ImageSource after){
   if(before==null||after==null)return;
   var layer=Compose(before,after,host.Background);
   host.Children.Add(layer);
   layers.Add(layer);remove.Add(()=>host.Children.Remove(layer));
  }
  static DoubleAnimation Ease(double from,double to){
   return new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(Duration)){EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
  }
  // Explorer does not expose a frame clock. Allow time for it to decode the new
  // wallpaper. In our own effects follow the mask at the centre of each widget.
  static double TimeAt(double progress){
   return Duration*Math.Acos(1-2*Math.Max(0,Math.Min(1,progress)))/Math.PI;
  }
  internal DoubleAnimation Tone(double x,double y,bool explorer){
   double start=0,end=Duration;
   if(explorer){start=550;end=1450;}
   else if(effect==Transition.Wave){
    double p=(x+.3*(y-.35))/1.09;
    start=TimeAt((p+.15)/2.55);end=TimeAt((p+1.4)/2.55);
   }else if(effect==Transition.Bloom){
    double p=Math.Sqrt((x-.5)*(x-.5)+(y-.5)*(y-.5))/.75;
    start=TimeAt(p/1.8);end=TimeAt((p+.8)/1.8);
   }
   var fade=Ease(0,1);
   fade.BeginTime=TimeSpan.FromMilliseconds(start);
   fade.Duration=TimeSpan.FromMilliseconds(end-start);
   return fade;
  }
  static void Animate(Grid layer,Transition kind,EventHandler completed=null){
   ConfigureReveal(layer.Children[layer.Children.Count-1],kind,
    (target,property,animation)=>target.BeginAnimation(property,animation),completed);
  }
  internal static void ConfigureReveal(UIElement incoming,Transition kind,
   Action<IAnimatable,DependencyProperty,DoubleAnimation> apply,EventHandler completed=null){
   var opacity=Ease(0,1);
   if(completed!=null)opacity.Completed+=completed;
   if(kind==Transition.Bloom){
    // A soft ellipse expands from the centre. Radius .75 covers the
    // corners of the normalized rectangle even in portrait orientation.
    var iris=new RadialGradientBrush(Colors.White,Colors.Transparent){RadiusX=.75,RadiusY=.75};
    apply(iris.GradientStops[0],GradientStop.OffsetProperty,Ease(-.8,1));
    apply(iris.GradientStops[1],GradientStop.OffsetProperty,Ease(0,1.8));
    incoming.OpacityMask=iris;opacity.From=1;
   }else if(kind==Transition.Wave){
    var mask=new LinearGradientBrush(Colors.White,Colors.Transparent,new Point(0,.35),new Point(1,.65));
    apply(mask.GradientStops[0],GradientStop.OffsetProperty,Ease(-1.4,1.15));
    apply(mask.GradientStops[1],GradientStop.OffsetProperty,Ease(-.15,2.4));
    incoming.OpacityMask=mask;opacity.From=1;
   }else{
    if(kind==Transition.Drift){
     // An off-centre scale gives a gentle lateral drift without exposing
     // an edge. End at the native scale before handing back to Windows.
     var drift=new ScaleTransform();
     incoming.RenderTransformOrigin=new Point(.12,.5);incoming.RenderTransform=drift;
     apply(drift,ScaleTransform.ScaleXProperty,Ease(1.032,1));
     apply(drift,ScaleTransform.ScaleYProperty,Ease(1.032,1));
    }else if(kind==Transition.Zoom){
     var zoom=new ScaleTransform();
     incoming.RenderTransformOrigin=new Point(.5,.5);incoming.RenderTransform=zoom;
     apply(zoom,ScaleTransform.ScaleXProperty,Ease(1.055,1));
     apply(zoom,ScaleTransform.ScaleYProperty,Ease(1.055,1));
    }
   }
   apply(incoming,UIElement.OpacityProperty,opacity);
  }
  internal event Action Finished;
  TaskCompletionSource<bool> reveal;
  // Animate over the real, unchanged wallpaper. Commit only after the WPF
  // clock reaches the final frame. A stalled renderer must not block playback.
  internal Task<bool> RevealDesktop(){
   var ready=reveal=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
   if(!Active||effect==Transition.Off){Dispose();return ready.Task;}
   try{
    Animate(layers[0],effect,(s,e)=>ready.TrySetResult(true));
    for(int i=1;i<layers.Count;i++)Animate(layers[i],effect);
    cleanup.Interval=TimeSpan.FromMilliseconds(Duration+600);cleanup.Start();
   }catch(Exception){Dispose();}
   return ready.Task;
  }
  internal void Play(){
   if(!Active||effect==Transition.Off){Dispose();return;}
   try{
    cleanup.Stop();
    if(reveal!=null){
     // SetWallpaper can return before Explorer has finished its own cross-fade.
     // Keep a static, opaque frame over the shell, including slow multi-screen
     // updates. A reverse fade here exposes the outgoing wallpaper again.
     cleanup.Interval=TimeSpan.FromMilliseconds(DesktopHold);
    }else{
     foreach(var layer in layers){
      Animate(layer,effect);
      var end=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(170)){BeginTime=TimeSpan.FromMilliseconds(Duration+50)};
      layer.BeginAnimation(UIElement.OpacityProperty,end);
     }
     cleanup.Interval=TimeSpan.FromMilliseconds(Duration+240);
    }
    cleanup.Start();
   }catch(Exception){Dispose();}
  }
  public void Dispose(){
   cleanup.Stop();frames.Clear();
   foreach(var detach in remove)detach();
   remove.Clear();layers.Clear();revealed.Clear();
   foreach(var view in windows){
    try{view.Dispose();}catch(Exception){}
   }
   windows.Clear();
   if(reveal!=null)reveal.TrySetResult(false);
   var done=Finished;Finished=null;if(done!=null)done();
  }
 }
}
