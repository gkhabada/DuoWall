using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Duo {
 sealed partial class WidgetFace {
  // A fixed alphabet of ten digits, shared by every display. No per-tick path parsing.
  static readonly Geometry[] GlassDigits={
   Shape("M50 10 C-4 10 -4 146 50 146 C104 146 104 10 50 10 Z"),
   Shape("M9 34 L38 11 V145"),
   Shape("M12 43 C17 -5 95 -1 89 47 C86 75 33 92 11 145 H91"),
   Shape("M14 30 C42 -13 119 23 73 66 L50 75 C123 78 87 180 11 132"),
   Shape("M75 145 V11 H59 L6 102 H97"),
   Shape("M87 11 H18 L14 73 Q29 61 51 61 C109 61 108 146 50 146 Q21 146 10 126"),
   Shape("M81 22 C37 -15 5 41 9 102 C13 163 94 160 91 103 C89 51 12 54 9 103"),
   Shape("M10 11 H92 Q42 80 32 145"),
   Shape("M50 75 C-3 75 0 10 50 10 C100 10 103 75 50 75 C-6 75 -5 146 50 146 C105 146 106 75 50 75 Z"),
   Shape("M19 134 C63 171 95 115 91 54 C87 -7 6 -4 9 53 C11 105 88 102 91 53")
  };
  static readonly Brush Crystal=Gradient(0xffffff,0x9bc4de,200,112);
  static readonly Brush Smoke=Gradient(0x102436,0x1b3959,242,179);
  static readonly Brush ClearEdge=Gradient(0xffffff,0xd3f0ff,155,62);
  static readonly Brush EdgeShade=Paint(0x10243d,75);
  static Pen RoundedPen(Brush color,double thickness){
   var p=new Pen(color,thickness){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
   p.Freeze();return p;
  }
  static readonly Pen GlassBorder=RoundedPen(ClearEdge,31),GlassShadow=RoundedPen(EdgeShade,32),
   GlassLight=RoundedPen(Crystal,28),GlassDark=RoundedPen(Smoke,28);
  void CrystalTime(string time,bool dark){
   var center=opt.Colors[0]==0?(dark?GlassDark:GlassLight):RoundedPen(fg,28);
   double width=opt.Seconds?6*124+2*53:4*124+53;
   double k=opt.Seconds?.31:Math.Min(272/width,.56);
   if(opt.Twelve)k=Math.Min(k,.46);
   dc.PushTransform(new ScaleTransform(k,k));
   double x=-width/2;
   for(int i=0;i<time.Length;i++){
    char c=time[i];
    if(c==':'){
     Dot(x+26,-30,14,center.Brush);Dot(x+26,30,14,center.Brush);x+=53;continue;
    }
    DrawCell(c,i,new Rect(x-3,-90,130,180),digit=>{
     var glyph=GlassDigits[digit-'0'];
     dc.PushTransform(new TranslateTransform(x+(digit=='1'?38:11),-78));
     dc.PushTransform(new TranslateTransform(0,4));dc.DrawGeometry(null,GlassShadow,glyph);dc.Pop();
     dc.DrawGeometry(null,GlassBorder,glyph);
     dc.DrawGeometry(null,center,glyph);dc.Pop();
    });
    x+=124;
   }
   dc.Pop();
  }
  void Ring(double radius,double progress,Brush track,Brush active,double stroke=7){
   dc.DrawEllipse(null,new Pen(track,stroke),new Point(),radius,radius);
   double angle=progress*Math.PI*2;
   var end=new Point(radius*Math.Sin(angle),-radius*Math.Cos(angle));
   if(progress>=1)dc.DrawEllipse(null,new Pen(active,stroke),new Point(),radius,radius);
   else if(progress>0){
    var g=new StreamGeometry();
    using(var pen=g.Open()){
     pen.BeginFigure(new Point(0,-radius),false,false);
     pen.ArcTo(end,new Size(radius,radius),0,progress>.5,SweepDirection.Clockwise,true,false);
    }
    g.Freeze();dc.DrawGeometry(null,RoundedPen(active,stroke),g);
   }
   Dot(end.X,end.Y,stroke<3?2.1:2.4,stroke<3?active:White);
  }
  void FlipTime(string time,bool dark){
   int pairs=opt.Seconds?3:2;
   double cell=222.0/pairs;
   for(int i=0;i<pairs;i++){
    dc.PushTransform(new TranslateTransform((i-(pairs-1)*.5)*cell,0));
    double half=cell/2-3;
    PanelBox(half*2,88,FlipRadius,dark?Paper:Tile,new Pen(Hinge,.65));
    TimeLabel(time.Substring(i*3,2),0,-2,72,fg,Bold,cell-14,i*3);
    Line(-half,0,half,0,dark?Hinge:Ebony,2);
    Line(-half+4,2,half-4,2,Hinge,.6);
    for(int j=-1;j<=1;j+=2)dc.DrawRoundedRectangle(Ebony,new Pen(Hinge,.6),new Rect(j*(half-2)-2,-7,4,14),1,1);
    dc.Pop();
   }
  }
  // Narrow, filled numerals. Keep all ten outlines immutable and give 1 its own advance.
  static readonly Geometry[] PosterDigits={
   Shape("M0 50 Q0 -2 50 -2 Q100 -2 100 50 V186 Q100 238 50 238 Q0 238 0 186 Z M35 50 V186 Q35 207 50 207 Q65 207 65 186 V50 Q65 29 50 29 Q35 29 35 50Z"),
   Shape("M0 25 L34 0 H63 V236 H27 V45 L0 60Z"),
   Shape("M0 74 V51 Q0 -2 50 -2 Q100 -2 100 51 Q100 89 78 122 L41 183 Q35 194 35 204 H100 V236 H0 V208 Q0 181 19 152 L53 96 Q65 76 65 51 Q65 29 50 29 Q35 29 35 51 V74Z"),
   Shape("M0 68 V49 Q0 -2 49 -2 Q99 -2 99 49 V79 Q99 104 79 115 Q101 127 101 153 V186 Q101 238 50 238 Q0 238 0 186 V163 H35 V186 Q35 207 50 207 Q66 207 66 186 V151 Q66 132 48 132 H28 V100 H48 Q64 100 64 79 V49 Q64 29 49 29 Q35 29 35 49 V68Z"),
   Shape("M0 140 L51 0 H94 V144 H107 V176 H94 V236 H60 V176 H0Z M30 144 H60 V55Z"),
   Shape("M4 0 H98 V31 H35 L33 82 Q41 72 61 72 Q102 72 102 121 V183 Q102 238 51 238 Q0 238 0 184 V161 H35 V188 Q35 207 51 207 Q67 207 67 188 V122 Q67 103 51 103 Q35 103 35 123 V128 H1Z"),
   Shape("M100 67 H65 V49 Q65 29 50 29 Q35 29 35 49 V95 Q44 84 61 84 Q100 84 100 130 V186 Q100 238 50 238 Q0 238 0 186 V49 Q0 -2 50 -2 Q100 -2 100 49Z M35 133 V186 Q35 207 50 207 Q65 207 65 186 V133 Q65 114 50 114 Q35 114 35 133Z"),
   Shape("M0 0 H100 V32 L47 236 H10 L64 32 H0Z"),
   Shape("M0 50 Q0 -2 50 -2 Q100 -2 100 50 V76 Q100 104 82 114 Q102 125 102 153 V185 Q102 238 50 238 Q-2 238 -2 185 V153 Q-2 125 18 114 Q0 104 0 76 Z M34 51 V78 Q34 99 50 99 Q66 99 66 78 V51 Q66 29 50 29 Q34 29 34 51 Z M33 151 V186 Q33 207 50 207 Q67 207 67 186 V151 Q67 129 50 129 Q33 129 33 151 Z"),
   Shape("M0 169 H35 V187 Q35 207 50 207 Q65 207 65 187 V141 Q56 152 39 152 Q0 152 0 106 V50 Q0 -2 50 -2 Q100 -2 100 50 V187 Q100 238 50 238 Q0 238 0 187Z M65 103 V50 Q65 29 50 29 Q35 29 35 50 V103 Q35 122 50 122 Q65 122 65 103Z")
  };
  static int PosterAdvance(char c){return c==':'?48:118;}
  void PosterTime(string time){
   double width=-16;
   foreach(char c in time)width+=PosterAdvance(c);
   double k=opt.Seconds?.30:Math.Min(238/width,opt.Twelve?.42:.50);
   dc.PushTransform(new ScaleTransform(k,k));
   double x=-width/2;
   for(int i=0;i<time.Length;i++){
    char c=time[i];
    if(c==':'){Dot(x+16,-43,16,fg);Dot(x+16,45,16,fg);}
    else{
     DrawCell(c,i,new Rect(x-4,-122,112,244),digit=>{
      dc.PushTransform(new TranslateTransform(x+(digit=='1'?18.5:0),-118));
      dc.DrawGeometry(fg,null,PosterDigits[digit-'0']);dc.Pop();
     });
    }
    x+=PosterAdvance(c);
   }
   dc.Pop();
  }
  void ThemeClock(int id,bool dark){
   if(id==6){
    Ring(78,(now.Hour%12+now.Minute/60.0)/12,HourTrack,RingHours);
    Ring(66,now.Minute/60.0,MinuteTrack,RingMinutes);
   }
   if(id==9)Rosette(opt.Analog?-58:archPair?-24:-32);
   if(opt.Analog){Dial(id);return;}
   string time=ClockText(now);
   string suffix=opt.Twelve?(now.Hour<12?"AM":"PM"):"";
   if(id==4){
    TimeLabel(time.Substring(0,2),-15,-34,65,fg,Serif,88);
    TimeLabel(time.Substring(3,2),13,23,65,fg,Serif,92,3);
    if(opt.Seconds||opt.Twelve)TimeLabel((opt.Seconds?time.Substring(6)+" ":"")+suffix,0,62,12,fg,Bold,76,6);
    return;
   }
   if(id==6){
    TimeLabel(time,0,0,35,fg,Bold,106);
    if(opt.Twelve)Label(suffix,0,29,12,fg,Bold,48);
    return;
   }
   if(id==9){
    TimeLabel(time,0,(archPair?39:23)-(opt.Twelve?10:0),56,fg,Serif,172);
    if(opt.Twelve)Label(suffix,0,60,13,accent,Bold);
    return;
   }
   if(id==2||id==13||id==14){
    TimeLabel(time,0,opt.Twelve?-5:0,46,fg,Bold,id==13?135:152);
    if(opt.Twelve)Label(suffix,0,35,13,fg,Bold);return;
   }
   if(opt.Twelve)dc.PushTransform(new TranslateTransform(0,-7));
   switch(id){
    case 3:FlipTime(time,dark);break;
    case 5:CrystalTime(time,dark);break;
    case 7:TimeLabel(time,0,-3,75,fg,Serif,208);break;
    case 8:TimeLabel(time,0,-2,64,fg,Bold,194);break;
    case 10:PosterTime(time);break;
    case 12:
     if(opt.Seconds)TimeLabel(time,0,-5,82,fg,Serif,213);
     else{
      TimeLabel(time.Substring(0,2),-57,-3,88,fg,Serif,94);
      TimeLabel(time.Substring(3),57,-3,88,fg,Serif,94,3);
      Dot(0,-17,3.8,accent);Dot(0,8,3.8,accent);
     }
     break;
    case 15:TimeLabel(time,0,-4,67,fg,Thin,192);break;
    default:TimeLabel(time,0,-4,83,fg,Thin,216);break;
   }
   if(opt.Twelve){
    dc.Pop();
    Label(suffix,0,opt.Natural(0).Height/2-10,12,fg,Bold,48);
   }
  }
  void Dial(int id){
   double r=id==8?51:id==6?53:id==9?54:74;
   if(id==9)dc.PushTransform(new TranslateTransform(0,21));
   if(id==2)Dot(0,0,72,DialShade);
   bool minimal=id==14||id==6||id==15||id==5||id==13;
   for(int i=0;i<60;i++){
    double a=i*Math.PI/30;
    bool hour=i%5==0,major=i%15==0;
    if(minimal&&!hour)continue;
    if(minimal&&!major&&id!=13)Dot(r*Math.Sin(a),-r*Math.Cos(a),1.6,fg);
    else Ray(a,r-(hour?8:3),r,fg,id==13?5:hour?2.3:.7);
    if(hour&&(!minimal||id==13&&major)&&(id!=8||major)){
     double d=r-17;
     Label((i==0?12:i/5).ToString(),d*Math.Sin(a),-d*Math.Cos(a),id==13?14:10,fg,
      id==13?Serif:Bold,20);
    }
   }
   if(id==8){
    dc.DrawGeometry(Red,null,North);
    var town=DayTimes.Get(opt.SunCity);
    if(now.ToLocalTime().Hour==town.Local(now).Hour)
     Label(town.Name.ToUpper(culture),0,-20,6,fg,Bold,60);
    Label(now.ToString(opt.Twelve?"hh:mm tt":"HH:mm",CultureInfo.InvariantCulture),0,21,9,fg,Bold,60);
   }
   Ray((now.Hour%12+now.Minute/60.0)*Math.PI/6,-4,r*.52,fg,id==14?7:4);
   Ray(now.Minute*Math.PI/30,-5,r*.84,fg,id==14?4:2.4);
   if(opt.Seconds)Ray(now.Second*Math.PI/30,-8,r*.91,accent,1.3);
   Dot(0,0,4.6,fg);Dot(0,0,2.2,accent);
   if(id==9)dc.Pop();
  }
  static readonly Brush DialShade=Paint(0x89857c,26);
  static readonly Geometry North=Shape("M0 -51 L-3 -42 H3Z");
 }
}
