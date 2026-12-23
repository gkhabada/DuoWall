using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Duo {
 partial class Program {
  // Only a change to the clock's footprint can introduce a style collision.
  // Keep manual overlaps and all sizes. Move a neighbour only if the clock cannot fit.
  void AvoidClockOverlap(WidgetOptions next){
   var current=selected.Options;
   if(!next.Clock||next.Natural(0)==current.Natural(0))return;
   var m=selected.Monitor;
   if(current.Conflicts(m.W,m.H,selected.Light,opt.Fit)!=0)return;
   FreeSlot(next,0);
   int conflicts=next.Conflicts(m.W,m.H,selected.Light,opt.Fit);
   if(conflicts==0)return;
   for(int i=1;i<WidgetOptions.Parts;i++)
    if((conflicts&(1<<i))!=0)FreeSlot(next,i);
   if(next.Conflicts(m.W,m.H,selected.Light,opt.Fit)!=0)
    Array.Copy(current.Position,next.Position,WidgetOptions.Parts);
  }
  WidgetOptions StyleChoice(int id){
   var next=selected.Options.Copy();
   next.Styles[part]=id;
   AvoidClockOverlap(next);
   return next;
  }
  void Styles(bool open){
   zooming=arranging=false;

   candidate=null;showStyles=open&&editing;
   RefreshEditor();
   if(showStyles){BuildGallery();Get<ScrollViewer>("StyleList").ScrollToHome();}
  }
  void BuildGallery(){
   var cards=Get<UniformGrid>("StyleCards");
   cards.Children.Clear();cards.Columns=window.ActualWidth>=1140?4:3;
   for(int i=1;i<=WidgetOptions.StyleCount;i++){
    int id=i;
    bool chosen=id==selected.Options.Styles[part];
    var o=selected.Options.Copy();o.Styles[part]=id;
    var stack=new StackPanel();
    stack.Children.Add(new Viewbox{Child=StyleArt(selected,o,true),Width=210,Height=118});
    var row=new DockPanel{Margin=new Thickness(1,8,1,3)};
    row.Children.Add(Text(i.ToString("00")+"  "+WidgetOptions.Name(i),15,chosen?"Accent":"Ink",true));
    stack.Children.Add(row);
    var button=Command("Preset"+i,WidgetOptions.Name(i)+(chosen?L.T(" · текущий"," · current"):""),stack,()=>InspectStyle(id));
    button.Height=166;button.Padding=new Thickness(4);button.Margin=new Thickness(4);
    Highlight(button,chosen);cards.Children.Add(button);
   }
  }
  void InspectStyle(int id){
   candidate=StyleChoice(id);
   RefreshEditor();
   Btn("BeforeStyle").Content=L.T("Сейчас","Current");
   Btn("AfterStyle").Content=L.T("Новый вид","Preview");
   Btn("UseStyle").Content=L.T("Выбрать стиль","Use style");
   Compare(false);Btn("AfterStyle").Focus();
  }
  void Compare(bool before){
   if(candidate==null)return;
   comparing=before;
   Highlight(Btn("BeforeStyle"),before);Highlight(Btn("AfterStyle"),!before);
   var host=Get<Viewbox>("StylePreview");
   var preview=before?selected.Options:candidate;
   if(!arranging&&!zooming){
    var m=selected.Monitor;
    bool off=!preview.Enabled(part);
    if(off&&!before){
     preview=preview.Copy();
     if(part==0){preview.Clock=true;preview.Depth=false;}
     if(part==1)preview.Calendar=true;
     if(part==2)preview.Sun=true;
     if(part==3)preview.Prayers=true;
    }
    string hint=off?L.T("Виджет выключен. Стиль можно выбрать заранее.","Widget off. You can choose a style in advance."):
     before?L.T("Текущее расположение","Current layout"):
     preview.Conflicts(m.W,m.H,selected.Light,opt.Fit)!=0?L.T("Виджеты пересекаются. После выбора нажмите «Расставить».","Widgets overlap. Use Arrange after applying."):
     !preview.Position.SequenceEqual(selected.Options.Position)?L.T("Виджеты сдвинутся, чтобы не перекрывать друг друга.","Widgets will move to avoid overlap."):
     L.T("Размер и положение сохранятся.","Size and position stay the same.");
    Txt("StyleHint").Text=PartName(part)+" · "+hint;
   }
   var scene=StyleArt(selected,preview,false);
   if(!zooming){host.Child=scene;return;}
   var r=candidate.Bounds(part,scene.Width,scene.Height,selected.Light,opt.Fit);
   r.Inflate(32,32);r.Intersect(new Rect(0,0,scene.Width,scene.Height));
   var viewport=new Canvas{Width=r.Width,Height=r.Height,ClipToBounds=true};
   Canvas.SetLeft(scene,-r.X);Canvas.SetTop(scene,-r.Y);viewport.Children.Add(scene);host.Child=viewport;
  }
  void AcceptStyle(){
   if(candidate==null)return;
   int id=candidate.Styles[part];
   if(arranging){
    if(!Modify(o=>o.CopyGeometry(candidate)))return;
   }else if(!zooming&&!Modify(o=>{o.Styles[part]=id;Array.Copy(candidate.Position,o.Position,WidgetOptions.Parts);}))return;
   Styles(false);Btn("StylesButton").Focus();
  }
  void UpdateWidgetArt(){
   if(!editing||selected==null)return;
   if(candidate!=null){Compare(comparing);return;}
   if(showStyles){BuildGallery();return;}
   var host=Get<Viewbox>("CurrentStyle");
   host.Child=selected.Image.Source==null?null:StyleArt(selected,selected.Options,true);
   UpdatePlacement();
  }
  // Draw from the selected display's decoded preview. Never open a photo here.
  Canvas StyleArt(Tile tile,WidgetOptions o,bool compact){
   double w=tile.Monitor.W,h=tile.Monitor.H;
   var background=tile.Photo.Background??Brushes.Black;
   if(tile.Light==null)tile.Light=SampleLight(tile.Image.Source as BitmapSource);
   if(compact){
    var zoom=o.Copy();zoom.Depth=false;
    var canvas=new Canvas{Width=280,Height=157.5,ClipToBounds=true,Background=background};
    canvas.Children.Add(new Image{Source=tile.Image.Source,Stretch=Stretch.UniformToFill,Width=280,Height=157.5});
    var sample=new WidgetFace{Width=246,Height=143};
    sample.Configure(zoom,part,tile.Light,zoom.Bounds(part,w,h,tile.Light,opt.Fit),w,h,opt.Fit,matte);
    Canvas.SetLeft(sample,17);Canvas.SetTop(sample,7);canvas.Children.Add(sample);return canvas;
   }
   var result=new Canvas{Width=w,Height=h,Background=background,ClipToBounds=true};
   result.Children.Add(new Image{Source=tile.Image.Source,Stretch=opt.Fit?Stretch.Uniform:Stretch.UniformToFill,Width=w,Height=h});
   for(int i=0;i<WidgetOptions.Parts;i++){
    if(!o.Enabled(i))continue;
    var r=o.Bounds(i,w,h,tile.Light,opt.Fit);var face=new WidgetFace{Width=r.Width,Height=r.Height};
    face.Configure(o,i,tile.Light,r,w,h,opt.Fit,matte);
    Canvas.SetLeft(face,r.Left);Canvas.SetTop(face,r.Top);result.Children.Add(face);
   }
   return result;
  }

  WallpaperMotion demo;
  readonly TransitionPicker demoPicker=new TransitionPicker();
  void StopDemo(){
   if(demo!=null){demo.Dispose();demo=null;}
   Get<Image>("DemoImage").Source=null;
  }
  void RefreshDemo(){
   if(!SettingsOpen||!Visible||Get<ScrollViewer>("Prefs").Visibility!=Visibility.Visible)return;
   var first=tiles.Select(t=>t.Image.Source).FirstOrDefault(src=>src!=null);
   bool enabled=opt.Motion!=Transition.Off&&(testing||WallpaperMotion.Allowed())&&!Asleep;
   var button=Btn("DemoButton");
   Get<Image>("DemoImage").Source=first??SampleScene(false);
   ShowFitSample();
   button.Content=L.T("Посмотреть переход обоев","Preview wallpaper transition");button.IsEnabled=enabled;
   Txt("DemoHint").Text=opt.Motion==Transition.Off?L.T("Для просмотра выберите эффект.","Choose an effect to preview it."):
    !enabled?L.T("Анимации недоступны в этом сеансе Windows.","Animation is unavailable in this Windows session."):
    !testing&&!new DesktopPlane().SeparateBackground()?L.T("На рабочем столе переход выполняет Windows, чтобы значки оставались видны. Эффекты DuoWall видны в окне.","Windows handles desktop transitions to keep icons visible. DuoWall effects appear in the preview."):
    L.T("Предпросмотр не меняет обои и очередь.","Preview keeps your wallpaper and queue unchanged.");
  }
  static ImageSource SampleScene(bool warm){
   var brush=new LinearGradientBrush(warm?Color.FromRgb(245,179,128):Color.FromRgb(115,188,203),
    warm?Color.FromRgb(108,43,82):Color.FromRgb(14,47,63),90);
   var group=new DrawingGroup();
   using(var dc=group.Open()){
    dc.DrawRectangle(brush,null,new Rect(0,0,160,90));
    dc.DrawEllipse(Brushes.Cornsilk,null,new Point(warm?119:38,30),12,12);
    dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(185,19,44,55)),null,
     Geometry.Parse(warm?"M0,82 L41,42 89,74 120,53 160,78 160,90 0,90 Z":"M0,61 L35,50 61,66 107,33 160,65 160,90 0,90 Z"));
   }
   var art=new DrawingImage(group);art.Freeze();return art;
  }
  void PlayDemo(){
   if(!SettingsOpen||!Btn("DemoButton").IsEnabled||Asleep)return;
   var image=Get<Image>("DemoImage");
   var before=image.Source;
   if(before==null||!tiles.Any(t=>t.Image.Source!=null))before=SampleScene(false);
   var after=tiles.Select(t=>t.Image.Source).FirstOrDefault(src=>src!=null&&src!=before)??SampleScene(true);
   StopDemo();
   image.Source=after;
   demo=new WallpaperMotion(demoPicker.Pick(opt.Motion),false);
   demo.Preview(Get<Grid>("DemoHost"),before,after);demo.Play();
  }
 }
}
