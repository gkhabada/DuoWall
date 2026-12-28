using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Duo {
 sealed class WidgetOptions {
  internal const int Normal=15,StyleCount=17;
  internal static readonly int[] Sizes=Enumerable.Range(0,26).Select(i=>25+5*i).ToArray();
  static readonly int[] LegacyScale={7,10,13,15,18,21,25,25};
  static readonly int[] Formats={1,2,2,0,0,1,1,0,2,1,1,1,1,2,2,2,2};
  static readonly string[] Ru={"Высота","Швейцарская сетка","Перекидные часы","Киото","Блик","Кольца","Золотой час","Атлас","Михраб","Масштаб","Солнечный путь","Этюд","Гербарий","Панорама","Лёд","Закат в горах","Прибой"};
  static readonly string[] En={"Altitude","Swiss grid","Flip clock","Kyoto","Glint","Rings","Golden hour","Atlas","Mihrab","Scale","Solar path","Etude","Herbarium","Panorama","Ice","Mountain sunset","Surf"};
  internal int Format=1;
  internal int[] Styles={1,1,1,1},Colors=new int[Parts];
  internal int Style{get{return Styles[0];}set{for(int i=0;i<Parts;i++)Styles[i]=value;}}
  internal bool Analog;
  internal bool Clock,Calendar,Seconds,Twelve;
  internal bool ClockPlate=true;
  // The legacy animation flag maps to Off (0) or Lift (1) without rewriting profiles.
  internal int DigitEffect=1;
  internal const int Parts=4;
  internal int City,SunMode,PrayerMode;
  internal int SunCity;
  internal int[] Recent=new int[0];
  internal void ChooseCity(int id,bool prayer){
   if(prayer){
    if(!DayTimes.Get(id).HasPrayers)throw new ArgumentException();
    City=id;
   }else SunCity=id;
   Recent=new[]{id}.Concat(Recent.Where(x=>x!=id)).Take(5).ToArray();
  }
  internal bool Sun,Prayers,Depth;
  internal bool Enabled(int i){return i==0?Clock:i==1?Calendar:i==2?Sun:Prayers;}
  internal int First{get{return Clock?0:Calendar?1:Sun?2:3;}}
  internal bool Docked{get{return Clock&&Sun&&SunMode==0;}}
  internal int[] Scale={Normal,Normal,Normal,Normal};
  internal Point[] Position={new Point(.5,.27),new Point(.5,.59),new Point(.5,.83),new Point(.78,.74)};
  internal bool Any{get{return Clock||Calendar||Sun||Prayers;}}
  static bool LegacyAnalog(int id){return id==2||id==13||id==14;}
  internal static string Name(int id){return L.T(Ru[id-1],En[id-1]);}
  internal static int DefaultFormat(int id){return Formats[id-1];}
  internal WidgetOptions Copy(){
   var o=(WidgetOptions)MemberwiseClone();
   o.Styles=(int[])Styles.Clone();o.Colors=(int[])Colors.Clone();
   o.Recent=(int[])Recent.Clone();o.Scale=(int[])Scale.Clone();o.Position=(Point[])Position.Clone();return o;
  }
  internal void Preset(int id,bool tall){
   Style=id;Analog=LegacyAnalog(id);Format=DefaultFormat(id);Scale[0]=Scale[1]=Normal;
   if(!tall&&(Format==2||Analog||id==6)){
    Position[0]=new Point(.31,.47);Position[1]=new Point(.69,.47);
   }else{
    Position[0]=new Point(.5,tall?.26:.27);
    Position[1]=new Point(.5,tall?.61:Style==5?.76:.64);
   }
  }
  internal Size Natural(int part){return ThemeLayouts.Measure(this,part);}
  // Coordinates are normalized centers, independent of resolution, DPI and preview size.
  internal Rect Bounds(int part,double w,double h,WidgetLight sample=null,bool fit=false){
   var size=ThemeLayouts.Frame(this,part,w,h);
   double k=Math.Min(w/size.Width,h/size.Height)*.965;
   double scale=Math.Min(k,Math.Min(w,h)/410*Sizes[Scale[part]]/100.0);
   double a=size.Width*scale,b=size.Height*scale;
   var pos=Position[part];
   if(part==2&&Docked){
    var clock=Bounds(0,w,h,sample,fit);
    double gap=ThemeLayouts.UsesPanel(Styles[0])&&Styles[2]==Styles[0]?10*scale:3;
    double top=clock.Bottom+b+gap<=h?clock.Bottom+gap:Math.Max(0,clock.Top-b-gap);
    return new Rect(Math.Max(0,Math.Min(w-a,clock.X+(clock.Width-a)/2)),top,a,b);
   }
   var area=new Rect(Math.Max(0,Math.Min(w-a,pos.X*w-a/2)),Math.Max(0,Math.Min(h-b,pos.Y*h-b/2)),a,b);
   if(part==0&&Depth&&sample!=null&&sample.Ridge!=null)area.Y=sample.Ridge.Align(area,w,h,fit);
   return area;
  }
  internal static Point Center(double x,double y,double w,double h,Size size,bool snap){
   if(snap&&Math.Abs(x-w/2)<6)x=w/2;
   if(snap&&Math.Abs(y-h/2)<6)y=h/2;
   return new Point(Math.Max(size.Width/2,Math.Min(w-size.Width/2,x))/w,Math.Max(size.Height/2,Math.Min(h-size.Height/2,y))/h);
  }
  // Geometry is evaluated in display pixels, including any clock/sun attachment.
  internal int Conflicts(double w,double h,WidgetLight light,bool fit,double gap=0){
   int mask=0;
   for(int i=0;i<Parts;i++)if(Enabled(i)){
    var a=Bounds(i,w,h,light,fit);
    a.Inflate(gap,gap);
    for(int j=i+1;j<Parts;j++)if(Enabled(j)){
     if(i==0&&j==2&&Docked)continue;
     var other=Bounds(j,w,h,light,fit);
     if(a.IntersectsWith(other))mask|=(1<<i)|(1<<j);
    }
   }
   return mask;
  }
  internal void FindFree(int index,double w,double h,WidgetLight light,bool fit){
   if(!Enabled(index)||index==2&&Docked)return;
   int watch=1<<index;
   if(index==0&&Docked)watch|=4;
   if((Conflicts(w,h,light,fit)&watch)==0)return;
   var origin=Position[index];var best=origin;double cost=double.MaxValue;
   var size=Bounds(index,w,h,light,fit).Size;
   for(int y=0;y<=12;y++)for(int x=0;x<=12;x++){
    var p=Center(w*x/12,h*y/12,w,h,size,false);
    double d=(p-origin).LengthSquared;
    if(d>=cost)continue;
    Position[index]=p;
    if((Conflicts(w,h,light,fit,Math.Min(w,h)*.012)&watch)==0){best=p;cost=d;}
   }
   Position[index]=best;
  }
  // Compute an optional preview only on demand. Leave the persisted layout untouched.
  internal WidgetOptions Balanced(double w,double h,WidgetLight light,bool fit){
   var arranged=ThemeLayouts.ArrangePanels(this,w,h,light,fit);
   if(arranged!=null)return arranged;
   var order=new List<int>();
   for(int i=0;i<Parts;i++)if(Enabled(i)&&!(i==2&&Docked))order.Add(i);
   if(order.Count==0)return Copy();
   for(int shrink=0;shrink<Sizes.Length;shrink++){
    var next=Copy();
    for(int i=0;i<Parts;i++)if(Enabled(i))next.Scale[i]=Math.Max(0,Scale[i]-shrink);
    int n=order.Count;
    foreach(int columns in (w<h?new[]{1,2}:new[]{2,3,1,4})){
     if(columns>n)continue;
     int rows=(n+columns-1)/columns;
     double pad=Math.Min(w,h)*.024,available=h-(rows+1)*pad;
     var heights=new double[rows];
     for(int k=0;k<n;k++){
      int i=order[k],row=k/columns;
      double height=next.Bounds(i,w,h).Height;
      if(i==0&&Docked)height+=next.Bounds(2,w,h).Height+4;
      heights[row]=Math.Max(heights[row],height);
     }
     double extra=(available-heights.Sum())/(rows+1);
     if(extra<0)continue;
     double top=pad+extra;
     for(int k=0;k<n;k++){
      int i=order[k],row=k/columns,count=Math.Min(columns,n-row*columns);
      double cy=top+heights[row]/2;
      if(i==0&&Docked)cy-=(next.Bounds(2,w,h).Height+4)/2;
      next.Position[i]=new Point(((k%columns)+.5)/count,cy/h);
      if(k%columns==count-1)top+=heights[row]+pad+extra;
     }
     if(next.Conflicts(w,h,light,fit,pad*.5)==0)return next;
    }
   }
   return null;
  }
  internal void RestoreEdit(WidgetOptions from){
   CopyGeometry(from);Styles=(int[])from.Styles.Clone();Colors=(int[])from.Colors.Clone();
   Format=from.Format;Clock=from.Clock;Calendar=from.Calendar;Seconds=from.Seconds;Twelve=from.Twelve;ClockPlate=from.ClockPlate;Analog=from.Analog;DigitEffect=from.DigitEffect;
   Sun=from.Sun;Prayers=from.Prayers;Depth=from.Depth;City=from.City;SunCity=from.SunCity;
   SunMode=from.SunMode;PrayerMode=from.PrayerMode;Recent=(int[])from.Recent.Clone();
  }
  internal void CopyGeometry(WidgetOptions from){
   Position=(Point[])from.Position.Clone();Scale=(int[])from.Scale.Clone();
  }
  static int Unit(double value){return (int)Math.Round(value*10000);}
  internal string Encode(){
   return "v3:"+string.Join(",",new[]{Style,Format,Colors[0],Clock?1:0,Calendar?1:0,Seconds?1:0,Twelve?1:0,DigitEffect,
    Scale[0],Scale[1],Unit(Position[0].X),Unit(Position[0].Y),Unit(Position[1].X),Unit(Position[1].Y),
    Sun?1:0,Prayers?1:0,SunMode,PrayerMode,City,Depth?1:0,Scale[2],Scale[3],Unit(Position[2].X),Unit(Position[2].Y),Unit(Position[3].X),Unit(Position[3].Y),SunCity,Recent.Length}.Concat(Recent).Concat(Styles.Skip(1)).Concat(Colors.Skip(1)).Concat(new[]{Analog?1:0,ClockPlate?1:0}));
  }
  internal static WidgetOptions Parse(string value){
   if(value.Length>192)return null;
   // v2 profiles default to the theme's plate. v3 adds the per-monitor clock switch.
   bool v3=value.StartsWith("v3:",StringComparison.Ordinal);
   var modern=v3||value.StartsWith("v2:",StringComparison.Ordinal);
   var parts=(modern?value.Substring(3):value).Split(',');int[] max={StyleCount,2,5,1,1,1,1,1,7,7,10000,10000,10000,10000,1,1,2,2,DayTimes.Count-1,1,7,7,10000,10000,10000,10000};
   var v=new int[max.Length];
   int fields=parts.Length-(modern?(v3?8:7):0);
   if(modern){
    if(fields<28)return null;
    max[7]=3;
    max[8]=max[9]=max[20]=max[21]=Sizes.Length-1;
   }
   bool old=!modern&&(fields==14||fields==26);
   if(!old&&(fields<28||fields>33))return null;
   v[20]=v[21]=3;v[22]=5000;v[23]=8300;v[24]=7800;v[25]=7400;
   for(int i=0;i<Math.Min(parts.Length,v.Length);i++)
    if(!int.TryParse(parts[i],NumberStyles.None,CultureInfo.InvariantCulture,out v[i])||v[i]>max[i])return null;
   if(v[0]==0||(old?v[18]>=DayTimes.LegacyCount:!DayTimes.Get(v[18]).HasPrayers))return null;
   int sun=v[18],count=0;
   if(!old&&(!int.TryParse(parts[26],NumberStyles.None,CultureInfo.InvariantCulture,out sun)||sun>=DayTimes.Count||
    !int.TryParse(parts[27],NumberStyles.None,CultureInfo.InvariantCulture,out count)||count!=fields-28))return null;
   var recent=new int[count];
   for(int i=0;i<count;i++)
    if(!int.TryParse(parts[i+28],NumberStyles.None,CultureInfo.InvariantCulture,out recent[i])||recent[i]>=DayTimes.Count||
     Array.IndexOf(recent,recent[i],0,i)>=0)return null;
   var styles=Enumerable.Repeat(v[0],Parts).ToArray();
   var colors=Enumerable.Repeat(v[2],Parts).ToArray();
   bool analog=LegacyAnalog(v[0]);
   if(modern){
    for(int i=1;i<Parts;i++){
     if(!int.TryParse(parts[fields+i-1],NumberStyles.None,CultureInfo.InvariantCulture,out styles[i])||styles[i]<1||styles[i]>StyleCount||
        !int.TryParse(parts[fields+i+2],NumberStyles.None,CultureInfo.InvariantCulture,out colors[i])||colors[i]>5)return null;
    }
    if(parts[fields+6]!="0"&&parts[fields+6]!="1")return null;
    analog=parts[fields+6]=="1";
    if(v3&&parts[fields+7]!="0"&&parts[fields+7]!="1")return null;
   }else foreach(int i in new[]{8,9,20,21})v[i]=LegacyScale[v[i]];
   return new WidgetOptions{Styles=styles,Colors=colors,ClockPlate=!v3||parts[fields+7]=="1",Analog=analog,Format=v[1],Clock=v[3]==1,Calendar=v[4]==1,Seconds=v[5]==1,
    Twelve=v[6]==1,DigitEffect=v[7],Sun=v[14]==1,Prayers=v[15]==1,SunMode=v[16],PrayerMode=v[17],City=v[18],SunCity=sun,Recent=recent,Depth=v[19]==1,
    Scale=new[]{v[8],v[9],v[20],v[21]},
    Position=new[]{new Point(v[10]/10000.0,v[11]/10000.0),new Point(v[12]/10000.0,v[13]/10000.0),
     new Point(v[22]/10000.0,v[23]/10000.0),new Point(v[24]/10000.0,v[25]/10000.0)}};
  }
 }
 sealed class WidgetStore {
  readonly Dictionary<string,WidgetOptions> options=new Dictionary<string,WidgetOptions>();
  readonly string file,prior,previous,legacy;
  internal bool Damaged{get;private set;}
  internal WidgetStore(string home){
   legacy=Path.Combine(home,"widgets-v6.txt");
   previous=Path.Combine(home,"widgets-v61.txt");
   prior=Path.Combine(home,"widgets-v63.txt");
   file=Path.Combine(home,"widgets-v64.txt");
   Read();
  }
  void Read(){
   var loaded=new Dictionary<string,WidgetOptions>();
   Damaged=true;
   try{
    string input=null;
    foreach(var path in new[]{file,prior,previous,legacy}){
     try{if(!Local.Ordinary(path))return;input=path;break;}
     catch(FileNotFoundException){}
    }
    if(input==null)throw new FileNotFoundException();
    using(var stream=new FileStream(input,FileMode.Open,FileAccess.Read,FileShare.Read)){
     if(stream.Length>32768)return;
     using(var reader=new StreamReader(stream,new System.Text.UTF8Encoding(false,true),false)){
      string line;
      while((line=reader.ReadLine())!=null){
       if(line.Length<37||line[35]!='|'||loaded.Count>=128)return;
       string id=line.Substring(0,35).ToUpperInvariant();
       var value=line.Substring(36);
       if((input==file)!=(value.StartsWith("v2:",StringComparison.Ordinal)||value.StartsWith("v3:",StringComparison.Ordinal)))return;
       var opt=WidgetOptions.Parse(value);
       if(opt==null||loaded.ContainsKey(id)||!Program.ValidMonitorKey(id))return;
       loaded.Add(id,opt);
      }
     }
    }
   }catch(FileNotFoundException){}
   catch(IOException){return;}
   catch(UnauthorizedAccessException){return;}
   catch(System.Text.DecoderFallbackException){return;}
   options.Clear();
   foreach(var item in loaded)options[item.Key]=item.Value;
   Damaged=false;
  }
  internal bool Recover(){
   if(!Damaged)return false;
   Read();
   if(Damaged)throw new IOException();
   return true;
  }
  internal WidgetOptions Get(MonitorInfo monitor){
   WidgetOptions o;
   if(options.TryGetValue(monitor.Key,out o))return o;
   o=new WidgetOptions();o.Preset(monitor.Tall?15:1,monitor.Tall);
   return o;
  }
  internal void Save(MonitorInfo m,WidgetOptions next){
   string id=m.Key;
   if(Damaged)throw new IOException();
   if((File.Exists(file)&&!Local.Ordinary(file))||(!options.ContainsKey(id)&&options.Count>=128))throw new IOException();
   var lines=options.Where(k=>k.Key!=id).Select(k=>k.Key+"|"+k.Value.Encode()).Concat(new[]{id+"|"+next.Encode()});
   Local.Write(file,lines);options[id]=next.Copy();Damaged=false;
  }
 }

 // Detached low-resolution samples only. Never retain the desktop bitmap.
 sealed class WidgetLight {
  readonly byte[] pixels;
  readonly int w,h;
  readonly BitmapSource glass;
  // Reuse a tiny blurred copy from the original sample, not a live desktop capture.
  static BitmapSource Glass(BitmapSource small){
   int width=small.PixelWidth,height=small.PixelHeight;
   var bytes=new byte[width*height*4];
   new FormatConvertedBitmap(small,PixelFormats.Bgr32,null,0).CopyPixels(bytes,width*4,0);
   var tmp=new byte[bytes.Length];
   for(int axis=0;axis<2;axis++){
    int step=axis==0?4:width*4;
    for(int y=0;y<height;y++)for(int x=0;x<width;x++){
     bool first=axis==0?x==0:y==0,last=axis==0?x==width-1:y==height-1;
     int offset=(y*width+x)*4;
     for(int i=offset;i<offset+3;i++)tmp[i]=(byte)((bytes[first?i:i-step]+2*bytes[i]+bytes[last?i:i+step])/4);
    }
    var swap=bytes;bytes=tmp;tmp=swap;
   }
   var result=BitmapSource.Create(width,height,96,96,PixelFormats.Bgr32,null,bytes,width*4);
   result.Freeze();return result;
  }
  internal Brush Frost(Rect area,double width,double height,bool fit){
   if(area.Width<=0||area.Height<=0)return null;
   double z=fit?Math.Min(width/w,height/h):Math.Max(width/w,height/h);
   var brush=new ImageBrush(glass){Viewport=new Rect(((width-w*z)/2-area.X)/area.Width,
    ((height-h*z)/2-area.Y)/area.Height,w*z/area.Width,h*z/area.Height),Stretch=Stretch.Fill};
   brush.Freeze();return brush;
  }
  internal bool PanelLight(WidgetOptions o,int part,Rect area,double width,double height,bool fit,int matte){
   int style=o.Styles[part];
   if(!ThemeLayouts.SharedTone(style))return Bright(area,width,height,fit,matte);
   int light=0,count=0;
   for(int i=0;i<4;i++)if(o.Enabled(i)&&o.Styles[i]==style&&o.Colors[i]==0){
    var r=i==part?area:o.Bounds(i,width,height,this,fit);
    light+=Sum(r,width,height,fit,matte);count+=63;
   }
   return count==0?Bright(area,width,height,fit,matte):light>138*count;
  }
  internal readonly Horizon Ridge;
  internal readonly bool Checked;
  internal WidgetLight(BitmapSource source,bool depth=false){
   if(depth){Checked=true;Ridge=Horizon.Detect(source);}
   double scale=Math.Min(1,80.0/Math.Max(source.PixelWidth,source.PixelHeight));
   var small=scale<1?new TransformedBitmap(source,new ScaleTransform(scale,scale)):source;
   glass=Glass(small);
   var gray=new FormatConvertedBitmap(small,PixelFormats.Gray8,null,0);
   w=gray.PixelWidth;h=gray.PixelHeight;
   pixels=new byte[w*h];gray.CopyPixels(pixels,w,0);
  }
  internal static int Matte(uint rgb){
   return (int)((299*(rgb&255)+587*((rgb>>8)&255)+114*((rgb>>16)&255))/1000);
  }
  internal bool Bright(Rect area,double width,double height,bool fit,int matte=0){
   return Sum(area,width,height,fit,matte)>138*63;
  }
  int Sum(Rect area,double width,double height,bool fit,int matte){
   double zoom=fit?Math.Min(width/w,height/h):Math.Max(width/w,height/h);
   int light=0;
   for(int i=0;i<9;i++)for(int j=0;j<7;j++){
    int x=(int)Math.Floor((area.Left+(i+.5)*area.Width/9-width/2)/zoom+w*.5);
    int y=(int)Math.Floor((area.Top+(j+.5)*area.Height/7-height/2)/zoom+h*.5);
    light+=x>=0&&y>=0&&x<w&&y<h?pixels[y*w+x]:matte;
   }
   return light;
  }
 }
}
