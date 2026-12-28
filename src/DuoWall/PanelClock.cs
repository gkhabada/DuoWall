using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Duo {
 sealed partial class WidgetFace {
  sealed partial class Panel {
   // Offsets always refer to HH:mm:ss, including a seconds-only label.
   void Time(string value,int offset,double x,double y,double size,Brush color,Typeface font,double limit=224,int align=0,bool crystal=false){
    var t=new FormattedText(value,culture,FlowDirection.LeftToRight,font,size,color,1);
    double k=Math.Min(1,limit/t.Width);
    begin(x,y);c.PushTransform(new ScaleTransform(k,k));
    double start=align<0?0:-t.Width/2;
    bool changing=false;
    if(owner.digits!=null)for(int j=0;j<value.Length&&j+offset<owner.digits.Previous.Length;j++)
     if(value[j]>='0'&&value[j]<='9'&&value[j]!=owner.digits.Previous[j+offset])changing=true;
    if(!changing){
     if(crystal)Numeral(value,0,0,size,color);
     else text(value,0,0,size,color,font,align);
    }else{
     for(int i=0;i<value.Length;i++){
      var r=t.BuildHighlightGeometry(new Point(start,0),i,1).Bounds;
      double center=r.Left+r.Width/2;
      if(value[i]<'0'||value[i]>'9'||offset+i>=owner.digits.Previous.Length){
       text(value[i].ToString(),center,0,size,color,font);continue;
      }
      owner.DrawCell(value[i],offset+i,new Rect(r.Left,-size*.49,r.Width,size*.98),ch=>{
       if(crystal)Numeral(ch.ToString(),center,0,size,color);
       else text(ch.ToString(),center,0,size,color,font);
      });
     }
    }
    end();end();
   }
   void Numeral(string s,double x,double y,double sz,Brush color){
    if(halo||opt.Colors[0]!=0){text(s,x,y,sz,color,thin);return;}
    var t=new FormattedText(s,culture,FlowDirection.LeftToRight,thin,sz,ink,1);
    var glyph=t.BuildGeometry(new Point(x-t.Width/2,y-t.Height/2-sz*.038));
    var fill=dark?linear(.51,1,"#FFFFFF","#D6EAF8","#FFFFFF"):linear(.51,1,"#28385D","#0C2436","#365477");
    c.DrawGeometry(null,P(B(dark?"#32FFFFFF":"#8CFFFFFF"),1.85),glyph);c.DrawGeometry(fill,P(ink,.55),glyph);
   }
   void Clock(double h){
    double y=h/2;
    if((PanoramaPanel||AuroraIce)&&opt.Analog){PanoramaDial(y);return;}
    if(HoneyMeadow&&opt.Analog){MeadowDial(y);return;}
    if(Camellia&&opt.Analog){CamelliaDial(y);return;}
    if(Orbit&&opt.Analog){OrbitDial(y);return;}
    if(Poster&&opt.Analog){PosterDial(y);return;}
    if(LandscapePanel&&opt.Analog){LandscapePanelDial(y);return;}
    if(style==6&&opt.Analog){ScaleDial(y);return;}
    if(opt.Analog){Dial(y);return;}
    string time=owner.ClockText(now),suffix=now.Hour<12?"AM":"PM";
    bool sec=opt.Seconds,mer=opt.Twelve,extra=sec||mer;
    if(AuroraIce){
     Time(time.Substring(0,5),0,112,y-(extra?12:halo?0:6),66,ink,thin,182);
     if(extra){
      string tag=sec?time.Substring(6)+L.T(" сек"," sec")+(mer?"   ·   "+suffix:""):suffix;
      Time(tag,6,112,y+31,13,halo?ink:mark,Bold);
     }
    }else if(PanoramaPanel){
     double shift=halo?(extra?(Surf?13:11):0):Surf?(extra?28:20):(extra?23:15);
     Time(time.Substring(0,5),0,112,y-shift,Surf?69:64,ink,Surf?Thin:Bold,Surf?180:171);
     if(extra){
      string tag=sec?time.Substring(6)+L.T(" сек"," sec")+(mer?"   ·   "+suffix:""):suffix;
      Time(tag,6,112,y+(halo?28:Surf?10:15),13,halo||Surf?ink:mark,Bold);
     }
    }else if(HoneyMeadow){
     Time(time.Substring(0,5),0,112,y-(extra?16:6),64,ink,meadowBold,175);
     if(extra){
      string tag=sec?time.Substring(6)+L.T(" сек"," sec")+(mer?"   ·   "+suffix:""):suffix;
      Time(tag,6,112,y+21,13,ink,Bold);
     }
    }else if(Camellia){
     Time(time.Substring(0,5),0,halo?112:14,y-(extra?9:0),52,ink,Plain,halo?177:115,halo?0:-1);
     if(extra){
      string tag=sec?time.Substring(6)+L.T(" сек"," sec")+(mer?"   ·   "+suffix:""):suffix;
      Time(tag,6,halo?112:17,y+27,13,halo?ink:mark,Bold,145,halo?0:-1);
     }
    }else if(Orbit){
     OrbitArc(h);
     Time(time.Substring(0,5),0,112,h*(extra?.566:.623),54,ink,Thin,128);
     if(extra){
      string tag=sec?time.Substring(6)+L.T(" сек"," sec")+(mer?"   ·   "+suffix:""):suffix;
      Time(tag,6,112,h*.816,12.5,halo?ink:soft,Bold);
     }
    }else if(Poster){
     double k=Math.Min((h-(extra?49:29))/244,.383);
     double cy=y-(extra?11:0);
     for(int i=0;i<5;i++){
      if(i==2)continue;
      double x=112+(i<2?-1:1)*(i==0||i==4?194:76)*k;
      if(owner.digits==null)PosterNumber(time[i],x,cy,k);
      else owner.DrawCell(time[i],i,new Rect(x-58*k,cy-126*k,116*k,252*k),ch=>PosterNumber(ch,x,cy,k));
     }
     PosterDot(cy-43*k,k);PosterDot(cy+45*k,k);
     if(extra){
      string tag=sec?time.Substring(6)+L.T(" сек"," sec")+(mer?"   ·   "+suffix:""):suffix;
      Time(tag,6,112,cy+118*k+15,13,ink,din);
     }
    }else if(LandscapePanel){
     if(Crescent)Time(time.Substring(0,5),0,halo?112:13,y-(extra?9:0),61,ink,thin,halo?164:138,halo?0:-1);
     else if(Atlas)Time(time.Substring(0,5),0,112,y-(extra?10:0),69,ink,thin,158);
     else if(Amber)Time(time.Substring(0,5),0,17,y+(extra?-3:6),70,ink,Bold,188,-1);
     else Time(time.Substring(0,5),0,112,y-(extra?23:16),78,ink,thin,184);
     if(extra){
      string tag=sec?time.Substring(6)+L.T(" сек"," sec")+(mer?"   ·   "+suffix:""):suffix;
      if(Crescent)Time(tag,6,halo?112:17,y+27,13,halo?ink:mark,Bold,145,halo?0:-1);
      else Time(tag,6,Amber?20:112,y+(Amber?35:Atlas?32:21),Amber?14:13,halo?ink:Amber?mark:soft,Bold,145,Amber?-1:0);
     }
    }else if(style==6){
     // The left scale spans twelve hours and the right one 30 two-minute steps.
     ScaleTicks(y,false);ScaleTicks(y,true);
     Time(time.Substring(0,5),0,112,y-(extra?9:0),57,ink,Bold,151);
     if(extra){
      string tag=sec?time.Substring(6)+L.T(" сек"," sec")+(mer?"   ·   "+suffix:""):suffix;
      Time(tag,6,112,y+27,13.2,halo?ink:soft,Bold);
     }
    }else if(style==1){
     double cx=112-(extra?16:0),s=extra?57:70;
     for(int i=0;i<5;i++){
      double x=cx+(i==0?-1.07:i==1?-.515:i==3?.515:i==4?1.07:0)*s;
      if(i==2){dot(x,y-s*.134,s*.049,ink);dot(x,y+s*.134,s*.049,ink);}
      else Time(time[i].ToString(),i,x,y,s,ink,Plain);
     }
     if(sec)Time(time.Substring(6),6,193,mer?y-9:y,18,halo?ink:mark,Bold);
     if(mer)text(suffix,193,sec?y+11:y,12,halo?ink:sec?soft:mark,Bold);
    }else if(style==2){
     Time(time.Substring(0,5),0,13,y,extra?60:74,ink,starke,extra?156:198,-1);
     if(sec)Time(time.Substring(6),6,192,mer?y-8:y,20,halo?ink:!dark?B("#AB310E"):ink,starke);
     if(mer)text(suffix,192,sec?y+11:y,13,ink,starke);
    }else if(style==3){
     double w=sec?72:109,gap=sec?4:6;
     for(int j=0;j<(sec?3:2);j++){
      double x=j*(w+gap);
      Leaf(x,0,w,h,10);
      Time(time.Substring(j*3,2),j*3,x+w/2,y,sec?49:78,j==2&&!halo?(dark?soft:B("#A52E0B")):ink,starke,w-10);
      if(mer&&j==0)text(suffix,x+8,y-(sec?32:39),10,halo?ink:soft,Bold,-1);
      Fold(x,y,w);
     }
    }else{
     bool lens=style==5;
     double cy=y-(lens?(extra?10:1):(extra?25:17));
     if(lens){
      Time(time.Substring(0,2),0,63,cy,73,ink,thin,100,0,true);
      Time(time.Substring(3,2),3,161,cy,73,ink,thin,100,0,true);
      for(int j=-1;j<2;j+=2){
       double t=cy+j*3.8*2.52;
       if(halo)dot(112,t,5.3,B(dark?"#B40D2332":"#D7F8FBFF"));
       dot(112,t,3.8,halo?ink:mark);
      }
     }else Time(time.Substring(0,5),0,112,cy,55,ink,serif,166);
     if(extra){
      string tag=sec?time.Substring(6)+L.T(" сек"," sec")+(mer?"   ·   "+suffix:""):suffix;
      Time(tag,6,112,lens?cy+47:y+10,lens?14:13.3,halo?ink:soft,Bold,146);
     }
    }
   }
   void Leaf(double x,double y,double w,double h,double r){
    if(halo)return;
    BeginBackground();
    var shape=new RectangleGeometry(new Rect(x+.4,y+.4,w-.8,h-.8),r,r);
    c.PushClip(shape);
    round(x,y,w,h/2+.1,0,dark?(Fade("#2B2F35","#1B1E22")):Fade("#FFFDF6","#E1DACE"));
    round(x,y+h/2,w,h/2,0,dark?(Fade("#25292F","#191C20")):Fade("#FFF9F1","#F0E9DA"));
    end();c.DrawGeometry(null,P(B(dark?"#26FFFFFF":"#29141619"),.7),shape);
    EndBackground();
   }
   void Fold(double x,double y,double w){
    if(halo)return;
    BeginBackground();
    round(x,y-.8,w,1.6,0,dark?B("#D506080A"):B("#A9494138"));
    round(x,y+.9,w,.5,0,B("#55FFFFFF"));
    foreach(double px in new[]{x+.5,x+w-4.1}){
     round(px,y-6,3.6,12,1.3,Fade("#888B8D","#16191A"));
     round(px+.6,y-4.8,2.4,8.5,.9,Fade("#191B1D","#5F6264"));
    }
    EndBackground();
   }
   void Hand(double degrees,double start,double stop,Brush fill,double w){
    double a=degrees*Math.PI/180.0,x=Math.Sin(a),y=-Math.Cos(a);
    if(halo){
     if(style==5||Crescent||Poster||Orbit||Camellia||HoneyMeadow||PanoramaPanel||AuroraIce)line(start*x,start*y,stop*x,stop*y,B(dark?"#3D0D2332":"#46F8FBFF"),w+4);
     line(start*x,start*y,stop*x,stop*y,B(dark?"#B40D2332":"#D7F8FBFF"),w+(style==5||Crescent||Poster||Orbit||Camellia||HoneyMeadow||PanoramaPanel?1.95:1.5));
    }
    line(start*x,start*y,stop*x,stop*y,fill,w);
   }
   // Reuse the pens across a scale, including the outline on bare wallpaper.
   void TickMarks(int count,double active,double inner,double outer,double width,bool minute,bool full){
    var lit=P(minute?MinuteColor:HourColor,width);
    var rest=P(minute?MinuteRest:HourRest,width);
    var outline=halo?P(B(dark?"#AB121422":"#CCFFFFFF"),full?3.65:4.6):null;
    for(int i=0;i<count;i++){
     double turn=full?i/60.0:(minute?1:-1)*(.055+.39*i/(count-1.0));
     double x=Math.Sin(turn*2*Math.PI),y=-Math.Cos(turn*2*Math.PI);
     var a=new Point(x*inner,y*inner);var b=new Point(x*outer,y*outer);
     if(halo)c.DrawLine(outline,a,b);
     c.DrawLine(i<active?lit:rest,a,b);
    }
   }
   void ScaleTicks(double y,bool right){
    double cx=right?151:73;
    int count=right?30:12;
    int hour=now.Hour%12;
    double active=right?now.Minute/2.0:hour+now.Minute/60.0;
    begin(cx,y);
    TickMarks(count,active,51,58,right?2.1:3.1,right,false);
    end();
   }
   void PosterNumber(char digit,double x,double y,double k){
    begin(x,y);c.PushTransform(new ScaleTransform(k,k));
    begin(digit=='1'?-31.5:-50,-118);
    var shape=PosterDigits[digit-'0'];
    if(halo){
     c.DrawGeometry(null,P(B(dark?"#460D2332":"#64FFF5D0"),15),shape);
     c.DrawGeometry(null,P(B(dark?"#B40D2332":"#C9FFF5D0"),5),shape);
    }
    c.DrawGeometry(ink,null,shape);end();end();end();
   }
   void PosterDot(double y,double k){
    if(halo)dot(112,y,15*k+1.3,B(dark?"#BC0D2332":"#D7F8FBFF"));
    dot(112,y,15*k,halo?ink:mark);
   }
   static readonly Typeface meadowBold=new Typeface("Segoe UI Bold");
   void DialSurface(double y){
    bool lens=style==5;
    if(!(PanoramaPanel||AuroraIce||HoneyMeadow||Camellia||Orbit||Crescent||Amber||lens))return;
    double k=lens?Math.Min(79.1,y-4)/70:Math.Min(1.13,(y-6)/70);
    begin(112,y);c.PushTransform(new ScaleTransform(k,k));
    if(PanoramaPanel||AuroraIce){
     if(Elbrus)c.DrawEllipse(B(dark?"#AB132C49":"#B4F7FAFF"),P(edge,1.05),new Point(),65,65);
     else if(AuroraIce)c.DrawEllipse(B(dark?"#A012324B":"#A6F4FFFF"),P(B(dark?"#60BDE5F8":"#586294B0"),1),new Point(),63,63);
     else c.DrawEllipse(B(dark?"#D71A304C":"#D9F9F4EF"),P(PanoramaEdge,1),new Point(),63,63);
    }
    else if(HoneyMeadow)Bloom(0,0,66,opt.Colors[0]!=0&&dark?B("#102E26"):dark?B("#FFE186"):Honey);
    else if(Camellia)Flower(0,0,45,true);
    else if(Orbit)c.DrawEllipse(tint,P(edge,1.05),new Point(),65,65);
    else if(lens)c.DrawEllipse(B(dark?"#2A051929":"#48FFFFFF"),P(B("#A3FFFFFF"),1),new Point(),65,65);
    else if(Crescent){
     dot(0,0,66,paper);
     c.DrawEllipse(null,P(edge,1.2),new Point(),65,65);
    }else if(Amber){
     Shine(0,0,76,76,dark?"#98692D0B":"#CDFFEABD");
     c.DrawEllipse(null,P(mark,1.3),new Point(),65,65);
    }
    end();end();
   }
   void PanoramaDial(double y){
    double k=Math.Min(1.13,(y-6)/70);
    begin(112,y);c.PushTransform(new ScaleTransform(k,k));
    for(int j=0;j<60;j++){
     bool hour=j%5==0;
     if(!hour&&(SoftDial||halo))continue;
     double a=j*Math.PI/30;
     if(Elbrus){
      if(j%15==0)text(j==0?"12":(j/5).ToString(),44*Math.Sin(a),-44*Math.Cos(a),14,ink,Bold);
      Hand(j*6,hour?54:59,61,hour?ink:edge,hour?2.45:.9);
     }else{
      double x=53*Math.Sin(a),dy=-53*Math.Cos(a);
      if(halo)dot(x,dy,4.3,B(dark?"#BF0D2332":"#CFF8FBFF"));
      dot(x,dy,j%15==0?3.5:1.75,halo||j%15!=0?ink:mark);
     }
    }
    double minutes=now.Minute+(opt.Seconds?now.Second/60.0:0);
    Hand((now.Hour%12)*30+minutes/2,-4,SoftDial?27:23,ink,SoftDial?5:3.8);
    Hand(minutes*6,-6,SoftDial?42:34,halo?ink:mark,SoftDial?3:2.4);
    if(opt.Seconds)Hand(now.Second*6,-12,49,halo?ink:glow,1.15);
    dot(0,0,4.2,ink);dot(0,0,2.1,glow);end();end();
   }
   void MeadowDial(double y){
    double k=Math.Min(1.13,(y-6)/70);
    begin(112,y);c.PushTransform(new ScaleTransform(k,k));
    bool manual=opt.Colors[0]!=0;
    // Keep pale custom hands legible on a dark dial.
    bool pine=manual&&dark;
    Brush hand=halo||manual?ink:B("#16382B");
    for(int j=0;j<12;j++){
     double a=j*Math.PI/6;
     if(j%3==0)text(j==0?"12":j.ToString(),45*Math.Sin(a),-45*Math.Cos(a),15,hand,meadowBold);
     else Hand(j*30,42,49,hand,3.4);
    }
    double minutes=now.Minute+(opt.Seconds?now.Second/60.0:0);
    Hand((now.Hour%12)*30+minutes/2,-4,24,hand,5);
    Hand(minutes*6,-6,35,hand,3.5);
    if(opt.Seconds)Hand(now.Second*6,-12,49,halo?hand:pine?Honey:B("#974409"),1.15);
    dot(0,0,4.2,hand);dot(0,0,2.1,halo?glow:B("#FDF0A9"));end();end();
   }
   void CamelliaDial(double y){
    double k=Math.Min(1.13,(y-6)/70);
    begin(112,y);c.PushTransform(new ScaleTransform(k,k));
    for(int j=0;j<60;j++){
     bool hour=j%5==0;
     if(!hour&&halo)continue;
     Hand(j*6,hour?52:59,61,halo?ink:hour?mark:edge,hour?3.5:.82);
    }
    double minutes=now.Minute+(opt.Seconds?now.Second/60.0:0);
    Hand((now.Hour%12)*30+minutes/2,-4,25,ink,5);
    Hand(minutes*6,-6,46,halo?ink:mark,3);
    if(opt.Seconds)Hand(now.Second*6,-12,49,halo?ink:glow,1.1);
    dot(0,0,4.2,ink);dot(0,0,2.1,glow);end();end();
   }
   void OrbitArc(double h){
    double phase=now.TimeOfDay.TotalMinutes/1440;
    if(opt.Docked){int rise,set;phase=owner.SunProgress(out rise,out set);}
    double cy=h*.763,ry=h*.605;
    var active=P(halo?ink:mark,1.85);var pending=P(halo?ink:edge,1.1);
    var pastTick=P(halo?ink:mark,1);var tick=P(halo?ink:edge,1);
    var rim=halo?P(B(dark?"#700D2332":"#C1F8FBFF"),3.65):null;
    Point a=new Point(18,cy);
    for(int j=0;j<96;j++){
     double angle=(j+1)*Math.PI/96;
     Point b=new Point(112-94*Math.Cos(angle),cy-ry*Math.Sin(angle));
     bool past=j<phase*96;
     if(halo)c.DrawLine(rim,a,b);
     c.DrawLine(past?active:pending,a,b);
     if(j%4==0){
      double length=j%24==0?7:3.5;
      c.DrawLine(past?pastTick:tick,a,new Point(a.X+length*(112-a.X)/94,a.Y+length*(cy-a.Y)/ry));
     }
     a=b;
    }
    double x=112-94*Math.Cos(Math.PI*phase),y=cy-ry*Math.Sin(Math.PI*phase);
    dot(x,y,10,tint);dot(x,y,6,halo?ink:glow);dot(x,y,2.8,B(dark?"#FFFBE4":"#FFF5D4"));
   }
   void OrbitDial(double y){
    double k=Math.Min(1.13,(y-6)/70);
    begin(112,y);c.PushTransform(new ScaleTransform(k,k));
    for(int j=0;j<60;j++){
     bool hour=j%5==0;
     if(!hour&&halo)continue;
     Hand(j*6,hour?55:58,61,hour?ink:edge,hour?2:.88);
    }
    for(int j=0;j<12;j++){
     double a=j*Math.PI/6;
     text(j==0?"12":j.ToString(),42*Math.Sin(a),-42*Math.Cos(a),11.7,ink,Plain);
    }
    double minutes=now.Minute+(opt.Seconds?now.Second/60.0:0);
    Hand((now.Hour%12)*30+minutes/2,-4,23,ink,3.5);
    Hand(minutes*6,-6,34,halo?ink:mark,2.4);
    if(opt.Seconds)Hand(now.Second*6,-12,49,halo?ink:glow,1.15);
    dot(0,0,4.2,ink);dot(0,0,2.1,glow);end();end();
   }
   void PosterDial(double y){
    double k=Math.Min(1.13,(y-6)/70);
    begin(112,y);c.PushTransform(new ScaleTransform(k,k));
    for(int j=0;j<60;j++){
     bool hour=j%5==0;
     if(j%15==0||(!hour&&halo))continue;
     Hand(j*6,hour?53:59,62,hour?ink:edge,hour?3:1.1);
    }
    PosterNumber('1',-6,-50,.109);PosterNumber('2',6,-50,.109);
    PosterNumber('3',53,0,.109);PosterNumber('6',0,50,.109);PosterNumber('9',-53,0,.109);
    double minutes=now.Minute+(opt.Seconds?now.Second/60.0:0);
    Hand((now.Hour%12)*30+minutes/2,-5,25,ink,6);
    Hand(minutes*6,-7,40,halo?ink:mark,3.8);
    if(opt.Seconds)Hand(now.Second*6,-13,49,halo?ink:mark,1.25);
    dot(0,0,4.7,ink);dot(0,0,2.4,mark);end();end();
   }
   void LandscapePanelDial(double y){
    double k=Math.Min(1.13,(y-6)/70);
    begin(112,y);c.PushTransform(new ScaleTransform(k,k));
    for(int j=0;j<60;j++){
     bool hour=j%5==0;
     if(Dotted&&!hour)continue;
     Hand(j*6,hour?(Continuous?48:53):57.5,60,halo?ink:hour?mark:edge,hour?(Continuous?3:2.45):.8);
    }
    for(int j=0;j<12;j+=3){
     double a=j*Math.PI/6;
     text(j==0?"12":j.ToString(),39*Math.Sin(a),-39*Math.Cos(a),14,ink,Continuous?Bold:Plain);
    }
    double minutes=now.Minute+(opt.Seconds?now.Second/60.0:0);
    Hand((now.Hour%12)*30+minutes/2,-4,23,ink,Continuous?5:3.5);
    bool accentHand=Atlas||Crescent;
    Hand(minutes*6,-6,accentHand?33:32,accentHand&&!halo?mark:ink,Continuous?3:Atlas?2.4:2.1);
    if(opt.Seconds)Hand(now.Second*6,-12,49,accentHand||halo?ink:glow,accentHand?1.15:1.25);
    dot(0,0,4.2,ink);dot(0,0,2.1,glow);end();end();
   }
   void ScaleDial(double y){
    double k=Math.Min(1.13,(y-10)/70);
    begin(112,y);c.PushTransform(new ScaleTransform(k,k));
    double minutes=now.Minute+(opt.Seconds?now.Second/60.0:0);
    double angle=(now.Hour%12)*30+minutes/2;
    TickMarks(60,minutes,60.5,67.5,2.1,true,true);
    if(halo)c.DrawEllipse(null,P(B(dark?"#95484253":"#CFFFFFFF"),5.8),new Point(),54,54);
    c.DrawEllipse(null,P(HourRest,3.8),new Point(),54,54);
    if(angle>0){
     double a=angle*Math.PI/180;
     var arc=new StreamGeometry();
     using(var g=arc.Open()){
      g.BeginFigure(new Point(0,-54),false,false);
      g.ArcTo(new Point(54*Math.Sin(a),-54*Math.Cos(a)),new Size(54,54),0,angle>180,SweepDirection.Clockwise,true,false);
     }
     c.DrawGeometry(null,P(HourColor,3.8),arc);
    }
    for(int j=0;j<12;j++){
     double a=j*Math.PI/6;
     if(j%3==0)text(j==0?"12":j.ToString(),40*Math.Sin(a),-40*Math.Cos(a),13,ink,Bold);
     else Hand(j*30,41.3,44,ink,1.55);
    }
    Hand(angle,-4,21,ink,4.2);Hand(minutes*6,-5,31,ink,2.55);
    if(opt.Seconds)Hand(now.Second*6,-11,42,halo?ink:HourColor,1.3);
    dot(0,0,4,ink);dot(0,0,1.75,HourColor);
    end();end();
   }
   void Dial(double y){
    bool height=style==1,swiss=style==2,flip=style==3,kyoto=style==4,lens=style==5;
    begin(112,y);
    double k=(height?y-.8:swiss?Math.Min(y-6,90):flip?Math.Min(y-5,95):lens?Math.Min(79.1,y-4):y-5)/70;
    c.PushTransform(new ScaleTransform(k,k));
    if(height)c.DrawEllipse(null,P(halo?ink:B("#79FFFFFF"),.8),new Point(),65,65);
    for(int j=0;j<60;j++){
     bool hour=j%5==0;
     if(height)Hand(j*6,hour?53:57.6,60,hour?(j==0?mark:ink):halo?soft:edge,hour?1.55:.85);
     if(swiss&&hour)Hand(j*6,50,64,ink,5);
     if(flip&&!hour)Hand(j*6,57.5,60,halo?soft:edge,.95);
     if(kyoto&&hour)Hand(j*6,49,62,ink,2.25);
     if(lens)Hand(j*6,hour?53:59,61,hour?ink:soft,hour?2:.76);
    }
    for(int j=0;j<12;j+=swiss?6:kyoto?3:1){
     double a=j*Math.PI/6,r=swiss?37:kyoto?38:flip?47:43;
     text(j==0?"12":j.ToString(),r*Math.Sin(a),-r*Math.Cos(a),swiss?16:kyoto?14:flip?12:11.2,ink,swiss?starke:kyoto?serif:flip?din:Bold);
    }
    double seconds=now.Second*6,minutes=(now.Minute+now.Second/60.0)*6;
    Hand((now.Hour%12)*30+minutes/12,height?0:swiss?-7:kyoto?-6:-5,swiss?31:flip?29:height?30:kyoto?26:25,ink,swiss?6.6:flip?5:height?4:4.2);
    Hand(minutes,height?0:swiss||kyoto||lens?-7:-5,height?47:swiss?48:flip?40:kyoto?39:32,ink,height?2.4:swiss?4.2:flip?2.8:lens&&halo?3.2:2.6);
    Brush needle=swiss||flip?red:mark;
    if(opt.Seconds){
     Hand(seconds,height?-11:flip?-12:-14,height?52:flip?56:54,needle,height?1.25:swiss?1.8:flip?1.5:kyoto?1.05:halo?1.55:1.1);
     if(swiss||kyoto||lens){
      double rad=swiss?50:-14,a=seconds*Math.PI/180;
      dot(rad*Math.Sin(a),-rad*Math.Cos(a),swiss?5.1:kyoto?2.9:2.35,needle);
     }
    }
    dot(0,0,swiss?4.7:flip?4.3:height?4.2:4,needle);dot(0,0,height?1.55:swiss||flip?1.6:1.65,reverse);
    end();end();
   }
  }
 }
}
