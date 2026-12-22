using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Duo {
 // Original test artwork. No personal files or online image services are needed.
 static class Scenes {
  static Color ColorOf(string hex){return (Color)ColorConverter.ConvertFromString("#"+hex);}
  static Brush Ink(string hex){return new SolidColorBrush(ColorOf(hex));}
  static Brush Sky(string a,string b){return new LinearGradientBrush(ColorOf(a),ColorOf(b),90);}
  static readonly string[] Names={"Golden pass","Jade valley","Afterglow","Still water","First light","Blue hour","Cedar lake","Moonrise","Breakwater","West wind","Cloud line","Evergreen","Glacier","Alpine dusk","Cold air","Shelter","Ember","Morning mist"};
  static readonly string[] Palettes={
   "F28775 FFE4A0 FFF7C7 E9A067 CB6A56 A14349 5B3044 291F37",
   "52A8BF FCEEC4 FFF9D8 82B7AC 4A9992 237172 11515A 092F44",
   "162B57 81CFCF FFF3C4 598FA9 386485 234666 142C4B 0A2036",
   "504980 FFA386 FFF3C0 BA7784 925878 583862 312947 17203D",
   "34838F F9D6AC FFF8DB 87B3AB 579295 265F6C 144450 0A2638",
   "183546 F2BD9A FFF7D0 879EB0 56788B 2A5265 18374B 092232"
  };
  static void Ridge(DrawingContext dc,Brush fill,Point[] pts,double floor){
   var path=new StreamGeometry();
   using(var c=path.Open()){
    c.BeginFigure(new Point(pts[0].X,floor),true,true);
    c.PolyLineTo(pts,true,false);
    c.LineTo(new Point(pts[pts.Length-1].X,floor),true,false);
   }
   path.Freeze();dc.DrawGeometry(fill,null,path);
  }
  static void Tree(DrawingContext dc,Brush brush,double x,double y,double h){
   dc.DrawRectangle(brush,null,new Rect(x-h*.014,y-h*.9,h*.028,h*.93));
   for(int i=0;i<5;i++){
    var size=h*(.04+i*.024);var top=y-h+i*h*.143;
    Ridge(dc,brush,new[]{new Point(x-size,top+h*.31),new Point(x,top),new Point(x+size,top+h*.31)},top+h*.31);
   }
  }
  internal static void Draw(DrawingContext dc,int n,int w,int h){
   int style=(new[]{0,1,3,4,0,2,4,2,0,1,4,1,5,5,2,1,3,1})[n-1];
   var colors=Palettes[style].Split(' ');var random=new Random(774+n);
   dc.DrawRectangle(Sky(colors[0],colors[1]),null,new Rect(0,0,w,h*.58));
   double cx=w*(n%2==0?.41:.62),cy=h*.295,rad=Math.Min(w,h)*.109;
   var sun=Ink(colors[2]);
   if(style>1){
    for(int i=0;i<78;i++){
     double r=.35+random.NextDouble()*1.25;
     dc.DrawEllipse(sun,null,new Point(random.NextDouble()*w,random.NextDouble()*h*.33),r,r);
    }
   }
   dc.DrawEllipse(sun,null,new Point(cx,cy),rad,rad);
   for(int i=0;i<13;i++){
    double x=w*random.NextDouble(),y=(.12+random.NextDouble()*.24)*h;
    dc.DrawEllipse(Ink("36FFFFFF"),null,new Point(x,y),w*(.04+random.NextDouble()*.15),h*.0025);
   }
   double lake=h*.685;
   dc.DrawRectangle(Sky(colors[1],colors[5]),null,new Rect(0,h*.57,w,h*.45));
   for(int level=0;level<5;level++){
    double seed=random.NextDouble()*30;
    var ink=Ink(colors[level+3]);var pts=new Point[321];
    for(int k=0;k<pts.Length;k++){
     double t=k/320.0;
     double ridge=Math.Abs(t-.52)*(.37+level*.045)+.058*Math.Sin(11*t+seed)+.035*Math.Cos(23*t+seed)+.009*Math.Sin(67*t)+.014*random.NextDouble();
     double y=h*(.51+level*.088-ridge);
     if(level==4)y+=h*.18;
     pts[k]=new Point(w*t,y);
    }
    if(level<4){
     var mirror=new Point[pts.Length];
     for(int k=0;k<pts.Length;k++)mirror[k]=new Point(pts[k].X,2*lake-Math.Min(lake,pts[k].Y));
     dc.PushOpacity(.35);Ridge(dc,ink,mirror,lake);dc.Pop();
     for(int k=0;k<pts.Length;k++)pts[k].Y=Math.Min(lake,pts[k].Y);
    }
    Ridge(dc,ink,pts,level<4?lake:h*1.1);
    if(level>=2)foreach(var point in pts){
     if(point.Y>=lake-1&&level<4)continue;
     double height=(.2+random.NextDouble())*Math.Min(w,h)*(level==4?.165:level==3?.048:.019);
     Tree(dc,ink,point.X,point.Y+2,height);
    }
    if(level==3){
     for(int i=0;i<140;i++){
      double t=random.NextDouble();
      dc.DrawEllipse(Ink("8CFFF4D8"),null,new Point(cx+(random.NextDouble()-.5)*rad*(1+t),lake+t*h*.32),1+random.NextDouble()*rad*.23,.6+random.NextDouble());
     }
    }
   }
  }
  internal static string Make(string home,bool tall){
   var dir=Directory.CreateDirectory(Path.Combine(home,tall?"Portrait":"Landscape")).FullName;
   for(int i=1;i<=(tall?8:18);i++){
    int w=tall?432:768,h=tall?768:432;
    var v=new DrawingVisual();
    using(var dc=v.RenderOpen())Draw(dc,i,w,h);
    var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
    bmp.Render(v);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
    using(var f=File.Open(Path.Combine(dir,i.ToString("000")+" - "+Names[i-1]+".png"),FileMode.CreateNew))png.Save(f);
   }
   return dir;
  }
  static void Panel(DrawingContext dc,int image,int x,int y,int width,int height){
   var rect=new Rect(x,y,width,height);
   dc.DrawRoundedRectangle(Ink("203E4B"),new Pen(Ink("517580"),2),new Rect(x-7,y-7,width+14,height+14),22,22);
   dc.PushClip(new RectangleGeometry(rect,16,16));
   dc.PushTransform(new TranslateTransform(x,y));
   Draw(dc,image,width,height);dc.Pop();dc.Pop();
  }
  internal static void Banner(string folder,BitmapSource logo){
   var art=new DrawingVisual();
   using(var dc=art.RenderOpen()){
    dc.DrawRectangle(Ink("10252F"),null,new Rect(0,0,1440,390));
    dc.DrawImage(logo,new Rect(74,126,104,104));
    var font=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
    dc.DrawText(new FormattedText("DuoWall",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,font,96,Ink("F5FAFC"),1),new Point(196,106));
    dc.DrawText(new FormattedText("Independent wallpapers for Windows",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),32,Ink("ACDACE"),1),new Point(81,241));
    Panel(dc,1,710,64,464,261);
    Panel(dc,2,1202,39,176,312);
   }
   var bmp=new RenderTargetBitmap(1440,390,96,96,PixelFormats.Pbgra32);
   bmp.Render(art);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
   using(var stream=File.Open(Path.Combine(folder,"banner.png"),FileMode.CreateNew))png.Save(stream);
  }
  internal static void Demo(string folder){
   var gif=new GifBitmapEncoder();
   var views=new BitmapImage[4];
   for(int i=0;i<4;i++){
    var frame=new BitmapImage();
    using(var file=File.OpenRead(Path.Combine(folder,"demo"+i+".png"))){
     frame.BeginInit();frame.StreamSource=file;frame.CacheOption=BitmapCacheOption.OnLoad;frame.DecodePixelWidth=680;frame.EndInit();
    }
    views[i]=frame;
   }
   for(int j=0;j<4;j++)for(int k=0;k<6;k++){
    int width=views[0].PixelWidth,height=views[0].PixelHeight;
    var visual=new DrawingVisual();var bounds=new Rect(0,0,width,height);
    using(var dc=visual.RenderOpen()){
     dc.DrawImage(views[j],bounds);
     if(k!=0){
      dc.PushOpacity((1-Math.Cos(Math.PI*k/6))/2);
      dc.DrawImage(views[(j+1)%4],bounds);dc.Pop();
     }
    }
    var frame=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);frame.Render(visual);
    var pal=new BitmapPalette(frame,256);
    gif.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(frame,PixelFormats.Indexed8,pal,0),null,null,null));
   }
   // The WPF GIF encoder omits timing metadata. Keep its LZW frames and
   // add the graphic control blocks explicitly, with a pause on each still.
   byte[] data;
   using(var memory=new MemoryStream()){gif.Save(memory);data=memory.ToArray();}
   using(var output=File.Open(Path.Combine(folder,"switch.gif"),FileMode.CreateNew)){
    int pos=13+((data[10]&128)==0?0:6<<(data[10]&7));
    output.Write(data,0,pos);
    var loop=new byte[]{33,255,11,78,69,84,83,67,65,80,69,50,46,48,3,1,0,0,0};
    output.Write(loop,0,loop.Length);
    int index=0;
    while(data[pos]!=59){
     if(data[pos]==33){
      pos+=2;while(data[pos]!=0)pos+=1+data[pos];pos++;continue;
     }
     if(data[pos]!=44)throw new InvalidDataException("Unexpected GIF block");
     int start=pos;
     pos+=10+((data[start+9]&128)==0?0:6<<(data[start+9]&7));
     pos++;while(data[pos]!=0)pos+=1+data[pos];pos++;
     var control=new byte[]{33,249,4,4,(byte)(index%6==0?145:10),0,0,0};
     output.Write(control,0,control.Length);output.Write(data,start,pos-start);index++;
    }
    if(index!=24)throw new InvalidDataException("Missing frames");
    output.WriteByte(59);
   }
  }
 }
}
