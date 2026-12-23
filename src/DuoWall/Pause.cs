using System;
using System.Runtime.InteropServices;
using System.Text;
using Forms=System.Windows.Forms;

namespace Duo {
 partial class Program {
  [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RectNative r);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder name,int n);
  [DllImport("shell32.dll")]static extern int SHQueryUserNotificationState(out int state);
  [DllImport("user32.dll")]static extern IntPtr RegisterPowerSettingNotification(IntPtr h,ref Guid setting,int flags);
  [DllImport("user32.dll")]static extern bool UnregisterPowerSettingNotification(IntPtr registration);
  [DllImport("wtsapi32.dll")]static extern bool WTSRegisterSessionNotification(IntPtr h,int flags);
  [DllImport("wtsapi32.dll")]static extern bool WTSUnRegisterSessionNotification(IntPtr h);
  static readonly Guid DisplayStatus=new Guid("2B84C20E-AD23-4DDF-93DB-05FFBD7EFCA5");
  IntPtr powerToken;
  bool locked,screenOff,suspended,waitingApply;
  string hold;
  void ObserveSession(){
   var id=DisplayStatus;
   powerToken=RegisterPowerSettingNotification(handle,ref id,0);
   WTSRegisterSessionNotification(handle,0);
  }
  void EndSessionWatch(){
   if(powerToken!=IntPtr.Zero)UnregisterPowerSettingNotification(powerToken);
   WTSUnRegisterSessionNotification(handle);
  }
  void SessionMessage(int message,IntPtr code,IntPtr data){
   long value=code.ToInt64();
   if(message==0x2b1){
    if(value==7||value==2||value==4)locked=true;
    else if(value==8||value==1||value==3)locked=false;
    else return;
   }else if(message==0x218){
    if(value==4)suspended=true;
    else if(value==18||value==7)suspended=false;
    else if(value==0x8013&&powerToken!=IntPtr.Zero&&data!=IntPtr.Zero){
     if((Guid)Marshal.PtrToStructure(data,typeof(Guid))!=DisplayStatus||Marshal.ReadInt32(data,16)!=4)return;
     screenOff=Marshal.ReadInt32(data,20)==0;
    }else return;
   }else return;
   if(Asleep)StopDemo();
   TickWidgets();
   if(quit||!running)return;
   if(Asleep)Defer(false);
   else if(hold!=null)Wake();
  }
  bool Asleep{get{return locked||screenOff||suspended;}}
  bool Fullscreen(){
   int state;
   if(SHQueryUserNotificationState(out state)==0&&(state==3||state==4))return true;
   var h=GetForegroundWindow();RectNative r;
   if(h==IntPtr.Zero||h==handle||!GetWindowRect(h,out r))return false;
   var name=new StringBuilder(128);GetClassName(h,name,128);
   string c=name.ToString();
   if(c=="Progman"||c=="WorkerW"||c=="Shell_TrayWnd"||c=="Shell_SecondaryTrayWnd")return false;
   var area=Forms.Screen.FromHandle(h).Bounds;
   return r.Left<=area.Left&&r.Top<=area.Top&&r.Right>=area.Right&&r.Bottom>=area.Bottom;
  }
  string PauseReason(){
   if(Asleep)return locked?L.T("Windows заблокирована","Windows locked"):L.T("экран выключен","display off");
   if(opt.Battery&&Forms.SystemInformation.PowerStatus.PowerLineStatus==Forms.PowerLineStatus.Offline)return L.T("питание от батареи","on battery");
   if(opt.Quiet&&Fullscreen())return L.T("полноэкранный режим","full screen");
   return null;
  }
  void Defer(bool apply,string reason=null){
   StopMotion();waitingApply|=apply;
   hold=reason??PauseReason();
   timer.Stop();
   if(!Asleep){timer.Interval=TimeSpan.FromSeconds(30);timer.Start();}
   Update();DefaultStatus();
  }
  void Wake(){
   if(!running)return;
   if(Asleep){Defer(false);return;}
   var wait=due-DateTime.Now;
   timer.Interval=waitingApply||wait.TotalSeconds<2?TimeSpan.FromSeconds(2):wait>TimeSpan.FromDays(1)?TimeSpan.FromDays(1):wait;
   due=DateTime.Now+timer.Interval;
   hold=null;timer.Start();Update();DefaultStatus();
  }
  void MenuAdvance(){
   if(quit||Asleep)return;
   if(!running){if(!testing)Show();return;}
   if(waitingApply||folderBusy||importing||PlaybackBlocked||lib==null||!lib.Complete||PauseReason()!=null)return;
   if(motion!=null&&motion.Active){pendingShortcut=5;return;}
   if(loading)return;
   var before=lib.Current;
   lib.AdvanceTimer(true);
   if(lib.Current!=before)CommitSelection();
  }
  void OnDue(){
   if(!running||quit)return;
   if(folderBusy||loading||importing){timer.Interval=TimeSpan.FromSeconds(5);return;}
   string reason=PauseReason();
   if(reason!=null){Defer(false,reason);return;}
   hold=null;
   if(waitingApply){waitingApply=false;Preview(true);return;}
   if(lib==null){Schedule();return;}
   var before=lib.Current;
   lib.AdvanceTimer();
   if(lib.Current==before){Schedule();Update();DefaultStatus();return;}
   lib.Save();Preview(true);
  }
 }
}
