using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Duo {
 sealed partial class WidgetFace:FrameworkElement {
  internal static readonly Color[] Colors={Color.FromRgb(93,169,156),Color.FromRgb(255,255,255),Color.FromRgb(16,35,51),
   Color.FromRgb(143,240,211),Color.FromRgb(255,213,147),Color.FromRgb(248,178,204)};
  static readonly CultureInfo Russian=CultureInfo.GetCultureInfo("ru-RU"),English=CultureInfo.GetCultureInfo("en-US");
  static readonly Typeface Plain=new Typeface("Segoe UI"),Thin=new Typeface("Segoe UI Light"),Bold=new Typeface("Segoe UI Semibold"),
   Serif=new Typeface("Georgia"),Script=new Typeface("Segoe Script"),Heavy=new Typeface("Segoe UI Black");
  static readonly string[] Roman={"XII","I","II","III","IV","V","VI","VII","VIII","IX","X","XI"};
  static readonly Brush White=Brushes.White,Dark=Make(255,14,34,48),Mint=Make(255,139,239,214),Gold=Make(255,255,213,146),Cream=Make(255,255,247,224);
  static Brush Make(byte a,byte r,byte g,byte b){return Solid(Color.FromArgb(a,r,g,b));}
  static Brush Solid(Color color){var brush=new SolidColorBrush(color);brush.Freeze();return brush;}
  WidgetOptions opt;
  int part;
  bool bright;
  DateTime now;
  Geometry mask;
  internal bool Hidden{get{return part==0&&opt!=null&&opt.Depth&&mask==null;}}
  internal void Configure(WidgetOptions o,int index,WidgetLight sample,Rect area,double w,double h,bool fit,int matte){
   Geometry clip=index==0&&o.Depth&&sample!=null&&sample.Ridge!=null?sample.Ridge.Mask(area,o.Natural(0),w,h,fit):null;
   Set(o,index,sample!=null&&sample.Bright(area,w,h,fit,matte),DateTime.Now,clip);
  }
  internal void Set(WidgetOptions options,int index,bool light,DateTime time,Geometry clip=null){
   mask=clip;
   opt=options;part=index;bright=light;now=time;InvalidateVisual();
  }
  internal void Tick(DateTime time){
   if(opt==null||Hidden)return;
   if(now.Date!=time.Date||part!=1&&(now.Minute!=time.Minute||now.Hour!=time.Hour||part==0&&opt.Seconds&&now.Second!=time.Second)){
    now=time;InvalidateVisual();
   }
  }
  internal void Reveal(bool delay){
   var ease=new SineEase{EasingMode=EasingMode.EaseInOut};
   // Base opacity stays visible even when the animation is canceled.
   Opacity=1;
   if(!delay){
    BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(570)){FillBehavior=FillBehavior.Stop,EasingFunction=ease});
    return;
   }
   var sequence=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
   sequence.KeyFrames.Add(new DiscreteDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.Zero)));
   sequence.KeyFrames.Add(new DiscreteDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(430))));
   sequence.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1000)),ease));
   BeginAnimation(OpacityProperty,sequence);
  }
  DrawingContext dc;
  CultureInfo culture;
  Brush fg,accent;
  void Label(string value,double x,double y,double size,Brush color,Typeface font,double limit=206){
   var t=new FormattedText(value,culture,FlowDirection.LeftToRight,font,size,color,1);
   double k=Math.Min(1,limit/Math.Max(t.Width,1));
   dc.PushTransform(new TranslateTransform(x,y));
   dc.PushTransform(new ScaleTransform(k,k));
   dc.DrawText(t,new Point(-t.Width/2,-t.Height/2-size*.03));dc.Pop();dc.Pop();
  }
  void Dot(double x,double y,double radius,Brush brush){dc.DrawEllipse(brush,null,new Point(x,y),radius,radius);}
  void Line(double x,double y,double a,double b,Brush color,double width){
   dc.DrawLine(new Pen(color,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},new Point(x,y),new Point(a,b));
  }
  void Ray(double angle,double start,double end,Brush color,double width){
   double x=Math.Sin(angle),y=-Math.Cos(angle);Line(x*start,y*start,x*end,y*end,color,width);
  }
  protected override void OnRender(DrawingContext g){
   if(opt==null||Hidden||ActualWidth<1||ActualHeight<1)return;
   dc=g;culture=L.T("ru","en")=="ru"?Russian:English;
   Size sz=opt.Natural(part);
   double k=Math.Min(ActualWidth/sz.Width,ActualHeight/sz.Height);
   g.PushTransform(new TranslateTransform(ActualWidth/2,ActualHeight/2));
   g.PushTransform(new ScaleTransform(k,k));
   if(mask!=null)g.PushClip(mask);
   int id=opt.Style;
   bool tinted=id==3||id==9||id==15||id==14||id==2||id==13||id==5;
   bool dark=opt.Color==2||opt.Color==0&&(id==14||bright);
   fg=opt.Color==0?(dark?Dark:White):Solid(Colors[opt.Color]);
   accent=dark?Make(255,0,96,98):(id==3||id==15||id==1?Mint:Gold);
   if((part>=2||part==1&&opt.Format!=0)&&!tinted){
    var backing=dark?Make(211,246,251,253):Make(180,8,25,37);
    g.DrawRoundedRectangle(backing,null,new Rect(-sz.Width/2+3,-sz.Height/2+3,sz.Width-6,sz.Height-6),id==6||id==10?5:13,id==6||id==10?5:13);
   }else if(tinted){
    Brush glass=dark?(id==14?Cream:id==9?Make(230,255,225,199):id==3?Make(225,183,222,255):id==15?Make(207,227,251,255):Make(216,235,247,233)):id==9?Make(209,47,18,31):
     id==3?Make(213,34,64,115):id==15?Make(198,11,39,54):Make(160,11,26,34);
    var border=new Pen(id==9?Gold:Make(98,229,255,255),1);
    if(part==0&&(opt.Analog||id==5)){
     g.DrawEllipse(glass,border,new Point(),81,81);
    }else if(part==0&&id==9){
     var arch=Geometry.Parse("M-103,69 L-103,-2 Q-101,-42 0,-70 Q101,-42 103,-2 L103,69 Z");
     g.DrawGeometry(glass,border,arch);
     Label("✧",0,-42,21,accent,Serif);
    }else{
     g.DrawRoundedRectangle(glass,border,new Rect(-sz.Width/2+3,-sz.Height/2+3,sz.Width-6,sz.Height-6),14,14);
     if(id==14&&part==1)foreach(int x in new[]{-73,73})Line(x,-sz.Height/2+2,x,-sz.Height/2+12,Make(255,147,78,42),4);
    }
   }else{
    // Local contrast for small type on detailed photographs.
    var shade=dark?new RadialGradientBrush(Color.FromArgb(100,255,255,255),Color.FromArgb(0,255,255,255)):
     new RadialGradientBrush(Color.FromArgb(150,2,14,25),Color.FromArgb(0,2,14,25));
    g.DrawRectangle(shade,null,new Rect(-sz.Width/2,-sz.Height/2,sz.Width,sz.Height));
   }
   if(part==0)Clock(id);else if(part==1)Calendar(id);else if(part==2)SunPath(id);else Prayers(id);
   if(mask!=null)g.Pop();
   g.Pop();g.Pop();dc=null;
  }
  void Clock(int id){
   if(opt.Analog){
    for(int i=0;i<60;i++){
     double a=i*Math.PI/30;
     bool full=i%5==0;
     Ray(a,full?64:70,74,fg,full?1.7:.6);
     if(full&&(id!=14||i%15==0))Label(id==13?Roman[i/5]:(i==0?12:i/5).ToString(),52*Math.Sin(a),-52*Math.Cos(a),11,fg,id==14?Bold:Serif,22);
    }
    Ray((now.Hour%12+now.Minute/60.0)*Math.PI/6,-5,35,fg,4);
    Ray(now.Minute*Math.PI/30,-6,57,fg,2.4);
    if(opt.Seconds)Ray(now.Second*Math.PI/30,-8,64,accent,1.3);
    Dot(0,0,4,accent);return;
   }
   string time=now.ToString((opt.Twelve?"hh":"HH")+":mm"+(opt.Seconds?":ss":""),CultureInfo.InvariantCulture);
   string suffix=opt.Twelve?(now.Hour<12?" AM":" PM"):"";
   if(id==6){
    Label(time.Substring(0,2),0,-36,93,accent,Heavy);
    Label(time.Substring(3,2),0,35,93,fg,Heavy);
    Label((opt.Seconds?time.Substring(6):"")+suffix,84,38,16,fg,Bold,48);return;
   }
   if(id==5){
    int count=DateTime.DaysInMonth(now.Year,now.Month);
    for(int i=0;i<count;i++){
     double a=2*Math.PI*i/count;
     double x=70*Math.Sin(a),y=-70*Math.Cos(a);
     if(i+1==now.Day)Dot(x,y,6.6,accent);
     Label((i+1).ToString(),x,y,7.3,i+1==now.Day?(accent==Gold||accent==Mint?Dark:White):fg,Bold);
    }
    Label(time+suffix,0,0,44,fg,Thin,116);return;
   }
   if(id==7||id==11){
    double p=now.TimeOfDay.TotalMinutes/1440;
    if(opt.Docked){int rise,set;p=SunProgress(out rise,out set);}
    for(int i=0;i<72;i++){
     double a=i*Math.PI/72,b=(i+1)*Math.PI/72;
     Line(-100*Math.Cos(a),36-84*Math.Sin(a),-100*Math.Cos(b),36-84*Math.Sin(b),i<72*p?accent:fg,1);
     if(id==11&&i%3==0)Line(-100*Math.Cos(a),36-84*Math.Sin(a),-94*Math.Cos(a),36-78*Math.Sin(a),fg,1);
    }
    double x=-100*Math.Cos(Math.PI*p),y=36-84*Math.Sin(Math.PI*p);
    Dot(x,y,12,Make(70,255,194,81));Dot(x,y,5,accent);
    Label(time+suffix,0,9,55,fg,Thin,154);return;
   }
   if(id==8)time=time.Replace(":","│");
   if(id==12)Label(culture.DateTimeFormat.GetDayName(now.DayOfWeek),0,-40,24,fg,Script);
   if(id==10)Line(-94,42,94,42,accent,2);
   Label(time+suffix,0,id==9||id==12?14:0,id==4?65:id==15?68:id==3?61:84,fg,
    id==4||id==9?Serif:id==10?Bold:Thin,id==9?169:202);
  }
  void Calendar(int id){
   var font=id==2||id==4||id==9||id==13?Serif:Bold;
   var day=culture.DateTimeFormat;
   if(opt.Format==0){
    var label=now.ToString(culture==Russian?"dddd, d MMMM":"dddd, MMMM d",culture);
    Label(culture.TextInfo.ToUpper(label.Substring(0,1))+label.Substring(1),0,0,17,fg,font,194);return;
   }
   bool week=opt.Format==1;
   int weekday=((int)now.DayOfWeek+6)%7;
   var first=new DateTime(now.Year,now.Month,1);
   int offset=((int)first.DayOfWeek+6)%7;
   int count=DateTime.DaysInMonth(now.Year,now.Month);
   int rows=(count+offset+6)/7;
   string month=day.GetMonthName(now.Month);
   month=culture.TextInfo.ToUpper(month.Substring(0,1))+month.Substring(1);
   Label(month+(week?"":"  "+now.Year),0,week?-30:-74,15,fg,font);
   for(int i=0;i<7;i++){
    string label=day.GetAbbreviatedDayName((DayOfWeek)((i+1)%7)).TrimEnd('.');
    Label(label,(i-3)*(week?28:27),week?-3:-47,10.6,fg,Plain,23);
   }
   for(int j=0;j<(week?7:count);j++){
    int cell=week?j:j+offset;
    double x=(cell%7-3)*(week?28:27),dy=116.0/rows;
    double y=week?20:-36+dy*(cell/7+.5);
    bool today=week?j==weekday:j+1==now.Day;
    if(today)Dot(x,y,week?11:Math.Min(10,dy*.47),accent);
    int d=week?now.AddDays(j-weekday).Day:j+1;
    Label(d.ToString(),x,y,week?12.5:11.5,today?(accent==Mint||accent==Gold?Dark:White):fg,today?Bold:Plain);
   }
  }
 }
}
