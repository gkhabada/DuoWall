using System;
using System.Windows;
using System.Windows.Media;

namespace Duo {
 sealed partial class WidgetFace {
  // All geometry originates here. No SVG, image or theme file is loaded at runtime.
  static Brush Paint(int rgb,byte alpha=255){
   return Make(alpha,(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
  }
  static Brush Gradient(int a,int b,byte start=255,byte end=255){
   var g=new LinearGradientBrush(Color.FromArgb(start,(byte)(a>>16),(byte)(a>>8),(byte)a),
    Color.FromArgb(end,(byte)(b>>16),(byte)(b>>8),(byte)b),70);
   g.Freeze();return g;
  }
  static Brush Shade(bool light){
   var g=light?new RadialGradientBrush(Color.FromArgb(100,255,255,255),Color.FromArgb(0,255,255,255)):
    new RadialGradientBrush(Color.FromArgb(150,2,14,25),Color.FromArgb(0,2,14,25));
   g.Freeze();return g;
  }
  static Geometry Shape(string figures){
   var g=Geometry.Parse(figures);g.Freeze();return g;
  }
  static readonly Brush LightShade=Shade(true),DarkShade=Shade(false),
   Paper=Paint(0xf7f1e5),Charcoal=Paint(0x202523),Vermilion=Paint(0xfb582b),Red=Paint(0xc9432d),
   Ebony=Paint(0x141619),Tile=Gradient(0x414447,0x15181c),Hinge=Paint(0x686b70),
   Pearl=Gradient(0xfffdf7,0xd1e6ee),Lilac=Gradient(0xede6ff,0xd1ccf6),Sky=Gradient(0x8fb7ef,0xffdab6),
   Violet=Paint(0x604bb6),Pine=Paint(0x18382e),Leaf=Gradient(0xe5f7c5,0xa6d8b7),Ivory=Paint(0xf3efdf),
   Moss=Paint(0xe3f3cb),Honey=Paint(0xffdb75),Navy=Paint(0x0c2431),Brass=Paint(0xf3cc89),
   Apricot=Paint(0xffe6be),Butter=Paint(0xfff0c4),Coral=Paint(0xff8c91),Cyan=Paint(0x85ebff),
   Glass=Gradient(0xe6f8ff,0x0b2843,111,178),Frost=Gradient(0xffffff,0x9cbed4,110,125),IceRim=Gradient(0xffffff,0xc0e9fa,235,115),
   ClearPaper=Paint(0xf8fbff,202),Glow=Paint(0xffcc66,55),
   HorizonBack=Paint(0x7186ae),HorizonFront=Paint(0x324970),RingHours=Gradient(0xff357a,0xffa45f),
   RingMinutes=Gradient(0x8b72ff,0x47e6fc),HourTrack=Paint(0x562b43,202),MinuteTrack=Paint(0x263552,205);
  static readonly Geometry Crescent=Shape("M4 -10 A11 11 0 1 0 10 5 A10 10 0 0 1 4 -10Z"),
   Arch=Shape("M-100 100 V-18 Q-100 -59 0 -100 Q100 -59 100 -18 V100Z"),
   Petal=Shape("M0 0 L-6 -15 L0 -27 L6 -15 Z"),
   BackHills=Shape("M-112 29 Q-60 -15 -10 18 Q43 50 112 -5 V62 H-112Z"),
   FrontHills=Shape("M-112 30 Q-73 51 -17 38 Q66 8 112 24 V112 H-112Z");
  static Geometry Outline(int lobes,double radius,double amplitude,int offset){
   var shape=new StreamGeometry();
   using(var context=shape.Open()){
    for(int i=0;i<240;i++){
     double a=i*Math.PI/120;
     double r=radius+amplitude*Math.Sin(a*lobes+offset*.12);
     if(offset>=0)r+=4*Math.Cos(a*5);
     var point=new Point(Math.Sin(a)*r,-Math.Cos(a)*r);
     if(i==0)context.BeginFigure(point,true,true);else context.LineTo(point,true,false);
    }
   }
   shape.Freeze();return shape;
  }
  static readonly Geometry Bloom=Outline(12,79,4,-1),SunBloom=Outline(15,71,3,-1);
  static readonly DrawingGroup Relief=Contours();
  static DrawingGroup Contours(){
   var result=new DrawingGroup();
   using(var c=result.Open()){
    var pen=new Pen(Paint(0xf3efdf,132),.65);
    for(int i=0;i<7;i++)c.DrawGeometry(null,pen,Outline(8,55+3*i,4,i));
   }
   result.Freeze();return result;
  }
  static readonly Typeface Italic=new Typeface(new FontFamily("Georgia"),FontStyles.Italic,FontWeights.Normal,FontStretches.Normal);
  void PanelBox(double width,double height,double radius,Brush brush,Pen border=null){
   dc.DrawRoundedRectangle(brush,border,new Rect(-width/2,-height/2,width,height),radius,radius);
  }
  void IconMoon(double x,double y,Brush color){
   dc.PushTransform(new TranslateTransform(x,y));dc.DrawGeometry(color,null,Crescent);dc.Pop();
  }
  void IconSun(double x,double y,Brush color){
   dc.PushTransform(new TranslateTransform(x,y));
   Dot(0,0,6,color);
   for(int i=0;i<12;i++)Ray(i*Math.PI/6,9,12,color,1.5);
   dc.Pop();
  }
  void Portal(double w,double h,Brush bg){
   for(int k=0;k<2;k++){
    dc.PushTransform(new ScaleTransform((w-6-k*12)/200,(h-6-k*14)/200));
    dc.DrawGeometry(k==0?bg:null,new Pen(accent,1),Arch);dc.Pop();
   }
  }
  static readonly Geometry OuterArch=Shape("M-98 80 V-5 Q-98 -45 0 -77 Q98 -45 98 -5 V80");
  static readonly Geometry InnerArch=Shape("M-92 80 V-5 Q-92 -41 0 -70 Q92 -41 92 -5 V80");
  static readonly Geometry OuterFoot=Shape("M-98 -51 V48 H98 V-51");
  static readonly Geometry InnerFoot=Shape("M-92 -51 V42 H92 V-51");
  void JoinedPortal(Brush bg){
   var edge=new Pen(accent,1);
   dc.DrawGeometry(bg,edge,part==0?OuterArch:OuterFoot);
   dc.DrawGeometry(null,edge,part==0?InnerArch:InnerFoot);
  }
  void Rosette(double y){
   dc.PushTransform(new TranslateTransform(0,y));dc.PushTransform(new ScaleTransform(.64,.64));
   var pen=new Pen(accent,1.25);
   for(int i=0;i<8;i++){
    dc.PushTransform(new RotateTransform(i*45));dc.DrawGeometry(null,pen,Petal);dc.Pop();
   }
   dc.Pop();dc.Pop();
  }
  const double FlipRadius=10;
  void Lens(double width,double height,double radius,bool darkInk){
   var rim=new Pen(IceRim,1.15);
   PanelBox(width,height,radius,darkInk?ClearPaper:Navy);
   PanelBox(width,height,radius,darkInk?Frost:Glass,rim);
   PanelBox(width-5,height-5,Math.Max(1,radius-2.5),null,new Pen(IceRim,.45));
  }
  void DrawTheme(int id,Size size,int color,bool dark){
   bool auto=color==0;
   const double cardRadius=16;
   double w=size.Width-6,h=size.Height-6;
   Brush bg=null;
   // Opaque surfaces have their own contrast. Free lettering samples the wallpaper.
   switch(id){
    case 1:accent=dark?Strong[6]:Gold;break;
    case 2:
     dark=auto?part!=2:dark;
     bg=dark?(part==1?Vermilion:Paper):Charcoal;
     accent=(part==1||part==3)&&dark?Charcoal:Vermilion;
     break;
    case 3:dark=!auto&&dark;bg=dark?Paper:Ebony;accent=Vermilion;break;
    case 4:
     dark=auto?part==1||part==2:dark;
     bg=part==0?(dark?Apricot:Red):dark?Paper:Charcoal;
     accent=dark?Red:Apricot;break;
    case 5:accent=dark?Strong[4]:Butter;break;
    case 6:accent=dark?Strong[5]:Coral;break;
    case 7:accent=dark?Strong[6]:Gold;break;
    case 8:dark=auto?part!=3:dark;bg=dark?Ivory:Pine;accent=dark?Red:Gold;break;
    case 9:dark=!auto&&dark;bg=dark?Ivory:Navy;accent=dark?Strong[8]:Brass;break;
    case 10:
     if(part==3){dark=auto||dark;bg=dark?Butter:Charcoal;}
     accent=dark?Strong[9]:Butter;break;
    case 12:accent=dark?Strong[11]:Apricot;break;
    case 13:
     dark=auto?part!=1:dark;
     bg=dark?(part==0?Leaf:part==2?Honey:Moss):Pine;
     accent=dark?Pine:Honey;break;
    case 14:
     dark=auto||dark;
     bg=dark?(part==0?Pearl:part==1?White:part==2?Sky:Lilac):Navy;
     accent=dark?(part==3?Violet:Red):Apricot;break;
    case 15:accent=dark?Strong[14]:Cyan;break;
   }
   if(auto)fg=dark?(id==13||id==8?Pine:Dark):id==10?Butter:id==9?Ivory:White;
   markerInk=dark&&id!=3?White:Dark;
   if(id==2)PanelBox(w,h,Math.Min(18,h/2),bg);
   else if(id==3){if(part!=0||opt.Analog)PanelBox(w,h,FlipRadius,bg);}
   else if(id==4){
    if(part==0)Dot(0,0,83,bg);else PanelBox(w,h,2,bg);
   }else if(id==8){
    if(part==0&&opt.Analog){
     dc.DrawDrawing(Relief);Dot(0,0,59,bg);
     dc.DrawEllipse(null,new Pen(fg,.65),new Point(),56,56);
    }else PanelBox(w,h,3,bg);
   }else if(id==9){
    if(archPair)JoinedPortal(bg);
    else if(part==0||part==3&&opt.PrayerMode==2)Portal(size.Width,size.Height,bg);
    else PanelBox(w,h,10,bg,new Pen(accent,.85));
   }else if(id==13){
    if(part==0)dc.DrawGeometry(bg,null,Bloom);
    else if(part==2&&opt.SunMode==1)dc.DrawGeometry(bg,null,SunBloom);
    else if(part==3&&opt.PrayerMode==0)dc.DrawGeometry(bg,null,Dome);
    else PanelBox(w,h,Math.Min(40,h/2),bg);
   }else if(id==14)PanelBox(w,h,Math.Min(44,h/2),bg);
   else if(id==15||id==5&&(part!=0||opt.Analog))
    Lens(w,h,part==0&&opt.Analog?h/2:Math.Min(22,h/2),dark);
   else if(id==6&&(part==1&&opt.Format==2||part==3&&opt.PrayerMode!=0))
    PanelBox(w,h,22,dark?ClearPaper:MinuteTrack);
   else if(id==10&&part==3)PanelBox(w,h,cardRadius,bg);
   else if(part==1&&opt.Format==2||part==3&&opt.PrayerMode!=0)
    PanelBox(w,h,cardRadius,dark?ClearPaper:Night[id-1]);
   else if(id!=7||part!=2)dc.DrawRectangle(dark?LightShade:DarkShade,null,new Rect(-size.Width/2,-size.Height/2,size.Width,size.Height));
   if(part==0)ThemeClock(id,dark);
   else if(part==1)ThemeCalendar(id,dark);
   else if(part==2)SunPath(id);
   else Prayers(id);
  }
  static readonly Geometry Dome=Shape("M-72 -6 A72 72 0 0 1 72 -6 V78 H-72Z");
 }
}
