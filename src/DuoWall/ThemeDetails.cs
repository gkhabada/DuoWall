using System;
using System.Windows;
using System.Windows.Media;

namespace Duo {
 sealed partial class WidgetFace {
  string Capital(string s){return culture.TextInfo.ToUpper(s.Substring(0,1))+s.Substring(1);}
  static string Spaced(string s){
   return string.Join("\u2009",Array.ConvertAll(s.ToCharArray(),c=>c.ToString()));
  }
  void DateOnly(int id){
   string weekday=Capital(culture.DateTimeFormat.GetDayName(now.DayOfWeek));
   string monthName=now.ToString("MMMM",culture);
   string stamp=now.ToString(culture==Russian?"d MMMM":"MMMM d",culture);
   string day=now.Day.ToString();
   switch(id){
    case 1:
     Label(Spaced((weekday+",  "+stamp).ToUpper(culture)),0,0,15,fg,Bold,204);break;
    case 2:
     Label(monthName.ToUpper(culture),0,-60,14,fg,Bold,132);
     Label(day,0,-8,83,fg,Heavy,132);Label(weekday,0,55,18,fg,Bold,136);break;
    case 4:
     Label(day,0,-76,22,fg,Serif,38);
     string upper=monthName.ToUpper(culture);
     for(int i=0;i<upper.Length;i++)
      Label(upper[i].ToString(),0,-48+(i+.5)*98/upper.Length,11,fg,Bold,33);
     dc.DrawRectangle(accent,null,new Rect(-15,59,30,26));
     Label(culture.DateTimeFormat.GetAbbreviatedDayName(now.DayOfWeek).ToUpper(culture),0,72,12,markerInk,Bold,26);
     break;
    case 8:
     Label(day,-61,-2,55,fg,Serif,77);Line(-14,-32,-14,32,fg,1);
     Label(weekday.ToUpper(culture),47,-15,14,accent,Bold,107);
     Label(now.ToString("MMM yyyy",culture).ToUpper(culture),47,14,14,fg,Bold,107);break;
    case 9:
     Label(stamp,0,archPair?-25:-13,16,accent,Serif,135);
     Label(weekday.ToUpper(culture),0,archPair?6:15,11,fg,Bold,166);
     if(archPair){Dot(-68,-25,2,accent);Dot(68,-25,2,accent);}break;
    case 10:
     Label(weekday,-88,0,13,fg,Bold,63);Label(stamp,80,0,13,fg,Bold,79);break;
    case 12:
     Label(weekday,0,-18,44,fg,Italic,210);
     Label(Spaced((stamp+"  "+now.Year).ToUpper(culture)),0,22,14,fg,Bold,207);break;
    default:
     Label(weekday+", "+stamp,0,0,id==5?21:18,fg,id==7?Serif:Bold,201);break;
   }
  }
  void ThemeCalendar(int id,bool dark){
   if(opt.Format==0){DateOnly(id);return;}
   bool week=opt.Format==1;
   int weekday=((int)now.DayOfWeek+6)%7;
   int first=((int)new DateTime(now.Year,now.Month,1).DayOfWeek+6)%7;
   int count=DateTime.DaysInMonth(now.Year,now.Month);
   int rows=(first+count+6)/7;
   var type=id==4||id==9||id==12?Serif:Bold;
   var chosen=accent;
   var selectedInk=markerInk;
   double height=opt.Natural(1).Height;
   bool header=!week||id==6||height>=90;
   if(header){
    string month=Capital(culture.DateTimeFormat.GetMonthName(now.Month));
    double y=week?-30:id==14?-77:-72;
    if(id==14||id==6){
     Label(month,-40,y,id==14?20:16,id==14?accent:fg,Bold,111);
     Label(now.Year.ToString(),65,y,14,fg,Plain,51);
    }else Label(month+"  "+now.Year,0,y,16,fg,type,186);
   }
   // Leave room for the first and last day inside rounded week cards.
   double step=!week||id==13||id==14?27:id==5||id==15||id==3?28:30;
   for(int i=0;i<7;i++){
    double x=(i-3)*step;
    string name=culture.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)((i+1)%7)).TrimEnd('.');
    if(week){
     bool today=i==weekday;
     double y=header?12:0;
     if(id==3)dc.DrawRoundedRectangle(today?chosen:dark?Ivory:Tile,null,new Rect(x-13,-11,26,22),4,4);
     else if(today&&id==6)Dot(x,y+8,12,chosen);
     else if(today)dc.DrawRoundedRectangle(chosen,null,new Rect(x-13,y-21,26,42),13,13);
     Brush c=today?selectedInk:fg;
     Label(name,x,y-(id==3?6:id==6?14:9),id==3?8:10,id==6?fg:c,Plain,25);
     Label(now.AddDays(i-weekday).Day.ToString(),x,y+(id==3?5:8),id==3?10:14,c,type,25);
    }else Label(name,x,-45,10.5,fg,Plain,24);
   }
   if(week)return;
   double dy=(id==14?133.0:id==6?120.0:115.0)/rows;
   for(int i=0;i<count;i++){
    int cell=i+first;
    double x=(cell%7-3)*27,y=(id==6?-35:-33)+dy*(cell/7+.5);
    bool today=i+1==now.Day;
    bool ring=today&&id==6;
    if(ring){
     double radius=Math.Min(11,dy/2);
     dc.DrawEllipse(null,new Pen(dark?Strong[4]:RingMinutes,2),new Point(x,y),radius,radius);
    }
    else if(today)Dot(x,y,Math.Min(11,dy*.48),chosen);
    Label((i+1).ToString(),x,y,13,today&&!ring?selectedInk:fg,today?Bold:type,24);
   }
  }
  void NextPrayer(int id,string city,string name,string time,string remaining){
   string wait=L.T("через ","in ")+remaining;
   if(id==1){
    Label(name+"   "+time,0,-10,21,fg,Bold,201);
    Label(city+"   /   "+wait,0,16,13,fg,Plain,198);return;
   }
   if(id==3){
    Label(name.ToUpper(culture),0,-16,13,accent,Bold,185);
    Label(time,0,10,26,fg,Plain,192);return;
   }
   if(id==4){
    Label(name+"    "+time,0,0,22,fg,Serif,191);return;
   }
   if(id==7){
    IconMoon(-92,0,accent);
    Label(name+"  "+time,-21,0,16,fg,Bold,108);
    Label(wait,73,0,12,accent,Plain,68);return;
   }
   if(id==8){
    IconMoon(-88,0,accent);
    Label(name.ToUpper(culture),-24,0,13,fg,Bold,84);Label(time,61,0,20,fg,Plain,73);return;
   }
   if(id==13||id==15){
    IconMoon(id==15?-39:0,id==15?-26:-39,accent);
    Label(name,id==15?16:0,id==15?-26:-15,14,fg,Bold,id==15?80:127);
    Label(time,0,7,25,fg,id==13?Serif:Thin,128);
    Label(wait,0,33,12,fg,Plain,124);return;
   }
   if(id==6)Dot(-78,0,22,MinuteTrack);
   IconMoon(-78,0,id==6?Cyan:accent);
   if(id==5||id==10){
    Label(name+"  "+time,16,0,20,fg,Bold,151);
    return;
   }
   var font=id==12?Serif:Bold;
   if(id==2){
    Label(name,-22,-12,14,fg,font,82);Label(time,-22,10,20,fg,font,82);
    Label(remaining,62,3,14,fg,Bold,73);return;
   }
   bool top=id==6||id==12;
   Label(name+"  "+time,18,top?10:-10,20,fg,font,150);
   Label(wait,18,top?-13:13,13,fg,Plain,150);
  }
  void PrayerHighlight(int id,Rect bounds){
   double radius=id==4?2:id==8?3:id==13||id==14?12:6;
   dc.DrawRoundedRectangle(accent,null,bounds,radius,radius);
  }
  void ThemeList(int id,string title,string city,string[] names,DayTimes place,DateTime t,int active){
   bool portal=id==9,panorama=id==14;
   var type=portal||id==4||id==12?Serif:Bold;
   if(portal){
    IconMoon(0,-103,accent);
    Label(city,0,-69,20,fg,Serif,159);
    Label(title,0,-36,13,accent,Bold,175);
   }else if(panorama){
    IconMoon(-76,-78,accent);Label(city,13,-78,17,fg,Bold,142);
    if(active<0)Label(title,0,-54,12,fg,Plain,178);
   }else{
    Label(city,0,-79,14,fg,type,166);
    Label(title,0,-55,13,fg,Plain,183);
   }
   for(int i=0;i<5;i++){
    double y=portal?-2+i*28:panorama?(active<0?-25+i*29:-42+i*31):-26+i*25;
    bool current=active==i;
    Brush text=current?markerInk:fg;
    if(current)PrayerHighlight(id,new Rect(-88,y-12,176,24));
    int minutes=place.Prayer(t,i);
    Label(names[i],-46,y,15,text,type,78);
    Label(DayTimes.Time(minutes)+(minutes>=1440?"+":""),51,y,15,text,Bold,68);
   }
  }
  static Geometry SunCurve(double w,double h){
   var g=new StreamGeometry();
   using(var c=g.Open()){
    c.BeginFigure(new Point(-w/2,0),false,false);
    for(int i=1;i<=64;i++)c.LineTo(new Point(-w/2+w*i/64,-h*Math.Sin(i*Math.PI/64)),true,false);
   }
   g.Freeze();return g;
  }
  const double GoldenHeight=67;
  static readonly Geometry GoldenArc=SunCurve(320,GoldenHeight),IceArc=SunCurve(126,39),RegularArc=SunCurve(175,42);
  static readonly Geometry Pointer=Shape("M-5 -3 H5 L0 5Z");
  static readonly Geometry HalfSun=Shape("M-8 2 A8 8 0 0 1 8 2Z");
  static readonly Geometry HillClip=ClipHills();
  static Geometry ClipHills(){
   var g=new RectangleGeometry(new Rect(-109,-109,218,218),44,44);g.Freeze();return g;
  }
  void ThemeSun(int id,string up,string down,double progress,int duration){
   if(opt.SunMode==2){
    if(id==14){
     dc.PushClip(HillClip);
     Dot(-75+150*progress,16-61*Math.Sin(progress*Math.PI),36,Butter);
     dc.DrawGeometry(HorizonBack,null,BackHills);dc.DrawGeometry(HorizonFront,null,FrontHills);dc.Pop();
     Label(L.T("Солнце","Sun"),-45,-78,17,fg,Bold,90);
     Label("↑ "+up,-47,68,17,opt.Colors[2]==2||fg==Dark?White:fg,Bold,85);
     Label("↓ "+down,47,68,17,opt.Colors[2]==2||fg==Dark?White:fg,Bold,85);return;
    }
    bool wide=id==7,narrow=id==15;
    double width=wide?320:narrow?126:175,height=wide?GoldenHeight:narrow?39:42;
    double y=wide?25:8,x=width*(progress-.5),dy=y-height*Math.Sin(Math.PI*progress);
    dc.PushTransform(new TranslateTransform(0,y));
    dc.DrawGeometry(null,new Pen(accent,1.3),wide?GoldenArc:narrow?IceArc:RegularArc);dc.Pop();
    Dot(x,dy,wide?9:8,Glow);Dot(x,dy,wide?5:4,accent);
    double labelX=wide?153:narrow?42:70;
    Label(wide||narrow?up:"↑ "+up,-labelX,wide?41:30,wide?12:14,fg,Bold,wide?52:60);
    Label(wide||narrow?down:"↓ "+down,labelX,wide?41:30,wide?12:14,fg,Bold,wide?52:60);
    if(!narrow){
     string daylight=L.T("День ","Day ")+duration/60+L.T(" ч "," h ")+(duration%60).ToString("00")+L.T(" мин"," min");
     Label(wide?daylight.ToUpper(culture):daylight,0,wide?-10:4,wide?10:13,wide?accent:fg,Bold,wide?130:115);
    }
    return;
   }
   if(id==9){
    IconSun(0,0,accent);
    Label(up,-63,0,19,fg,Serif,74);Label(down,63,0,19,fg,Serif,74);
   }
   if(opt.SunMode==1&&id!=8){
    dc.PushTransform(new TranslateTransform(id==13||id==9?0:-78,id==13?-35:0));
    Ring(16,progress,fg==Dark||opt.Colors[2]==2?EdgeShade:Hinge,accent,2);
    dc.Pop();
   }
   if(id==9)return;
   if(id==13&&opt.SunMode==1){
    IconSun(0,-35,fg);Label("↑ "+up,0,-4,18,fg,Bold,105);Label("↓ "+down,0,23,18,fg,Bold,100);return;
   }
   if(id==6)Dot(-78,0,14,HourTrack);
   if(id==4)Dot(-78,0,10,accent);
   else if(id==5||id==6||id==10||id==12){
    var sunInk=id==6?Apricot:accent;
    dc.PushTransform(new TranslateTransform(-78,0));
    dc.DrawGeometry(sunInk,null,HalfSun);
    Line(-12,6,12,6,sunInk,1.5);
    for(int ray=-2;ray<=2;ray++)Ray(ray*.7,10,12,sunInk,1.4);
    dc.Pop();
   }else if(id!=8||opt.SunMode!=1)IconSun(-78,0,accent);
   if(id==2&&opt.SunMode==1){
    Label(L.T("Восход","Rise"),-22,-12,12,fg,Plain,62);
    Label(L.T("Закат","Set"),58,-12,12,fg,Plain,62);
    Label(up,-22,8,17,fg,Bold,67);Label(down,58,8,17,fg,Bold,67);return;
   }
   if(opt.SunMode==1&&(id==6||id==12)){
    Label(id==12?L.T("Восход и закат","Sunrise and sunset"):L.T("Световой день","Daylight")+"  "+DayTimes.Time(duration),22,-12,12,fg,Plain,147);
    Label(up+" – "+down,22,9,18,fg,id==12?Serif:Bold,147);return;
   }
   if(id==8&&opt.SunMode==1){
    for(int i=0;i<=28;i++)Line(-91+6.5*i,-7,-91+6.5*i,i%4==0?-17:-12,fg,1);
    dc.PushTransform(new TranslateTransform(-91+182*progress,-22));
    dc.DrawGeometry(accent,null,Pointer);dc.Pop();
    Label(up,-66,11,15,fg,Bold,59);Label(down,66,11,15,fg,Bold,59);return;
   }
   Label(up+"  –  "+down,19,0,id==1?22:20,fg,id==4?Serif:id==1?Thin:Bold,151);
  }
 }
}
