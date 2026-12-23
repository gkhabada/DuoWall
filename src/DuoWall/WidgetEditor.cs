using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Duo {
 partial class Program {
  bool editing,showStyles,syncing,comparing;
  Tile selected;
  int part;
  WidgetOptions candidate;
  readonly Button[] parts=new Button[WidgetOptions.Parts];
  readonly CheckBox[] enabledParts=new CheckBox[WidgetOptions.Parts];
  static WidgetLight SampleLight(BitmapSource source,bool depth=false){
   try{return source==null?null:new WidgetLight(source,depth);}catch(Exception){return null;}
  }
  static Visibility VisibleIf(bool show){return show?Visibility.Visible:Visibility.Collapsed;}
  bool arranging,zooming,inspectingOff;
  void ShowArrangement(bool zoom){
   if(selected==null||showStyles||!editing)return;
   var m=selected.Monitor;var o=selected.Options;
   var next=zoom?o.Copy():o.Balanced(m.W,m.H,selected.Light,opt.Fit);
   if(next==null){Status(L.T("Уменьшите виджеты или отключите глубину и повторите.","Reduce sizes or disable depth, then try again."),true);return;}
   candidate=next;showStyles=true;zooming=zoom;arranging=!zoom;
   RefreshEditor();
   Txt("BrandTitle").Text=(zoom?PartName(part):L.T("Расстановка","Arrangement"))+"  ·  "+Label(m);
   Btn("UseStyle").Content=zoom?L.T("Готово","Done"):L.T("Применить","Apply");
   Btn("BeforeStyle").Content=L.T("Сейчас","Current");
   Btn("AfterStyle").Content=L.T("Новый вид","Preview");
   Txt("StyleHint").Text=zoom?L.T("Увеличенный фрагмент. Размер на рабочем столе не изменится.","Detail only. Desktop size stays the same."):
    L.T("Изменятся позиции и, если нужно, размеры. Можно отменить.","Positions and sizes may change. You can undo this.");
   Compare(false);Btn("UseStyle").Focus();
  }
  void UndoPlacement(){
   var t=selected;
   if(t==null||t.Undo==null)return;
   var saved=t.Undo;
   if(Modify(o=>o.CopyGeometry(saved))){t.Undo=null;Controls();}
  }
  void FreeSlot(WidgetOptions o,int index){
   var m=selected.Monitor;
   o.FindFree(index,m.W,m.H,selected.Light,opt.Fit);
  }
  void CheckOverlap(Tile t){
   var o=t.Options;var m=t.Monitor;
   int mask=o.Conflicts(m.W,m.H,t.Light,opt.Fit);
   for(int i=0;i<WidgetOptions.Parts;i++)if((mask&(1<<i))!=0)
    t.Handles[i].BorderBrush=(Brush)window.FindResource("Warning");
   var hint=Txt("DragHint");
   hint.SetResourceReference(TextBlock.ForegroundProperty,mask==0?"Ink":"Warning");
   hint.Text=mask!=0?L.T("Виджеты пересекаются. Попробуйте «Расставить».","Widgets overlap. Try Arrange."):
    part==2&&o.Docked?L.T("Солнце следует за часами","Sun follows the clock"):
    o.Enabled(part)?L.T("Перетащите виджет или выберите позицию","Drag a widget or choose a position"):
    L.T("Изменения сохраняются автоматически","Changes are saved automatically");
  }
  void SetupWidgets(){
   Click("UndoPlace",UndoPlacement);
   Click("Arrange",()=>ShowArrangement(false));
   Click("ZoomPart",()=>ShowArrangement(true));
   Box("KeepPosition").Click+=(s,e)=>{if(candidate!=null)InspectStyle(candidate.Style);};
   widgets=new WidgetStore(profile);
   widgetTimer.Tick+=(s,e)=>TickWidgets();
   Click("WidgetBack",BackFromWidgets);
   Get<ScrollViewer>("StyleList").SizeChanged+=(s,e)=>{
    if(showStyles)Get<UniformGrid>("StyleCards").Columns=window.ActualWidth>=1140?4:3;
   };
   Click("WidgetsButton",()=>EditWidgets(!editing));
   Click("StylesButton",()=>Styles(true));
   Click("UseStyle",AcceptStyle);
   Click("BeforeStyle",()=>Compare(true));
   Click("AfterStyle",()=>Compare(false));
   Click("ReplayWidget",()=>{if(selected!=null&&WallpaperMotion.Allowed())RevealPreview(selected,false);});
   Click("DemoButton",PlayDemo);
   SetupTownSearch();Click("PlacePicker",ChooseTown);
   Box("Depth").Click+=(s,e)=>Modify(o=>o.Depth=Box("Depth").IsChecked==true);
   Box("Seconds").Click+=(s,e)=>Modify(o=>o.Seconds=Box("Seconds").IsChecked==true);
   Box("Reveal").Click+=(s,e)=>Modify(o=>o.Animate=Box("Reveal").IsChecked==true);
   var slider=Get<Slider>("WidgetSize");
   slider.ValueChanged+=(s,e)=>{
    if(syncing||selected==null||!editing)return;
    var draft=selected.Options.Copy();draft.Scale[part]=(int)slider.Value;
    Txt("ScaleValue").Text=WidgetOptions.Sizes[draft.Scale[part]]+" %";
    selected.Options=draft;PositionWidgets(selected);
    if(!slider.IsMouseCaptureWithin)CommitSize();
   };
   slider.LostMouseCapture+=(s,e)=>CommitSize();
   RefreshEditor();
  }
  void CommitSize(){
   if(syncing||!editing||selected==null||!tiles.Contains(selected))return;
   int size=(int)Get<Slider>("WidgetSize").Value;
   if(widgets.Get(selected.Monitor).Scale[part]!=size)Modify(o=>o.Scale[part]=size);
  }
  static void RevealPreview(Tile t,bool delay){
   for(int i=0;i<WidgetOptions.Parts;i++)if(t.Options.Enabled(i))t.Faces[i].Reveal(delay);
  }
  void BackFromWidgets(){
   if(townTile!=null){CloseTown();return;}
   if(arranging||zooming){Styles(false);return;}
   if(candidate!=null){Styles(true);return;}
   if(showStyles){Styles(false);Btn("StylesButton").Focus();return;}
   EditWidgets(false);
  }
  void EditWidgets(bool open){
   if(open&&(tiles.Count==0||NeedsSetup||SettingsOpen))return;
   editing=open;Styles(false);
   Btn("WidgetsButton").Focus();
  }
  void RefreshEditor(){
   CloseTown();
   if(!tiles.Contains(selected)){
    var id=selected==null?null:selected.Monitor.Id;
    selected=tiles.FirstOrDefault(t=>t.Monitor.Id==id)??tiles.FirstOrDefault();
    showStyles=zooming=arranging=false;candidate=null;
   }
   if(selected==null)editing=false;
   var on=VisibleIf(editing&&!showStyles);
   var off=VisibleIf(!editing);
   Btn("WidgetBack").Visibility=VisibleIf(showStyles);
   Btn("WidgetBack").ToolTip=L.T("Назад (Esc)","Back (Esc)");
   AutomationProperties.SetName(Btn("WidgetBack"),L.T("Назад","Back"));
   Get<Image>("Brand").Visibility=off;
   Get<DockPanel>("PlayStatus").Visibility=off;
   Txt("BrandTitle").Text=SettingsOpen?L.T("Настройки","Settings"):!editing?"DuoWall":showStyles?
    (candidate==null?L.T("Стили оформления","Widget styles"):WidgetOptions.Name(candidate.Style))+"  ·  "+Label(selected.Monitor):L.T("Виджеты","Widgets");
   Btn("WidgetsButton").Visibility=VisibleIf(!showStyles&&!SettingsOpen);
   Btn("WidgetsButton").Content=editing?L.T("Готово","Done"):L.T("Виджеты","Widgets");
   Btn("WidgetsButton").SetResourceReference(Button.StyleProperty,editing?(object)"Primary":typeof(Button));
   Get<WrapPanel>("EditActions").Visibility=on;
   Btn("BeforeStyle").Visibility=Btn("AfterStyle").Visibility=VisibleIf(!zooming);
   Box("KeepPosition").Visibility=VisibleIf(!zooming&&!arranging&&candidate!=null&&candidate.Style!=selected.Options.Style&&selected.Options.Any);
   Btn("UseStyle").Visibility=VisibleIf(candidate!=null);
   Get<ScrollViewer>("ToolStrip").Visibility=off;
   Get<Border>("PlayerBar").Visibility=off;
   Get<DockPanel>("ScreenBar").Visibility=on;
   Get<Border>("Inspector").Visibility=on;
   Get<Grid>("EditorTools").Visibility=on;
   Get<ScrollViewer>("StyleList").Visibility=VisibleIf(showStyles&&candidate==null);
   Get<Grid>("StyleCompare").Visibility=VisibleIf(candidate!=null);
   Get<UniformGrid>("StyleCards").Children.Clear();
   Get<Viewbox>("StylePreview").Child=null;
   Get<Viewbox>("CurrentStyle").Child=null;
   foreach(var t in tiles){
    t.Overlay.IsHitTestVisible=editing&&!showStyles;
    t.Frame.AllowDrop=!editing;
    ToolTipService.SetIsEnabled(t.Frame,!editing);
   }
   ArrangeTiles();
   if(!editing||showStyles)return;
   BuildInspector();
   Choose(selected,part);
  }
  void Choose(Tile t,int index,bool inspect=false){
   inspectingOff=inspect;
   bool change=selected!=t;
   selected=t;part=index;
   if(change)ArrangeTiles();
   if(!inspect&&!t.Options.Enabled(part)){
    if(t.Options.Any)part=t.Options.First;
   }
   PositionWidgets(t);Controls();
   if(change)Get<ScrollViewer>("InspectorScroll").ScrollToHome();
  }
  string WidgetSaveError{get{return L.T("Не удалось сохранить виджеты. Проверьте доступ к профилю.","Could not save widgets. Check profile access.");}}
  bool Modify(Action<WidgetOptions> change){
   if(!editing||selected==null||!tiles.Contains(selected))return false;
   var t=selected;
   try{
    if(widgets.Recover()){
     foreach(var tile in tiles){
      tile.Undo=null;
      tile.Options=widgets.Get(tile.Monitor);PositionWidgets(tile);
      PlaceWidgets(tile.Monitor,false,false);
     }
     TickWidgets();
     Status(L.T("Настройки восстановлены. Проверьте их и повторите изменение.","Settings restored. Check them and retry the change."));
     if(showStyles)Styles(false);else Controls();
     return false;
    }
    var before=widgets.Get(t.Monitor);
    var next=before.Copy();
    change(next);
    widgets.Save(t.Monitor,next);
    if(!before.Position.SequenceEqual(next.Position)||!before.Scale.SequenceEqual(next.Scale))t.Undo=before.Copy();
    t.Options=next;
   }catch(Exception){
    t.Options=widgets.Get(t.Monitor);PositionWidgets(t);
    Status(widgets.Damaged?WidgetReadError:WidgetSaveError,true);
    Controls();return false;
   }
   PositionWidgets(t);
   if(displayed!=null&&appliedPhotos!=null&&displayed.At(t.Monitor)==appliedPhotos.At(t.Monitor))
    shellLights[t.Monitor.Id]=t.Light;
   PlaceWidgets(t.Monitor,false,false);
   TickWidgets();DefaultStatus();
   Controls();return true;
  }
  void BindWidgets(Tile t){
   t.Options=widgets.Get(t.Monitor);
   t.Frame.Children.Add(t.Overlay);t.Frame.Children.Add(t.Outline);
   t.Overlay.MouseLeftButtonDown+=(s,e)=>{if(editing)Choose(t,part);};
   for(int i=0;i<WidgetOptions.Parts;i++){
    int index=i;
    var face=t.Faces[i]=new WidgetFace();
    var box=t.Handles[i]=new Border{Child=face,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),
     Background=Brushes.Transparent,Cursor=Cursors.SizeAll};
    t.Overlay.Children.Add(box);
    Vector offset=new Vector();
    box.MouseLeftButtonDown+=(s,e)=>{
     if(!editing)return;
     e.Handled=true;Choose(t,index);
     if(index==2&&t.Options.Docked)return;
     offset=e.GetPosition(t.Overlay)-new Point(Canvas.GetLeft(box)+box.Width/2,Canvas.GetTop(box)+box.Height/2);
     if(box.CaptureMouse())t.Options=t.Options.Copy();
    };
    box.MouseMove+=(s,e)=>{
     if(!box.IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed||!editing)return;
     Point center=e.GetPosition(t.Overlay)-offset;
     t.Options.Position[index]=WidgetOptions.Center(center.X,center.Y,t.Frame.Width,t.Frame.Height,new Size(box.Width,box.Height),true);
     PositionWidgets(t);
    };
    box.MouseLeftButtonUp+=(s,e)=>{
     if(!box.IsMouseCaptured)return;
     e.Handled=true;
     Point position=t.Options.Position[index];
     bool changed=position!=widgets.Get(t.Monitor).Position[index];
     box.ReleaseMouseCapture();
     if(t==selected&&changed)Modify(o=>o.Position[index]=position);
    };
    box.LostMouseCapture+=(s,e)=>{t.Options=widgets.Get(t.Monitor);PositionWidgets(t);};
   }
  }
  void PositionWidgets(Tile t){
   double w=t.Frame.Width,h=t.Frame.Height;
   if(double.IsNaN(w)||double.IsNaN(h))return;
   var o=t.Options;
   bool current=editing&&!showStyles&&selected==t;
   t.Outline.BorderBrush=current?(Brush)window.FindResource("Accent"):null;
   if(o.Any&&(t.Light==null||o.Depth&&o.Clock&&!t.Light.Checked)&&t.Image.Source!=null)t.Light=SampleLight(t.Image.Source as BitmapSource,o.Depth&&o.Clock);
   for(int i=0;i<WidgetOptions.Parts;i++){
    var box=t.Handles[i];
    bool enabled=o.Enabled(i);
    box.Visibility=enabled?Visibility.Visible:Visibility.Collapsed;
    if(!enabled)continue;
    bool active=current&&i==part;
    box.BorderBrush=active?Brushes.Aquamarine:null;
    Panel.SetZIndex(box,active?1:0);
    var r=o.Bounds(i,w,h,t.Light,opt.Fit);
    box.Width=r.Width;box.Height=r.Height;Canvas.SetLeft(box,r.Left);Canvas.SetTop(box,r.Top);
    t.Faces[i].Configure(o,i,t.Light,r,w,h,opt.Fit,matte);
    if(i==0&&t.Faces[i].Hidden){
     if(!active)box.Visibility=Visibility.Collapsed;
     else box.BorderBrush=(Brush)window.FindResource("Accent");
    }
    if(i==2)box.Cursor=o.Docked?Cursors.Arrow:Cursors.SizeAll;
    if(i==0&&current&&o.Depth)DepthHint(t);
   }
   if(current){
    CheckOverlap(t);
    if(parts[0]!=null&&o.Clock){
     var hidden=o.Depth&&t.Faces[0].Hidden;
     parts[0].Content=PartName(0)+(hidden?L.T(" · скрыты"," · hidden"):"");
     if(part==0)Btn("ZoomPart").IsEnabled=!hidden;
    }
   }
  }
  void DepthHint(Tile t){
   Txt("DepthHelp").Text=t.Faces[0].Hidden?
    L.T("Часы скрыты. Перетащите рамку к границе неба и гор или отключите эффект.","Clock hidden. Move the outline to the skyline or disable the effect."):
    L.T("Контур найден. На неподходящих фото часы скроются.","Skyline detected. Unsuitable photos hide the clock.");
  }
  static void Highlight(Button b,bool active){
   b.SetResourceReference(Button.BackgroundProperty,active?"Tint":"Control");
   b.SetResourceReference(Button.ForegroundProperty,active?"Accent":"Ink");
   b.SetResourceReference(Button.BorderBrushProperty,active?"Accent":"Outline");
  }
  static string PartName(int index){return index==0?L.T("Часы","Clock"):index==1?L.T("Календарь","Calendar"):index==2?L.T("Солнце","Sun"):L.T("Намазы","Prayers");}
  void TogglePart(int index,bool on){
   inspectingOff=false;part=index;
   Modify(o=>{if(index==0)o.Clock=on;
    else if(index==1)o.Calendar=on;
    else if(index==2)o.Sun=on;
    else{
     if(on&&!o.Prayers&&o.Position[3]==new Point(.78,.74)&&selected.Monitor.Tall)o.Position[3]=new Point(.5,.84);
     o.Prayers=on;
    }
    if(on)FreeSlot(o,index);
   });
  }
  void BuildInspector(){
   var tabs=Get<StackPanel>("ScreenTabs");tabs.Children.Clear();
   foreach(var tile in tiles){
    var b=Command("Screen"+tile.Number,Label(tile.Monitor)+" · "+tile.Monitor,Label(tile.Monitor),()=>Choose(tile,part));
    b.Height=34;b.Margin=new Thickness(0,0,6,0);tabs.Children.Add(b);
   }
   Get<ScrollViewer>("InspectorScroll").ScrollToHome();
   Btn("ReplayWidget").Content=L.T("Повторить эффект","Replay effect");
   Btn("ReplayWidget").Padding=new Thickness(9,0,9,0);
   Btn("ZoomPart").Content=L.T("Крупнее","Zoom in");
   Btn("Arrange").Content=L.T("Расставить","Arrange");
   Btn("UndoPlace").Content=L.T("Отменить","Undo");
   Btn("UndoPlace").ToolTip=L.T("Отменить последнее перемещение или изменение размера","Undo the last move or resize");
   Box("KeepPosition").Content=L.T("Сохранить мои позиции и размеры","Keep positions and sizes");
   Btn("ReplayWidget").ToolTip=L.T("Посмотреть появление виджетов","Preview widget appearance");
   Txt("StyleLabel").Text=L.T("Стиль оформления","Widget style");
   Btn("StylesButton").ToolTip=L.T("Выбрать один из 15 стилей","Explore 15 styles");
   Box("Seconds").Content=L.T("Показывать секунды","Show seconds");
   Txt("SharedHeading").Text=L.T("Для всего экрана","Display settings");
   Txt("ColorLabel").Text=L.T("Цвет виджетов","Widget color");
   Box("Reveal").Content=L.T("Появление при смене обоев","Animate on wallpaper change");
   Txt("RevealHint").Text=L.T("«Повторить» показывает эффект в окне","Replay previews the effect in this window");
   var rows=Get<StackPanel>("PartRows");rows.Children.Clear();
   for(int i=0;i<WidgetOptions.Parts;i++){
    int index=i;
    string name=PartName(i);
    var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
    var toggle=enabledParts[i]=new CheckBox{Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center};
    toggle.Click+=(s,e)=>TogglePart(index,toggle.IsChecked==true);
    AutomationProperties.SetName(toggle,name);
    DockPanel.SetDock(toggle,Dock.Right);row.Children.Add(toggle);
    var edit=parts[i]=Command("Part"+i,name,name,()=>{
     Choose(selected,index,true);
    });
    edit.PreviewKeyDown+=(s,e)=>{
     if(index!=part||(index==2&&selected.Options.Docked)||!selected.Options.Enabled(index))return;
     int dx=e.Key==Key.Left?-1:e.Key==Key.Right?1:0;
     int dy=e.Key==Key.Up?-1:e.Key==Key.Down?1:0;
     if(dx==0&&dy==0)return;
     e.Handled=true;
     if(!e.IsRepeat)Modify(n=>{
      double w=selected.Frame.Width,h=selected.Frame.Height;
      if(!(w>0&&h>0))return;
      var r=n.Bounds(index,w,h);
      n.Position[index]=WidgetOptions.Center(r.Left+r.Width/2+dx*w*.01,r.Top+r.Height/2+dy*h*.01,w,h,r.Size,false);
     });
    };
    row.Children.Add(edit);rows.Children.Add(row);
   }
   ModeButtons("TimeModes",new[]{L.T("24 часа","24 hour"),L.T("12 часов","12 hour")},(o,i)=>o.Twelve=i==1);
   ModeButtons("DateModes",new[]{L.T("Дата","Date"),L.T("Неделя","Week"),L.T("Месяц","Month")},(o,i)=>o.Format=i);
   ModeButtons("SunModes",new[]{L.T("Под часами","Below clock"),L.T("Шкала","Line"),L.T("Дуга","Arc")},(o,i)=>o.SunMode=i);
   ModeButtons("PrayerModes",new[]{L.T("Ближайший","Next"),L.T("Строка","Row"),L.T("Список","List")},(o,i)=>o.PrayerMode=i);
   var colors=Get<StackPanel>("ColorChoices");colors.Children.Clear();
   string[] names=L.T("Авто Белый Тёмный Мята Золото Розовый","Auto White Dark Mint Gold Rose").Split(' ');
   for(int i=0;i<names.Length;i++){
    int index=i;
    var dot=new System.Windows.Shapes.Ellipse{Width=21,Height=21,Fill=new SolidColorBrush(WidgetFace.Colors[i]),StrokeThickness=1};
    dot.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"Rule");
    var b=Command("Color"+i,names[i],i==0?(object)names[i]:dot,()=>Modify(n=>n.Color=index));
    b.Padding=new Thickness(1);b.Width=i==0?60:34;b.Height=34;b.Margin=new Thickness(0,0,3,0);colors.Children.Add(b);
   }
   var grid=Get<UniformGrid>("Placement");grid.Children.Clear();
   var titles=L.T("Сверху слева|Сверху по центру|Сверху справа|Слева|По центру|Справа|Снизу слева|Снизу по центру|Снизу справа",
    "Top left|Top center|Top right|Middle left|Center|Middle right|Bottom left|Bottom center|Bottom right").Split('|');
   for(int i=0;i<9;i++){
    int index=i;
    var b=Command("Place"+index,titles[i],new System.Windows.Shapes.Ellipse{Width=6,Height=6},()=>Modify(o=>o.Position[part]=Anchor(o,index)));
    ((FrameworkElement)b.Content).SetResourceReference(System.Windows.Shapes.Shape.FillProperty,"Muted");
    b.Padding=new Thickness(0);b.Height=24;b.Margin=new Thickness(1);grid.Children.Add(b);
   }
  }
  sealed class TownRow {
   internal DayTimes Place;
   internal bool Prayer,Current,Recent,Expired;
   public string Title{get{return Place.Name;}}
   public string Detail{get{return Place.Region+(Prayer?"  ·  "+Place.Source:"");}}
   public string Zone{get{return Place.Zone;}}
   public string Badge{get{return Expired?L.T("Нет на сегодня","Unavailable"):Current?L.T("Выбрано","Selected"):Recent?L.T("Недавно","Recent"):"";}}
   public override string ToString(){return Title+", "+Detail+", "+Zone+" "+Badge;}
  }
  Tile townTile;
  bool townPrayer;
  void SetupTownSearch(){
   Click("TownClose",CloseTown);
   var layer=Get<Grid>("TownLayer");
   layer.MouseLeftButtonDown+=(s,e)=>{if(e.OriginalSource==layer){e.Handled=true;CloseTown();}};
   Get<TextBox>("TownQuery").TextChanged+=(s,e)=>{if(townTile!=null)FilterTowns();};
   var list=Get<ListBox>("TownList");
   list.PreviewMouseLeftButtonUp+=(s,e)=>{
    var item=ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) as ListBoxItem;
    if(item!=null&&item.IsSelected){e.Handled=true;Guard(()=>UseTown(item.Content as TownRow));}
   };
   layer.PreviewKeyDown+=(s,e)=>{
    if(e.Key==Key.Enter){
     e.Handled=true;
     if(Btn("TownClose").IsKeyboardFocused)CloseTown();
     else if(!e.IsRepeat)Guard(()=>UseTown(list.SelectedItem as TownRow));
    }else if(e.Key==Key.Down&&Get<TextBox>("TownQuery").IsKeyboardFocused&&list.Items.Count>0){
     e.Handled=true;
     list.SelectedIndex=0;list.ScrollIntoView(list.SelectedItem);list.UpdateLayout();
     var item=list.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;
     if(item!=null)item.Focus();
    }else if(e.Key==Key.Up&&list.SelectedIndex==0&&list.IsKeyboardFocusWithin){
     e.Handled=true;Get<TextBox>("TownQuery").Focus();
    }
   };
  }
  void ChooseTown(){
   if(selected==null||!editing||part<2)return;
   var query=Get<TextBox>("TownQuery");
   query.Clear();townTile=selected;townPrayer=part==3;
   Txt("TownTitle").Text=townPrayer?L.T("Город для намазов","Prayer location"):L.T("Город для солнца","Sun location");
   Txt("TownPrompt").Text=L.T("Город, село или регион","City, village or region");
   AutomationProperties.SetName(query,Txt("TownPrompt").Text);
   AutomationProperties.SetName(Btn("TownClose"),L.T("Закрыть","Close"));
   Btn("TownClose").ToolTip=L.T("Закрыть (Esc)","Close (Esc)");
   Get<Grid>("TownLayer").Visibility=Visibility.Visible;
   FilterTowns();query.Focus();
  }
  void FilterTowns(){
   var filter=Get<TextBox>("TownQuery").Text.Trim();
   Txt("TownPrompt").Visibility=VisibleIf(filter.Length==0);
   var opt=townTile.Options;
   int current=townPrayer?opt.City:opt.SunCity;
   var list=Get<ListBox>("TownList");
   var utc=DateTime.UtcNow;
   var results=DayTimes.Search(filter,townPrayer,opt.Recent).Select(p=>new TownRow{
    Place=p,Current=p.Id==current,Prayer=townPrayer,Recent=opt.Recent.Contains(p.Id),Expired=townPrayer&&!p.Covers(p.Local(utc))
   }).ToArray();
   list.ItemsSource=results;
   if(results.Length>0){
    list.SelectedIndex=filter.Length==0?-1:0;
    list.ScrollIntoView(results[0]);
   }
   Txt("TownHint").Text=results.Length==0?(townPrayer?
    L.T("Нет расписания для этого места. Попробуйте другой запрос.","No matching schedule. Try another location."):
    L.T("Ничего не найдено. Проверьте название.","No matches. Check the spelling.")):
    (townPrayer?L.T("Только места с расписанием","Locations with schedules"):L.T("Населённые пункты","Locations"))+" · "+results.Length+
     (filter.Length==0?L.T("    Сейчас — ","    Current — ")+DayTimes.Get(current).Name:"");
  }
  void CloseTown(){
   if(townTile==null)return;
   townTile=null;Get<Grid>("TownLayer").Visibility=Visibility.Collapsed;
   Get<ListBox>("TownList").ItemsSource=null;
   Get<TextBox>("TownQuery").Clear();
   Btn("PlacePicker").Focus();
  }
  void UseTown(TownRow row){
   if(row==null||townTile==null)return;
   bool valid=selected==townTile&&editing&&!showStyles&&part==(townPrayer?3:2);
   CloseTown();
   if(valid)Modify(o=>o.ChooseCity(row.Place.Id,row.Prayer));
  }
  Point Anchor(WidgetOptions o,int index){
   double w=selected.Frame.Width,h=selected.Frame.Height;
   if(!(w>0&&h>0))return new Point(.5,.5);
   var r=o.Bounds(part,w,h);
   double dx=Math.Max(0,w*.45-r.Width/2),dy=Math.Max(0,h*.45-r.Height/2);
   return new Point(.5+(index%3-1)*dx/w,.5+(index/3-1)*dy/h);
  }
  void ModeButtons(string name,string[] labels,Action<WidgetOptions,int> change){
   var group=Get<UniformGrid>(name);group.Children.Clear();
   for(int i=0;i<labels.Length;i++){
    int index=i;
    var b=Command(name+i,labels[i],labels[i],()=>Modify(n=>{change(n,index);if(part!=0)FreeSlot(n,part);}));
    b.Padding=new Thickness(1);b.Margin=new Thickness(2);b.Height=34;b.FontSize=13;group.Children.Add(b);
   }
  }
  static void Mark(Panel group,int index){
   for(int i=0;i<group.Children.Count;i++)Highlight((Button)group.Children[i],i==index);
  }
  void Controls(){
   if(!editing||selected==null||showStyles)return;
   var t=selected;var o=t.Options;
   if(!inspectingOff&&!o.Enabled(part)&&o.Any)part=o.First;
   bool inspectOff=!o.Enabled(part);
   syncing=true;
   try{
    Txt("ScreenDimensions").Text=t.Monitor.ToString();
    var tabs=Get<StackPanel>("ScreenTabs");Mark(tabs,tiles.IndexOf(t));
    ((Button)tabs.Children[tiles.IndexOf(t)]).BringIntoView();
    Txt("StyleName").Text=WidgetOptions.Name(o.Style);
    AutomationProperties.SetName(Btn("StylesButton"),Txt("StyleLabel").Text+" "+Txt("StyleName").Text);
    for(int i=0;i<WidgetOptions.Parts;i++){
     bool on=o.Enabled(i);
     enabledParts[i].IsChecked=on;
     Highlight(parts[i],i==part&&(on||o.Any||inspectingOff));
     var help=L.T("Настроить","Edit");
     parts[i].Content=on?PartName(i)+(i==0&&o.Depth&&t.Faces[0].Hidden?L.T(" · скрыты"," · hidden"):""):PartName(i)+L.T(" · выкл."," · off");
     parts[i].ToolTip=help+" "+PartName(i).ToLowerInvariant();
     AutomationProperties.SetName(parts[i],(string)parts[i].ToolTip);
    }
    Get<StackPanel>("PartControls").Visibility=VisibleIf(o.Any||inspectingOff);
    Get<StackPanel>("SharedControls").Visibility=VisibleIf(o.Any);
    Get<WrapPanel>("EditActions").Visibility=VisibleIf(o.Any);
    Btn("ZoomPart").IsEnabled=!inspectOff&&!t.Faces[part].Hidden;
    Btn("UndoPlace").IsEnabled=t.Undo!=null;
    Btn("Arrange").IsEnabled=Enumerable.Range(0,4).Count(i=>o.Enabled(i))>1;
    Txt("EnableHelp").Text=L.T("Включите виджет переключателем справа.","Use the switch to enable the widget.");
    Txt("EnableHelp").Visibility=VisibleIf(inspectOff);
    Txt("FormatTitle").Text=part==2?L.T("Восход и закат","Sunrise and sunset"):part==3?L.T("Время намазов","Prayer times"):part==1?L.T("Вид календаря","Calendar view"):o.Analog?L.T("Стрелочные часы","Analog clock"):L.T("Формат времени","Time format");
    Get<UniformGrid>("TimeModes").Visibility=VisibleIf(part==0&&!o.Analog);
    Get<UniformGrid>("DateModes").Visibility=VisibleIf(part==1);
    Mark(Get<UniformGrid>("TimeModes"),o.Twelve?1:0);Mark(Get<UniformGrid>("DateModes"),o.Format);
    Get<UniformGrid>("SunModes").Visibility=VisibleIf(part==2);
    Get<UniformGrid>("PrayerModes").Visibility=VisibleIf(part==3);
    Mark(Get<UniformGrid>("SunModes"),o.SunMode);Mark(Get<UniformGrid>("PrayerModes"),o.PrayerMode);
    Get<StackPanel>("PlaceBar").Visibility=VisibleIf(part>=2);
    if(part>=2){
     var town=DayTimes.Get(part==3?o.City:o.SunCity);
     Txt("PlaceCaption").Text=(part==3?L.T("Город для намазов","Prayer location"):L.T("Город для солнца","Sun location"))+" · "+town.Zone;
     Btn("PlacePicker").Content=new TextBlock{Text=town.Name+"   ▾",TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=218};
     AutomationProperties.SetName(Btn("PlacePicker"),town.Name+", "+town.Region+", "+town.Zone);
     Btn("PlacePicker").ToolTip=town.Region+" · "+town.Zone;
     Txt("PlaceDetail").Text=part==3?town.Source+"\n"+
      (!town.Covers(town.Local(DateTime.UtcNow))?L.T("Нет данных на сегодня.","No data for today."):
       town.MosqueTime?L.T("Фаджр — время в мечетях.","Fajr uses mosque times."):
       L.T("Сверяйте пропуски. «+» — после полуночи.","Check gaps. + means after midnight.")):
      o.SunMode==0&&!o.Clock?L.T("Включите часы для привязки.","Turn the clock on to attach."):
      L.T("Расчёт для центра города или района без учёта рельефа.","Estimate for the city or district center, ignoring terrain.");
    }
    Box("Depth").Visibility=VisibleIf(part==0);
    Box("Depth").Content=L.T("Часы за горизонтом","Behind the horizon");
    Box("Depth").IsChecked=o.Depth;
    Txt("DepthHelp").Visibility=VisibleIf(part==0&&o.Depth&&o.Clock);
    if(o.Depth&&o.Clock)DepthHint(t);
    Box("Seconds").Visibility=VisibleIf(part==0);Box("Seconds").IsChecked=o.Seconds;
    Box("Reveal").IsChecked=o.Animate;
    Txt("ScaleLabel").Text=part==0?L.T("Размер часов","Clock size"):part==1?L.T("Размер календаря","Calendar size"):L.T("Размер виджета","Widget size");
    var slider=Get<Slider>("WidgetSize");
    AutomationProperties.SetName(slider,Txt("ScaleLabel").Text);
    slider.Value=o.Scale[part];Txt("ScaleValue").Text=WidgetOptions.Sizes[o.Scale[part]]+" %";
    Mark(Get<StackPanel>("ColorChoices"),o.Color);
    Get<UniformGrid>("Placement").Visibility=VisibleIf(!inspectOff&&!(part==2&&o.Docked));
    Btn("ReplayWidget").Visibility=VisibleIf(o.Any);
    Btn("ReplayWidget").IsEnabled=WallpaperMotion.Allowed();
    UpdatePlacement();
    UpdateWidgetArt();
   }finally{syncing=false;}
  }
  void UpdatePlacement(){
   if(!editing||showStyles||selected==null)return;
   var o=selected.Options;
   int mark=-1;
   for(int i=0;i<9;i++)if((o.Position[part]-Anchor(o,i)).Length<.002)mark=i;
   Mark(Get<UniformGrid>("Placement"),mark);
   CheckOverlap(selected);
   Txt("DesktopHint").Text=appliedPhotos==null?L.T("Для вывода на рабочий стол запустите показ","Start the slideshow to show widgets on the desktop"):
    L.T("Только под значками рабочего стола","Behind desktop icons only");
  }
 }
}
