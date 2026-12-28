using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Duo {
 sealed partial class WidgetFace {
  static readonly Brush EdgeShade=Paint(0x10243d,75);
  static Pen RoundedPen(Brush color,double thickness){
   var p=new Pen(color,thickness){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
   p.Freeze();return p;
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
  void ThemeClock(int id,bool dark){
   if(opt.Analog){Dial(id);return;}
   string time=ClockText(now);
   string suffix=opt.Twelve?(now.Hour<12?"AM":"PM"):"";
   if(id==14){
    TimeLabel(time,0,opt.Twelve?-5:0,46,fg,Bold,152);
    if(opt.Twelve)Label(suffix,0,35,13,fg,Bold);return;
   }
   if(opt.Twelve)dc.PushTransform(new TranslateTransform(0,-7));
   switch(id){
    case 7:TimeLabel(time,0,-3,75,fg,Serif,208);break;
    case 8:TimeLabel(time,0,-2,64,fg,Bold,194);break;
    case 15:TimeLabel(time,0,-4,67,fg,Thin,192);break;
    default:TimeLabel(time,0,-4,83,fg,Thin,216);break;
   }
   if(opt.Twelve){
    dc.Pop();
    Label(suffix,0,opt.Natural(0).Height/2-10,12,fg,Bold,48);
   }
  }
  void Dial(int id){
   double r=id==8?51:74;
   bool minimal=id==14||id==15;
   for(int i=0;i<60;i++){
    double a=i*Math.PI/30;
    bool hour=i%5==0,major=i%15==0;
    if(minimal&&!hour)continue;
    if(minimal&&!major)Dot(r*Math.Sin(a),-r*Math.Cos(a),1.6,fg);
    else Ray(a,r-(hour?8:3),r,fg,hour?2.3:.7);
    if(hour&&!minimal&&(id!=8||major)){
     double d=r-17;
     Label((i==0?12:i/5).ToString(),d*Math.Sin(a),-d*Math.Cos(a),10,fg,Bold,20);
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
  }
  static readonly Geometry North=Shape("M0 -51 L-3 -42 H3Z");
 }
}
