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
  internal int[] BackgroundOpacity={100,100,100,100};
  internal bool HasBackground(int i){return BackgroundOpacity[i]!=0;}
  internal int[] Opacity={100,100,100,100};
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
   o.Styles=(int[])Styles.Clone();o.Colors=(int[])Colors.Clone();o.BackgroundOpacity=(int[])BackgroundOpacity.Clone();
   o.Opacity=(int[])Opacity.Clone();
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
  internal static Point Center(double x,double y,double w,double h,Size size){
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
    var p=Center(w*x/12,h*y/12,w,h,size);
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
   Opacity=(int[])from.Opacity.Clone();
   CopyGeometry(from);Styles=(int[])from.Styles.Clone();Colors=(int[])from.Colors.Clone();
   Format=from.Format;Clock=from.Clock;Calendar=from.Calendar;Seconds=from.Seconds;Twelve=from.Twelve;BackgroundOpacity=(int[])from.BackgroundOpacity.Clone();Analog=from.Analog;DigitEffect=from.DigitEffect;
   Sun=from.Sun;Prayers=from.Prayers;Depth=from.Depth;City=from.City;SunCity=from.SunCity;
   SunMode=from.SunMode;PrayerMode=from.PrayerMode;Recent=(int[])from.Recent.Clone();
  }
  internal void CopyGeometry(WidgetOptions from){
   Position=(Point[])from.Position.Clone();Scale=(int[])from.Scale.Clone();
  }
  static int Unit(double value){return (int)Math.Round(value*10000);}
  internal string Encode(){
   // Write the oldest lossless format. Only an intermediate background needs v6.
   bool partial=BackgroundOpacity.Any(n=>n!=0&&n!=100);
   var fields=new[]{Style,Format,Colors[0],Clock?1:0,Calendar?1:0,Seconds?1:0,Twelve?1:0,DigitEffect,
    Scale[0],Scale[1],Unit(Position[0].X),Unit(Position[0].Y),Unit(Position[1].X),Unit(Position[1].Y),
    Sun?1:0,Prayers?1:0,SunMode,PrayerMode,City,Depth?1:0,Scale[2],Scale[3],Unit(Position[2].X),Unit(Position[2].Y),Unit(Position[3].X),Unit(Position[3].Y),SunCity,Recent.Length}.Concat(Recent).Concat(Styles.Skip(1)).Concat(Colors.Skip(1)).Concat(new[]{Analog?1:0});
   if(partial)return "v6:"+string.Join(",",fields.Concat(BackgroundOpacity).Concat(Opacity));
   fields=fields.Concat(BackgroundOpacity.Select(n=>n==0?0:1));
   return Opacity.All(n=>n==100)?"v4:"+string.Join(",",fields):"v5:"+string.Join(",",fields.Concat(Opacity));
  }
  internal static WidgetOptions Parse(string value){
   if(value.Length>192)return null;
   // v2 has no plate fields, v3 stores only the clock. v4 stores one flag per widget.
   // v5 appends whole-widget opacity. v6 replaces the four flags with percentages.
   bool v6=value.StartsWith("v6:",StringComparison.Ordinal);
   bool v5=value.StartsWith("v5:",StringComparison.Ordinal);
   bool v4=value.StartsWith("v4:",StringComparison.Ordinal);
   bool v3=value.StartsWith("v3:",StringComparison.Ordinal);
   var modern=v6||v5||v4||v3||value.StartsWith("v2:",StringComparison.Ordinal);
   var parts=(modern?value.Substring(3):value).Split(',');int[] max={StyleCount,2,5,1,1,1,1,1,7,7,10000,10000,10000,10000,1,1,2,2,DayTimes.Count-1,1,7,7,10000,10000,10000,10000};
   var v=new int[max.Length];
   int plateCount=v6||v5||v4?Parts:v3?1:0;
   int fields=parts.Length-(modern?7+plateCount:0)-(v6||v5?Parts:0);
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
   var background=new[]{100,100,100,100};
   var opacity=new[]{100,100,100,100};
   if(v6||v5)for(int i=0;i<Parts;i++){
    if(!int.TryParse(parts[parts.Length-Parts+i],NumberStyles.None,CultureInfo.InvariantCulture,out opacity[i])||
       opacity[i]<20||opacity[i]>100)return null;
   }
   if(modern){
    for(int i=1;i<Parts;i++){
     if(!int.TryParse(parts[fields+i-1],NumberStyles.None,CultureInfo.InvariantCulture,out styles[i])||styles[i]<1||styles[i]>StyleCount||
        !int.TryParse(parts[fields+i+2],NumberStyles.None,CultureInfo.InvariantCulture,out colors[i])||colors[i]>5)return null;
    }
    if(parts[fields+6]!="0"&&parts[fields+6]!="1")return null;
    analog=parts[fields+6]=="1";
    for(int i=0;i<plateCount;i++){
     string field=parts[fields+7+i];
     if(v6){
      if(!int.TryParse(field,NumberStyles.None,CultureInfo.InvariantCulture,out background[i])||background[i]>100)return null;
     }else{
      if(field!="0"&&field!="1")return null;
      background[i]=field=="1"?100:0;
     }
    }
   }else foreach(int i in new[]{8,9,20,21})v[i]=LegacyScale[v[i]];
   return new WidgetOptions{Styles=styles,Colors=colors,BackgroundOpacity=background,Opacity=opacity,Analog=analog,Format=v[1],Clock=v[3]==1,Calendar=v[4]==1,Seconds=v[5]==1,
    Twelve=v[6]==1,DigitEffect=v[7],Sun=v[14]==1,Prayers=v[15]==1,SunMode=v[16],PrayerMode=v[17],City=v[18],SunCity=sun,Recent=recent,Depth=v[19]==1,
    Scale=new[]{v[8],v[9],v[20],v[21]},
    Position=new[]{new Point(v[10]/10000.0,v[11]/10000.0),new Point(v[12]/10000.0,v[13]/10000.0),
     new Point(v[22]/10000.0,v[23]/10000.0),new Point(v[24]/10000.0,v[25]/10000.0)}};
  }
 }
 sealed class WidgetStore {
  readonly Dictionary<string,WidgetOptions> options=new Dictionary<string,WidgetOptions>();
  readonly Dictionary<string,string> models=new Dictionary<string,string>(),aliases=new Dictionary<string,string>();
  static readonly string[] Files={"widgets-v64.txt","widgets-v63.txt","widgets-v61.txt","widgets-v6.txt"};
  const string Mirror="widgets-good-v1.txt",Displays="widget-displays-v1.txt";
  readonly string home,file;
  byte[] original;
  bool preserve,validMap=true;
  MonitorInfo[] connected=new MonitorInfo[0];
  internal bool Damaged{get;private set;}
  internal bool Restored{get;private set;}
  internal bool BackupWarning{get;private set;}
  internal bool Changed{get;private set;}
  internal bool Partial{get;private set;}
  internal bool Ambiguous{get;private set;}
  internal WidgetStore(string dir){
   home=Local.Folder(dir);file=Path.Combine(home,Files[0]);
   Optional(delegate{Changed=!WidgetSnapshot.Verify(home);});
   Read();
   validMap=Optional(ReadModels);
  }
  bool Optional(Action action){
   try{action();return true;}
   catch(IOException){}
   catch(UnauthorizedAccessException){}
   catch(System.Security.SecurityException){}
   catch(System.ComponentModel.Win32Exception){}
   catch(System.Security.Cryptography.CryptographicException){}
   BackupWarning=true;return false;
  }
  byte[] Bytes(string name){return WidgetSnapshot.Read(Path.Combine(home,name),32768);}
  // Replacement characters invalidate only the affected row. Never accept duplicate keys.
  static Dictionary<string,WidgetOptions> Parse(byte[] data,bool modern,out bool broken,out bool future){
   var loaded=new Dictionary<string,WidgetOptions>();
   var seen=new HashSet<string>();
   broken=future=false;
   using(var reader=new StringReader(System.Text.Encoding.UTF8.GetString(data))){
    string line;int rows=0;
    while((line=reader.ReadLine())!=null){
     if(++rows>128){future=broken=true;break;}
     if(line.Length<37||line[35]!='|'){broken=true;continue;}
     string id=line.Substring(0,35).ToUpperInvariant(),value=line.Substring(36);
     if(!Program.ValidMonitorKey(id)){broken=true;continue;}
     if(!seen.Add(id)){loaded.Remove(id);broken=true;continue;}
     bool versioned=value.StartsWith("v2:",StringComparison.Ordinal)||value.StartsWith("v3:",StringComparison.Ordinal)||value.StartsWith("v4:",StringComparison.Ordinal)||
      value.StartsWith("v5:",StringComparison.Ordinal)||value.StartsWith("v6:",StringComparison.Ordinal);
     if(!versioned&&value.StartsWith("v",StringComparison.Ordinal)&&value.Contains(":"))future=true;
     var opt=modern==versioned&&value.IndexOf('\0')<0?WidgetOptions.Parse(value):null;
     if(opt==null){broken=true;continue;}
     loaded.Add(id,opt);
    }
   }
   if(loaded.Count==0)broken=true;
   return loaded;
  }
  bool Merge(byte[] data,bool modern){
   if(data==null)return false;
   bool broken,future;
   var copy=Parse(data,modern,out broken,out future);
   if(broken){BackupWarning=true;return false;}
   foreach(var entry in copy){
    if(options.ContainsKey(entry.Key))continue;
    if(options.Count>=128){Damaged=true;return false;}
    options.Add(entry.Key,entry.Value);Restored=true;
   }
   return true;
  }
  void Read(){
   options.Clear();original=null;preserve=Damaged=Partial=Restored=false;
   byte[] mirror=null;
   bool readable=Optional(delegate{mirror=Bytes(Mirror);});
   bool primary=Optional(delegate{original=Bytes(Files[0]);});
   if(!primary)Damaged=true;
   if(original!=null){
    bool broken,future;
    var current=Parse(original,true,out broken,out future);
    foreach(var item in current)options.Add(item.Key,item.Value);
    preserve=Partial=broken;Damaged=future;
   }
   bool complete=Merge(mirror,true);
   if(!complete||Partial||Changed){
    Optional(delegate{
     var snapshot=WidgetSnapshot.Load(home);
     byte[] saved;
     if(!complete&&snapshot.TryGetValue(Mirror,out saved))Merge(saved,true);
     foreach(var name in Files){
      if(!snapshot.TryGetValue(name,out saved))continue;
      if(name==Files[0]&&original!=null&&saved.SequenceEqual(original))break;
      if(name==Files[0]||(options.Count==0&&original==null&&Bytes(name)==null))Merge(saved,name==Files[0]);
      break;
     }
    });
   }
   if(original==null&&options.Count==0&&primary){
    if(!Optional(delegate{
     foreach(var name in Files.Skip(1)){
      var data=Bytes(name);
      if(data==null)continue;
      bool broken,future;
      var legacy=Parse(data,false,out broken,out future);
      foreach(var item in legacy)options.Add(item.Key,item.Value);
      Partial=broken;Damaged=future||legacy.Count==0;break;
     }
    }))Damaged=true;
   }
   if(options.Count==0&&(Partial||!readable||mirror!=null))Damaged=true;
   if(!Damaged&&!Partial&&original!=null&&options.Count>0&&readable){
    var expected=System.Text.Encoding.UTF8.GetBytes(string.Join(Environment.NewLine,Lines())+Environment.NewLine);
    if(mirror==null||!mirror.SequenceEqual(expected))UpdateMirror();
   }
  }
  IEnumerable<string> Lines(){
   return options.Select(k=>k.Key+"|"+k.Value.Encode());
  }
  void UpdateMirror(){
   Optional(delegate{Local.Write(Path.Combine(home,Mirror),Lines());});
  }
  internal bool Recover(){
   if(!Damaged)return false;
   Read();
   if(Damaged)throw new IOException();
   Bind(connected);
   return true;
  }
  // Match a Windows DISPLAY model only when both sides are unique. Never use screen order.
  static string Model(MonitorInfo m){
   var pieces=m.Id.ToUpperInvariant().Split('#');
   if(pieces.Length<3||pieces[0]!=@"\\?\DISPLAY"||pieces[1].Length!=7||pieces[2].Length==0)return null;
   string model=pieces[1];
   if(model=="PNP0000"||model=="XXX0000"||
      !model.Take(3).All(c=>c>='A'&&c<='Z')||!model.Skip(3).All(Uri.IsHexDigit))return null;
   return Library.Digest(model);
  }
  void ReadModels(){
   var data=Bytes(Displays);
   if(data==null)return;
   using(var reader=new StringReader(System.Text.Encoding.UTF8.GetString(data))){
    string line;
    while((line=reader.ReadLine())!=null){
     var pair=line.Split('|');
     if(pair.Length!=2||!pair.All(Program.ValidMonitorKey)||models.Count>=128||models.ContainsKey(pair[0]))throw new IOException();
     models.Add(pair[0],pair[1]);
    }
   }
  }
  void WriteModels(){
   Optional(delegate{Local.Write(Path.Combine(home,Displays),models.Select(k=>k.Key+"|"+k.Value));});
  }
  internal void Bind(IEnumerable<MonitorInfo> monitors){
   connected=monitors.ToArray();aliases.Clear();Ambiguous=false;
   if(!validMap)return;
   bool changed=false;
   foreach(var group in connected.GroupBy(Model)){
    if(group.Key==null)continue;
    foreach(var m in group){
     if(options.ContainsKey(m.Key)&&!models.ContainsKey(m.Key)&&models.Count<128){
      models.Add(m.Key,group.Key);changed=true;
     }
    }
    var matches=models.Where(k=>k.Value==group.Key&&options.ContainsKey(k.Key)).Select(k=>k.Key).ToArray();
    if(matches.Length==0)continue;
    foreach(var m in group.Where(x=>!options.ContainsKey(x.Key))){
     if(group.Count()==1&&matches.Length==1&&!connected.Any(x=>x.Key==matches[0]))aliases[m.Key]=matches[0];
     else Ambiguous=true;
    }
   }
   if(changed&&!Damaged)WriteModels();
  }
  string Key(MonitorInfo monitor){
   string id=monitor.Key,owner;
   return aliases.TryGetValue(id,out owner)?owner:id;
  }
  internal WidgetOptions Get(MonitorInfo monitor){
   WidgetOptions o;
   if(options.TryGetValue(Key(monitor),out o))return o;
   o=new WidgetOptions();o.Preset(monitor.Tall?15:1,monitor.Tall);
   return o;
  }
  internal void Save(MonitorInfo m,WidgetOptions next){
   string id=Key(m);
   if(Damaged||(!options.ContainsKey(id)&&options.Count>=128))throw new IOException();
   Local.Folder(home);
   var current=Bytes(Files[0]);
   if((original==null)!=(current==null)||(current!=null&&!current.SequenceEqual(original))){
    Damaged=true;throw new IOException();
   }
   // Retain a damaged source before the first explicit edit. Never replace a different rescue copy.
   if(preserve){
    const string rescue="widgets-rejected-v64.txt";
    var saved=Bytes(rescue);
    if(saved==null){
     using(var f=new FileStream(Path.Combine(home,rescue),FileMode.CreateNew,FileAccess.Write,FileShare.None)){
      f.Write(original,0,original.Length);f.Flush(true);
     }
     saved=Bytes(rescue);
    }
    if(!original.SequenceEqual(saved))throw new IOException();
   }
   string row=id+"|"+next.Encode();
   var lines=options.Where(k=>k.Key!=id).Select(k=>k.Key+"|"+k.Value.Encode()).Concat(new[]{row}).ToArray();
   Local.Write(file,lines);
   original=System.Text.Encoding.UTF8.GetBytes(string.Join(Environment.NewLine,lines)+Environment.NewLine);
   options[id]=next.Copy();preserve=Restored=Partial=false;
   UpdateMirror();
   if(validMap&&!models.ContainsKey(id)&&models.Count<128){
    var model=Model(m);
    if(model!=null){models.Add(id,model);WriteModels();}
   }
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
   if(!o.HasBackground(part)||!ThemeLayouts.SharedTone(style))return Bright(area,width,height,fit,matte);
   int light=0,count=0;
   for(int i=0;i<4;i++)if(o.Enabled(i)&&o.HasBackground(i)&&o.Styles[i]==style&&o.Colors[i]==0){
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
