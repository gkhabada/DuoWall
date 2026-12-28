using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Duo {
 sealed partial class WidgetFace {
  sealed partial class Panel {
   string Title(string value){return culture.TextInfo.ToTitleCase(value);}
   void CamelliaDate(double x,double y,double r){
    for(int i=0;i<8;i++)dot(x+.58*r*Math.Cos(i*Math.PI/4),y+.58*r*Math.Sin(i*Math.PI/4),.52*r,mark);
    dot(x,y,.76*r,mark);
   }
   // The flip theme has inset tiles. Fade them together with the base to avoid
   // stacking two translucent fills. The next prayer stays a foreground marker.
   void FlipBackground(double h,bool data=true,int next=-1){
    if(style!=3||halo)return;
    BeginBackground();
    Background(0,h);
    if(data){
     var tile=TileColor;
     if(owner.part==1&&opt.Format==0){
      for(int i=0;i<2;i++)round(9+i*31,h/2-27,28,54,3,tile);
     }else if(owner.part==2&&opt.SunMode==0){
      for(int i=0;i<2;i++)round(8+108*i,7,100,h-14,3,tile);
     }else if(owner.part==3){
      if(opt.PrayerMode==0)round(8,h*.43,208,h*.57-7,3,tile);
      else{
       double x=6,top=21+(h-190)*.105;
       for(int i=0;i<5;i++){
        double w=ColumnWidths[i];
        if(i!=next){
         if(opt.PrayerMode==1)round(x+1,h*.372,w-2,h*.536,2,tile);
         else round(8,PrayerRow(top,h,false,i)-12,208,24,2,tile);
        }
        x+=w;
       }
      }
     }
    }
    EndBackground();
   }
   static double PrayerRow(double top,double h,bool height,int i){
    return top+(height?30:31)+i*(h-top-(height?55:56))/4;
   }
   void Calendar(double h){
    FlipBackground(h);
    bool height=style==1,swiss=style==2,flip=style==3,kyoto=style==4;
    var day=culture.DateTimeFormat;
    string name=Title(day.GetMonthName(now.Month)),year=now.Year.ToString(culture);
    Typeface font=Poster?din:height?Bold:swiss?starke:flip?din:kyoto?serif:style==6||Continuous||Orbit||Camellia||HoneyMeadow||Elbrus||AuroraIce?Bold:Plain;
    if(opt.Format==0){
     double y=h/2;
     string date=now.Day.ToString("00",culture);
     if(Poster){
      c.DrawEllipse(tint,P(mark,1.2),new Point(40,y),24,24);
      PosterNumber(date[0],32,y,.127);PosterNumber(date[1],48,y,.127);
     }else if(height){
      dot(41,y,24,mark);text(now.Day.ToString(),41,y,23,reverse,Bold,highlight:true);
     }else if(swiss){
      round(9,9,65,h-18,5,red);
      text(now.Day.ToString(),41,y,47,Charcoal,starke,0,62,true);
     }else if(flip){
      for(int i=0;i<2;i++){
       double x=9+i*31;
       text(date[i].ToString(),x+14,y,33,ink,din);
      }
     }else if(kyoto)text(now.Day.ToString(),40,y,37,mark,font);
     else{if(Continuous)round(16,y-24,48,48,13.2,mark);else if(HoneyMeadow)Bloom(40,y,24*1.12,mark);else if(Camellia)CamelliaDate(40,y,24);else dot(40,y,24,mark);text(now.Day.ToString(),40,y,22,reverse,Bold,highlight:true);}
     double left=height?77:swiss?85:flip?80:75;
     text(Title(day.GetDayName(now.DayOfWeek)),left,y-10,style<=3?16:15.2,ink,font,-1,212-left);
     text(name+" "+year,left,y+11,swiss?14:13,soft,swiss?book:flip?din:Plain,-1,212-left);
     return;
    }
    bool week=opt.Format==1;
    var first=new DateTime(now.Year,now.Month,1);
    int weekday=((int)now.DayOfWeek+6)%7,offset=((int)first.DayOfWeek+6)%7;
    int count=DateTime.DaysInMonth(now.Year,now.Month),rows=(count+offset+6)/7;
    var monday=now.Date.AddDays(-weekday);
    string title=name;
    if(week){
     var sunday=monday.AddDays(6);
     bool crosses=monday.Year!=sunday.Year;
     string format=culture==Russian?"d MMM":"MMM d";
     title=monday.ToString(format,culture).TrimEnd('.')+(height&&crosses?" "+monday.Year:"")+" – "+sunday.ToString(format,culture).TrimEnd('.');
     year=crosses&&!height?monday.Year+"/"+sunday.ToString("yy",culture):sunday.Year.ToString();
    }
    double cy=week?h*.215:(swiss?23:22)+(h-190)*.17,head=week?h*(flip?.477:.49):cy+24;
    if(Elbrus){
     text(title,16,cy,16,mark,Bold,-1,134);text(year,208,cy,13.4,ink,Plain,1);
    }else if(HoneyMeadow||SoftDial)text(title+"   "+year,112,cy,15,ink,Bold,0,160);
    else if(Camellia)text(title+"   "+year,112,cy,14.4,ink,Bold,0,180);
    else if(height||style==5||Orbit)text(title+(height&&week&&monday.Year!=monday.AddDays(6).Year?" ":"  ")+year,112,cy,15,ink,Bold,0,196);
    else if(Poster){
     text(title.ToUpper(culture),16,cy,15.5,ink,din,-1,136);
     text(year,208,cy,13,mark,din,1,50);
    }else if(LandscapePanel){
     text(title,16,cy,16,ink,Bold,-1,131);
     text(year,208,cy,13,Dotted?mark:soft,Dotted?Bold:Plain,1);
    }else{
     text(title,kyoto||style==6?16:15,cy,swiss?17:16,ink,font,-1,kyoto||style==6?131:134);
     text(year,kyoto||style==6?208:209,cy,13,flip&&!dark?B("#A52E0B"):soft,swiss?book:flip?din:Plain,1);
     if(flip)line(15,cy+11,209,cy+11,Rule,.8);
     if(swiss)line(15,cy+11,209,cy+11,ink,1.1);
    }
    double firstY=head+(height?22:21),step=(h-(height?24:23)-firstY)/(rows-1);
    double pitch=height?27.25:swiss?27.35:flip?27.9:27.55;
    for(int j=0;j<7;j++){
     double x=112+(j-3)*pitch;
     bool picked=week&&j==weekday&&flip;
     if(picked){
      round(x-12.8,h*.34,25.6,h*.544,2,red);
      line(x-12,h*.612,x+12,h*.612,B(dark?"#26FFFFFF":"#29141619"),.65);
     }
     string dayName=Title(day.GetAbbreviatedDayName((DayOfWeek)((j+1)%7)).TrimEnd('.'));
     text(dayName,x,head,swiss||style>=5?11.3:flip&&week?11.2:11,picked?coal:soft,height?Bold:swiss?book:flip?din:Plain,0,25,picked);
    }
    for(int j=0;j<(week?7:count);j++){
     int slot=week?j:j+offset;
     double x=112+(slot%7-3)*pitch,y=week?h*(height?.753:swiss?.758:flip?.731:.746):firstY+(slot/7)*step;
     bool active=week?j==weekday:j+1==now.Day;
     if(active){
      double r=week?(height?11.3:swiss?11.2:11.4):Math.Min(flip?11.4:11.25,step*(height?.475:.46));
      if(Poster)c.DrawEllipse(tint,P(mark,1.2),new Point(x,y),r,r);
      else if(HoneyMeadow)Bloom(x,y,r*1.12,mark);
      else if(Camellia)CamelliaDate(x,y,week?10.3:Math.Min(10.1,r));
      else if(Dotted)dot(x,y,week?10.3:Math.Min(10.1,r),mark);
      else if(Continuous)round(x-r,y-r,2*r,2*r,r*.55,mark);
      else if(height||style>=5)dot(x,y,r,mark);
      else if(swiss)round(x-11.65,y-r,23.3,2*r,5,red);
      else if(kyoto)round(x-r,y-r,2*r,2*r,3,mark);
      else if(!week)round(x-12.1,y-r,24.2,2*r,4,red);
     }
     var date=week?monday.AddDays(j):first.AddDays(j);
     double size=height?(week?13:12.75):flip?(week?13.3:13):kyoto&&!week?12.85:13.2;
     text(date.Day.ToString(),x,y,size,active&&!Poster?reverse:date.Month!=now.Month&&style<=2?soft:ink,
      swiss?(active?starke:book):flip?(active&&!week?Bold:din):active?Bold:kyoto?serif:Plain,highlight:active&&!Poster);
    }
   }
   Brush Rule{get{return B(dark?"#41464C":"#C9C1B5");}}
   Brush TileColor{get{return B(dark?"#2B2F35":"#E6DFD2");}}
   void SunIcon(double x,double y,bool east){
    if(style==4){
     begin(x,y);
     c.PushClip(new RectangleGeometry(new Rect(-10,-10,20,10)));
     if(east)dot(0,0,6.6,mark);else c.DrawEllipse(null,P(mark,1.3),new Point(),6,6);
     end();line(-9,2,9,2,mark,1.15);line(-5,5,5,5,mark,1.05);end();
    }else if(style>=5){
     Brush glyph=style==6?(east?HourColor:MinuteColor):mark;
     begin(x,y+3);
     c.PushClip(new RectangleGeometry(new Rect(-10,-10,20,10)));
     c.DrawEllipse(null,P(glyph,1.6),new Point(),5.3,5.3);
     end();line(-9,.25,9,.25,glyph,1.5);line(-5,3.6,5,3.6,glyph,1.25);
     double dir=east?-1:1;
     line(0,-12,0,-8,glyph,1.35);
     for(int i=-1;i<=1;i+=2){line(0,-10+dir*2.5,i*2.7,-10-dir*.22,glyph,1.4);line(i*6,-5.7,i*7.7,-7.4,glyph,1.2);}
     end();
    }else{
     begin(x,y);
     line(-9,6,9,6,mark,1.2);line(-5.4,8.5,5.4,8.5,mark,1);
     c.PushClip(new RectangleGeometry(new Rect(-10,-5,20,10)));
     c.DrawEllipse(null,P(mark,1.25),new Point(0,6),5.4,5.4);end();
     line(-8,1,-6.8,2.2,mark,1.15);line(8,1,6.8,2.2,mark,1.15);
     double k=east?1:-1;
     line(0,-10,0,-2.8,mark,1.2);
     line(0,-6.4-3.6*k,-2.9,-6.4-.7*k,mark,1.2);
     line(0,-6.4-3.6*k,2.9,-6.4-.7*k,mark,1.2);end();
    }
   }
   static Point ArcPoint(double t,double h){return new Point(20+184*t,h*(.615-.425*Math.Sin(t*Math.PI)));}
   void LandscapeArc(double h,double progress){
    if(Continuous||HoneyMeadow||SoftDial){
     var arc=new StreamGeometry();
     using(var g=arc.Open()){
      g.BeginFigure(ArcPoint(0,h),true,false);
      for(int i=1;i<=80;i++)g.LineTo(ArcPoint(i/80.0,h),true,false);
     }
     c.DrawGeometry(AuroraIce?Fade(dark?"#668DFCEB":"#6217CFC8","#002DC9FF"):Surf?Fade(dark?"#6FF4A578":"#82FC9D72","#00CDA556"):HoneyMeadow?Fade(dark?"#6FEEC741":"#A2FFDB75","#00CDA556"):Crescent?Fade(dark?"#48E7BA66":"#41C6984A","#00CDA556"):Fade(dark?"#60F58A22":"#63FFAD40","#00F99210"),P(edge,2.45),arc);
    }else{
     for(int i=0;i<=40;i++){var pt=ArcPoint(i/40.0,h);dot(pt.X,pt.Y,1.35,edge);}
    }
    var past=new StreamGeometry();
    using(var g=past.Open()){
     g.BeginFigure(ArcPoint(0,h),false,false);
     for(int i=1;i<=20;i++)g.LineTo(ArcPoint(progress*i/20.0,h),true,false);
    }
    c.DrawGeometry(null,P(mark,Continuous||HoneyMeadow||SoftDial?3:2),past);
   }
   void Sun(double h){
    int rise,set;
    double p=owner.SunProgress(out rise,out set);
    FlipBackground(h,set!=rise&&set-rise!=1440);
    if(set==rise||set-rise==1440){
     text(set==rise?L.T("Полярная ночь","Polar night"):L.T("Полярный день","Midnight sun"),112,h/2,15,ink,Bold,0,195);return;
    }
    string up=DayTimes.Time((rise+1440)%1440)+(rise<0?"−":"");
    string down=DayTimes.Time(set)+(set>=1440?"+":"");
    bool height=style==1,swiss=style==2,flip=style==3,kyoto=style==4;
    int mode=opt.SunMode;
    if(mode==0){
     for(int j=0;j<2;j++){
      bool east=j==0;
      double x=height||swiss?56+112*j:flip?58+108*j:59+106*j;
      string time=east?up:down;
      if(height){
       if(h>=88){SunIcon(x,h*.28,east);text(time,x,h*.635,20,ink,Bold);}
       else{SunIcon(east?26:149,h/2,east);text(time,east?45:207,h/2,15.4,ink,Bold,east?-1:1,57);}
      }else if(flip){
       SunIcon(h>=80?x:x-30,h>=80?h*.27:h/2,east);
       text(time,h>=80?x:x+12,h>=80?h*.64:h/2,h>=80?21:16.3,ink,din,0,64);
      }else{
       bool large=swiss?h>84:h>=82;
       if(large)SunIcon(x,h*(swiss?.228:.22),east);
       text(east?L.T("Восход","Sunrise"):L.T("Закат","Sunset"),x,h*(large?(swiss?.465:.433):swiss?.30:.305),11.5,soft,swiss?book:Plain);
       text(time,x,h*(large?(swiss?.708:.69):swiss?.68:.67),swiss?(h>=73?22:17):(h>=73?19:16),ink,Poster?din:swiss?starke:kyoto?serif:style==6||Continuous||Orbit||Camellia||HoneyMeadow||Elbrus||AuroraIce?Bold:Plain);
      }
     }
     return;
    }
    double sy=(h-36)*.48,xp=20+p*184;
    if(mode==1){
     if(LandscapePanel||Camellia||HoneyMeadow||SoftDial){
      if(Dotted||Camellia){
       for(int j=0;j<=36;j++){
        double x=20+j*184.0/36;
        line(x,sy-4,x,sy+4,x<=xp?mark:edge,1.8);
       }
      }else{
       line(20,sy,204,sy,edge,HoneyMeadow||SoftDial?3:5);line(20,sy,xp,sy,mark,HoneyMeadow||SoftDial?3:5);
      }
      dot(xp,sy,8,tint);dot(xp,sy,5,mark);
     }else if(style==6){
      line(20,sy,204,sy,MinuteRest,4);line(20,sy,xp,sy,HourColor,4);
      dot(xp,sy,8,tint);dot(xp,sy,5,HourColor);
     }else if(flip){
      var rule=Rule;
      for(int i=0;i<34;i++){
       double x=18+188*i/33.0;
       round(x-1.8,sy-7,3.6,14,.7,x<=xp?red:rule);
      }
     }else if(swiss){
      sy=(h-34)*.46;xp=18+188*p;
      line(18,sy,206,sy,edge,1.55);line(18,sy,xp,sy,red,1.8);
      for(int j=0;j<13;j++)line(18+j*188/12.0,sy-3,18+j*188/12.0,sy+3,ink,.85);
      dot(xp,sy,6,red);dot(xp,sy,2,Charcoal);
     }else{
      line(20,sy,204,sy,edge,Poster||Orbit||Elbrus?1.5:height?3:kyoto?1.2:2);line(20,sy,xp,sy,mark,Poster||Orbit||Elbrus?2:height?3:kyoto?2.4:2.5);
      if(height)for(int j=0;j<=4;j++)dot(20+46*j,sy,1.4,soft);
      if(!kyoto)dot(xp,sy,height?9:8,tint);
      dot(xp,sy,kyoto?6:5,mark);if(height)dot(xp,sy,2.25,reverse);
     }
    }else{
     if(LandscapePanel||Camellia||HoneyMeadow||SoftDial){
      LandscapeArc(h,p);
     }else if(flip){
      for(int j=0;j<=42;j++){
       double t=j/42.0;var pos=ArcPoint(t,h);dot(pos.X,pos.Y,1.36,t<=p?red:edge);
      }
     }else{
      var arc=new StreamGeometry();
      using(var g=arc.Open()){g.BeginFigure(ArcPoint(0,h),height,false);for(int i=1;i<=80;i++)g.LineTo(ArcPoint(i/80.0,h),true,false);}
      if(height)c.DrawGeometry(Fade(dark?"#50A3F4FB":"#420997DB","#00000000"),null,arc);
      c.DrawGeometry(null,P(style==6?MinuteColor:edge,height?1.2:swiss?2:kyoto?1.15:style==6?2.5:Poster||Orbit||Elbrus?1.3:1.25),arc);
      var past=new StreamGeometry();
      using(var g=past.Open()){g.BeginFigure(ArcPoint(0,h),false,false);for(int i=1;i<=20;i++)g.LineTo(ArcPoint(p*i/20.0,h),true,false);}
      c.DrawGeometry(null,P(style==6?HourColor:mark,height?1.8:swiss?2.45:style==6?3.25:Poster||Orbit||Elbrus?2:1.85),past);
     }
     sy=ArcPoint(p,h).Y;
     if(swiss)round(xp-5,sy-5,10,10,4,mark);
     else if(Camellia){
      dot(xp,sy,9,tint);Flower(xp,sy,9,false);dot(xp,sy,2.4,B("#F8F9FF"));
     }else if(Poster||HoneyMeadow||Elbrus){
      dot(xp,sy,9,tint);RaySun(xp,sy,10,mark);dot(xp,sy,2.4,B("#F8F9FF"));
     }else if(style==6||LandscapePanel||Orbit||SoftDial){
      dot(xp,sy,9,tint);dot(xp,sy,LandscapePanel||Orbit||SoftDial?6:5.25,LandscapePanel||Orbit||SoftDial?glow:HourColor);dot(xp,sy,2.4,B("#F8F9FF"));
     }else{
      if(!flip)dot(xp,sy,9,tint);
      dot(xp,sy,style<=3?5:5.5,flip?red:mark);
      if(height)dot(xp,sy,2.25,reverse);
      if(style==5)dot(xp-1,sy-1.6,1.55,B("#93FFFFFF"));
     }
     int minutes=set-rise;
     string length=minutes/60+L.T(" ч "," h ")+(minutes%60).ToString("00")+L.T(" мин"," min");
     text(length,112,h*(flip?.429:style<=2?.435:.434),flip?15:HoneyMeadow||SoftDial?14.7:14.4,ink,flip||Poster?din:kyoto?serif:Surf?Plain:Bold,0,111);
     text(L.T("Световой день","Daylight"),112,h*(flip?.594:style<=2?.598:.596),style<=2?10.4:flip?10.5:10.6,soft,flip?din:Plain);
    }
    double y=h-(style<=2?(swiss&&mode==1?22:24):23);
    SunIcon(flip?25:style<=2?26:27,y,true);SunIcon(style<=2?(swiss&&mode==1?148:149):flip?144:141,y,false);
    double size=style<=2?(swiss&&mode==1?16:15.4):flip?16.4:HoneyMeadow||SoftDial?16.8:15.8;
    var font=swiss&&mode==1?starke:flip?din:kyoto?serif:Bold;
    text(up,style<=2?45:43,y,size,ink,font,-1,62);text(down,style<=2&&!(swiss&&mode==1)?207:208,y,size,ink,font,1,55);
   }
   static readonly double[] ScaleColumns={43,39,35,51,36};
   static readonly double[] ColumnWidths={46,40,35.5,53.5,37};
   void Prayer(double h){
    var place=DayTimes.Get(opt.City);
    DateTime local=place.Local(now);
    if(!place.Covers(local)){
     FlipBackground(h,false);
     text(place.Name,112,h/2-12,13,ink,Bold,0,192);
     text(L.T("Нет данных на эту дату","No data for this date"),112,h/2+10,13,ink,Bold,0,196);return;
    }
    int delay;
    int index=place.Next(local,out delay);
    int due=local.Hour*60+local.Minute+delay;
    bool invalid=index<0,carry=index==4&&due!=place.Prayer(local,4);
    var names=culture==Russian?RuPrayer:EnPrayer;
    for(int i=0;i<5;i++)invalid|=place.Prayer(local,i)<0;
    bool single=opt.PrayerMode==0,row=opt.PrayerMode==1;
    bool height=style==1,swiss=style==2,flip=style==3,kyoto=style==4;
    var heading=swiss?starke:flip?din:kyoto?serif:Bold;
    string wait=invalid?(place.Prayer(local,4)>=0&&local.TimeOfDay.TotalMinutes>=place.Prayer(local,4)&&!place.Covers(local.AddDays(1))?
     L.T("Нет данных на завтра","No data for tomorrow"):L.T("Сверьте с Муфтиятом","Check with the Muftiate")):
     L.T("через ","in ")+(delay>=60?delay/60+L.T(" ч "," h "):"")+(delay%60).ToString("00")+L.T(" мин"," min");
    FlipBackground(h,!single||!invalid,invalid||carry?-1:index);
    if(single&&invalid){
     text(place.Name,112,h*.32,14,ink,heading,0,190);text(wait,112,h*.66,13,ink,Bold,0,196);return;
    }
    if(!single&&!invalid&&(index==5||carry))wait=(index==5?L.T("Завтра · ","Tomorrow · "):"")+names[index%5]+" "+DayTimes.Time(due);
    double top=single||row?h*(style>=6?.235:single&&height?.25:.22):21+(h-190)*.105;
    double left=swiss||flip?15:16;
    double maxWait=invalid||(!single&&index==5)?116:101;
    text(Poster?place.Name.ToUpper(culture):place.Name,left,top,swiss?13.4:height?14.5:HoneyMeadow||SoftDial?14.7:14.4,ink,Poster?din:Surf?Plain:heading,-1,185-maxWait);
    text(wait,224-left,top,11.8,soft,swiss?book:flip?din:Plain,1,maxWait);
    if(single){
     if(swiss)dot(20,h*.664,5,red);
     if(LandscapePanel||Poster||Orbit||Camellia||HoneyMeadow||PanoramaPanel||AuroraIce)RaySun(21,h*.655,8.5,mark);
     else if(style==6)dot(21,h*.655,5,mark);
     else if(style>=4)dot(20,h*.655,4.4,mark);
     Brush key=height?mark:flip?B(dark?"#FF8763":"#A52E0B"):ink;
     text(names[index%5],LandscapePanel||Poster||Orbit||Camellia||HoneyMeadow||PanoramaPanel||AuroraIce?36:swiss?34:height||flip?16:33,h*(height?.68:swiss?.669:.655),20,key,Surf?Plain:heading,-1,94);
     text(DayTimes.Time(due)+(index==4&&due>=1440?"+":""),flip?207:208,h*(height?.676:swiss?.669:.655),style<=3?23:22,swiss||flip||style==6&&!dark?ink:mark,Poster?din:heading,1,77);
     return;
    }
    if(flip&&!row)line(15,top+11,209,top+11,Rule,.8);
    if(swiss&&!row)line(15,top+13,209,top+13,ink,1.2);
    bool compact=style>=6;
    double x=compact?10:6;
    for(int i=0;i<5;i++){
     bool next=!invalid&&!carry&&index==i;
     string time=PrayerTime(place.Prayer(local,i));
     if(row){
      double w=(compact?ScaleColumns:ColumnWidths)[i],mid=x+w/2;
      if(flip&&next)round(x+1,h*.372,w-2,h*.536,2,red);
      else if(next){
       if(Poster||Orbit)c.DrawRoundedRectangle(tint,P(mark,1.1),new Rect(x+.5,h*.373,w-1,h*.527),Orbit?6:9,Orbit?6:9);
       else if(compact)round(x+1,h*.393,w-2,h*.478,HoneyMeadow||SoftDial?13:Continuous?12:Dotted||Camellia||Elbrus?7:10,mark);
       else if(style<=2)round(x,h*.392,w,h*.504,height?14:5,mark);
       else round(x,h*.373,w,h*.527,kyoto?4:11,mark);
      }
      Brush color=next&&!Poster&&!Orbit?reverse:ink;
      text(names[i],mid,h*(style<=2?.532:flip?.516:compact?.518:.515),height?11.35:swiss?11.5:flip?11.4:compact?11.45:11.55,color,
       next?(swiss?starke:Bold):swiss?book:flip?din:Plain,0,w-(flip?4:3),next&&!Poster&&!Orbit);
      text(time,mid,h*(style<=2?.748:flip?.758:compact?.742:.755),height?12.25:style<=3?12.6:compact?12.45:12.55,color,swiss?starke:flip?din:compact&&!next?Plain:Bold,0,w-(flip?3:2),next&&!Poster&&!Orbit);
      x+=w;
     }else{
      double y=PrayerRow(top,h,height,i);
      if(flip&&next)round(8,y-12,208,24,2,red);
      else if(next){
       if(Poster||Orbit)c.DrawRoundedRectangle(tint,P(mark,1),new Rect(9,y-12,206,24),Orbit?7:12,Orbit?7:12);
       else if(Camellia){round(11,y-12,202,24,7,mark);dot(20,y,2,reverse);}
       else if(compact)round(11,y-12,202,24,HoneyMeadow||SoftDial?12:Dotted||Elbrus?7:9,mark);
       else if(swiss||kyoto)dot(swiss?15:16,y,swiss?4.2:4.3,mark);
       else round(height?8:9,y-13,height?208:206,26,height?13:11,mark);
      }
      Brush color=next&&!swiss&&!kyoto&&!Poster&&!Orbit?reverse:ink;
      text(names[i],swiss||kyoto||Dotted||Camellia?27:flip?16:compact?20:18,y,14,color,next?(swiss?starke:Bold):swiss?book:flip?din:kyoto?serif:Plain,-1,95,next&&!swiss&&!kyoto&&!Poster&&!Orbit);
      text(time,compact?204:height||style>=4?206:208,y,14,color,kyoto?(next?Bold:serif):style>=5&&!next?Plain:heading,1,75,next&&!swiss&&!kyoto&&!Poster&&!Orbit);
     }
    }
   }
  }
 }
}
