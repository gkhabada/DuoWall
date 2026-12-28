using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Duo {
 partial class Program {
  sealed class SurfaceWidget {
   internal HwndSource Window;
   internal WidgetFace Face;
   internal bool Seconds;
   internal int Part,X,Y,W,H;
   internal void Close(){
    Face.EndDigits();Face.EndTone();
    try{if(!Window.IsDisposed)Window.Dispose();}catch(Exception){}
   }
  }
  readonly Dictionary<string,List<SurfaceWidget>> panels=new Dictionary<string,List<SurfaceWidget>>(StringComparer.OrdinalIgnoreCase);
  readonly DesktopPlane plane=new DesktopPlane();
  readonly DispatcherTimer widgetTimer=new DispatcherTimer(DispatcherPriority.Background);
  WidgetStore widgets;
  Selection appliedPhotos;
  readonly Dictionary<string,WidgetLight> shellLights=new Dictionary<string,WidgetLight>(StringComparer.OrdinalIgnoreCase);
  bool shellFit;
  int matte,shellMatte;
  enum WidgetIssue { None, Desktop, Size, Drawing }
  sealed class Problem {
   internal WidgetIssue Issue;
   internal DateTime RetryAfter;
  }
  readonly Dictionary<string,Problem> widgetIssues=new Dictionary<string,Problem>(StringComparer.OrdinalIgnoreCase);
  string WidgetReadError{get{return L.T("Не удалось прочитать настройки виджетов. Файл сохранён без изменений. Проверьте доступ и содержимое.",
   "Could not read widget settings. The file is unchanged. Check its permissions and contents.");}}
  void UpdateMatte(){
   if(!opt.Fit){
    matte=0;
    foreach(var tile in tiles)tile.Photo.Background=null;
    return;
   }
   uint rgb=0;
   if(!testing)try{rgb=desktop.Background;}catch(System.Runtime.InteropServices.COMException){}
   matte=WidgetLight.Matte(rgb);
   var brush=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb((byte)rgb,(byte)(rgb>>8),(byte)(rgb>>16)));
   brush.Freeze();
   foreach(var tile in tiles)tile.Photo.Background=brush;
  }
  void ClearPanel(string id){
   widgetIssues.Remove(id);
   List<SurfaceWidget> list;
   if(!panels.TryGetValue(id,out list))return;
   foreach(var panel in list)panel.Close();
   panels.Remove(id);
  }
  void ReleaseWidgets(){
   widgetTimer.Stop();
   foreach(string id in panels.Keys.ToArray())ClearPanel(id);
   appliedPhotos=null;shellLights.Clear();widgetIssues.Clear();
  }
  // Rebind existing displays by identity, even while the user has paused the slideshow.
  void RetainWidgets(){
   var previous=appliedPhotos;
   if(previous==null){ReleaseWidgets();return;}
   var retained=layout.Where(m=>previous.At(m)!=null).ToList();
   if(retained.Count==0){ReleaseWidgets();return;}
   widgetTimer.Stop();
   foreach(string id in panels.Keys.ToArray())ClearPanel(id);
   widgetIssues.Clear();
   appliedPhotos=new Selection(retained,previous.At);
   foreach(string id in shellLights.Keys.Where(k=>!retained.Any(m=>String.Equals(k,m.Id,StringComparison.OrdinalIgnoreCase))).ToArray())
    shellLights.Remove(id);
  }
  bool WidgetWarning(){
   foreach(var m in layout){
    Problem problem;
    if(!widgetIssues.TryGetValue(m.Id,out problem))continue;
    var message=problem.Issue==WidgetIssue.Size?
     L.T("Уменьшите размер виджета для этого разрешения.","Reduce the widget size for this resolution."):
     problem.Issue==WidgetIssue.Desktop?
     L.T("Слой под значками недоступен. Доступен предпросмотр.","The desktop icon layer is unavailable. Preview is available."):
     L.T("Не удалось вывести виджет. Повторим попытку автоматически.","Could not draw a widget. Retrying automatically.");
    Status(Label(m)+" · "+message,true);return true;
   }
   return false;
  }
  internal static bool FitsWidget(int width,int height){
   return width>0&&height>0&&(long)width*height<=4500000;
  }
  void PlaceWidgets(MonitorInfo m){
   if(testing||quit||appliedPhotos==null||appliedPhotos.At(m)==null){ClearPanel(m.Id);return;}
   var o=widgets.Get(m);
   if(!o.Any){ClearPanel(m.Id);return;}
   List<SurfaceWidget> previous;
   if(!panels.TryGetValue(m.Id,out previous))previous=new List<SurfaceWidget>();
   widgetIssues.Remove(m.Id);
   var issue=WidgetIssue.None;
   var list=new List<SurfaceWidget>();
   panels[m.Id]=list;
   WidgetLight light;shellLights.TryGetValue(m.Id,out light);
   bool available;
   try{available=plane.FindDesktop();}
   catch(Exception){available=false;}
   if(!available)issue=WidgetIssue.Desktop;
   else for(int part=0;part<WidgetOptions.Parts;part++){
    if(!o.Enabled(part))continue;
    var r=o.Bounds(part,m.W,m.H,light,shellFit);
    int w=(int)Math.Round(r.Width),h=(int)Math.Round(r.Height);
    if(!FitsWidget(w,h)){if(issue==WidgetIssue.None)issue=WidgetIssue.Size;continue;}
    try{
     int x=m.X+Math.Min(m.W-w,(int)Math.Round(r.X)),y=m.Y+Math.Min(m.H-h,(int)Math.Round(r.Y));
     var slot=previous.FirstOrDefault(v=>v.Part==part&&!v.Window.IsDisposed&&v.X==x&&v.Y==y&&v.W==w&&v.H==h&&plane.Owns(v.Window.Handle));
     var face=slot==null?new WidgetFace{IsHitTestVisible=false,Focusable=false}:slot.Face;
     face.Configure(o,part,light,r,m.W,m.H,shellFit,shellMatte);
     if(face.Hidden)continue;
     if(slot==null){
      var view=plane.Place(x,y,w,h,face);
      slot=new SurfaceWidget{Window=view,Face=face,Part=part,X=x,Y=y,W=w,H=h};
     }else previous.Remove(slot);
     slot.Seconds=part==0&&o.Seconds;list.Add(slot);
    }catch(Exception){issue=WidgetIssue.Drawing;}
   }
   foreach(var stale in previous)stale.Close();
   if(issue!=WidgetIssue.None)widgetIssues[m.Id]=new Problem{Issue=issue,RetryAfter=DateTime.UtcNow.AddMinutes(1)};
  }
  void EndWidgetTones(){
   foreach(var tile in tiles)foreach(var face in tile.Faces)if(face!=null)face.EndTone();
   foreach(var list in panels.Values)foreach(var slot in list)slot.Face.EndTone();
  }
  void StartWidgetTones(WallpaperMotion fx,Tile[] targets,WidgetLight[] lights,Selection next,
    bool reveal,bool desktopChange,bool previewChange){
   if(fx==null)return;
   for(int i=0;i<targets.Length;i++){
    var tile=targets[i];var m=tile.Monitor;var light=lights[i];var o=tile.Options;
    if(light==null||!o.Any||m.W<=0||m.H<=0)continue;
    bool preview=previewChange&&displayed!=null&&displayed.At(m)!=next.At(m)&&tile.Image.Source!=null;
    List<SurfaceWidget> list=null;
    if(desktopChange&&appliedPhotos!=null&&appliedPhotos.At(m)!=next.At(m)&&fx.Reveals(m)==reveal)
     panels.TryGetValue(m.Id,out list);
    if(!preview&&list==null)continue;
    for(int part=0;part<WidgetOptions.Parts;part++){
     if(!o.Enabled(part)||o.Colors[part]!=0)continue;
     var r=o.Bounds(part,m.W,m.H,light,opt.Fit);
     bool bright=light.PanelLight(o,part,r,m.W,m.H,opt.Fit,matte);
     double x=(r.X+r.Width/2)/m.W,y=(r.Y+r.Height/2)/m.H;
     if(preview)tile.Faces[part].BlendTo(bright,fx,x,y,false);
     if(list!=null)foreach(var slot in list)if(slot.Part==part&&!slot.Window.IsDisposed)
      slot.Face.BlendTo(bright,fx,x,y,!reveal);
    }
   }
  }
  void Applied(Selection selection,Tile[] targets,WidgetLight[] lights){
   var previous=appliedPhotos;
   bool fitChanged=shellFit!=opt.Fit||shellMatte!=matte;
   appliedPhotos=selection;shellFit=opt.Fit;shellMatte=matte;
   for(int i=0;i<targets.Length;i++){
    var m=targets[i].Monitor;
    bool changed=previous==null||previous.At(m)!=selection.At(m);
    if(lights[i]!=null||changed)shellLights[m.Id]=lights[i];
    if(fitChanged||changed||!panels.ContainsKey(m.Id)||targets[i].Options.Depth&&lights[i]!=null)
     PlaceWidgets(m);
   }
  }
  // One aligned wake-up for all displays. No render loop while idle.
  void TickWidgets(){
   widgetTimer.Stop();
   if(quit||Asleep)return;
   var now=DateTime.Now;
   bool any=false,seconds=false;
   bool preview=Visible&&!SettingsOpen;
   if(preview)foreach(var t in tiles){
    var o=t.Options;
    if(!o.Any)continue;
    any=true;seconds|=o.Clock&&o.Seconds&&!t.Faces[0].Hidden;
    for(int i=0;i<WidgetOptions.Parts;i++)if(o.Enabled(i))t.Faces[i].Tick(now);
   }
   if(!testing&&appliedPhotos!=null){
    bool refresh=false;
    foreach(var tile in tiles){
     var m=tile.Monitor;
     if(!tile.Options.Any||appliedPhotos.At(m)==null)continue;
     any=true;
     List<SurfaceWidget> list;
     Problem problem;
     bool retry=widgetIssues.TryGetValue(m.Id,out problem)&&problem.Issue!=WidgetIssue.Size&&DateTime.UtcNow>=problem.RetryAfter;
     if(!panels.TryGetValue(m.Id,out list)||retry||list.Any(v=>v.Window.IsDisposed)){
      PlaceWidgets(m);refresh=true;
      if(!panels.TryGetValue(m.Id,out list))continue;
     }
     foreach(var v in list){seconds|=v.Seconds;v.Face.Tick(now);}
    }
    if(refresh&&preview&&!loading)DefaultStatus();
   }
   if(!any)return;
   widgetTimer.Interval=TimeSpan.FromMilliseconds((seconds?1000:60000-now.Second*1000)-now.Millisecond+15);
   widgetTimer.Start();
  }
 }
}
