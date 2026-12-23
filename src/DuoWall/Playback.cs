using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Duo {
 partial class Program {
  readonly DispatcherTimer countdown=new DispatcherTimer();
  readonly DispatcherTimer intervalEdit=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};
  Popup IntervalPopup{get{return Get<Popup>("IntervalPopup");}}
  static string IntervalLabel(int minutes){
   if(minutes==1)return L.T("Каждую минуту","Every minute");
   if(minutes==60)return L.T("Каждый час","Every hour");
   if(minutes==1440)return L.T("Каждые сутки","Every day");
   return L.T("Каждые ","Every ")+minutes+L.T(" мин"," min");
  }
  void SelectTiming(){
   Radio(opt.Alternate?"Alternate":"Together").IsChecked=true;
  }
  void SetupPlayback(){
   SelectTiming();
   foreach(bool alternate in new[]{false,true}){
    Radio(alternate?"Alternate":"Together").Checked+=(s,e)=>{
     if(opt.Alternate==alternate)return;
     opt.Alternate=alternate;
     try{opt.Save(config);}
     catch(Exception error){
      opt.Alternate=!alternate;SelectTiming();
      Status(L.T("Не удалось сохранить режим смены. ","Could not save the mode. ")+error.Message,true);return;
     }
     if(running&&!waitingApply)Schedule();
     IntervalHint(false);PlaybackStatus();
    };
   }
   countdown.Tick+=(s,e)=>Guard(PlaybackStatus);
   window.IsVisibleChanged+=(s,e)=>{if(!Visible)countdown.Stop();};
   window.StateChanged+=(s,e)=>{if(!Visible)countdown.Stop();};
   var popup=IntervalPopup;
   popup.PlacementTarget=Btn("Speed");
   popup.Closed+=(s,e)=>{if(Visible&&!SettingsOpen)Btn("Speed").Focus();};
   popup.PreviewKeyDown+=(s,e)=>{
    if(e.Key==Key.Escape){popup.IsOpen=false;e.Handled=true;}
    if(e.Key==Key.Enter&&Input("QuickMinutes").IsKeyboardFocused){Guard(ApplyQuickMinutes);e.Handled=true;}
   };
   Click("Speed",()=>{
    if(popup.IsOpen){popup.IsOpen=false;return;}
    Input("QuickMinutes").Text=opt.Minutes.ToString();
    Txt("QuickHint").Text=L.T("От 1 до 1 440 минут","1 to 1,440 minutes");
    Txt("QuickHint").SetResourceReference(TextBlock.ForegroundProperty,"Muted");
    popup.IsOpen=true;
    Input("QuickMinutes").Focus();Input("QuickMinutes").SelectAll();
   });
   foreach(int m in new[]{5,15,30,60}){
    Click("M"+m,()=>SetInterval(m));
    Click("Quick"+m,()=>SetInterval(m));
   }
   Click("QuickApply",ApplyQuickMinutes);
   var field=Input("Minutes");
   field.Text=opt.Minutes.ToString();
   intervalEdit.Tick+=(s,e)=>Guard(()=>CommitMinutes(false));
   field.TextChanged+=(s,e)=>{
    intervalEdit.Stop();
    if(field.Text==opt.Minutes.ToString()){IntervalHint(false);return;}
    intervalEdit.Start();
   };
   field.KeyDown+=(s,e)=>{
    if(e.Key==Key.Enter){e.Handled=true;Guard(()=>CommitMinutes(false,confirm:true));}
   };
   field.LostKeyboardFocus+=(s,e)=>Guard(()=>CommitMinutes(true));
   field.IsVisibleChanged+=(s,e)=>{if(!field.IsVisible)Guard(()=>CommitMinutes(true));};
   UpdateInterval();
  }
  void ApplyQuickMinutes(){
   int minutes;
   int.TryParse(Input("QuickMinutes").Text,out minutes);
   SetInterval(minutes);
  }
  void CommitMinutes(bool leaving,bool confirm=false){
   intervalEdit.Stop();
   var field=Input("Minutes");
   if(quit||(!confirm&&field.Text==opt.Minutes.ToString()))return;
   int value;
   if(!int.TryParse(field.Text,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out value)||value<1||value>1440){
    if(leaving)field.Text=opt.Minutes.ToString();
    else IntervalHint(true);
    return;
   }
   SetInterval(value);
  }
  void IntervalHint(bool error){
   var hint=Txt("Delay");
   hint.Text=error?L.T("Введите от 1 до 1 440 минут. Сейчас установлено ","Enter 1 to 1,440 minutes. Currently ")+opt.Minutes+L.T(" мин."," min."):L.T("Текущий интервал — ","Current interval — ")+opt.Minutes+L.T(" мин"," min");
   if(!error&&lib!=null&&!layoutMismatch&&opt.Alternate&&layout.Count>1){
    int count=lib.Movable;
    hint.Text=count==0?L.T("Для смены по очереди добавьте ещё фото.","Add another photo to switch one at a time."):
     count==1?L.T("Смена на одном доступном экране каждые ","One available display changes every ")+opt.Minutes+L.T(" мин."," min."):
     L.T("Смена каждые ","Switch every ")+opt.Minutes+L.T(" мин. На каждом из "," min. Each of ")+count+L.T(" экранов — раз в "," displays changes every ")+(count*opt.Minutes)+L.T(" мин."," min.");
   }
   hint.SetResourceReference(TextBlock.ForegroundProperty,error?"Warning":"Muted");
  }
  void UpdateInterval(){
   Txt("SpeedText").Text=IntervalLabel(opt.Minutes);
   intervalEdit.Stop();
   IntervalHint(false);
   foreach(int m in new[]{5,15,30,60}){
    foreach(string id in new[]{"M","Quick"}){
     var b=Btn(id+m);
     b.SetResourceReference(Button.BorderBrushProperty,m==opt.Minutes?"Accent":"Outline");
     b.SetResourceReference(Button.BackgroundProperty,m==opt.Minutes?"Tint":"Control");
     b.SetResourceReference(Button.ForegroundProperty,m==opt.Minutes?"Accent":"Ink");
    }
   }
  }
  void SetInterval(int minutes){
   if(minutes<1||minutes>1440){
    string error=L.T("Введите число от 1 до 1 440 минут.","Enter a number from 1 to 1,440.");
    if(IntervalPopup.IsOpen){
     Txt("QuickHint").Text=error;Txt("QuickHint").SetResourceReference(TextBlock.ForegroundProperty,"Warning");
    }else Status(error,true);
    return;
   }
   int previous=opt.Minutes;
   if(previous!=minutes){
    opt.Minutes=minutes;
    try{opt.Save(config);}catch{
     opt.Minutes=previous;Input("Minutes").Text=previous.ToString();
     IntervalPopup.IsOpen=false;throw;
    }
   }
   IntervalPopup.IsOpen=false;
   Input("Minutes").Text=opt.Minutes.ToString();UpdateInterval();
   // An unapplied selection must still be applied when the pause ends.
   // Explicitly selecting the current interval also restarts the countdown.
   if(running&&!waitingApply)Schedule();
   Update();DefaultStatus();
   if(running&&!waitingApply&&hold==null)Status(L.T("Отсчёт начат заново. Интервал — ","Timer restarted. Interval — ")+minutes+L.T(" мин."," min."));
  }
  void PlaybackStatus(){
   countdown.Stop();
   if(!Visible)return;
   string text,color;
   if(!running){
    text=desktop.Captured?L.T("Показ приостановлен","Paused"):L.T("Только предпросмотр","Preview only");
    color=desktop.Captured?"Paused":"Muted";
   }else if(hold!=null){
    text=L.T("Автопауза — ","Auto-pause — ")+hold;color="Paused";
   }else if(lib==null||!lib.Complete){
    text=L.T("Ожидание фотографий","Waiting for photos");color="Muted";
   }else{
    color="Active";
    var left=due-DateTime.Now;
    int minutes=(int)Math.Ceiling(left.TotalMinutes);
    text=minutes<=0?L.T("Смена обоев…","Changing wallpaper…"):left.TotalSeconds<60?L.T("Смена меньше чем через минуту","Next change in under a minute"):L.T("Следующая смена через ","Next change in ")+minutes+L.T(" мин"," min");
    var target=lib.NextScreen();
    if(target!=null&&layout.Count>1)text+="  ·  "+Label(target);
    if(minutes>0){
     countdown.Interval=TimeSpan.FromSeconds(Math.Max(1,Math.Min(60,left.TotalSeconds-(minutes-1)*60+.1)));
     countdown.Start();
    }
   }
   Txt("Playback").Text=text;
   Txt("Playback").ToolTip=running&&hold==null&&due>DateTime.Now&&lib!=null&&lib.Any?L.T("Следующая смена в ","Next change at ")+due.ToString("HH:mm"):text;
   Get<Ellipse>("StateDot").SetResourceReference(Shape.FillProperty,color);
  }
 }
}
