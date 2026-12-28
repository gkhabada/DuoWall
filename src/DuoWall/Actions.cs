using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Duo {
 partial class Program {
  void ConfirmRestore(){
   var content=(FrameworkElement)((DataTemplate)window.FindResource("RestorePrompt")).LoadContent();
   var dialog=new Window{
    Owner=window,Title=window.Title,Icon=window.Icon,ShowInTaskbar=false,
    WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
    Width=446,SizeToContent=SizeToContent.Height,UseLayoutRounding=true,
    FontFamily=window.FontFamily,FontSize=window.FontSize,Content=content
   };
   dialog.Resources.MergedDictionaries.Add(window.Resources);
   dialog.SetResourceReference(Window.ForegroundProperty,"Ink");
   dialog.SetResourceReference(Window.BackgroundProperty,"Base");
   var cancel=(Button)LogicalTreeHelper.FindLogicalNode(content,"CancelRestore");
   var apply=(Button)LogicalTreeHelper.FindLogicalNode(content,"ApplyRestore");
   dialog.Loaded+=(s,e)=>cancel.Focus();
   cancel.Click+=(s,e)=>dialog.DialogResult=false;
   apply.Click+=(s,e)=>dialog.DialogResult=true;
   if(dialog.ShowDialog()!=true||quit)return;
   Restore();
   ShowSettings(false);
   Btn("Start").Focus();
  }
  void Reveal(string file){
   if(file==null)return;
   try{
    Local.Folder(Path.GetDirectoryName(file));
    if(!Library.Extension(file)||!Local.Ordinary(file))throw new IOException();
    var explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
    using(System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(explorer,"/select,\""+file+"\""){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory})){}
   }catch(Exception){Status(L.T("Не удалось показать файл. Проверьте, остался ли он в папке.","Could not show the file. Check whether it is still in the folder."),true);}
  }
  ContextMenu FileMenu(Func<string> getPath,MonitorInfo m){
   var menu=new ContextMenu();
   var reveal=new MenuItem{Header=L.T("Показать в Проводнике","Show in File Explorer")};
   reveal.Click+=(s,e)=>Reveal(getPath());
   menu.Items.Add(reveal);
   var add=new MenuItem{Header=L.T("Добавить фото…","Add photos…")};
   add.Click+=(s,e)=>Guard(()=>BrowseFiles(m));
   menu.Items.Add(add);
   var auto=new MenuItem{Header=L.T("Папка по ориентации","Use orientation folder")};
   auto.Click+=(s,e)=>Guard(()=>OverrideFolder(m,null));
   menu.Items.Add(auto);
   menu.Opened+=(s,e)=>{auto.IsEnabled=overrides.ContainsKey(m.Key)&&!folderBusy;reveal.IsEnabled=getPath()!=null;add.IsEnabled=lib!=null&&!folderBusy&&!importing;};
   return menu;
  }
  void Remix(){
   if(lib==null||!lib.Complete||PlaybackBlocked)return;
   opt.Shuffle=true;Box("Shuffle").IsChecked=true;opt.Save(config);
   lib.Remix();CommitSelection();
  }
  static void ValidateTransfer(string path){
   Local.Folder(Path.GetDirectoryName(path));
   if(!string.Equals(Path.GetExtension(path),".txt",StringComparison.OrdinalIgnoreCase)||path.IndexOf(':',2)>=0||
      (File.Exists(path)&&!Local.Ordinary(path)))throw new IOException(L.T("Выберите обычный локальный файл TXT.","Choose a local TXT file."));
  }
  const string SettingsHeader="DuoWall v4";
  static Options ReadSettings(string path){
   ValidateTransfer(path);
   if(new FileInfo(path).Length>8192)throw new IOException(L.T("Файл настроек слишком большой.","The settings file is too large."));
   string[] lines=Local.Lines(path);
   var candidate=new Options();
   int count=candidate.Lines().Length;
   if((lines.Length<count-2||lines.Length>count+1)||(lines[0]!=SettingsHeader&&lines[0]!="DvaVida v4"))throw new IOException(L.T("Выберите файл настроек DuoWall версии 4.","Choose a DuoWall v4 settings file."));
   var data=lines.Skip(1).ToArray();
   // Preserve strict field ordering for older exports (4.3, 4.4 and 6.5.1).
   if(data.Length==count-3)data=data.Concat(new[]{"E0"}).ToArray();
   if(data.Length==count-2)data=data.Concat(new[]{"U0"}).ToArray();
   if(data.Length==count-1)data=data.Concat(new[]{"G1"}).ToArray();
   candidate.Parse(data);
   var keys=candidate.Keys.Where(k=>k!=0).ToArray();
   if(!candidate.Lines().SequenceEqual(data)||keys.Distinct().Count()!=keys.Length)throw new IOException(L.T("Проверьте значения в файле настроек.","Check the values in the settings file."));

   return candidate;
  }
  void ExportSettings(){
   var dialog=new SaveFileDialog{Title=L.T("Экспорт настроек","Export settings"),FileName=L.T("DuoWall — настройки.txt","DuoWall settings.txt"),Filter=L.T("Настройки (*.txt)|*.txt","Settings (*.txt)|*.txt"),AddExtension=true,OverwritePrompt=true};
   if(dialog.ShowDialog(window)!=true)return;
   try{
    ValidateTransfer(dialog.FileName);
    if(string.Equals(Path.GetDirectoryName(dialog.FileName),profile,StringComparison.OrdinalIgnoreCase))throw new IOException(L.T("Выберите папку вне служебного профиля.","Choose a folder outside the app profile."));
    Local.Write(dialog.FileName,new[]{SettingsHeader}.Concat(opt.Lines()));
    Status(L.T("Настройки сохранены. Фотографии остаются на компьютере.","Settings saved. Photos stay on this PC."));
   }catch(Exception e){Status(e.Message,true);}
  }
  static bool UsableFolder(string path){
   try{Local.Folder(path);return true;}
   catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}catch(NotSupportedException){}
   return false;
  }
  bool MapImport(string name,ref string path,string current){
   if(UsableFolder(path))return true;
   using(var picker=new System.Windows.Forms.FolderBrowserDialog()){
    picker.ShowNewFolderButton=false;
    picker.Description=name+L.T(" · Укажите локальную папку на этом компьютере"," · Select a local folder on this PC");
    if(UsableFolder(current))picker.SelectedPath=current;
    if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return false;
    path=Local.Folder(picker.SelectedPath);return true;
   }
  }
  void ImportSettings(){
   if(folderBusy||importing)return;
   var dialog=new OpenFileDialog{Title=L.T("Импорт настроек","Import settings"),Filter=L.T("Настройки (*.txt)|*.txt","Settings (*.txt)|*.txt"),Multiselect=false};
   if(dialog.ShowDialog(window)!=true)return;
   try{
    var o=ReadSettings(dialog.FileName);
    bool same=string.Equals(o.Wide,o.Tall,StringComparison.OrdinalIgnoreCase);
    if(!MapImport(L.T("Горизонтальные обои","Landscape wallpapers"),ref o.Wide,opt.Wide))return;
    if(same)o.Tall=o.Wide;
    else if(!MapImport(L.T("Вертикальные обои","Portrait wallpapers"),ref o.Tall,opt.Tall))return;
    string details=L.T("Применить настройки и поставить показ на паузу?\n\n","Apply settings and pause the slideshow?\n\n")+o.Wide+"\n"+o.Tall+L.T("\n\nИнтервал — ","\n\nInterval — ")+o.Minutes+L.T(" мин. Автозапуск не изменится."," min. Startup preferences will stay the same.");
    if(MessageBox.Show(window,details,L.T("Импорт настроек","Import settings"),MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
    FillPaths(o);Change(false,false,false,false,o);
   }catch(Exception e){Status(e.Message,true);}
  }
  void AcceptSettings(Options o){
   o.Save(config);
   if(!testing)ReleaseKeys();
   opt.Parse(o.Lines());
   if(!testing)RegisterKeys();
   StopMotion();
   Radio("Effect"+(int)opt.Motion).IsChecked=true;
   Radio("Theme"+opt.Theme).IsChecked=true;Theme();
   SelectTiming();Input("Minutes").Text=opt.Minutes.ToString();UpdateInterval();
   Box("Shuffle").IsChecked=opt.Shuffle;Box("Daylight").IsChecked=opt.Daylight;
   Box("Colors").IsChecked=opt.Colors;Box("Quiet").IsChecked=opt.Quiet;
   Box("Battery").IsChecked=opt.Battery;Box("Fit").IsChecked=opt.Fit;
   KeyLabels();
  }
 }
}
