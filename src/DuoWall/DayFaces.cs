using System;
using System.Windows;
using System.Windows.Media;

namespace Duo {
 sealed partial class WidgetFace {
  static readonly string[] RuPrayer={"Фаджр","Зухр","Аср","Магриб","Иша"};
  static readonly string[] EnPrayer={"Fajr","Dhuhr","Asr","Maghrib","Isha"};
  DateTime LocalDay{get{return now.ToUniversalTime().AddHours(3);}}
  void Prayers(int id){
   DateTime t=LocalDay;
   var place=DayTimes.Get(opt.City);
   var names=culture==Russian?RuPrayer:EnPrayer;
   int wait;
   int next=place.Next(t,out wait);
   bool invalid=next<0;
   for(int i=0;i<5;i++)invalid|=place.Prayer(t,i)<0;
   string warning=L.T("Сверьте с Муфтиятом","Check with the Muftiate");
   var classic=id==4||id==9||id==13||id==2;
   var font=classic?Serif:Bold;
   string remaining=wait<0?warning:(wait>=60?wait/60+L.T(" ч "," h "):"")+wait%60+L.T(" мин"," min");
   if(opt.PrayerMode==0){
    Label(place.Name,0,-23,11,fg,Plain);
    if(invalid){Label(warning,0,6,14,accent,Bold);return;}
    Label(names[next%5]+"   "+DayTimes.Time(place.Prayer(next==5?t.AddDays(1):t,next%5)),0,0,24,fg,font);
    Label(L.T("через ","in ")+remaining,0,24,13,accent,Bold);return;
   }
   bool row=opt.PrayerMode==1;
   Label(invalid?warning:next==5?L.T("Завтра · Фаджр ","Tomorrow · Fajr ")+DayTimes.Time(place.Prayer(t.AddDays(1),0)):row?place.Name:names[next]+L.T(" через "," in ")+remaining,0,row?-23:-74,row?11:14,invalid?accent:fg,font);
   if(!row){
    if(!invalid&&next!=5)Label(place.Name,0,-89,10,fg,Plain);
    Line(-88,-56,88,-56,accent,.7);
   }
   for(int i=0;i<5;i++){
    double x=row?41*(i-2):0,y=row?8:-39+i*28;
    bool active=!invalid&&i==next;
    var c=active?accent:fg;
    if(active)dc.DrawRoundedRectangle(Make(35,128,203,185),new Pen(accent,.65),
     new Rect(x-(row?20:95),y-(row?18:13),row?40:190,row?37:26),6,6);
    Label(names[i],x-(row?0:54),y-(row?7:0),row?9.5:15,c,active?Bold:classic?Serif:Plain,row?37:76);
    Label(DayTimes.Time(place.Prayer(t,i)),x+(row?0:58),y+(row?7:0),row?11:16,c,active?Bold:Plain,row?37:65);
   }
  }
  double SunProgress(out int rise,out int set){
   var time=LocalDay;
   DayTimes.Get(opt.City).Solar(time,out rise,out set);
   return Math.Max(0,Math.Min(1,(time.Hour*60.0+time.Minute-rise)/(set-rise)));
  }
  void SunPath(int id){
   int rise,set;
   double progress=SunProgress(out rise,out set);
   int mode=opt.SunMode;
   var font=id==4||id==9||id==13||id==2?Serif:id==6?Heavy:id==12?Script:Bold;
   double y=mode==0?0:mode==1?10:29;
   if(mode==0){
    Label(L.T("Восход","Sunrise")+"  "+DayTimes.Time(rise),-50,y,13,fg,font,93);
    Label(L.T("Закат","Sunset")+"  "+DayTimes.Time(set),50,y,13,fg,font,93);
    Dot(0,0,1.8,accent);return;
   }
   if(mode==2){
    for(int i=0;i<48;i++){
     double a=i/48d,b=(i+1)/48d;
     Line(-92+184*a,14-46*Math.Sin(a*Math.PI),-92+184*b,14-46*Math.Sin(b*Math.PI),a<progress?accent:fg,1);
    }
    double dx=-92+184*progress,dy=14-46*Math.Sin(Math.PI*progress);
    Dot(dx,dy,8,Make(60,253,193,111));Dot(dx,dy,4,accent);
    int duration=set-rise;
    Label(L.T("День ","Day ")+duration/60+L.T(" ч "," h ")+(duration%60).ToString("00")+L.T(" мин"," min"),0,6,15,fg,font,152);
   }else{
    Line(-89,-11,89,-11,fg,1.5);
    Line(-89,-11,-89+178*progress,-11,accent,2.1);
    Dot(-89+178*progress,-11,4,accent);
   }
   Label("↑ "+DayTimes.Time(rise),-73,y,14,fg,font,61);
   Label("↓ "+DayTimes.Time(set),73,y,14,fg,font,61);
   if(mode==1)Label(DayTimes.Time(set-rise),0,y,12,accent,Plain,50);
  }
 }
}
