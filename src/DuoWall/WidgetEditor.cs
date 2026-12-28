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
  readonly TextBlock[] rowNames=new TextBlock[WidgetOptions.Parts],rowStyles=new TextBlock[WidgetOptions.Parts],chevrons=new TextBlock[WidgetOptions.Parts];
  readonly Button[] parts=new Button[WidgetOptions.Parts];
  readonly CheckBox[] enabledParts=new CheckBox[WidgetOptions.Parts];
  static WidgetLight SampleLight(BitmapSource source,bool depth=false){
   try{return source==null?null:new WidgetLight(source,depth);}catch(Exception){return null;}
  }
  static Visibility VisibleIf(bool show){return show?Visibility.Visible:Visibility.Collapsed;}
  bool arranging,themePreview,zooming,inspectingOff,partExpanded;
  void ShowArrangement(bool zoom,bool useTheme=false){
   if(selected==null||showStyles||!editing)return;
   var m=selected.Monitor;var o=selected.Options;
   var next=useTheme?ThemeLayouts.Preview(o,o.Styles[part],m.W,m.H,selected.Light,opt.Fit):
    zoom?o.Copy():o.Balanced(m.W,m.H,selected.Light,opt.Fit);
   if(next==null){Status(L.T("Уменьшите виджеты или отключите глубину и повторите.","Reduce sizes or disable depth, then try again."),true);return;}
   candidate=next;showStyles=true;zooming=zoom;arranging=!zoom;themePreview=useTheme;
   RefreshEditor();
   Txt("BrandTitle").Text=(useTheme?WidgetOptions.Name(o.Styles[part]):zoom?PartName(part):L.T("Расстановка","Arrangement"))+"  ·  "+Label(m);
   Btn("UseStyle").Content=zoom?L.T("Готово","Done"):L.T("Применить","Apply");
   Btn("BeforeStyle").Content=L.T("Сейчас","Current");
   Btn("AfterStyle").Content=L.T("Новый вид","Preview");
   Txt("StyleHint").Text=useTheme?L.T("У всех виджетов изменятся стиль, вид, размер и позиция. Можно отменить.","Changes style, format, size and position for all widgets. Undo available."):
    zoom?L.T("Увеличенный фрагмент. Размер на рабочем столе не изменится.","Detail only. Desktop size stays the same."):
    L.T("Изменятся позиции и, если нужно, размеры. Можно отменить.","Positions and sizes may change. You can undo this.");
   Compare(false);Btn("UseStyle").Focus();
  }
  void UndoPlacement(){
   var t=selected;
   if(t==null||t.Undo==null)return;
   var saved=t.Undo;
   if(Modify(o=>o.RestoreEdit(saved))){t.Undo=null;Controls();}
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
   if(hint.Tag==null||(bool)hint.Tag!=(mask!=0)){
    hint.Tag=mask!=0;
    hint.ToolTip=mask==0?L.T("Перетащите виджет. Esc отменяет перемещение.","Drag a widget. Esc cancels the move."):L.T("Попробуйте «Расставить».","Try Arrange.");
    hint.SetResourceReference(TextBlock.ForegroundProperty,mask==0?"Muted":"Warning");
   }
   hint.Text=mask!=0?L.T("Виджеты пересекаются","Widgets overlap"):
    drag!=null&&drag.Tile==t&&drag.Gaps!=null?drag.Gaps:
    part==2&&o.Docked?L.T("Солнце следует за часами","Sun follows the clock"):
    o.Enabled(part)?(opt.Guides==GuideMode.Off?L.T("Свободное перемещение","Free movement"):
     opt.Guides==GuideMode.Lines?L.T("Ctrl — привязка","Ctrl to snap"):L.T("Ctrl — без привязки","Ctrl to move freely")):
    L.T("Автосохранение","Auto-save");
  }
  bool fullPreview;
  static StackPanel IconLabel(string glyph,string title){
   var panel=new StackPanel{Orientation=Orientation.Horizontal};
   var icon=new TextBlock{Text=glyph,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=16,FontWeight=FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center};
   panel.Children.Add(icon);
   if(title.Length!=0)panel.Children.Add(new TextBlock{Text=title,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)});
   return panel;
  }
  static void EditorCommand(Button b,string icon,string label,string title){
   var existing=b.Content as StackPanel;
   if(existing==null||existing.Children.Count==0||!(existing.Children[0] is TextBlock)||((TextBlock)existing.Children[0]).Text!=icon||
      (existing.Children.Count>1?((TextBlock)existing.Children[1]).Text:"")!=label)
    b.Content=IconLabel(icon,label);
   b.ToolTip=title;
   AutomationProperties.SetName(b,title);
  }
  void EditorLayout(){
   if(!editing||showStyles||selected==null)return;
   double width=Get<Grid>("Root").ActualWidth;
   var inspector=Get<Border>("Inspector");
   inspector.Visibility=VisibleIf(!fullPreview);
   inspector.Width=width<920?332:340;
   inspector.Margin=new Thickness(0,0,width<920?14:24,0);
   double space=width-(fullPreview?0:inspector.Width+inspector.Margin.Right);
   bool compact=space<585;
   Txt("GuideTitle").Visibility=VisibleIf(space>=600);
   Get<Border>("GuideSymbol").Visibility=VisibleIf(space<600);
   var wall=Btn("EditorWall");wall.Width=compact?136:162;
   EditorCommand(wall,"\uE8B1",L.T("Сменить фон","Change photo"),L.T("Сменить фото на выбранном экране","Change the selected display only"));
   Box("EditorTransition").Width=compact?132:147;
   var undo=Btn("UndoPlace");undo.Width=compact?40:116;
   EditorCommand(undo,"\uE7A7",compact?"":L.T("Отменить","Undo"),L.T("Отменить последнее изменение на этом экране","Undo the last edit on this display"));
   var title=L.T("Расставить автоматически","Arrange automatically");
   var arrange=Btn("Arrange");arrange.Width=compact?141:238;
   EditorCommand(arrange,"\uE80A",compact?L.T("Расставить","Arrange"):title,title);
   EditorCommand(Btn("ExpandEditor"),fullPreview?"\uE73F":"\uE740","",fullPreview?L.T("Вернуть панель (Esc)","Restore panel (Esc)"):L.T("Расширить предпросмотр","Expand preview"));
  }
  string StyleTitle(){
   return part==0?L.T("Стили часов","Clock styles"):part==1?L.T("Стили календаря","Calendar styles"):
    part==2?L.T("Стили солнца","Sun styles"):L.T("Стили намазов","Prayer styles");
  }
  void TogglePanel(FrameworkElement panel,FrameworkElement other){
   other.Visibility=Visibility.Collapsed;
   panel.Visibility=VisibleIf(panel.Visibility!=Visibility.Visible);
   if(panel.Visibility==Visibility.Visible){panel.UpdateLayout();panel.BringIntoView();}
  }
  sealed class WidgetDrag {
   internal Tile Tile;
   internal int Index;
   internal Vector Offset;
   internal Point Raw;
   internal bool Moved;
   internal string Gaps;
   internal int First=-1,Second=-1;
   internal readonly Rect[] Boxes=new Rect[WidgetOptions.Parts];
   internal readonly GuideLayer Layer=new GuideLayer();
   internal Guide HeldX,HeldY;
  }
  WidgetDrag drag;
  void SetupDrag(){
   window.Deactivated+=(s,e)=>CancelDrag();
   window.PreviewKeyDown+=(s,e)=>{
    if(drag==null)return;
    if(e.Key==Key.LeftCtrl||e.Key==Key.RightCtrl){if(!e.IsRepeat&&drag.Moved)MoveDrag(true);return;}
    if(e.Key!=Key.Escape)e.Handled=true;
   };
   window.PreviewKeyUp+=(s,e)=>{
    if(drag!=null&&drag.Moved&&(e.Key==Key.LeftCtrl||e.Key==Key.RightCtrl))
     MoveDrag((Keyboard.Modifiers&ModifierKeys.Control)!=0);
   };
  }
  void SetupGuideModes(){
   var group=Get<Grid>("GuideModes");group.Children.Clear();
   Txt("GuideTitle").Text=L.T("Выравнивание","Alignment");
   var symbol=Get<Border>("GuideSymbol");
   symbol.ToolTip=L.T("Выравнивание виджетов при перетаскивании","Widget alignment while dragging");
   AutomationProperties.SetName(symbol,(string)symbol.ToolTip);
   AutomationProperties.SetName(group,L.T("Выравнивание при перетаскивании","Alignment while dragging"));
   string[] labels={L.T("Выкл.","Off"),L.T("Линии","Guides"),L.T("Привязка","Snap")};
   string[] tips={
    L.T("Свободное перемещение без линий и привязки","Move freely without guides or snapping"),
    L.T("Линии по краям и центрам. Пунктир — рядом, сплошная линия — совпадение. Золотые метки показывают интервалы. Удерживайте Ctrl для привязки.","Align edges and centers. Dashed lines mean nearby, solid lines mean aligned. Gold marks show gaps. Hold Ctrl to snap."),
    L.T("Мягкая привязка к линиям и равным интервалам. Удерживайте Ctrl для свободного движения.","Snap gently to guides and equal gaps. Hold Ctrl to move freely.")};
   for(int i=0;i<labels.Length;i++){
    int index=i;
    var b=Command("GuideMode"+i,labels[i],labels[i],()=>{
     if(opt.Guides==(GuideMode)index)return;
     var old=opt.Guides;
     opt.Guides=(GuideMode)index;
     try{opt.Save(config);}catch{opt.Guides=old;throw;}
     MarkGuideMode(group);CheckOverlap(selected);
    });
    b.SetResourceReference(Button.StyleProperty,"Quiet");
    b.Padding=new Thickness(1);b.Margin=new Thickness(1);b.Height=32;b.FontSize=13;
    b.ToolTip=tips[i];AutomationProperties.SetHelpText(b,tips[i]);
    Grid.SetColumn(b,i);group.Children.Add(b);
   }
   MarkGuideMode(group);
  }
  void MarkGuideMode(Grid group){
   Mark(group,(int)opt.Guides);
   for(int i=0;i<group.Children.Count;i++)
    AutomationProperties.SetItemStatus(group.Children[i],i==(int)opt.Guides?L.T("Выбрано","Selected"):"");
  }
  void BeginDrag(Tile t,int index,Vector offset){
   drag=new WidgetDrag{Tile=t,Index=index,Offset=offset};
   t.Options=t.Options.Copy();
   ((WidgetHandle)t.Handles[index]).Dragging=true;
   if(opt.Guides!=GuideMode.Off){
    Panel.SetZIndex(drag.Layer,5);
    t.Frame.Children.Add(drag.Layer);
   }
  }
  void FinishDrag(bool commit){
   var d=drag;if(d==null)return;
   drag=null;
   var t=d.Tile;
   var box=t.Handles[d.Index];
   ((WidgetHandle)box).Dragging=false;
   Point position=t.Options.Position[d.Index];
   t.Frame.Children.Remove(d.Layer);
   if(box.IsMouseCaptured)box.ReleaseMouseCapture();
   t.Options=widgets.Get(t.Monitor);
   if(commit&&d.Moved&&editing&&!showStyles&&selected==t&&tiles.Contains(t)&&position!=t.Options.Position[d.Index]){
    Modify(o=>o.Position[d.Index]=position);
   }else PositionWidgets(t);
  }
  void CancelDrag(){FinishDrag(false);}
  static Rect PreviewBox(Tile t,int i){
   var b=t.Handles[i];
   return new Rect(Canvas.GetLeft(b),Canvas.GetTop(b),b.Width,b.Height);
  }
  // The Sun may be above the clock near the bottom edge. Use the actual union in either case.
  static Rect GroupBox(Tile t,int i){
   var r=PreviewBox(t,i);
   if(i==0&&t.Options.Docked)r.Union(PreviewBox(t,2));
   return r;
  }
  int GuideBoxes(WidgetDrag d){
   var t=d.Tile;
   var m=t.Monitor;var o=t.Options;
   var r=o.Bounds(d.Index,m.W,m.H,t.Light,opt.Fit);
   if(d.Index==0&&o.Docked)r.Union(o.Bounds(2,m.W,m.H,t.Light,opt.Fit));
   r.Scale(t.Frame.Width/m.W,t.Frame.Height/m.H);
   d.Boxes[0]=r;
   int n=1;
   for(int i=0;i<WidgetOptions.Parts;i++){
    if(i==d.Index||!t.Options.Enabled(i)||i==2&&t.Options.Docked||i==0&&t.Faces[0].Hidden)continue;
    d.Boxes[n++]=GroupBox(t,i);
   }
   return n;
  }
  void MoveDrag(bool ctrl){
   var d=drag;var t=d.Tile;var o=t.Options;int i=d.Index;
   double w=t.Frame.Width,h=t.Frame.Height;
   if(!(w>0&&h>0)||selected!=t||!editing||showStyles){CancelDrag();return;}
   var size=PreviewBox(t,i).Size;
   var raw=WidgetOptions.Center(d.Raw.X,d.Raw.Y,w,h,size);
   o.Position[i]=raw;
   if(opt.Guides==GuideMode.Off){PositionWidgets(t);return;}
   int count=GuideBoxes(d);
   bool snap=WidgetGuides.Magnetic(opt.Guides,ctrl);
   if(!snap)d.HeldX=d.HeldY=new Guide();
   var x=WidgetGuides.Find(d.Boxes,count,false,w,h,d.HeldX,t.Monitor.W/w);
   var y=WidgetGuides.Find(d.Boxes,count,true,h,w,d.HeldY,t.Monitor.H/h);
   if(snap){
    // Leave vertical positioning to the skyline when depth is enabled.
    double dx=x.Delta,dy=i==0&&o.Depth?0:y.Delta;
    d.HeldX=x;d.HeldY=y;
    if(Math.Abs(dx)>.001||Math.Abs(dy)>.001){
     var proposed=WidgetOptions.Center(raw.X*w+dx,raw.Y*h+dy,w,h,size);
     var m=t.Monitor;int affected=1<<i;
     if(i==0&&o.Docked)affected|=4;
     int before=o.Conflicts(m.W,m.H,t.Light,opt.Fit);
     bool dock=i==0&&o.Docked;
     bool above=dock&&o.Bounds(2,m.W,m.H,t.Light,opt.Fit).Top<raw.Y*m.H;
     o.Position[i]=proposed;
     int after=o.Conflicts(m.W,m.H,t.Light,opt.Fit);
     bool flipped=dock&&above!=(o.Bounds(2,m.W,m.H,t.Light,opt.Fit).Top<proposed.Y*m.H);
     if(flipped||((after&affected)!=0&&((before&affected)==0||(after&~before)!=0))){
      o.Position[i]=raw;d.HeldX=d.HeldY=new Guide();
     }else{
      count=GuideBoxes(d);
      x=WidgetGuides.Find(d.Boxes,count,false,w,h,new Guide(),t.Monitor.W/w);
      y=WidgetGuides.Find(d.Boxes,count,true,h,w,new Guide(),t.Monitor.H/h);
     }
    }
   }
   var g=x.Spacing?x:y;
   if(g.Spacing&&!g.Labels){
    int first=g.First,second=g.Second;
    if(first!=d.First||second!=d.Second){
     d.First=first;d.Second=second;
     d.Gaps=L.T("Интервалы ","Gaps ")+first+" · "+second+L.T(" пкс"," px");
    }
   }else{d.Gaps=null;d.First=-1;}
   PositionWidgets(t);
   if(i==0&&t.Faces[0].Hidden){
    x=y=d.HeldX=d.HeldY=new Guide();d.Gaps=null;CheckOverlap(t);
   }
   d.Layer.Boxes=d.Boxes;d.Layer.Count=count;
   d.Layer.X=x;d.Layer.Y=y;d.Layer.InvalidateVisual();
  }
  void SetupWidgets(){
   SetupDrag();
   Get<Grid>("Root").SizeChanged+=(s,e)=>{if(e.WidthChanged)EditorLayout();};
   Click("ExpandEditor",()=>{fullPreview=!fullPreview;EditorLayout();});
   Click("PositionButton",()=>TogglePanel(Get<DockPanel>("PositionPanel"),Get<StackPanel>("ColorPanel")));
   Click("ColorButton",()=>TogglePanel(Get<StackPanel>("ColorPanel"),Get<DockPanel>("PositionPanel")));
   Click("UndoPlace",UndoPlacement);
   Click("EditorWall",()=>{if(editing&&!showStyles&&selected!=null)Single(selected.Monitor);});
   Click("Arrange",()=>ShowArrangement(false));
   Click("ThemeLayout",()=>ShowArrangement(false,true));
   Click("ZoomPart",()=>ShowArrangement(true));
   Click("ResetSize",()=>Modify(o=>o.Scale[part]=WidgetOptions.Normal));
   Click("ResetOpacity",()=>Modify(o=>o.Opacity[part]=100));
   Click("SameStyle",()=>Modify(o=>o.Style=o.Styles[part]));
   Click("PrevSkin",()=>ShiftStyle(-1));
   Click("NextSkin",()=>ShiftStyle(1));
   Click("StylesButton",()=>Styles(true));
   widgets=new WidgetStore(profile);
   widgetTimer.Tick+=(s,e)=>TickWidgets();
   Click("WidgetBack",BackFromWidgets);
   Click("GalleryClose",BackFromWidgets);
   Get<ScrollViewer>("StyleList").SizeChanged+=(s,e)=>{
    if(showStyles&&candidate==null)GalleryColumns();
   };
   Click("WidgetsButton",()=>EditWidgets(!editing));
   Click("UseStyle",AcceptStyle);
   Click("BeforeStyle",()=>Compare(true));
   Click("AfterStyle",()=>Compare(false));

   Click("DemoButton",PlayDemo);
   SetupTownSearch();Click("PlacePicker",ChooseTown);
   Box("Depth").Click+=(s,e)=>Modify(o=>o.Depth=Box("Depth").IsChecked==true);
   Box("WidgetPlate").Click+=(s,e)=>Modify(o=>o.Plates[part]=Box("WidgetPlate").IsChecked==true);
   Box("Seconds").Click+=(s,e)=>Modify(o=>o.Seconds=Box("Seconds").IsChecked==true);

   var slider=Get<Slider>("WidgetSize");
   slider.Maximum=WidgetOptions.Sizes.Length-1;
   slider.ValueChanged+=(s,e)=>{
    if(syncing||selected==null||!editing)return;
    var draft=selected.Options.Copy();draft.Scale[part]=(int)slider.Value;
    Txt("ScaleValue").Text=WidgetOptions.Sizes[draft.Scale[part]]+" %";
    selected.Options=draft;PositionWidgets(selected);
    if(!slider.IsMouseCaptureWithin)CommitSize();
   };
   slider.LostMouseCapture+=(s,e)=>CommitSize();

   var opacity=Get<Slider>("WidgetOpacity");
   opacity.ValueChanged+=(s,e)=>{
    if(syncing||selected==null||!editing)return;
    int percent=(int)Math.Round(opacity.Value);
    Txt("OpacityValue").Text=percent+" %";
    // During a drag update only the visual. Keep hit targets, layout and the profile intact.
    selected.Faces[part].Opacity=percent/100.0;
    if(!opacity.IsMouseCaptureWithin)CommitOpacity();
   };
   opacity.LostMouseCapture+=(s,e)=>CommitOpacity();
   RefreshEditor();
  }
  void CommitOpacity(){
   if(syncing||!editing||selected==null||!tiles.Contains(selected))return;
   int percent=(int)Math.Round(Get<Slider>("WidgetOpacity").Value);
   if(widgets.Get(selected.Monitor).Opacity[part]!=percent)Modify(o=>o.Opacity[part]=percent);
  }
  void CommitSize(){
   if(syncing||!editing||selected==null||!tiles.Contains(selected))return;
   int size=(int)Get<Slider>("WidgetSize").Value;
   if(widgets.Get(selected.Monitor).Scale[part]!=size)Modify(o=>o.Scale[part]=size);
  }
  void ShiftStyle(int delta){
   Modify(o=>o.Styles[part]=(o.Styles[part]-1+WidgetOptions.StyleCount+delta)%WidgetOptions.StyleCount+1);
  }
  void BackFromWidgets(){
   if(drag!=null){CancelDrag();return;}
   if(townTile!=null){CloseTown();return;}
   if(arranging||zooming){Styles(false);return;}
   if(candidate!=null){Styles(true);return;}
   if(showStyles){ReturnFromStyles();return;}
   if(fullPreview){fullPreview=false;EditorLayout();return;}
   EditWidgets(false);
  }
  void EditWidgets(bool open){
   if(open&&(tiles.Count==0||NeedsSetup||SettingsOpen))return;
   fullPreview=partExpanded=inspectingOff=false;CloseDetails();editing=open;Styles(false);
   Btn("WidgetsButton").Focus();
  }
  void RefreshEditor(){
   CancelDrag();
   CloseTown();
   if(!tiles.Contains(selected)){
    var id=selected==null?null:selected.Monitor.Id;
    selected=tiles.FirstOrDefault(t=>t.Monitor.Id==id)??tiles.FirstOrDefault();
    showStyles=zooming=arranging=themePreview=false;candidate=null;
   }
   if(selected==null){editing=fullPreview=showStyles=false;candidate=null;}
   bool gallery=showStyles&&candidate==null;
   var on=VisibleIf(editing&&candidate==null);
   Get<Grid>("Gallery").Visibility=VisibleIf(gallery);
   Get<Grid>("Viewer").IsEnabled=!gallery;
   Get<Grid>("PageHeader").IsEnabled=!gallery;
   var off=VisibleIf(!editing);
   Btn("WidgetBack").Visibility=VisibleIf(candidate!=null);
   Btn("WidgetBack").ToolTip=L.T("Назад (Esc)","Back (Esc)");
   AutomationProperties.SetName(Btn("WidgetBack"),L.T("Назад","Back"));
   Get<Image>("Brand").Visibility=VisibleIf(candidate==null);
   Get<Border>("EditorHeader").Visibility=on;
   Get<Grid>("ScreenSelector").Visibility=on;
   Txt("WidgetCount").Visibility=on;
   Get<Grid>("Viewer").Margin=new Thickness(0,on==Visibility.Visible?20:0,0,0);
   Get<Canvas>("Map").Margin=new Thickness(editing?0:12);
   Get<Border>("PreviewMat").SetResourceReference(Border.BackgroundProperty,editing?"Base":"Surface");
   Get<DockPanel>("PlayStatus").Visibility=off;
   Txt("BrandTitle").Text=SettingsOpen?L.T("Настройки","Settings"):!editing?"DuoWall":candidate!=null?
    WidgetOptions.Name(candidate.Styles[part])+"  ·  "+Label(selected.Monitor):L.T("Виджеты","Widgets");
   Btn("WidgetsButton").Visibility=VisibleIf(candidate==null&&!SettingsOpen);
   var finish=Btn("WidgetsButton");
   finish.SetResourceReference(Button.StyleProperty,editing?(object)"EditorAction":typeof(Button));
   finish.Width=editing?40:double.NaN;
   if(editing)EditorCommand(finish,"\uE711","",L.T("Закрыть редактор (Esc)","Close editor (Esc)"));
   else{
    finish.Content=L.T("Виджеты","Widgets");
    finish.ToolTip=null;AutomationProperties.SetName(finish,(string)finish.Content);
   }
   Btn("BeforeStyle").Visibility=Btn("AfterStyle").Visibility=VisibleIf(!zooming);
   Btn("UseStyle").Visibility=VisibleIf(candidate!=null);
   Get<ScrollViewer>("ToolStrip").Visibility=off;
   Get<Border>("PlayerBar").Visibility=off;
   Get<DockPanel>("ScreenBar").Visibility=on;
   Get<Border>("Inspector").Visibility=fullPreview?Visibility.Collapsed:on;
   Get<Grid>("EditorTools").Visibility=on;

   Get<Grid>("StyleCompare").Visibility=VisibleIf(candidate!=null);
   Get<UniformGrid>("StyleCards").Children.Clear();
   Get<Viewbox>("StylePreview").Child=null;
   EditorLayout();
   foreach(var t in tiles){
    t.Overlay.IsHitTestVisible=editing&&!showStyles;
    t.Frame.AllowDrop=!editing;
    ToolTipService.SetIsEnabled(t.Frame,!editing);
   }
   ArrangeTiles();
   if(!editing||showStyles)return;
   BuildInspector();
   Choose(selected,part,inspectingOff,partExpanded);
  }
  void CloseDetails(){
   Get<DockPanel>("PositionPanel").Visibility=Visibility.Collapsed;
   Get<StackPanel>("ColorPanel").Visibility=Visibility.Collapsed;
  }
  void Choose(Tile t,int index,bool inspect=false,bool expand=true){
   inspectingOff=inspect;
   partExpanded=expand;
   bool change=selected!=t;
   if(!expand||change||part!=index)CloseDetails();
   selected=t;part=index;
   if(change)ArrangeTiles();
   if(!inspect&&!t.Options.Enabled(part)){
    if(t.Options.Any)part=t.Options.First;
   }
   PositionWidgets(t);Controls();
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
      PlaceWidgets(tile.Monitor);
     }
     TickWidgets();
     Status(L.T("Настройки восстановлены. Проверьте их и повторите изменение.","Settings restored. Check them and retry the change."));
     if(showStyles)Styles(false);else Controls();
     return false;
    }
    var before=widgets.Get(t.Monitor);
    var next=before.Copy();
    change(next);
    if(before.Encode()==next.Encode()){t.Options=before;PositionWidgets(t);Controls();return true;}
    widgets.Save(t.Monitor,next);
    t.Undo=before.Copy();
    t.Options=next;
   }catch(Exception){
    t.Options=widgets.Get(t.Monitor);PositionWidgets(t);
    Status(widgets.Damaged?WidgetReadError:WidgetSaveError,true);
    Controls();return false;
   }
   PositionWidgets(t);
   if(displayed!=null&&appliedPhotos!=null&&displayed.At(t.Monitor)==appliedPhotos.At(t.Monitor))
    shellLights[t.Monitor.Id]=t.Light;
   PlaceWidgets(t.Monitor);
   TickWidgets();DefaultStatus();
   Controls();return true;
  }
  void BindWidgets(Tile t){
   t.Options=widgets.Get(t.Monitor);
   t.Frame.Children.Add(t.Overlay);t.Frame.Children.Add(t.Outline);
   t.Overlay.MouseLeftButtonDown+=(s,e)=>{if(editing)Choose(t,part,inspectingOff,partExpanded);};
   for(int i=0;i<WidgetOptions.Parts;i++){
    int index=i;
    var face=t.Faces[i]=new WidgetFace();
    var box=t.Handles[i]=new WidgetHandle{Child=face,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),
     Background=Brushes.Transparent,Cursor=Cursors.SizeAll};
    t.Overlay.Children.Add(box);
    box.MouseLeftButtonDown+=(s,e)=>{
     if(!editing||showStyles||drag!=null)return;
     e.Handled=true;Choose(t,index);
     if(index==2&&t.Options.Docked)return;
     Vector offset=e.GetPosition(t.Overlay)-new Point(Canvas.GetLeft(box)+box.Width/2,Canvas.GetTop(box)+box.Height/2);
     if(box.CaptureMouse())BeginDrag(t,index,offset);
    };
    box.MouseMove+=(s,e)=>{
     if(drag==null||drag.Tile!=t||drag.Index!=index||!box.IsMouseCaptured)return;
     if(e.LeftButton!=MouseButtonState.Pressed){CancelDrag();return;}
     drag.Raw=e.GetPosition(t.Overlay)-drag.Offset;drag.Moved=true;
     MoveDrag((Keyboard.Modifiers&ModifierKeys.Control)!=0);
    };
    box.MouseLeftButtonUp+=(s,e)=>{
     if(drag==null||drag.Tile!=t||drag.Index!=index||!box.IsMouseCaptured)return;
     e.Handled=true;FinishDrag(true);
    };
    box.LostMouseCapture+=(s,e)=>{if(drag!=null&&drag.Tile==t&&drag.Index==index)CancelDrag();};
   }
  }
  void PositionWidgets(Tile t){
   double w=t.Frame.Width,h=t.Frame.Height;
   if(!(w>0&&h>0&&t.Monitor.W>0&&t.Monitor.H>0))return;
   // Resolve docking and the skyline at monitor resolution before scaling for WPF.
   double sx=w/t.Monitor.W,sy=h/t.Monitor.H;
   var o=t.Options;
   bool current=editing&&!showStyles&&selected==t;
   t.Outline.BorderBrush=null;
   if(o.Any&&(t.Light==null||o.Depth&&o.Clock&&!t.Light.Checked)&&t.Image.Source!=null)t.Light=SampleLight(t.Image.Source as BitmapSource,o.Depth&&o.Clock);
   for(int i=0;i<WidgetOptions.Parts;i++){
    var box=t.Handles[i];
    bool enabled=o.Enabled(i);
    box.Visibility=enabled?Visibility.Visible:Visibility.Collapsed;
    if(!enabled)continue;
    bool active=current&&i==part;
    box.BorderBrush=active?Brushes.Aquamarine:null;
    Panel.SetZIndex(box,active?1:0);
    var r=o.Bounds(i,t.Monitor.W,t.Monitor.H,t.Light,opt.Fit);
    box.Width=r.Width*sx;box.Height=r.Height*sy;Canvas.SetLeft(box,r.Left*sx);Canvas.SetTop(box,r.Top*sy);
    if(current){
     int style=o.Styles[i];
     bool card=o.Plates[i]&&!(i==0&&(o.Analog&&style==1||!o.Analog&&style==3));
     double radius=card?ThemeLayouts.PanelRadius(style)*box.Width/224+1:5;
     box.CornerRadius=new CornerRadius(Math.Min(radius,Math.Min(box.Width,box.Height)/2));
    }
    t.Faces[i].Configure(o,i,t.Light,r,t.Monitor.W,t.Monitor.H,opt.Fit,matte);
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
     rowNames[0].Text=PartName(0)+(hidden?L.T(" · скрыты"," · hidden"):"");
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
   if(!partExpanded)part=index;
   inspectingOff=true;
   Modify(o=>{if(index==0)o.Clock=on;
    else if(index==1)o.Calendar=on;
    else if(index==2)o.Sun=on;
    else{
     if(on&&!o.Prayers&&o.Position[3]==new Point(.78,.74)&&selected.Monitor.Tall)o.Position[3]=new Point(.5,.84);
     o.Prayers=on;
    }
    // A clock can be deliberately placed behind or over another widget.
    // Preserve its saved centre and let CheckOverlap offer an explicit arrangement.
    if(on&&index!=0)FreeSlot(o,index);
   });
  }
  void BuildInspector(){
   Txt("DragHint").Tag=null;
   SetupGuideModes();
   var tabs=Get<StackPanel>("ScreenTabs");tabs.Children.Clear();
   foreach(var tile in tiles){
    var m=tile.Monitor;
    var content=new StackPanel{Orientation=Orientation.Horizontal};
    var shape=new System.Windows.Shapes.Path{
     Data=Geometry.Parse(m.Tall?"M2,1 H14 V17 H2 Z M7,15 H9":"M1,2 H17 V13 H1 Z M9,13 V16 M6,16 H12"),
     Width=19,Height=19,StrokeThickness=1.2,StrokeLineJoin=PenLineJoin.Round,
     VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,9,0)};
    shape.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new System.Windows.Data.Binding("(TextElement.Foreground)"){Source=content});
    content.Children.Add(shape);
    content.Children.Add(new TextBlock{Text=Label(m),VerticalAlignment=VerticalAlignment.Center});
    var b=Command("Screen"+tile.Number,Label(m)+" · "+m,content,()=>Choose(tile,part,inspect:partExpanded,expand:partExpanded));
    b.SetResourceReference(Button.StyleProperty,"Quiet");
    b.Height=36;b.Width=tiles.Count>2?104:130;b.Padding=new Thickness(0);tabs.Children.Add(b);
   }
   Get<ScrollViewer>("InspectorScroll").ScrollToHome();
   Btn("ColorButton").ToolTip=L.T("Цвет виджета","Widget color");
   Box("EditorTransition").Content=L.T("Переход","Transition");
   Box("EditorTransition").ToolTip=L.T("Эффекты DuoWall на всех экранах. Если слой занят значками, фон меняет Windows.","DuoWall effects on all screens. Windows handles the transition where icons share the layer.");
   Btn("ZoomPart").Content=L.T("Крупнее","Zoom in");
   Btn("ZoomPart").ToolTip=L.T("Увеличить виджет в предпросмотре","Zoom in on the widget preview");
   Btn("ResetSize").ToolTip=L.T("Вернуть 100 %","Reset to 100%");
   Btn("ResetOpacity").ToolTip=L.T("Вернуть непрозрачность 100 %","Reset opacity to 100%");
   Txt("OpacityLabel").Text=L.T("Непрозрачность","Opacity");
   var opacity=Get<Slider>("WidgetOpacity");
   AutomationProperties.SetName(opacity,Txt("OpacityLabel").Text);
   opacity.ToolTip=L.T("Меньше — прозрачнее. Меняет весь виджет вместе с фоном.","Lower values fade the whole widget, including its background.");
   ToolTipService.SetShowOnDisabled(Btn("SameStyle"),true);
   Btn("SameStyle").Content=L.T("Стиль для всех","Style all");
   Btn("SameStyle").ToolTip=L.T("Применить этот стиль ко всем четырём виджетам только на этом экране","Use this style for all four widgets on this display only");
   Btn("PrevSkin").ToolTip=L.T("Предыдущий стиль","Previous style");
   Btn("NextSkin").ToolTip=L.T("Следующий стиль","Next style");
   foreach(string key in new[]{"PrevSkin","NextSkin","ResetSize","ResetOpacity","SameStyle","ColorButton"})AutomationProperties.SetName(Btn(key),(string)Btn(key).ToolTip);
   Txt("StyleLabel").Text=L.T("Стиль","Style");
   Btn("StylesButton").ToolTip=L.T("Открыть все стили","Open all styles");
   Box("WidgetPlate").Content=L.T("Показывать фон","Show background");
   Box("Seconds").Content=L.T("Показывать секунды","Show seconds");
   Txt("ColorLabel").Text=L.T("Цвет виджета","Widget color");
   var rows=Get<StackPanel>("PartRows");rows.Children.Clear();
   string[] glyphs={"\uE823","\uE787","\uE706","\uE708"};
   for(int i=0;i<WidgetOptions.Parts;i++){
    int index=i;
    string name=PartName(i);
    var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
    var toggle=enabledParts[i]=new CheckBox{Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center};
    toggle.SetResourceReference(CheckBox.StyleProperty,"EditorSwitch");
    toggle.Click+=(s,e)=>TogglePart(index,toggle.IsChecked==true);
    AutomationProperties.SetName(toggle,name);
    DockPanel.SetDock(toggle,Dock.Right);row.Children.Add(toggle);
    var edit=parts[i]=Command("Part"+i,name,name,()=>{
     Choose(selected,index,inspect:true,expand:!partExpanded||part!=index);
    });
    edit.SetResourceReference(Button.StyleProperty,"Quiet");
    var content=new DockPanel{Width=211};
    var icon=Text(glyphs[i],19,"Ink");icon.FontFamily=new FontFamily("Segoe MDL2 Assets");icon.Margin=new Thickness(0,0,12,0);
    content.Children.Add(icon);
    var arrow=chevrons[i]=Text("",13,"Muted");arrow.FontFamily=icon.FontFamily;DockPanel.SetDock(arrow,Dock.Right);content.Children.Add(arrow);
    var labels=new StackPanel();labels.Children.Add(rowNames[i]=Text(name,16,"Ink",true));
    labels.Children.Add(rowStyles[i]=Text("",13,"Muted"));content.Children.Add(labels);
    edit.Content=content;edit.Height=58;edit.Padding=new Thickness(1);
    edit.PreviewKeyDown+=(s,e)=>{
     if(!partExpanded||index!=part||(index==2&&selected.Options.Docked)||!selected.Options.Enabled(index))return;
     int dx=e.Key==Key.Left?-1:e.Key==Key.Right?1:0;
     int dy=e.Key==Key.Up?-1:e.Key==Key.Down?1:0;
     if(dx==0&&dy==0)return;
     e.Handled=true;
     if(!e.IsRepeat)Modify(n=>{
      double w=selected.Frame.Width,h=selected.Frame.Height;
      if(!(w>0&&h>0))return;
      var r=n.Bounds(index,w,h);
      n.Position[index]=WidgetOptions.Center(r.Left+r.Width/2+dx*w*.01,r.Top+r.Height/2+dy*h*.01,w,h,r.Size);
     });
    };
    row.Children.Add(edit);
    var divider=new Border{Child=row,BorderThickness=new Thickness(0,i==0?0:1,0,0)};
    divider.SetResourceReference(Border.BorderBrushProperty,"Edge");rows.Children.Add(divider);
   }
   ModeButtons("ClockModes",new[]{L.T("Цифры","Digital"),L.T("Стрелки","Analog")},(o,i)=>o.Analog=i==1);
   ModeButtons("TimeModes",new[]{L.T("24 часа","24 hour"),L.T("12 часов","12 hour")},(o,i)=>o.Twelve=i==1);
   Txt("DigitTitle").Text=L.T("Смена цифр","Digit animation");
   ModeButtons("DigitModes",new[]{L.T("Выкл.","Off"),L.T("Подъём","Lift"),L.T("Прокрутка","Roll"),L.T("Затухание","Fade")},(o,i)=>o.DigitEffect=i);
   AutomationProperties.SetName(Get<Grid>("DigitModes"),Txt("DigitTitle").Text);
   ModeButtons("DateModes",new[]{L.T("Дата","Date"),L.T("Неделя","Week"),L.T("Месяц","Month")},(o,i)=>o.Format=i);
   ModeButtons("SunModes",new[]{L.T("Под часами","Below clock"),L.T("Шкала","Line"),L.T("Дуга","Arc")},(o,i)=>o.SunMode=i);
   ModeButtons("PrayerModes",new[]{L.T("Ближайший","Next"),L.T("Строка","Row"),L.T("Список","List")},(o,i)=>o.PrayerMode=i);
   var colors=Get<StackPanel>("ColorChoices");colors.Children.Clear();
   string[] names=L.T("Авто Белый Тёмный Мята Золото Розовый","Auto White Dark Mint Gold Rose").Split(' ');
   for(int i=0;i<names.Length;i++){
    int index=i;
    var dot=new System.Windows.Shapes.Ellipse{Width=21,Height=21,Fill=new SolidColorBrush(WidgetFace.Colors[i]),StrokeThickness=1};
    dot.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"Rule");
    var b=Command("Color"+i,names[i],i==0?(object)names[i]:dot,()=>Modify(n=>n.Colors[part]=index));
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
   var group=Get<Panel>(name);group.Children.Clear();
   for(int i=0;i<labels.Length;i++){
    int index=i;
    var b=Command(name+i,labels[i],labels[i],()=>{
     if(Modify(n=>{change(n,index);if(part!=0)FreeSlot(n,part);})&&name=="DigitModes")
      selected.Faces[0].PreviewDigits();
    });
    b.SetResourceReference(Button.StyleProperty,"Quiet");b.Padding=new Thickness(1);b.Margin=new Thickness(1);b.Height=34;b.FontSize=13;
    if(group is Grid)Grid.SetColumn(b,i);
    group.Children.Add(b);
   }
  }
  static void Mark(Panel group,int index){
   for(int i=0;i<group.Children.Count;i++){
    var b=(Button)group.Children[i];
    if(group.Name=="Placement"||group.Name=="ColorChoices"){Highlight(b,i==index);continue;}
    b.SetResourceReference(Button.ForegroundProperty,i==index?"Accent":"Muted");
    b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;
    if(i==index){
     b.SetResourceReference(Button.BackgroundProperty,"Paper");
     b.SetResourceReference(Button.BorderBrushProperty,"Edge");
    }
   }
  }
  void UpdateEditorWall(){
   if(!editing||selected==null)return;
   var slot=lib==null||layoutMismatch?null:lib.Find(selected.Monitor);
   Btn("EditorWall").IsEnabled=!PlaybackBlocked&&slot!=null&&lib.Complete&&slot.CanChange;
  }
  void Controls(){
   if(!editing||selected==null||showStyles)return;
   var t=selected;var o=t.Options;
   if(!inspectingOff&&!o.Enabled(part)&&o.Any)part=o.First;
   bool inspectOff=!o.Enabled(part);
   syncing=true;
   try{
    UpdateEditorWall();
    int count=Enumerable.Range(0,WidgetOptions.Parts).Count(o.Enabled);
    Txt("WidgetCount").Text=L.T("Включено "+count+" из 4",count+" of 4 enabled");
    Txt("DesktopHint").Visibility=VisibleIf(count==0);
    Txt("ScreenDimensions").Text=Label(t.Monitor)+" · "+t.Monitor;
    var tabs=Get<StackPanel>("ScreenTabs");Mark(tabs,tiles.IndexOf(t));
    ((Button)tabs.Children[tiles.IndexOf(t)]).BringIntoView();
    var rows=Get<StackPanel>("PartRows");var controls=Get<StackPanel>("PartControls");
    bool movePanel=rows.Children.IndexOf(controls)!=part+1;
    bool reveal=partExpanded&&(movePanel||controls.Visibility!=Visibility.Visible);
    if(movePanel){CloseDetails();rows.Children.Remove(controls);rows.Children.Insert(part+1,controls);}
    controls.Visibility=VisibleIf(partExpanded);
    int style=o.Styles[part];
    Txt("StyleName").Text=WidgetOptions.Name(style);
    Btn("SameStyle").IsEnabled=o.Styles.Any(id=>id!=style);
    AutomationProperties.SetName(Btn("StylesButton"),StyleTitle()+" · "+Txt("StyleName").Text+" · "+Btn("StylesButton").ToolTip);
    for(int i=0;i<WidgetOptions.Parts;i++){
     bool on=o.Enabled(i);
     enabledParts[i].IsChecked=on;
     bool open=partExpanded&&i==part;
     rowNames[i].SetResourceReference(TextBlock.ForegroundProperty,open?"Accent":"Ink");
     parts[i].Height=open?(part==1?48:40):(!partExpanded||part==1?60:46);
     var help=open?L.T("Свернуть","Collapse"):L.T("Настроить","Edit");
     rowNames[i].Text=PartName(i)+(i==0&&on&&o.Depth&&t.Faces[0].Hidden?L.T(" · скрыты"," · hidden"):"");
     chevrons[i].Text=open?"\uE70D":"\uE76C";
     rowStyles[i].Text=o.Styles[i].ToString("00")+"  "+WidgetOptions.Name(o.Styles[i]);
     rowStyles[i].Visibility=VisibleIf(!open);
     parts[i].ToolTip=help+" "+PartName(i).ToLowerInvariant();
     AutomationProperties.SetName(parts[i],(string)parts[i].ToolTip);
    }

    Get<UniformGrid>("ClockModes").Visibility=VisibleIf(part==0);
    Mark(Get<UniformGrid>("ClockModes"),o.Analog?1:0);
    Btn("ZoomPart").IsEnabled=!inspectOff&&!t.Faces[part].Hidden;
    Btn("UndoPlace").IsEnabled=t.Undo!=null;
    Btn("Arrange").IsEnabled=count>1;
    var layoutButton=Btn("ThemeLayout");
    layoutButton.Visibility=VisibleIf(partExpanded);
    layoutButton.IsEnabled=o.Any;
    EditorCommand(layoutButton,"\uE8A9",L.T("Макет темы","Theme layout"),
     L.T("Посмотреть макет «"+WidgetOptions.Name(style)+"» для всех виджетов экрана","Preview "+WidgetOptions.Name(style)+" for all widgets on this display"));
    Txt("EnableHelp").Text=L.T("Включите виджет переключателем справа.","Use the switch to enable the widget.");
    Txt("EnableHelp").Visibility=VisibleIf(inspectOff);
    string description=part==2?L.T("Восход и закат","Sunrise and sunset"):part==3?L.T("Время намазов","Prayer times"):part==1?L.T("Вид календаря","Calendar view"):o.Analog?L.T("Стрелочные часы","Analog clock"):L.T("Формат времени","Time format");
    AutomationProperties.SetName(controls,description);
    Get<UniformGrid>("TimeModes").Visibility=VisibleIf(part==0&&!o.Analog);
    Get<StackPanel>("DigitPanel").Visibility=VisibleIf(part==0&&!o.Analog);
    Mark(Get<Grid>("DigitModes"),o.DigitEffect);
    Get<UniformGrid>("DateModes").Visibility=VisibleIf(part==1);
    Mark(Get<UniformGrid>("TimeModes"),o.Twelve?1:0);Mark(Get<UniformGrid>("DateModes"),o.Format);
    Get<UniformGrid>("SunModes").Visibility=VisibleIf(part==2);
    Get<UniformGrid>("PrayerModes").Visibility=VisibleIf(part==3);
    Mark(Get<UniformGrid>("SunModes"),o.SunMode);Mark(Get<UniformGrid>("PrayerModes"),o.PrayerMode);
    Get<StackPanel>("PlaceBar").Visibility=VisibleIf(part>=2);
    if(part>=2){
     var town=DayTimes.Get(part==3?o.City:o.SunCity);
     Txt("PlaceCaption").Text=L.T("Город","City")+" · "+town.Zone;
     Txt("PlaceName").Text=town.Name;
     AutomationProperties.SetName(Btn("PlacePicker"),town.Name+", "+town.Region+", "+town.Zone);
     Btn("PlacePicker").ToolTip=town.Name+" · "+town.Region+" · "+town.Zone;
     Txt("PlaceDetail").Text=part==3?town.SourceName:
      o.SunMode==0&&!o.Clock?L.T("Включите часы для привязки.","Turn the clock on to attach."):
      L.T("Расчёт для центра города или района без учёта рельефа.","Estimate for the city or district center, ignoring terrain.");
    }
    Box("Depth").Visibility=VisibleIf(part==0);
    Box("Depth").Content=L.T("Часы за горизонтом","Behind the horizon");
    Box("Depth").IsChecked=o.Depth;
    Txt("DepthHelp").Visibility=VisibleIf(part==0&&o.Depth&&o.Clock);
    if(o.Depth&&o.Clock)DepthHint(t);
    Box("WidgetPlate").IsChecked=o.Plates[part];
    Box("Seconds").Visibility=VisibleIf(part==0);Box("Seconds").IsChecked=o.Seconds;

    Txt("ScaleLabel").Text=L.T("Размер","Size");
    var slider=Get<Slider>("WidgetSize");
    AutomationProperties.SetName(slider,Txt("ScaleLabel").Text);
    slider.Value=o.Scale[part];Txt("ScaleValue").Text=WidgetOptions.Sizes[o.Scale[part]]+" %";
    Get<Slider>("WidgetOpacity").Value=o.Opacity[part];
    Txt("OpacityValue").Text=o.Opacity[part]+" %";
    Mark(Get<StackPanel>("ColorChoices"),o.Colors[part]);
    bool place=!inspectOff&&!(part==2&&o.Docked);
    Get<UniformGrid>("Placement").Visibility=VisibleIf(place);
    Btn("PositionButton").IsEnabled=!inspectOff;
    if(part==2&&o.Docked)
     EditorCommand(Btn("PositionButton"),"\uE71E",L.T("Под часами","Docked"),L.T("Солнце следует за часами","Sun follows the clock"));
    else EditorCommand(Btn("PositionButton"),"\uE80A",L.T("Положение","Position"),L.T("Положение виджета","Widget position"));
    if(inspectOff)Get<DockPanel>("PositionPanel").Visibility=Visibility.Collapsed;
    UpdatePlacement();
    if(reveal){
     var scroll=Get<ScrollViewer>("InspectorScroll");
     scroll.UpdateLayout();
     scroll.ScrollToVerticalOffset(Math.Max(0,parts[part].TranslatePoint(new Point(),rows).Y-3));
    }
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
   Txt("ScreenDimensions").ToolTip=Txt("DesktopHint").Text;
  }
 }
}
