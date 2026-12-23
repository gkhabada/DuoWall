using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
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

 // A short-lived composition for the screens that actually change. No desktop
 // capture, input hooks, permanent background window or shell modifications.
 sealed class WallpaperMotion : IDisposable {
  const int Duration=1080;
  sealed class Frame {
   internal MonitorInfo Monitor;
   internal string Next;
   internal BitmapSource Before,After;
  }
  readonly List<Frame> frames=new List<Frame>();
  readonly List<HwndSource> windows=new List<HwndSource>();
  readonly List<Grid> layers=new List<Grid>();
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

  // Only use the raised desktop layout with separate icon and wallpaper planes.
  // Never create a top-level overlay, or ask Explorer to change its window tree.
  [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
  [DllImport("user32.dll")]static extern uint GetWindowLong(IntPtr hwnd,int index);
  [DllImport("user32.dll")]static extern IntPtr GetParent(IntPtr hwnd);
  [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out RectNative r);
  [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,int flags);
  const uint NoRedirection=0x00200000,Layered=0x00080000;
  IntPtr shell,icons;
  RectNative bounds;
  bool FindDesktop(){
   shell=GetShellWindow();
   if(shell==IntPtr.Zero||(GetWindowLong(shell,-20)&NoRedirection)==0||!GetWindowRect(shell,out bounds))return false;
   icons=FindWindowEx(shell,IntPtr.Zero,"SHELLDLL_DefView",null);
   return icons!=IntPtr.Zero&&(GetWindowLong(icons,-20)&Layered)!=0&&
          FindWindowEx(shell,icons,"WorkerW",null)!=IntPtr.Zero;
  }
  internal void Plan(Desktop desktop,Selection target){
   try{
    if(!FindDesktop()||desktop.WallpaperPosition!=(fit?2:4))return;
    uint rgb=desktop.Background;
    background=Color.FromRgb((byte)rgb,(byte)(rgb>>8),(byte)(rgb>>16));
    long budget=9000000;
    foreach(var m in desktop.Read()){
     var next=target.At(m);
     if(next==null||string.IsNullOrEmpty(m.Wallpaper)||String.Equals(next,m.Wallpaper,StringComparison.OrdinalIgnoreCase))continue;
     // Only read an old image in the same local collection as the new one.
     if(!String.Equals(System.IO.Path.GetDirectoryName(m.Wallpaper),System.IO.Path.GetDirectoryName(next),StringComparison.OrdinalIgnoreCase))continue;
     if(m.W>4096||m.H>4096||m.X<bounds.Left||m.Y<bounds.Top||m.X+m.W>bounds.Right||m.Y+m.H>bounds.Bottom)continue;
     budget-=(long)m.W*m.H;
     if(budget<0)break;
     frames.Add(new Frame{Monitor=m,Next=next});
    }
   }catch(Exception){frames.Clear();}
  }
  // Run on the existing single decoder worker. A missing former file must
  // never prevent Windows from receiving a valid new wallpaper.
  internal void Decode(){
   foreach(var f in frames){
    try{
     f.Before=Local.Decode(f.Monitor.Wallpaper,f.Monitor.W,null,f.Monitor.H);
     f.After=Local.Decode(f.Next,f.Monitor.W,null,f.Monitor.H);
    }catch(Exception){f.Before=f.After=null;}
   }
  }
  Grid Compose(ImageSource before,ImageSource after,Brush matte){
   var stretch=fit?Stretch.Uniform:Stretch.UniformToFill;
   var pair=new Grid{ClipToBounds=true,IsHitTestVisible=false};
   foreach(var picture in new[]{before,after}){
    var plane=new Border{Background=matte,Child=new Image{Source=picture,Stretch=stretch}};
    pair.Children.Add(plane);
   }
   pair.Children[1].Opacity=0;
   return pair;
  }
  internal void ShowDesktop(){
   if(frames.Count==0)return;
   try{
    if(GetShellWindow()!=shell||GetParent(icons)!=shell||FindWindowEx(shell,icons,"WorkerW",null)==IntPtr.Zero)return;
    foreach(var f in frames){
     if(f.Before==null||f.After==null)continue;
     var m=f.Monitor;
     int x=m.X-bounds.Left,y=m.Y-bounds.Top;
     var settings=new HwndSourceParameters("DuoWall",m.W,m.H){
      ParentWindow=shell,PositionX=x,PositionY=y,
      WindowStyle=0x4C000000, // WS_CHILD | WS_DISABLED | WS_CLIPSIBLINGS
      ExtendedWindowStyle=0x080000A0, // NOACTIVATE | TOOLWINDOW | TRANSPARENT
      UsesPerPixelTransparency=true
     };
     var view=new HwndSource(settings);
     windows.Add(view);
     if(GetParent(view.Handle)!=shell||(GetWindowLong(view.Handle,-20)&Layered)==0)throw new InvalidOperationException();
     var layer=Compose(f.Before,f.After,new SolidColorBrush(background));
     view.SizeToContent=SizeToContent.Manual;
     view.RootVisual=layer;
     if(!SetWindowPos(view.Handle,icons,x,y,m.W,m.H,0x0050))throw new InvalidOperationException(); // show without activation
     RectNative r;
     if(!GetWindowRect(view.Handle,out r)||r.Left!=m.X||r.Top!=m.Y||r.Right-r.Left!=m.W||r.Bottom-r.Top!=m.H)throw new InvalidOperationException();
     layers.Add(layer);
    }
   }catch(Exception){Dispose();}
   finally{frames.Clear();}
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
  static void Animate(Grid layer,Transition kind){
   var incoming=layer.Children[1];
   if(kind==Transition.Bloom){
    // A soft ellipse expands from the centre. Radius .75 covers the
    // corners of the normalized rectangle even in portrait orientation.
    var iris=new RadialGradientBrush(Colors.White,Colors.Transparent){RadiusX=.75,RadiusY=.75};
    iris.GradientStops[0].BeginAnimation(GradientStop.OffsetProperty,Ease(-.8,1));
    iris.GradientStops[1].BeginAnimation(GradientStop.OffsetProperty,Ease(0,1.8));
    incoming.OpacityMask=iris;incoming.Opacity=1;
   }else if(kind==Transition.Wave){
    var mask=new LinearGradientBrush(Colors.White,Colors.Transparent,new Point(0,.35),new Point(1,.65));
    mask.GradientStops[0].BeginAnimation(GradientStop.OffsetProperty,Ease(-1.25,1));
    mask.GradientStops[1].BeginAnimation(GradientStop.OffsetProperty,Ease(0,2.25));
    incoming.OpacityMask=mask;incoming.Opacity=1;
   }else{
    if(kind==Transition.Drift){
     // An off-centre scale gives a gentle lateral drift without exposing
     // an edge. End at the native scale before handing back to Windows.
     var drift=new ScaleTransform();
     incoming.RenderTransformOrigin=new Point(.12,.5);incoming.RenderTransform=drift;
     drift.BeginAnimation(ScaleTransform.ScaleXProperty,Ease(1.032,1));
     drift.BeginAnimation(ScaleTransform.ScaleYProperty,Ease(1.032,1));
    }else if(kind==Transition.Zoom){
     var zoom=new ScaleTransform();
     layer.Children[0].RenderTransformOrigin=new Point(.5,.5);layer.Children[0].RenderTransform=zoom;
     zoom.BeginAnimation(ScaleTransform.ScaleXProperty,Ease(1,1.035));
     zoom.BeginAnimation(ScaleTransform.ScaleYProperty,Ease(1,1.035));
    }
    incoming.BeginAnimation(UIElement.OpacityProperty,Ease(0,1));
   }
  }
  internal void Play(){
   if(!Active||effect==Transition.Off){Dispose();return;}
   try{
    foreach(var layer in layers){
     Animate(layer,effect);
     // Feather the hand-off to the shell's final resampled frame.
     var end=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(170)){BeginTime=TimeSpan.FromMilliseconds(Duration)};
     layer.BeginAnimation(UIElement.OpacityProperty,end);
    }
    cleanup.Interval=TimeSpan.FromMilliseconds(Duration+220);cleanup.Start();
   }catch(Exception){Dispose();}
  }
  public void Dispose(){
   cleanup.Stop();frames.Clear();
   foreach(var detach in remove)detach();
   remove.Clear();layers.Clear();
   foreach(var view in windows){
    try{view.Dispose();}catch(Exception){}
   }
   windows.Clear();
  }
 }
}
