using System;
using System.Windows;
using System.Windows.Media;

namespace Duo {
 sealed partial class WidgetFace {
  static readonly string[] RuPrayer={"Фаджр","Зухр","Аср","Магриб","Иша"};
  static readonly string[] EnPrayer={"Fajr","Dhuhr","Asr","Maghrib","Isha"};
  void Prayers(int id){
   var place=DayTimes.Get(opt.City);
   DateTime t=place.Local(now);
   double maxWidth=Math.Min(206,opt.Natural(3).Width-22);
   if(!place.Covers(t)){
    Label(place.Name,0,-12,12,fg,Bold,Math.Min(192,maxWidth));
    Label(L.T("Нет данных на эту дату","No data for this date"),0,10,13,accent,Bold,Math.Min(202,maxWidth));
    return;
   }
   var names=culture==Russian?RuPrayer:EnPrayer;
   int wait;
   int next=place.Next(t,out wait);
   bool invalid=next<0;
   for(int i=0;i<5;i++)invalid|=place.Prayer(t,i)<0;
   bool carry=next==4&&t.Hour*60+t.Minute+wait!=place.Prayer(t,4);
   int due=t.Hour*60+t.Minute+wait;
   string warning=place.Prayer(t,4)>=0&&t.Hour*60+t.Minute>=place.Prayer(t,4)&&next<0&&!place.Covers(t.AddDays(1))?
    L.T("Нет данных на завтра","No data for tomorrow"):L.T("Сверьте с Муфтиятом","Check with the Muftiate");
   var classic=id==4;
   var font=classic?Serif:Bold;
   string remaining=wait<0?warning:(wait>=60?wait/60+L.T(" ч "," h "):"")+wait%60+L.T(" мин"," min");
   if(opt.PrayerMode==0){
    if(!invalid){
     NextPrayer(id,place.Name,names[next%5],DayTimes.Time(due)+(due>=1440&&next==4?"+":""),remaining);return;
    }
    Label(place.Name,0,-23,11,fg,Plain,maxWidth);
    Label(warning,0,6,14,accent,Bold,maxWidth);return;
   }
   bool row=opt.PrayerMode==1;
   string title=invalid?warning:carry?names[4]+"  "+DayTimes.Time(due)+"  ·  "+remaining:next==5?L.T("Завтра · Фаджр ","Tomorrow · Fajr ")+DayTimes.Time(place.Prayer(t.AddDays(1),0)):row?place.Name:names[next]+L.T(" через "," in ")+remaining;
   if(!row){
    ThemeList(id,title,place.Name,names,place,t,invalid||carry?-1:next);return;
   }
   Label(title,0,-23,11,invalid?accent:fg,font);
   bool inset=(id==5||id==14||id==15);
   double cell=inset?36:40;
   for(int i=0;i<5;i++){
    double x=(inset?38:41)*(i-2),y=8;
    bool active=!invalid&&!carry&&i==next;
    var c=active?markerInk:fg;
    if(active)PrayerHighlight(id,new Rect(x-cell/2,y-18,cell,37));
    int minutes=place.Prayer(t,i);
    var nameFont=active?Bold:classic?Serif:Plain;
    Label(names[i],x,y-7,9.5,c,nameFont,inset?35:37);
    Label(PrayerTime(minutes),x,y+7,11,c,active?Bold:Plain,inset?35:37);
   }
  }
  static string PrayerTime(int minutes){
   return DayTimes.Time(minutes)+(minutes>=1440?"+":"");
  }
  void PrayerLine(string name,int minutes,double y,double halfWidth,Brush ink,Typeface nameFont,Typeface timeFont,double timeSize){
   double edge=halfWidth-14;
   Label(name,-edge,y,15,ink,nameFont,78,TextAlignment.Left);
   Label(PrayerTime(minutes),edge,y,timeSize,ink,timeFont,68,TextAlignment.Right);
  }
  double SunProgress(out int rise,out int set){
   var place=DayTimes.Get(opt.SunCity);
   var time=place.Local(now);
   place.Solar(time,out rise,out set);
   int minutes=time.Hour*60+time.Minute;
   if(set==rise)return 0;
   if(set>1440&&minutes<set-1440)minutes+=1440;
   if(rise<0&&minutes>=1440+rise)minutes-=1440;
   return Math.Max(0,Math.Min(1,(minutes-rise)/(double)(set-rise)));
  }
  void SunPath(int id){
   int rise,set;
   double progress=SunProgress(out rise,out set);
   if(set==rise||set-rise==1440){
    Label(set==rise?L.T("Полярная ночь","Polar night"):L.T("Полярный день","Midnight sun"),0,0,15,fg,Bold,Math.Min(206,opt.Natural(2).Width-16));return;
   }
   string up=DayTimes.Time((rise+1440)%1440)+(rise<0?"−":"");
   string down=DayTimes.Time(set)+(set>=1440?"+":"");
   ThemeSun(id,up,down,progress,set-rise);
  }
 }
}
