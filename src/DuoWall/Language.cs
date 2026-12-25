using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Duo {
 static class L {
  static volatile bool russian=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru";
  internal static void Select(int mode){
   russian=mode==2||(mode==0&&CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru");
  }
  internal static string T(string ru,string en){return russian?ru:en;}
 }

 partial class Program {
  int language;
  string LanguageFile{get{return Path.Combine(profile,"language.txt");}}
  void ReadLanguage(){
   try{
    int saved;
    if(int.TryParse(Local.Lines(LanguageFile).FirstOrDefault(),out saved)&&saved>=0&&saved<=2)language=saved;
   }catch(IOException){}catch(UnauthorizedAccessException){}
   L.Select(language);
  }
  void SetupLanguage(){
   Localize();
   Txt("AboutVersion").Text="DuoWall 6.4.3   ·   © 2026 DuoWall contributors";
   Radio("Lang"+language).IsChecked=true;
   for(int i=0;i<3;i++){
    int choice=i;
    Radio("Lang"+i).Checked+=(sender,args)=>Guard(()=>SwitchLanguage(choice));
   }
  }
  void MenuLabels(){
   Box("MenuNext").Content=L.T("«Следующий фон DuoWall» в классическом меню рабочего стола","Add Next DuoWall wallpaper to the classic desktop menu");
   var info=Btn("MenuInfo");
   string hint=L.T("Во время показа команда меняет фон на одном экране за раз.\n\nВ Windows 11 нажмите правой кнопкой на рабочем столе и выберите «Показать дополнительные параметры».",
                   "During playback, the command changes the wallpaper on one display at a time.\n\nIn Windows 11, right-click the desktop and choose Show more options.");
   ((TextBlock)((ToolTip)info.ToolTip).Content).Text=hint;
   AutomationProperties.SetName(info,L.T("Как работает «Следующий фон DuoWall»","How Next DuoWall wallpaper works"));
   AutomationProperties.SetHelpText(info,hint);
   AutomationProperties.SetHelpText(Box("MenuNext"),hint);
  }
  void SwitchLanguage(int mode){
   if(mode==language)return;
   try{Local.Write(LanguageFile,new[]{mode.ToString(CultureInfo.InvariantCulture)});}
   catch{Radio("Lang"+language).IsChecked=true;throw;}
   language=mode;L.Select(mode);Localize();
   var images=tiles.Select(t=>t.Image.Source).ToArray();
   BuildTiles();UpdateMatte();
   for(int i=0;i<tiles.Count;i++){
    tiles[i].Image.Source=images[i];PositionWidgets(tiles[i]);PlaceWidgets(tiles[i].Monitor);
   }
   ShowSettings(true);UpdateInterval();Update();
  }
  void Localize(){
   MenuLabels();
   Txt("ChoiceLabel").Text=L.T("Как выбирать фотографии","Photo selection");
   Txt("CustomLabel").Text=L.T("Свой интервал","Custom");
   Txt("PauseLabel").Text=L.T("Автопауза","Automatic pause");
   Txt("ExportHint").Text=L.T("Экспортируются общие настройки без фотографий, виджетов и привязок папок к экранам.","Export excludes photos, widgets and per-display folders.");
   window.Resources["LocOverrideNotice"]=L.T("Не удалось прочитать часть назначений экранов. Для них выбраны папки по ориентации. Проверьте папки в настройках.","Some display assignments could not be read. Those displays use folders by orientation. Check your folders in Settings.");
   window.Resources["LocRestoreWindowsBackground"]=L.T("Восстановить фон Windows?","Restore Windows background?");
   window.Resources["LocTheSlideshowWillStopWindowsWillRestoreTh"]=L.T("Показ остановится. Windows вернёт прежние обои или слайд-шоу.","The slideshow will stop. Windows will restore the previous wallpaper or slideshow.");
   window.Resources["LocToStartAgainClickStartOnTheMainScreen"]=L.T("Чтобы снова включить показ, нажмите «Запустить» на главном экране приложения.","To start again, click Start on the main screen.");
   window.Resources["LocCancel"]=L.T("Отмена","Cancel");
   window.Resources["LocRestore"]=L.T("Восстановить","Restore");
   window.Resources["LocSlideshowOff"]=L.T("Показ выключен","Slideshow off");
   window.Resources["LocChangeBoth"]=L.T("Сменить оба","Change both");
   window.Resources["LocNextWallpapersForAllDisplays"]=L.T("Следующие обои для всех экранов","Next wallpapers for all displays");
   window.Resources["LocStartANewShuffleAndClearHistory"]=L.T("Начать новый случайный порядок и очистить историю","Start a new shuffle and clear history");
   window.Resources["LocShuffle"]=L.T("Перемешать заново","Reshuffle");
   window.Resources["LocChangeTheInterval"]=L.T("Изменить интервал автосмены","Change the interval");
   window.Resources["LocSlideshowInterval"]=L.T("Интервал автосмены","Slideshow interval");
   window.Resources["LocStart"]=L.T("Запустить","Start");
   window.Resources["Loc5Min"]=L.T("5 мин","5 min");
   window.Resources["Loc15Min"]=L.T("15 мин","15 min");
   window.Resources["Loc30Min"]=L.T("30 мин","30 min");
   window.Resources["Loc1Hour"]=L.T("1 час","1 hour");
   window.Resources["LocApply"]=L.T("Применить","Apply");
   window.Resources["LocCustomIntervalInMinutes"]=L.T("Свой интервал в минутах","Custom interval in minutes");
   window.Resources["LocMin"]=L.T("мин","min");
   window.Resources["Loc1To1440Minutes"]=L.T("От 1 до 1 440 минут","1 to 1,440 minutes");
   window.Resources["LocWallpapersForYourDisplays"]=L.T("Обои для ваших экранов","Wallpapers for your displays");
   window.Resources["LocChooseAFolderOfPhotosOnThisPCYouCanSetAD"]=L.T("Выберите папку с фотографиями на этом компьютере. Позже в настройках можно назначить отдельную папку каждому экрану.","Choose a folder of photos on this PC. You can set a different folder for each display in Settings.");
   window.Resources["LocChooseFolder"]=L.T("Выбрать папку","Choose folder");
   window.Resources["LocPreviewFirstYourDesktopChangesOnlyWhenYo"]=L.T("Сначала появится предпросмотр. Фон изменится только после запуска показа.","Preview first. Your desktop changes only when you click Start.");
   window.Resources["LocAppearance"]=L.T("Оформление","Appearance");
   window.Resources["LocSystem"]=L.T("Как в Windows","System");
   window.Resources["LocLight"]=L.T("Светлая","Light");
   window.Resources["LocDark"]=L.T("Тёмная","Dark");
   window.Resources["LocLanguage"]=L.T("Язык","Language");
   window.Resources["LocFitTheEntirePhoto"]=L.T("Показывать фото целиком","Fit the entire photo");
   window.Resources["LocMayShowMarginsAroundTheImage"]=L.T("По краям снимка могут появиться поля","May show margins around the image");
   window.Resources["LocWallpaperRotation"]=L.T("Смена обоев","Wallpaper rotation");
   window.Resources["LocIntervalInMinutes"]=L.T("Интервал в минутах","Interval in minutes");
   window.Resources["LocDisplayOrder"]=L.T("Автосмена на экранах","Display order");
   window.Resources["LocBothAtOnce"]=L.T("Оба сразу","Both at once");
   window.Resources["LocChangeAllDisplaysAtOnceOnTheTimer"]=L.T("По таймеру менять обои на всех экранах одновременно","Change all displays at once on the timer");
   window.Resources["LocOneAtATime"]=L.T("По очереди","One at a time");
   window.Resources["LocTheFirstDisplayIsRandomTheRestFollowInOr"]=L.T("Первый экран выбирается случайно, затем экраны чередуются","The first display is random. The rest follow in order.");
   window.Resources["LocTransition"]=L.T("Переход между обоями","Transition");
   window.Resources["LocNavTransitions"]=L.T("Переходы","Transitions");
   window.Resources["LocNavFolders"]=L.T("Папки","Folders");
   window.Resources["LocRandom"]=L.T("Случайный","Random");
   window.Resources["LocChooseADifferentTransitionEachTime"]=L.T("Выбирать плавный переход без повторов подряд","Choose a different transition each time");
   window.Resources["LocFade"]=L.T("Затухание","Fade");
   window.Resources["LocBlendOneImageIntoTheNext"]=L.T("Один снимок плавно сменяет другой","Blend one image into the next");
   window.Resources["LocWave"]=L.T("Волна","Wave");
   window.Resources["LocRevealTheNewImageFromLeftToRight"]=L.T("Новый снимок мягко проявляется слева направо","Reveal the new image from left to right");
   window.Resources["LocZoom"]=L.T("Приближение","Zoom");
   window.Resources["LocChangeTheImageWithAGentleZoom"]=L.T("Смена кадра с лёгким изменением масштаба","Change the image with a gentle zoom");
   window.Resources["LocDrift"]=L.T("Наплыв","Drift");
   window.Resources["LocDriftTip"]=L.T("Плавная смена с лёгким сдвигом нового кадра","Crossfade with a gentle drift");
   window.Resources["LocBloom"]=L.T("Сияние","Bloom");
   window.Resources["LocBloomTip"]=L.T("Мягкое проявление от центра к краям","Reveal the photo softly from the centre outwards");
   window.Resources["LocOff"]=L.T("Без эффекта","Off");
   window.Resources["LocUseTheDefaultWindowsTransition"]=L.T("Оставить смену обоев Windows","Use the default Windows transition");
   window.Resources["LocShufflePhotosWithinEachFolder"]=L.T("Перемешивать фотографии в каждой папке","Shuffle photos within each folder");
   window.Resources["LocMatchTheTimeOfDay"]=L.T("Подбирать обои по времени суток","Match the time of day");
   window.Resources["LocUsesBrightnessContrastAndColorsMorningSt"]=L.T("По яркости, контрасту и оттенкам самого изображения. Утро с 06:00, день с 11:00, вечер с 18:00, ночь с 23:00.","Uses brightness, contrast and colors. Morning starts at 06:00, day at 11:00, evening at 18:00 and night at 23:00.");
   window.Resources["LocMatchColorsAndBrightness"]=L.T("Сочетать фотографии по цвету и яркости","Match colors and brightness");
   window.Resources["LocCompareUpToThreeDominantColorsPerPhotoAl"]=L.T("Подбирать разные снимки со схожими оттенками и яркостью. Все снимки остаются в очереди.","Match distinct photos by hue and brightness. Every photo stays in rotation.");
   window.Resources["LocPhotoFolders"]=L.T("Папки изображений","Photo folders");
   window.Resources["LocChooseLandscapeFolder"]=L.T("Выбрать папку горизонтального экрана","Choose landscape folder");
   window.Resources["LocBrowse"]=L.T("Выбрать…","Browse…");
   window.Resources["LocOpenLandscapeFolder"]=L.T("Открыть папку горизонтального экрана","Open landscape folder");
   window.Resources["LocOpen"]=L.T("Открыть","Open");
   window.Resources["LocLandscape"]=L.T("По горизонтали","Landscape");
   window.Resources["LocEnterAPathAndPressEnterOrLeaveTheField"]=L.T("Введите путь и нажмите Enter или перейдите в другое поле","Enter a path and press Enter or leave the field");
   window.Resources["LocLandscapeFolder"]=L.T("Горизонтальная папка","Landscape folder");
   window.Resources["LocChoosePortraitFolder"]=L.T("Выбрать папку вертикального экрана","Choose portrait folder");
   window.Resources["LocOpenPortraitFolder"]=L.T("Открыть папку вертикального экрана","Open portrait folder");
   window.Resources["LocPortrait"]=L.T("По вертикали","Portrait");
   window.Resources["LocPortraitFolder"]=L.T("Вертикальная папка","Portrait folder");
   window.Resources["LocPerDisplayFolders"]=L.T("Настроить по экранам","Customize by display");
   window.Resources["LocAutoFollowsOrientationACustomFolderStays"]=L.T("По умолчанию папка зависит от ориентации экрана. Своя папка сохраняется при повороте.","By default, the folder follows the display orientation. A custom folder stays assigned when you rotate the display.");
   window.Resources["LocSystemAlt"]=L.T("Система","System");
   window.Resources["LocStartInTheTrayAndRunTheSlideshowAtSignIn"]=L.T("Запускать показ в трее при входе в Windows","Start in the tray and run the slideshow at sign-in");
   window.Resources["LocPauseForFullScreenGamesAndVideo"]=L.T("Приостанавливать смену в полноэкранных играх и видео","Pause for full-screen games and video");
   window.Resources["LocPauseOnBattery"]=L.T("Приостанавливать смену при питании от батареи","Pause on battery");
   window.Resources["LocShortcuts"]=L.T("Горячие клавиши","Shortcuts");
   window.Resources["LocExportSettings"]=L.T("Экспорт общих настроек…","Export general settings…");
   window.Resources["LocImportSettings"]=L.T("Импорт настроек…","Import settings…");
   window.Resources["LocRestoreWindowsBackgroundAlt"]=L.T("Вернуть прежний фон Windows","Restore Windows background");
   window.Resources["LocStopAndRestoreYourPreviousWallpaperOrWin"]=L.T("Остановить показ и вернуть прежний фон или слайд-шоу Windows","Stop and restore your previous wallpaper or Windows slideshow");
   window.Resources["LocAbout"]=L.T("О программе","About");
   window.Resources["LocAuthor"]=L.T("Автор — gkhabada","Author — gkhabada");
   window.Resources["LocMultiMonitorWallpapersWorksOfflineMITLic"]=L.T("Для нескольких мониторов • Работает без интернета • Лицензия MIT","Multi-monitor wallpapers • Works offline • MIT license");
   window.Resources["LocBackToSettings"]=L.T("←  К настройкам","←  Back to settings");
   window.Resources["LocClickAButtonOnTheRightThenPressAShortcut"]=L.T("Нажмите кнопку справа, затем сочетание с Ctrl или Alt. Esc отменяет ввод, Delete отключает действие.","Click a button on the right, then press a shortcut with Ctrl or Alt. Esc cancels and Delete clears it.");
   window.Resources["LocChangeAllWallpapers"]=L.T("Сменить обои на всех экранах","Change all wallpapers");
   window.Resources["LocPreviousWallpapers"]=L.T("Предыдущие обои","Previous wallpapers");
   window.Resources["LocFirstLandscapeDisplay"]=L.T("Первый горизонтальный экран","First landscape display");
   window.Resources["LocFirstPortraitDisplay"]=L.T("Первый вертикальный экран","First portrait display");
   window.Resources["LocStartOrPauseTheSlideshow"]=L.T("Запустить или приостановить показ","Start or pause the slideshow");
  }
 }
}
