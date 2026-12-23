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
  WidgetOptions StyleChoice(int id){
   var next=selected.Options.Copy();
   if(next.Style!=id)next.Preset(id,selected.Monitor.Tall);
   if(!next.Any)next.Clock=next.Calendar=true;
   var m=selected.Monitor;
   if(next.Style!=selected.Options.Style&&next.Conflicts(m.W,m.H,selected.Light,opt.Fit)!=0)
    next=next.Balanced(m.W,m.H,selected.Light,opt.Fit)??next;
   return next;
  }
  void Styles(bool open){
   zooming=arranging=false;
   Box("KeepPosition").IsChecked=false;
   candidate=null;showStyles=open&&editing;
   RefreshEditor();
   if(showStyles){BuildGallery();Get<ScrollViewer>("StyleList").ScrollToHome();}
  }
  void BuildGallery(){
   var cards=Get<UniformGrid>("StyleCards");
   cards.Children.Clear();cards.Columns=window.ActualWidth>=1140?4:3;
   for(int i=1;i<=15;i++){
    int id=i;
    bool chosen=id==selected.Options.Style;
    var o=StyleChoice(id);
    var stack=new StackPanel();
    stack.Children.Add(new Viewbox{Child=StyleArt(selected,o,true),Width=210,Height=118});
    var row=new DockPanel{Margin=new Thickness(1,8,1,3)};
    if(chosen){
     var check=Text("\uE73E",15,"Accent",true);check.FontFamily=new FontFamily("Segoe MDL2 Assets");
     DockPanel.SetDock(check,Dock.Right);row.Children.Add(check);
    }
    row.Children.Add(Text(WidgetOptions.Name(i),15,chosen?"Accent":"Ink",true));
    stack.Children.Add(row);
    string caption=o.Clock?(o.Analog?L.T("Стрелки","Analog"):L.T("Цифры","Digital")):"";
    if(o.Calendar)caption+=(caption==""?"":" · ")+(o.Format==0?L.T("Дата","Date"):o.Format==1?L.T("Неделя","Week"):L.T("Месяц","Month"));
    if(o.Sun||o.Prayers)caption+=(caption==""?"":" · ")+DayTimes.Get(o.Prayers?o.City:o.SunCity).Name;
    stack.Children.Add(Text(caption,12,"Muted"));
    var button=Command("Preset"+i,WidgetOptions.Name(i)+(chosen?L.T(" · текущий"," · current"):""),stack,()=>InspectStyle(id));
    button.Height=192;button.Padding=new Thickness(4);button.Margin=new Thickness(4);
    Highlight(button,chosen);cards.Children.Add(button);
   }
  }
  void InspectStyle(int id){
   candidate=StyleChoice(id);
   if(Box("KeepPosition").IsChecked==true)candidate.CopyGeometry(selected.Options);
   RefreshEditor();
   Btn("BeforeStyle").Content=L.T("Сейчас","Current");
   Btn("AfterStyle").Content=L.T("Новый вид","Preview");
   bool same=id==selected.Options.Style;
   Btn("UseStyle").Content=!selected.Options.Any?L.T("Включить часы и календарь","Enable clock and calendar"):
    same?L.T("Оставить как есть","Keep current"):L.T("Выбрать стиль","Use style");
   var m=selected.Monitor;
   Txt("StyleHint").Text=candidate.Conflicts(m.W,m.H,selected.Light,opt.Fit)!=0?L.T("Есть пересечение. Измените позиции после выбора.","Overlap detected. Adjust positions after applying."):
    same||Box("KeepPosition").IsChecked==true?L.T("Размеры и позиции сохранятся.","Your sizes and positions will be kept."):
    L.T("У нового стиля свои размеры, позиции и формат календаря.","This style has its own sizes, positions and calendar format.");
   Compare(false);Btn("AfterStyle").Focus();
  }
  void Compare(bool before){
   if(candidate==null)return;
   comparing=before;
   Highlight(Btn("BeforeStyle"),before);Highlight(Btn("AfterStyle"),!before);
   var host=Get<Viewbox>("StylePreview");
   var scene=StyleArt(selected,before?selected.Options:candidate,false);
   if(!zooming){host.Child=scene;return;}
   var r=candidate.Bounds(part,scene.Width,scene.Height,selected.Light,opt.Fit);
   r.Inflate(32,32);r.Intersect(new Rect(0,0,scene.Width,scene.Height));
   var viewport=new Canvas{Width=r.Width,Height=r.Height,ClipToBounds=true};
   Canvas.SetLeft(scene,-r.X);Canvas.SetTop(scene,-r.Y);viewport.Children.Add(scene);host.Child=viewport;
  }
  void AcceptStyle(){
   if(candidate==null)return;
   int id=candidate.Style;
   if(arranging){
    if(!Modify(o=>o.CopyGeometry(candidate)))return;
   }else if(!zooming&&(id!=selected.Options.Style||!selected.Options.Any)){
    if(!Modify(o=>{
     o.Style=id;o.Format=candidate.Format;
     o.CopyGeometry(candidate);
     if(!o.Any)o.Clock=o.Calendar=true;
    }))return;
   }
   Styles(false);Btn("StylesButton").Focus();
  }
  void UpdateWidgetArt(){
   if(!editing||selected==null)return;
   if(candidate!=null){Compare(comparing);return;}
   if(showStyles){BuildGallery();return;}
   var host=Get<Viewbox>("CurrentStyle");
   host.Child=selected.Image.Source==null?null:StyleArt(selected,StyleChoice(selected.Options.Style),true);
   UpdatePlacement();
  }
  // Draw from the selected display's decoded preview. Never open a photo here.
  Canvas StyleArt(Tile tile,WidgetOptions o,bool compact){
   double w=tile.Monitor.W,h=tile.Monitor.H;
   var result=new Canvas{Width=w,Height=h,Background=tile.Photo.Background??Brushes.Black,ClipToBounds=true};
   var picture=new Image{Source=tile.Image.Source,Stretch=opt.Fit?Stretch.Uniform:Stretch.UniformToFill,Width=w,Height=h};
   result.Children.Add(picture);
   if(tile.Light==null)tile.Light=SampleLight(tile.Image.Source as BitmapSource);
   for(int i=0;i<WidgetOptions.Parts;i++){
    if(!o.Enabled(i))continue;
    var r=o.Bounds(i,w,h,tile.Light,opt.Fit);var face=new WidgetFace{Width=r.Width,Height=r.Height};
    face.Configure(o,i,tile.Light,r,w,h,opt.Fit,matte);
    Canvas.SetLeft(face,r.Left);Canvas.SetTop(face,r.Top);result.Children.Add(face);
   }
   if(!compact)return result;
   // Portrait cards use the free space for a readable clock detail.
   var tray=new Canvas{Width=560,Height=315,Clip=new RectangleGeometry(new Rect(0,0,560,315),16,16)};
   var full=new Viewbox{Child=result,Width=tile.Monitor.Tall?194:560,Height=315};
   tray.Children.Add(full);
   if(tile.Monitor.Tall){
    var detail=new WidgetFace{Width=342,Height=282};
    var zoom=o.Copy();zoom.Color=0;zoom.Depth=false;
    detail.Set(zoom,o.First,false,DateTime.Now);
    Canvas.SetLeft(detail,206);Canvas.SetTop(detail,16);
    var backdrop=new Border{Width=360,Height=315,CornerRadius=new CornerRadius(14),Background=new SolidColorBrush(Color.FromRgb(25,49,60))};
    Canvas.SetLeft(backdrop,200);tray.Children.Add(backdrop);tray.Children.Add(detail);
   }
   return tray;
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
