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
   Serif=new Typeface("Georgia"),Heavy=new Typeface("Segoe UI Black");
  static readonly Brush White=Brushes.White,Dark=Make(255,14,34,48),Gold=Make(255,255,213,146);
  static Brush Make(byte a,byte r,byte g,byte b){return Solid(Color.FromArgb(a,r,g,b));}
  static Brush Solid(Color color){var brush=new SolidColorBrush(color);brush.Freeze();return brush;}
  // Cached pairs keep the same material for a style across widget types.
  static Brush[] Materials(byte opacity,params int[] rgb){
   return Array.ConvertAll(rgb,c=>Make(opacity,(byte)(c>>16),(byte)(c>>8),(byte)c));
  }
  static readonly Brush[] Night=Materials(215,0x0d2332,0x102e24,0x1d3d67,0x432936,0x151936,0x542a18,0x3a2420,0x1f394b,0x2f121f,0x223031,0x172f43,0x3b3143,0x101f18,0x42281b,0x0d293a);
  static readonly Brush[] Day=Materials(227,0xeff8fc,0xe5f3df,0xb7deff,0xffeeea,0xe1e4ff,0xffd798,0xffedd3,0xe0f3ff,0xffe1c7,0xf5f2e3,0xf1eddd,0xf4e8f4,0xe4ddbb,0xfff7e0,0xe3fbff);
  static readonly Brush[] Strong=Materials(255,0x006062,0x245637,0x234572,0x893241,0x433d91,0x852d0e,0x844216,0x26546f,0x7f3724,0x76511b,0x754109,0x753853,0x574622,0x913720,0x055268);
  static readonly Brush[] Soft=Materials(255,0x8befd6,0xffda91,0x9bffcf,0xffcfca,0xbdcaff,0xffce88,0xffc971,0xc3e6fe,0xffd592,0xffbc65,0xffdf8d,0xf5c1e6,0xf5da9b,0xffc799,0x88eae6);
  Brush markerInk;
  WidgetOptions opt;
  int part;
  bool bright,archPair;
  DateTime now;
  Geometry mask;
  internal bool Hidden{get{return part==0&&opt!=null&&opt.Depth&&mask==null;}}
  internal void Configure(WidgetOptions o,int index,WidgetLight sample,Rect area,double w,double h,bool fit,int matte){
   Geometry clip=index==0&&o.Depth&&sample!=null&&sample.Ridge!=null?sample.Ridge.Mask(area,o.Natural(0),w,h,fit):null;
   Set(o,index,sample!=null&&sample.Bright(area,w,h,fit,matte),DateTime.Now,clip,index<2&&ThemeLayouts.ArchPair(o,w,h));
  }
  AnimationClock outgoing,incoming;
  bool nextLight;
  internal bool Blending{get{return incoming!=null;}}
  internal void EndTone(){
   if(incoming==null)return;
   incoming.Completed-=ToneDone;
   incoming=outgoing=null;
   InvalidateVisual();
  }
  void ToneDone(object sender,EventArgs e){
   // During a desktop reveal the real wallpaper is still the old one.
   // Hold the final colours until commit or cancellation.
   if(sender==incoming&&bright==nextLight)EndTone();
  }
  internal void BlendTo(bool light,WallpaperMotion motion,double x,double y,bool explorer){
   EndTone();
   if(opt==null||motion==null||bright==light||Hidden||opt.Colors[part]!=0)return;
   // These styles have a fixed palette in Auto mode (see DrawTheme).
   int id=opt.Styles[part];
   if(id==2||id==3||id==4||id==8||id==9||id==13||id==14||id==10&&part==3)return;
   var fade=motion.Tone(x,y,explorer);
   incoming=fade.CreateClock();
   fade.From=1;fade.To=0;
   outgoing=fade.CreateClock();
   nextLight=light;
   incoming.Completed+=ToneDone;
   InvalidateVisual();
  }
  internal void Set(WidgetOptions options,int index,bool light,DateTime time,Geometry clip=null,bool joined=false){
   if(Blending&&(light!=nextLight||index!=part||options.Colors[index]!=0||options.Styles[index]!=opt.Styles[part]))EndTone();
   EndDigits();
   mask=clip;archPair=joined;
   opt=options;part=index;bright=light;now=time;InvalidateVisual();
  }
  internal void Tick(DateTime time){
   if(opt==null||Hidden)return;
   if(now.Date!=time.Date||part!=1&&(now.Minute!=time.Minute||now.Hour!=time.Hour||part==0&&opt.Seconds&&now.Second!=time.Second)){
    var previous=now;
    now=time;
    if(part==0&&!opt.Analog&&opt.DigitEffect!=0)StartDigits(previous,IsVisible&&WallpaperMotion.Allowed());
    InvalidateVisual();
   }
  }
  // One short WPF timeline per clock change, shared by every changing glyph.
  // Distances are in cell heights so the same motion works for all typefaces.
  sealed class DigitChange {
   internal readonly string Previous;
   internal readonly ClockGroup Group;
   internal readonly AnimationClock In,Out;
   internal readonly TranslateTransform Rise,Fall;
   internal DigitChange(string previous,int effect){
    Previous=previous;
    bool roll=effect==2;
    double travel=roll?1.01:effect==1?.12:0;
    var duration=TimeSpan.FromMilliseconds(roll?460:effect==1?400:340);
    // Keep motion and opacity on one time base. The frame request applies
    // only to this short transition, never to the dispatcher or other widgets.
    var timeline=new ParallelTimeline();
    Timeline.SetDesiredFrameRate(timeline,60);
    if(!roll){
     timeline.Children.Add(Curve(0,1,duration));
     timeline.Children.Add(Curve(1,0,duration));
    }
    if(travel>0){
     timeline.Children.Add(Curve(0,-travel,duration));
     timeline.Children.Add(Curve(travel,0,duration));
    }
    Group=timeline.CreateClock();
    var tracks=Group.Children;
    int i=0;
    if(!roll){
     In=(AnimationClock)tracks[i++];
     Out=(AnimationClock)tracks[i++];
    }
    if(travel>0){
     Rise=new TranslateTransform();Fall=new TranslateTransform(0,travel);
     Rise.ApplyAnimationClock(TranslateTransform.YProperty,(AnimationClock)tracks[i++]);
     Fall.ApplyAnimationClock(TranslateTransform.YProperty,(AnimationClock)tracks[i]);
    }
   }
   static DoubleAnimation Curve(double from,double to,TimeSpan duration){
    return new DoubleAnimation(from,to,duration){AccelerationRatio=.35,DecelerationRatio=.45};
   }
  }
  DigitChange digits;
  internal bool ChangingDigits{get{return digits!=null;}}
  string ClockText(DateTime t){
   return t.ToString((opt.Twelve?"hh":"HH")+":mm"+(opt.Seconds?":ss":""),CultureInfo.InvariantCulture);
  }
  internal void EndDigits(){
   if(digits==null)return;
   digits.Group.Completed-=DigitsDone;
   digits.Group.Controller.Remove();
   digits=null;InvalidateVisual();
  }
  void DigitsDone(object sender,EventArgs e){
   if(digits!=null&&sender==digits.Group)EndDigits();
  }
  internal void StartDigits(DateTime previous,bool allowed){
   EndDigits();
   if(!allowed||part!=0||opt==null||!opt.Clock||opt.Analog||opt.DigitEffect==0||Hidden)return;
   // Resuming after sleep or correcting the system clock should show the time immediately.
   long unit=opt.Seconds?TimeSpan.TicksPerSecond:TimeSpan.TicksPerMinute;
   if(now.Ticks/unit-previous.Ticks/unit!=1)return;
   digits=new DigitChange(ClockText(previous),opt.DigitEffect);
   digits.Group.Completed+=DigitsDone;
   InvalidateVisual();
  }
  internal void PreviewDigits(){
   if(opt!=null&&opt.Clock&&!opt.Analog&&opt.DigitEffect!=0)
    StartDigits(now.AddSeconds(opt.Seconds?-1:-60),WallpaperMotion.Allowed());
  }
  void DrawCell(char value,int index,Rect cell,Action<char> draw){
   if(digits==null||digits.Previous[index]==value){draw(value);return;}
   dc.PushClip(new RectangleGeometry(cell));
   for(int i=0;i<2;i++){
    bool entering=i==1;
    var shift=entering?digits.Fall:digits.Rise;
    var opacity=entering?digits.In:digits.Out;
    if(opacity!=null)dc.PushOpacity(entering?0:1,opacity);
    if(shift!=null){
     dc.PushTransform(new ScaleTransform(1,cell.Height));
     dc.PushTransform(shift);
     dc.PushTransform(new ScaleTransform(1,1/cell.Height));
    }
    draw(entering?value:digits.Previous[index]);
    if(shift!=null){dc.Pop();dc.Pop();dc.Pop();}
    if(opacity!=null)dc.Pop();
   }
   dc.Pop();
  }
  // Keep the original text layout, including punctuation and AM/PM. Replace
  // only the changing digits with moving glyphs while the effect is active.
  void TimeLabel(string value,double x,double y,double size,Brush color,Typeface font,double limit,int offset=0){
   if(digits==null){Label(value,x,y,size,color,font,limit);return;}
   var text=new FormattedText(value,culture,FlowDirection.LeftToRight,font,size,color,1);
   double k=Math.Min(1,limit/Math.Max(text.Width,1));
   var origin=new Point(-text.Width/2,-text.Height/2-size*.03);
   dc.PushTransform(new TranslateTransform(x,y));
   dc.PushTransform(new ScaleTransform(k,k));
   for(int i=0;i<value.Length&&i+offset<digits.Previous.Length;i++){
    if(value[i]<'0'||value[i]>'9'||value[i]==digits.Previous[i+offset])continue;
    var bounds=text.BuildHighlightGeometry(origin,i,1).Bounds;
    var cell=new Rect(bounds.Left,-size*.49,bounds.Width,size*.98);
    text.SetForegroundBrush(Brushes.Transparent,i,1);
    DrawCell(value[i],i+offset,cell,c=>{
     var glyph=new FormattedText(c.ToString(),culture,FlowDirection.LeftToRight,font,size,color,1);
     dc.DrawText(glyph,new Point(bounds.Left+(bounds.Width-glyph.Width)/2,origin.Y));
    });
   }
   dc.DrawText(text,origin);
   dc.Pop();dc.Pop();
  }
  DrawingContext dc;
  CultureInfo culture;
  Brush fg,accent;
  void Label(string value,double x,double y,double size,Brush color,Typeface font,double limit=206,TextAlignment align=TextAlignment.Center){
   var t=new FormattedText(value,culture,FlowDirection.LeftToRight,font,size,color,1);
   double k=Math.Min(1,limit/Math.Max(t.Width,1));
   dc.PushTransform(new TranslateTransform(x,y));
   dc.PushTransform(new ScaleTransform(k,k));
   double left=align==TextAlignment.Left?0:align==TextAlignment.Right?-t.Width:-t.Width/2;
   dc.DrawText(t,new Point(left,-t.Height/2-size*.03));dc.Pop();dc.Pop();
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
   // WPF composites the two vector drawings. No per-frame sampling or timer.
   if(Blending){
    g.PushOpacity(1,outgoing);DrawPalette(sz,!nextLight);g.Pop();
    g.PushOpacity(0,incoming);DrawPalette(sz,nextLight);g.Pop();
   }else DrawPalette(sz,bright);
   if(mask!=null)g.Pop();
   g.Pop();g.Pop();dc=null;
  }
  void DrawPalette(Size sz,bool light){
   int id=opt.Styles[part],color=opt.Colors[part];
   bool dark=color==2||color==0&&light;
   fg=color==0?(dark?Dark:White):Solid(Colors[color]);
   markerInk=dark?White:Dark;
   accent=(dark?Strong:Soft)[id-1];
   if(id==ThemeLayouts.SolarPath)SolarFace(sz,dark);
   else DrawTheme(id,sz,color,dark);
  }
  // Existing Solar Path appearance, including the horizon mask and solar marker.
  void SolarFace(Size sz,bool dark){
   const int id=ThemeLayouts.SolarPath;
   if(part!=0||opt.Analog){
    var material=(dark?Day:Night)[id-1];
    if(part==0){
     dc.DrawEllipse(material,null,new Point(),81,81);
     dc.DrawEllipse(null,new Pen(accent,1),new Point(),77,77);
    }else dc.DrawRoundedRectangle(material,null,new Rect(-sz.Width/2+3,-sz.Height/2+3,sz.Width-6,sz.Height-6),13,13);
   }else{
    dc.DrawRectangle(dark?LightShade:DarkShade,null,new Rect(-sz.Width/2,-sz.Height/2,sz.Width,sz.Height));
   }
   if(part==1){SolarCalendar();return;}
   if(part==2){SunPath(id);return;}
   if(part==3){Prayers(id);return;}
   if(opt.Analog){
    for(int i=0;i<60;i++){
     double a=i*Math.PI/30;
     bool full=i%5==0;
     Ray(a,full?64:70,74,fg,full?1.7:.6);
     if(full)Label((i==0?12:i/5).ToString(),52*Math.Sin(a),-52*Math.Cos(a),11,fg,Serif,22);
    }
    Ray((now.Hour%12+now.Minute/60.0)*Math.PI/6,-5,35,fg,4);
    Ray(now.Minute*Math.PI/30,-6,57,fg,2.4);
    if(opt.Seconds)Ray(now.Second*Math.PI/30,-8,64,accent,1.3);
    Dot(0,0,4,accent);return;
   }
   string time=ClockText(now);
   string suffix=opt.Twelve?(now.Hour<12?" AM":" PM"):"";
   double p=now.TimeOfDay.TotalMinutes/1440;
   if(opt.Docked){int rise,set;p=SunProgress(out rise,out set);}
   for(int i=0;i<72;i++){
    double a=i*Math.PI/72,b=(i+1)*Math.PI/72;
    Line(-100*Math.Cos(a),36-84*Math.Sin(a),-100*Math.Cos(b),36-84*Math.Sin(b),i<72*p?accent:fg,1);
    if(i%3==0)Line(-100*Math.Cos(a),36-84*Math.Sin(a),-94*Math.Cos(a),36-78*Math.Sin(a),fg,1);
   }
   double x=-100*Math.Cos(Math.PI*p),y=36-84*Math.Sin(Math.PI*p);
   Dot(x,y,12,Make(70,255,194,81));Dot(x,y,5,accent);
   TimeLabel(time+suffix,0,9,55,fg,Thin,154);
  }
  void SolarCalendar(){
   var font=Bold;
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
    Label(d.ToString(),x,y,week?12.5:11.5,today?markerInk:fg,today?Bold:Plain);
   }
  }
 }
}
