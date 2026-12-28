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
   Violet=Paint(0x604bb6),Pine=Paint(0x18382e),Ivory=Paint(0xf3efdf),
   Honey=Paint(0xffdb75),Navy=Paint(0x0c2431),
   Apricot=Paint(0xffe6be),Butter=Paint(0xfff0c4),Coral=Paint(0xff8c91),Cyan=Paint(0x85ebff),
   Glass=Gradient(0xe6f8ff,0x0b2843,111,178),Frost=Gradient(0xffffff,0x9cbed4,110,125),IceRim=Gradient(0xffffff,0xc0e9fa,235,115),
   ClearPaper=Paint(0xf8fbff,202),Glow=Paint(0xffcc66,55),
   HorizonBack=Paint(0x7186ae),HorizonFront=Paint(0x324970);
  static readonly Geometry Crescent=Shape("M4 -10 A11 11 0 1 0 10 5 A10 10 0 0 1 4 -10Z"),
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
  static readonly DrawingGroup Relief=Contours();
  static DrawingGroup Contours(){
   var result=new DrawingGroup();
   using(var c=result.Open()){
    var pen=new Pen(Paint(0xf3efdf,132),.65);
    for(int i=0;i<7;i++)c.DrawGeometry(null,pen,Outline(8,55+3*i,4,i));
   }
   result.Freeze();return result;
  }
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
    case 7:accent=dark?Strong[6]:Gold;break;
    case 8:dark=auto?part!=3:dark;bg=dark?Ivory:Pine;accent=dark?Red:Gold;break;
    case 14:
     dark=auto||dark;
     bg=dark?(part==0?Pearl:part==1?White:part==2?Sky:Lilac):Navy;
     accent=dark?(part==3?Violet:Red):Apricot;break;
    case 15:accent=dark?Strong[14]:Cyan;break;
   }
   if(auto)fg=dark?(id==8?Pine:Dark):White;
   markerInk=dark&&id!=3?White:Dark;
   int background=opt.BackgroundOpacity[part];
   if(background>0&&background<100)dc.PushOpacity(background/100.0);
   if(background==0){
    if(auto)fg=bright?Dark:White;
   }else if(id==8){
    if(part==0&&opt.Analog){
     dc.DrawDrawing(Relief);Dot(0,0,59,bg);
     dc.DrawEllipse(null,new Pen(fg,.65),new Point(),56,56);
    }else PanelBox(w,h,3,bg);
   }else if(id==14)PanelBox(w,h,Math.Min(44,h/2),bg);
   else if(id==15)
    Lens(w,h,part==0&&opt.Analog?h/2:Math.Min(22,h/2),dark);
   else if(part==1&&opt.Format==2||part==3&&opt.PrayerMode!=0)
    PanelBox(w,h,cardRadius,dark?ClearPaper:Night[id-1]);
   else if(id!=7||part!=2)dc.DrawRectangle(dark?LightShade:DarkShade,null,new Rect(-size.Width/2,-size.Height/2,size.Width,size.Height));
   if(background>0&&background<100)dc.Pop();
   if(part==0)ThemeClock(id,dark);
   else if(part==1)ThemeCalendar(id,dark);
   else if(part==2)SunPath(id);
   else Prayers(id);
  }
 }
}
