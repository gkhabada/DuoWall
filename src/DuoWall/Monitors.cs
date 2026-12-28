using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace Duo {
 partial class Program {
  sealed class Tile {
   internal MonitorInfo Monitor;
   internal WidgetOptions Options,Undo;
   internal WidgetLight Light;
   internal Canvas Overlay=new Canvas{Background=Brushes.Transparent};
   internal Border[] Handles=new Border[WidgetOptions.Parts];
   internal WidgetFace[] Faces=new WidgetFace[WidgetOptions.Parts];
   internal Border Badge;
   internal Border Outline=new Border{BorderThickness=new Thickness(2),CornerRadius=new CornerRadius(10),IsHitTestVisible=false};
   internal Grid Frame,Photo;
   internal Image Image;
   internal Button Change,Folder,Auto;
   internal TextBlock Name,PathLabel;
   internal string Number;
  }
  readonly List<Tile> tiles=new List<Tile>();
  List<MonitorInfo> layout=new List<MonitorInfo>();
  Dictionary<string,string> overrides=new Dictionary<string,string>();
  string OverrideFile{get{return Path.Combine(profile,"monitors-v5.txt");}}
  internal static bool ValidMonitorKey(string key){
   if(key.Length!=35)return false;
   for(int i=0;i<key.Length;i++)
    if(i%3==2 ? key[i]!='-' : !Uri.IsHexDigit(key[i]))return false;
   return true;
  }
  static Dictionary<string,string> ReadOverrides(string path,out bool damaged){
   damaged=false;
   var map=new Dictionary<string,string>();
   try{
    // At most 128 rows of 295 characters, including the display ID.
    if(File.Exists(path)){
     if(!Local.Ordinary(path))throw new IOException();
     using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
      if(stream.Length>131072)throw new IOException();
      using(var reader=new StreamReader(stream,new System.Text.UTF8Encoding(false,true),false)){
       string line;
       while((line=reader.ReadLine())!=null){
        if(line.IndexOf('|')!=35||line.Length>295||map.Count>=128){damaged=true;continue;}
        string key=line.Substring(0,35).ToUpperInvariant(),dir=line.Substring(36);
        if(!ValidMonitorKey(key)||!Local.ValidFolderPath(dir)||map.ContainsKey(key)){damaged=true;continue;}
        map.Add(key,dir);
       }
      }
     }
    }
   }catch(IOException){damaged=true;}
   catch(UnauthorizedAccessException){damaged=true;}
   catch(System.Security.SecurityException){damaged=true;}
   catch(System.Text.DecoderFallbackException){damaged=true;}
   return map;
  }
  void SaveOverrides(Dictionary<string,string> folders){
   if(folders.Count>128||folders.Values.Any(p=>p.Length>259))
    throw new IOException(L.T("Слишком много назначений или слишком длинный путь.","Too many assignments or the path is too long."));
   Local.Write(OverrideFile,folders.Select(p=>p.Key+"|"+p.Value));
   overrides=folders;
   Txt("OverrideNotice").Visibility=Visibility.Collapsed;
  }
  void OverrideFolder(MonitorInfo m,string dir){
   if(folderBusy||importing||quit||!layout.Contains(m))return;
   var proposed=new Dictionary<string,string>(overrides);
   if(dir==null)proposed.Remove(m.Key);else proposed[m.Key]=Local.Folder(dir);
   FillPaths(opt);Change(false,false,custom:proposed);
  }
  void PickMonitor(MonitorInfo m){
   if(folderBusy||importing||picking)return;
   using(var picker=new Forms.FolderBrowserDialog()){
    picker.ShowNewFolderButton=false;
    picker.Description=Label(m)+L.T(" · Своя папка"," · Custom folder");
    try{picker.SelectedPath=Local.Folder(ScreenBoard.Folder(m,opt.Wide,opt.Tall,overrides));}
    catch(IOException){}catch(UnauthorizedAccessException){}
    picking=true;
    try{if(picker.ShowDialog()!=Forms.DialogResult.OK)return;}finally{picking=false;if(pendingLayout)ReloadLayout();}
    OverrideFolder(m,picker.SelectedPath);
   }
  }
  string Label(MonitorInfo m){return L.T("Экран ","Display ")+(layout.FindIndex(x=>x.Id==m.Id)+1);}
  string AllLabel{get{return layout.Count==1?L.T("Сменить обои","Change wallpaper"):layout.Count==2?L.T("Сменить оба","Change both"):L.T("Сменить все","Change all");}}
  // A -> B -> A rebuilds the preview controls twice, even if the
  // final monitor coordinates still match the last completed scan.
  int layoutRevision,loadedLayoutRevision;
  bool pendingLayout;
  bool layoutMismatch{get{return lib!=null&&loadedLayoutRevision!=layoutRevision;}}
  bool Displays(){return SetLayout(desktop.Read());}
  bool SetLayout(List<MonitorInfo> monitors){
   if(monitors.Count==0||Desktop.SameLayout(layout,monitors))return false;
   CancelDrag();
   layout=monitors.OrderBy(m=>m.X).ThenBy(m=>m.Y).ThenBy(m=>m.Key).ToList();
   widgets.Bind(layout);
   ++layoutRevision;++ticket;loading=false;StopMotion();Unload();RetainWidgets();
   BuildTiles();return true;
  }
  void ReloadLayout(){
   if(quit||NeedsSetup)return;
   if(folderBusy||picking||importing){pendingLayout=true;return;}
   pendingLayout=false;
   FillPaths(opt);retries=2;
   Change(false,false,false,true);
  }
  void InitDisplays(){
   bool damaged;
   overrides=ReadOverrides(OverrideFile,out damaged);
   Txt("OverrideNotice").Visibility=damaged?Visibility.Visible:Visibility.Collapsed;
   Get<Canvas>("Map").SizeChanged+=(s,e)=>ArrangeTiles();
   Get<UniformGrid>("MonitorTools").SizeChanged+=(s,e)=>ArrangeTools();
  }
  static TextBlock Text(string text,double size,string brush,bool bold=false){
   var label=new TextBlock{Text=text,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
    VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
   label.SetResourceReference(TextBlock.ForegroundProperty,brush);
   return label;
  }
  static Border Badge(string number,bool onPhoto){
   var label=Text(number,14,"Accent",true);label.HorizontalAlignment=HorizontalAlignment.Center;
   var badge=new Border{Width=30,Height=30,CornerRadius=new CornerRadius(8),Child=label,VerticalAlignment=VerticalAlignment.Center};
   if(onPhoto){
    label.Foreground=Brushes.White;
    badge.Background=new SolidColorBrush(Color.FromArgb(180,14,24,32));
    badge.HorizontalAlignment=HorizontalAlignment.Left;badge.VerticalAlignment=VerticalAlignment.Top;
    badge.Margin=new Thickness(10);
   }else badge.SetResourceReference(Border.BackgroundProperty,"Tint");
   return badge;
  }
  Button Command(string name,string title,object content,Action click){
   var b=new Button{Content=content,ToolTip=title,Padding=new Thickness(10,0,10,0),VerticalAlignment=VerticalAlignment.Center};
   AutomationProperties.SetAutomationId(b,name);AutomationProperties.SetName(b,title);
   b.Click+=(s,e)=>Guard(click);
   return b;
  }
  void BuildTiles(){
   var map=Get<Canvas>("Map");var tools=Get<UniformGrid>("MonitorTools");var settings=Get<StackPanel>("MonitorFolders");
   tiles.Clear();map.Children.Clear();tools.Children.Clear();settings.Children.Clear();
   Btn("Next").Content=AllLabel;
   Radio("Together").Content=layout.Count==2?L.T("Оба сразу","Both at once"):L.T("Все сразу","All at once");
   ((FrameworkElement)Radio("Together").Parent).Visibility=layout.Count==1?Visibility.Collapsed:Visibility.Visible;
   foreach(var m in layout){
    string num=(tiles.Count+1).ToString();
    var t=new Tile{Monitor=m,Number=num,Image=new Image(),Photo=new Grid(),Frame=new Grid{AllowDrop=true}};
    tiles.Add(t);
    t.Frame.SetResourceReference(Panel.BackgroundProperty,"Outline");
    var empty=Text(L.T("Выберите папку","Choose a folder"),14,"Muted");empty.HorizontalAlignment=HorizontalAlignment.Center;
    t.Photo.Children.Add(empty);t.Photo.Children.Add(t.Image);
    t.Frame.Children.Add(t.Photo);BindWidgets(t);
    if(layout.Count>1){
     t.Badge=Badge(num,true);t.Badge.IsHitTestVisible=false;
     t.Frame.Children.Add(t.Badge);
    }
    DropZone(t.Frame,m);
    t.Frame.ContextMenu=FileMenu(()=>lib==null?null:lib.Current.At(m),m);
    map.Children.Add(t.Frame);
    var row=new DockPanel{Height=56,Margin=new Thickness(8,3,8,3)};
    if(layout.Count>1){var id=Badge(num,false);id.Margin=new Thickness(0,0,10,0);row.Children.Add(id);}
    var icon=new System.Windows.Shapes.Path{Data=(Geometry)window.FindResource("FolderIcon"),Width=20,Height=17,StrokeThickness=1.4,StrokeLineJoin=PenLineJoin.Round};
    icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"Ink");
    t.Folder=Command("Folder"+num,Label(m)+L.T(" · Выбрать папку"," · Choose folder"),icon,()=>PickMonitor(m));
    t.Folder.ContextMenu=FileMenu(()=>lib==null?null:lib.Current.At(m),m);
    t.Folder.Padding=new Thickness(0);t.Folder.Width=40;
    t.Change=Command("Change"+num,Label(m)+L.T(" · Сменить обои"," · Change wallpaper"),L.T("Сменить","Change"),()=>Single(m));
    t.Change.Margin=new Thickness(8,0,0,0);
    DockPanel.SetDock(t.Change,Dock.Right);row.Children.Add(t.Change);
    DockPanel.SetDock(t.Folder,Dock.Right);row.Children.Add(t.Folder);
    var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0)};
    t.Name=Text("",16,"Ink",true);labels.Children.Add(t.Name);
    var info=Text(m.ToString(),13,"Muted");info.Margin=new Thickness(0,3,0,0);labels.Children.Add(info);
    t.Name.ContextMenu=FileMenu(()=>lib==null?null:lib.Current.At(m),m);
    Action emphasize=()=>{
     if(editing)return;
     bool on=row.IsMouseOver||row.IsKeyboardFocusWithin||t.Frame.IsMouseOver;
     t.Outline.BorderBrush=on?(Brush)window.FindResource("Accent"):null;
     t.Name.SetResourceReference(TextBlock.ForegroundProperty,on?"Accent":"Ink");
    };
    row.MouseEnter+=(s,e)=>emphasize();row.MouseLeave+=(s,e)=>emphasize();
    row.IsKeyboardFocusWithinChanged+=(s,e)=>emphasize();
    t.Frame.MouseEnter+=(s,e)=>emphasize();t.Frame.MouseLeave+=(s,e)=>emphasize();
    row.Children.Add(labels);tools.Children.Add(row);
    var pref=new DockPanel{Margin=new Thickness(0,9,0,0)};
    var pick=Command("Choose"+num,Label(m)+L.T(" · Выбрать свою папку"," · Choose custom folder"),L.T("Выбрать…","Browse…"),()=>PickMonitor(m));
    pick.SetBinding(Button.IsEnabledProperty,new System.Windows.Data.Binding("IsEnabled"){Source=t.Folder});
    DockPanel.SetDock(pick,Dock.Right);pref.Children.Add(pick);
    t.Auto=Command("Auto"+num,L.T("Использовать папку по ориентации","Choose folder by orientation"),L.T("По ориентации","Use orientation"),()=>OverrideFolder(m,null));
    t.Auto.Margin=new Thickness(8,0,8,0);DockPanel.SetDock(t.Auto,Dock.Right);pref.Children.Add(t.Auto);
    var screen=Text(Label(m),14,"Ink",true);screen.Width=91;pref.Children.Add(screen);
    t.PathLabel=Text("",14,"Muted");pref.Children.Add(t.PathLabel);settings.Children.Add(pref);
   }
   RefreshEditor();ArrangeTools();ArrangeTiles();RefreshTray();TickWidgets();
  }
  void ArrangeTools(){
   var tools=Get<UniformGrid>("MonitorTools");
   int columns=Math.Max(1,Math.Min(tiles.Count,(int)(tools.ActualWidth/245)));
   tools.Columns=columns;
   foreach(var t in tiles){
    bool slim=tools.ActualWidth/columns<300;
    if(slim&&!(t.Change.Content is TextBlock)){
     var symbol=Text("\uE72C",16,"Ink");symbol.FontFamily=new FontFamily("Segoe MDL2 Assets");
     t.Change.Width=40;t.Change.Content=symbol;
    }else if(!slim&&t.Change.Content is TextBlock){t.Change.Width=Double.NaN;t.Change.Content=L.T("Сменить","Change");}
   }
  }
  void ArrangeTiles(){
   var area=Get<Canvas>("Map");
   if(tiles.Count==0||area.ActualWidth<1||area.ActualHeight<1)return;
   var screens=editing&&selected!=null?new List<MonitorInfo>{selected.Monitor}:layout;
   int x=screens.Min(m=>m.X),y=screens.Min(m=>m.Y);
   double w=screens.Max(m=>m.X+m.W)-x,h=screens.Max(m=>m.Y+m.H)-y;
   double scale=Math.Min(area.ActualWidth/w,area.ActualHeight/h);
   double gap=screens.Count==1?0:Math.Min(14,scale*layout.Min(m=>Math.Min(m.W,m.H))*.08);
   foreach(var t in tiles){
    t.Frame.Visibility=editing&&selected!=t?Visibility.Collapsed:Visibility.Visible;
    if(t.Badge!=null)t.Badge.Visibility=editing?Visibility.Collapsed:Visibility.Visible;
    if(t.Frame.Visibility==Visibility.Collapsed)continue;
    var m=t.Monitor;
    double fit=scale-gap/Math.Min(m.W,m.H);
    double width=Math.Max(1,m.W*fit),height=Math.Max(1,m.H*fit);
    if(drag!=null&&drag.Tile==t&&(t.Frame.Width!=width||t.Frame.Height!=height))CancelDrag();
    t.Frame.Width=width;t.Frame.Height=height;
    Canvas.SetLeft(t.Frame,(area.ActualWidth-w*scale+m.W*scale-width)/2+(m.X-x)*scale);
    Canvas.SetTop(t.Frame,(area.ActualHeight-h*scale+m.H*scale-height)/2+(m.Y-y)*scale);
    PositionWidgets(t);
    t.Frame.Clip=new RectangleGeometry(new Rect(0,0,width,height),10,10);
   }
   UpdatePlacement();
  }
  static string PhotoCount(int count){
   return count+"\u00A0"+L.T("фото",count==1?"photo":"photos");
  }
  void UpdateTiles(){
   UpdateEditorWall();
   bool changing=layoutMismatch;
   foreach(var t in tiles){
    var m=t.Monitor;var slot=lib==null||changing?null:lib.Find(m);
    string file=slot==null?null:slot.File;
    bool custom=overrides.ContainsKey(m.Key);
    string folder=ScreenBoard.Folder(m,opt.Wide,opt.Tall,overrides)??"";
    t.PathLabel.Text=custom?L.T("Своя · ","Custom · ")+(folder.Length>39?"…"+folder.Substring(folder.Length-38):folder):
     m.Tall?L.T("По вертикали","Portrait"):L.T("По горизонтали","Landscape");
    t.PathLabel.ToolTip=folder;
    t.Auto.Visibility=VisibleIf(custom);
    t.Auto.IsEnabled=custom&&!folderBusy;
    t.Folder.IsEnabled=!NeedsSetup&&!folderBusy&&!importing;
    t.Folder.ToolTip=(custom?L.T("Своя папка","Custom folder"):L.T("Авто","Auto"))+"  ·  "+folder+L.T("\nВыбрать папку для этого экрана","\nChoose a folder for this display");
    t.Change.IsEnabled=!PlaybackBlocked&&slot!=null&&lib.Complete&&slot.CanChange&&layout.Count>1;
    t.Change.Visibility=layout.Count==1?Visibility.Collapsed:Visibility.Visible;
    t.Name.Text=Scene.Title(file);t.Name.ToolTip=t.Name.Text+L.T("\nПравая кнопка — действия с фото","\nRight-click for photo actions");
    t.Image.Stretch=opt.Fit?Stretch.Uniform:Stretch.UniformToFill;
    t.Frame.ToolTip=Label(m)+"  ·  "+m+"\n"+t.Name.Text;
   }
   Txt("Summary").Text=lib==null?"":string.Join("     ·     ",tiles.Select(t=>{
    var slot=lib.Find(t.Monitor);
    return Label(t.Monitor)+" — "+PhotoCount(slot==null?0:slot.Deck.Length)+
     (overrides.ContainsKey(t.Monitor.Key)?L.T(" (своя папка)"," (custom folder)"):"");
   }));
   UpdateSkippedPhotos(changing||lib==null?null:lib.Index.Issues);
  }

  sealed class SkipRow {
   readonly SkippedPhoto issue;
   readonly string displays;
   internal SkipRow(SkippedPhoto item,string labels){issue=item;displays=labels;}
   public string File{get{return issue.File;}}
   string Name{get{return File.Substring(File.LastIndexOf('\\')+1);}}
   public string Title{get{return displays+"  ·  "+Name;}}
   public string Reason{get{return issue.Message;}}
   public string Action{get{return L.T("Показать в Проводнике","Show in File Explorer");}}
   public string RevealLabel{get{return Action+" — "+Title;}}
   public bool CanReveal{get{return issue.Reason!=SkipReason.Path&&issue.Reason!=SkipReason.NotLocal;}}
   internal string Hint(){
    var name=Name;
    if(name.Length>36)name=name.Substring(0,20)+"…"+name.Substring(name.Length-12);
    return displays+"  ·  "+name+"\n"+Reason;
   }
  }
  List<SkippedPhoto> shownIssues;
  int shownLanguage;
  IEnumerable<SkipRow> SkipRows(){
   var labels=lib.Slots.GroupBy(s=>s.Folder,StringComparer.OrdinalIgnoreCase)
    .ToDictionary(g=>g.Key,g=>string.Join(", ",g.Select(s=>Label(s.Monitor))),StringComparer.OrdinalIgnoreCase);
   foreach(var issue in shownIssues){
    // Avoid Path.GetDirectoryName for paths beyond MAX_PATH.
    int end=issue.File.LastIndexOf('\\');
    string folder=issue.File.Substring(0,end==2?3:end);
    string display;
    yield return new SkipRow(issue,labels.TryGetValue(folder,out display)?display:folder);
   }
  }
  Window skippedDialog;
  Window CreateSkippedDialog(){
   var content=(FrameworkElement)((DataTemplate)window.FindResource("SkippedPrompt")).LoadContent();
   var dialog=new Window{
    Owner=window,Title=AutomationProperties.GetName(Btn("SkippedInfo")),Icon=window.Icon,ShowInTaskbar=false,
    WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
    Width=620,SizeToContent=SizeToContent.Height,UseLayoutRounding=true,
    FontFamily=window.FontFamily,FontSize=window.FontSize,Content=content
   };
   dialog.Resources.MergedDictionaries.Add(window.Resources);
   dialog.SetResourceReference(Window.ForegroundProperty,"Ink");
   dialog.SetResourceReference(Window.BackgroundProperty,"Surface");
   var close=(Button)LogicalTreeHelper.FindLogicalNode(content,"CloseSkipped");
   close.Content=L.T("Закрыть","Close");
   var list=(ListBox)LogicalTreeHelper.FindLogicalNode(content,"SkippedList");
   list.ItemsSource=SkipRows().ToList();
   AutomationProperties.SetName(list,dialog.Title);
   list.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{
    var button=e.OriginalSource as Button;
    var row=button==null?null:button.DataContext as SkipRow;
    if(row!=null&&row.CanReveal)Reveal(row.File);
   }));
   return dialog;
  }
  void ShowSkippedList(){
   if(shownIssues==null||skippedDialog!=null)return;
   ((ToolTip)Btn("SkippedInfo").ToolTip).IsOpen=false;
   skippedDialog=CreateSkippedDialog();
   try{skippedDialog.ShowDialog();}finally{skippedDialog=null;}
  }
  void UpdateSkippedPhotos(List<SkippedPhoto> issues){
   if(issues!=null&&issues.Count==0)issues=null;
   if(shownIssues==issues&&shownLanguage==language)return;
   if(skippedDialog!=null)skippedDialog.Close();
   shownIssues=issues;shownLanguage=language;
   var info=Btn("SkippedInfo");
   var tip=(ToolTip)info.ToolTip;
   tip.IsOpen=false;
   info.Visibility=VisibleIf(issues!=null);
   var count=issues==null?"":L.T("Пропущено — ","Skipped — ")+issues.Count;
   Txt("SkippedCount").Text=issues==null?"":"     ·     "+count;
   var text=(TextBlock)tip.Content;
   if(issues==null){
    text.Text="";
   }else{
    text.Text=string.Join("\n\n",SkipRows().Take(5).Select(r=>r.Hint()));
    if(issues.Count>5)text.Text+="\n\n"+L.T("Ещё ","More files: ")+(issues.Count-5);
    text.Text+=L.T("\n\nНажмите, чтобы открыть список.","\n\nClick to view the list.");
   }
   AutomationProperties.SetName(info,count);
   AutomationProperties.SetHelpText(info,text.Text);
  }
  Forms.ContextMenuStrip trayMenu;
  Forms.ToolStripItem trayPlay,trayExit;
  void SyncTrayLabels(){
   if(trayPlay==null)return;
   trayPlay.Text=running?L.T("Пауза","Pause"):desktop.Captured?L.T("Продолжить","Resume"):L.T("Запустить","Start");
   trayExit.Text=desktop.Captured?L.T("Выйти и вернуть прежний фон","Exit and restore wallpaper"):L.T("Выход","Exit");
  }
  void RefreshTray(){
   if(trayMenu==null)return;
   while(trayMenu.Items.Count>0)trayMenu.Items[0].Dispose();
   trayMenu.Items.Add(L.T("Открыть","Open"),null,(s,e)=>Guard(Show));
   trayMenu.Items.Add(AllLabel,null,(s,e)=>Guard(()=>Step(false)));
   trayMenu.Items.Add(L.T("Перемешать заново","Reshuffle"),null,(s,e)=>Guard(Remix));
   if(layout.Count>1)foreach(var m in layout){
    trayMenu.Items.Add(L.T("Сменить · ","Change · ")+Label(m)+" · "+m,null,(s,e)=>Guard(()=>Single(m)));
   }
   trayPlay=trayMenu.Items.Add("",null,(s,e)=>Guard(Play));
   trayExit=trayMenu.Items.Add("",null,(s,e)=>Guard(Exit));SyncTrayLabels();
  }
 }
}
