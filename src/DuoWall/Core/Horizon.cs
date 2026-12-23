using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Duo {
 // Keep just the skyline in sample coordinates. No file names, disk cache or model.
 sealed class Horizon {
  readonly int w,h;
  readonly double[] ridge;
  Horizon(int width,int height,double[] values){w=width;h=height;ridge=values;}
  internal static Horizon Detect(BitmapSource source){
   double scale=Math.Min(1,384d/Math.Max(source.PixelWidth,source.PixelHeight));
   var small=scale<1?new TransformedBitmap(source,new ScaleTransform(scale,scale)):source;
   var gray=new FormatConvertedBitmap(small,PixelFormats.Gray8,null,0);
   int width=gray.PixelWidth,height=gray.PixelHeight;
   if(width<90||height<75)return null;
   var bytes=new byte[width*height];gray.CopyPixels(bytes,width,0);
   // Pick a continuous boundary, preferring smooth sky above a strong edge.
   // Test both silhouettes and sunlit snow against a dark sky.
   int first=height/9,last=(int)(height*.78);
   var dirs=new sbyte[width*height];
   var prev=new int[height];var next=new int[height];
   for(int x=0;x<width;x++){
    for(int y=first;y<=last;y++){
     int best=prev[y],step=0;
     for(int d=-3;d<=3;d++){
      if(y+d<first||y+d>last)continue;
      int score=prev[y+d]-Math.Abs(d)*12;
      if(score>best){best=score;step=d;}
     }
     int i=y*width+x;
     int edge=Math.Abs(bytes[i-width]+bytes[i-2*width]-bytes[i]-bytes[i+width]);
     int noise=Math.Abs(bytes[i-2*width]-bytes[i-4*width])+Math.Abs(bytes[i-4*width]-bytes[i-7*width]);
     next[y]=best+Math.Min(edge,145)-Math.Min(noise*2,120);
     dirs[i]=(sbyte)step;
    }
    var tmp=prev;prev=next;next=tmp;
   }
   int at=first;
   for(int i=first+1;i<=last;i++)if(prev[i]>prev[at])at=i;
   var result=new double[width];
   int up=0,down=0,noiseSum=0,lo=height,hi=0;
   for(int x=width-1;x>=0;x--){
    int i=at*width+x;
    int diff=bytes[i-width]+bytes[i-2*width]-bytes[i]-bytes[i+width];
    if(diff>42)down++;else if(diff< -42)up++;
    noiseSum+=Math.Abs(bytes[i-3*width]-bytes[i-6*width]);
    result[x]=at;lo=Math.Min(at,lo);hi=Math.Max(at,hi);
    at+=dirs[i];
   }
   if(Math.Max(up,down)<width*.61||noiseSum>width*12||hi-lo<height*.038)return null;
   return new Horizon(width,height,result);
  }
  internal double Align(Rect r,double width,double height,bool fit){
   double z=fit?Math.Min(width/w,height/h):Math.Max(width/w,height/h);
   double left=(width-w*z)/2,top=(height-h*z)/2;
   double y=height;
   for(int i=6;i<95;i++){
    int index=Math.Max(0,Math.Min(w-1,(int)((r.Left+r.Width*i/100-left)/z)));
    y=Math.Min(y,top+ridge[index]*z);
   }
   double target=y-.675*r.Height;
   return target>=0&&target+r.Height<=height&&Math.Abs(target-r.Top)<height*.36?target:r.Top;
  }
  internal Geometry Mask(Rect r,Size size,double width,double height,bool fit){
   double z=fit?Math.Min(width/w,height/h):Math.Max(width/w,height/h);
   double left=(width-w*z)/2,top=(height-h*z)/2;
   if(r.Left<left-1||r.Right>left+w*z+1||r.Top<top-1)return null;
   var points=new Point[101];
   double low=1,high=0;int clipped=0;
   for(int i=0;i<=100;i++){
    int index=Math.Max(0,Math.Min(w-1,(int)((r.Left+r.Width*i/100-left)/z)));
    double y=(top+ridge[index]*z-r.Top)/r.Height;
    if(i>5&&i<95){
     low=Math.Min(low,y);high=Math.Max(high,y);
     if(y<.735)clipped++;
     if(i>6&&Math.Abs(points[i-1].Y/size.Height-Math.Min(y,1))>.14)return null;
    }
    points[i]=new Point(size.Width*(i/100d-.5),size.Height*Math.Min(y,1));
   }
   if(low<.60||low>.71||high<.76||clipped<3||clipped>48)return null;
   var path=new StreamGeometry();
   using(var c=path.Open()){
    c.BeginFigure(new Point(-size.Width/2,-size.Height/2),true,true);
    for(int i=0;i<=100;i++)c.LineTo(new Point(points[i].X,points[i].Y-size.Height/2),true,false);
    c.LineTo(new Point(size.Width/2,-size.Height/2),true,false);
   }
   path.Freeze();return path;
  }
 }
}
