using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Duo {
 partial class Program {
  int captureKey=-1;
  readonly bool[] activeKeys=new bool[5];
  static string Describe(int code){
   if(code==0)return L.T("Не назначено","Unassigned");
   var key=KeyInterop.KeyFromVirtualKey(code&255);
   return ((code&512)!=0?"Ctrl + ":"")+((code&256)!=0?"Alt + ":"")+((code&1024)!=0?"Shift + ":"")+
    (key==Key.Right?"→":key==Key.Left?"←":key==Key.Up?"↑":key==Key.Down?"↓":key==Key.Space?L.T("Пробел","Space"):key>=Key.D0&&key<=Key.D9?(key-Key.D0).ToString():key.ToString());
  }
  void KeyLabels(){
   for(int i=0;i<5;i++){
    var button=Btn("Key"+i);
    button.Content=captureKey==i?L.T("Введите сочетание…","Press a shortcut…"):Describe(opt.Keys[i])+(opt.Keys[i]!=0&&!activeKeys[i]&&!testing?L.T(" • занято"," • in use"):"");
   }
  }
  void RunPendingShortcut(){
   int i=pendingShortcut;CancelShortcut();
   if(i==5){Guard(MenuAdvance);return;}
   if(!quit&&i>=0&&captureKey<0&&activeKeys[i]&&!Asleep)Guard(()=>ChangeByShortcut(i));
  }
  void BackFromKeys(){
   ShowSettings(true);
   FadeSettings();
   Btn("Hot").Focus();
  }
  void SetupKeys(){
   var info=Btn("MenuInfo");
   var tip=(ToolTip)info.ToolTip;
   tip.PlacementTarget=info;
   Click("MenuInfo",()=>tip.IsOpen=true);
   info.MouseLeave+=(s,e)=>tip.IsOpen=false;
   info.LostKeyboardFocus+=(s,e)=>tip.IsOpen=false;
   info.IsVisibleChanged+=(s,e)=>{if(!info.IsVisible)tip.IsOpen=false;};
   Get<ScrollViewer>("Prefs").ScrollChanged+=(s,e)=>{if(e.VerticalChange!=0)tip.IsOpen=false;};
   Click("Hot",()=>{
    StopDemo();
    Get<ScrollViewer>("Prefs").Visibility=Visibility.Collapsed;
    var pane=Get<ScrollViewer>("KeysPane");
    pane.Visibility=Visibility.Visible;pane.ScrollToHome();KeyLabels();
    FadeSettings();Btn("KeysBack").Focus();
    Status(L.T("Сочетания работают во всех приложениях, пока работает DuoWall.","These shortcuts work in any app while DuoWall is running."));
   });
   Click("KeysBack",BackFromKeys);
   for(int i=0;i<5;i++){
    int index=i;
    Click("Key"+index,()=>{captureKey=index;KeyLabels();});
   }
   window.Deactivated+=(s,e)=>{tip.IsOpen=false;if(captureKey>=0){captureKey=-1;KeyLabels();}};
   window.PreviewKeyDown+=(s,e)=>{
    if(e.Key==Key.Escape&&tip.IsOpen){tip.IsOpen=false;e.Handled=true;return;}
    if(captureKey<0){
     if(e.Key==Key.Escape&&editing&&!e.IsRepeat){
      e.Handled=true;
      BackFromWidgets();
      return;
     }
     if(e.Key==Key.Escape&&SettingsOpen&&!e.IsRepeat){
      e.Handled=true;
      Guard(()=>{
       if(Get<ScrollViewer>("KeysPane").IsVisible)BackFromKeys();
       else{ShowSettings(false);Btn("SettingsButton").Focus();}
      });
     }
     return;
    }
    e.Handled=true;
    Key key=e.Key==Key.System?e.SystemKey:e.Key;
    if(key==Key.LeftCtrl||key==Key.RightCtrl||key==Key.LeftAlt||key==Key.RightAlt||key==Key.LeftShift||key==Key.RightShift)return;
    if(key==Key.Escape){captureKey=-1;KeyLabels();return;}
    int code=key==Key.Delete?0:((int)Keyboard.Modifiers<<8)|KeyInterop.VirtualKeyFromKey(key);
    Guard(()=>Assign(captureKey,code));
   };
  }
  void Assign(int i,int code){
   if(code!=0&&!Options.Valid(code)){Status(L.T("Используйте Ctrl или Alt с буквой, цифрой, стрелкой, пробелом или F1–F11.","Use Ctrl or Alt with a letter, digit, arrow, Space or F1–F11."),true);return;}
   int old=opt.Keys[i];
   if(code!=0&&old!=code&&Array.IndexOf(opt.Keys,code)>=0){Status(L.T("Это сочетание уже назначено другой команде.","Another action already uses this shortcut."),true);return;}
   if(activeKeys[i])UnregisterHotKey(handle,Hotkey+i);
   activeKeys[i]=false;
   if(code!=0&&!testing&&!RegisterHotKey(handle,Hotkey+i,(uint)(0x4000|(code>>8)),(uint)(code&255))){
    if(old!=0)activeKeys[i]=RegisterHotKey(handle,Hotkey+i,(uint)(0x4000|(old>>8)),(uint)(old&255));
    Status(L.T("Это сочетание занято. Выберите другое.","Shortcut in use. Choose another."),true);return;
   }
   activeKeys[i]=code!=0&&!testing;opt.Keys[i]=code;captureKey=-1;KeyLabels();opt.Save(config);
   Status(L.T("Сочетание сохранено.","Shortcut saved."));
  }
  void RegisterKeys(){
   for(int i=0;i<5;i++){
    int code=opt.Keys[i];
    activeKeys[i]=code!=0&&RegisterHotKey(handle,Hotkey+i,(uint)(0x4000|(code>>8)),(uint)(code&255));
   }
   KeyLabels();
  }
  void ReleaseKeys(){
   for(int i=0;i<5;i++)if(activeKeys[i])UnregisterHotKey(handle,Hotkey+i);
  }
  // A repeated shortcut must not tear down the transition that just started.
  // Keep the latest request, without blocking the message pump or queuing decodes.
  int pendingShortcut=-1;
  void CancelShortcut(){
   pendingShortcut=-1;
  }
  void HandleKey(int index){
   if(captureKey>=0||!activeKeys[index])return;
   CancelShortcut();
   if(index==4){Play();return;}
   if(motion!=null&&motion.Active&&opt.Motion!=Transition.Off){
    pendingShortcut=index;
    return;
   }
   ChangeByShortcut(index);
  }
  void ChangeByShortcut(int index){
   if(index<2)Step(index==1);else Single(index==3);
  }
 }
}
