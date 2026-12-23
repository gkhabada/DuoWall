using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32.SafeHandles;

namespace Duo {
 // The descriptor has no knowledge of file names, EXIF, the clock or the cache.
 sealed class PhotoTone {
  // 6 brightness bands, mean, standard deviation, warmth, 3 x (R,G,B,share).
  // Convert the band counts into byte fractions, keeping the total exactly 255.
  const int Mean=6, Contrast=7, Warmth=8, First=9, Size=21;
  readonly byte[] data;
  // Compute hue once per cached swatch. Chroma limits the influence of
  // unstable hue angles in shadows and near-neutral photographs.
  struct Swatch {
   internal readonly int Hue,Chroma,Share;
   internal Swatch(byte[] bytes,int i){
    int r=bytes[i],g=bytes[i+1],b=bytes[i+2];
    int max=Math.Max(r,Math.Max(g,b));
    Chroma=max-Math.Min(r,Math.Min(g,b));Share=bytes[i+3];
    Hue=Chroma<8?0:max==r?(360+60*(g-b)/Chroma)%360:
     max==g?120+60*(b-r)/Chroma:240+60*(r-g)/Chroma;
   }
  }
  readonly Swatch[] swatches=new Swatch[3];
  readonly int saturation;
  PhotoTone(byte[] bytes){
   data=bytes;
   for(int i=0;i<swatches.Length;i++){
    var s=swatches[i]=new Swatch(bytes,First+4*i);
    // HSV saturation with a floor on value to suppress noise in deep shadows.
    int start=First+4*i;
    int peak=Math.Max((int)bytes[start],Math.Max(bytes[start+1],bytes[start+2]));
    saturation+=s.Chroma*255/Math.Max(128,peak)*s.Share;
   }
   saturation/=255;
  }
  internal int Brightness {get{return data[Mean];}}
  internal int Spread {get{return data[Contrast];}}
  internal int Temperature {get{return data[Warmth]-128;}}
  internal string Encode(){return Convert.ToBase64String(data);}
  static bool Normalized(byte[] a,int start,int stride,int n){
   int sum=0;
   for(int i=0;i<n;i++)sum+=a[start+i*stride];
   return sum==255;
  }
  internal static PhotoTone Parse(string s){
   if(s.Length!=28)return null;
   byte[] a;
   try{a=Convert.FromBase64String(s);}catch(FormatException){return null;}
   if(a.Length!=Size||a[Contrast]>128||!Normalized(a,0,1,6)||!Normalized(a,First+3,4,3))return null;
   return new PhotoTone(a);
  }
  struct Bin {
   public int Weight;
   long r,g,b;
   public int R{get{return (int)(r/Weight);}}
   public int G{get{return (int)(g/Weight);}}
   public int B{get{return (int)(b/Weight);}}
   public void Accumulate(int red,int green,int blue,int w){
    r+=red*w;g+=green*w;b+=blue*w;Weight+=w;
   }
   public void Merge(Bin other){
    Weight+=other.Weight;r+=other.r;g+=other.g;b+=other.b;
   }
  }
  static int Distance(int r,int g,int b){return 3*r*r+4*g*g+2*b*b;}
  static int Fraction(int n,int total){return (n*255+total/2)/total;}

  // Work on at most 64 quantized RGB cells. Merge neighboring shades, then
  // assign the remaining cells to their closest representative by area.
  static void Extract(Bin[] cells,int total,byte[] dst){
   var palette=new Bin[3];int count=0;
   while(count<3){
    int best=-1;
    for(int j=0;j<cells.Length;j++)
     if(cells[j].Weight>0&&(best<0||cells[j].Weight>cells[best].Weight))best=j;
    if(best<0)break;
    var seed=cells[best];
    for(int j=0;j<cells.Length;j++){
     var c=cells[j];
     if(c.Weight==0||Distance(c.R-seed.R,c.G-seed.G,c.B-seed.B)>9*32*32)continue;
     palette[count].Merge(c);cells[j]=new Bin();
    }
    count++;
   }
   // Freeze representatives during assignment so cell traversal can't move them.
   var sums=(Bin[])palette.Clone();
   foreach(var cell in cells){
    if(cell.Weight==0)continue;
    int pos=0,score=int.MaxValue;
    for(int k=0;k<count;k++){
     var c=palette[k];
     int d=Distance(cell.R-c.R,cell.G-c.G,cell.B-c.B);
     if(d<score){score=d;pos=k;}
    }
    sums[pos].Merge(cell);
   }
   int area=0,previous=0;
   for(int k=0;k<count;k++){
    int i=First+4*k;var c=sums[k];
    dst[i]=(byte)c.R;dst[i+1]=(byte)c.G;dst[i+2]=(byte)c.B;
    area+=c.Weight;
    int next=Fraction(area,total);
    dst[i+3]=(byte)(next-previous);previous=next;
   }
  }
  internal static PhotoTone Sample(BitmapSource image){
   int w=image.PixelWidth,h=image.PixelHeight;
   if(w<1||h<1||w>Palette.Edge||h>Palette.Edge)throw new IOException(L.T("Недопустимый размер миниатюры.","Invalid thumbnail size."));
   var pixels=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
   var buffer=new byte[w*h*4];
   pixels.CopyPixels(buffer,w*4,0);
   var cells=new Bin[64];var bands=new int[6];
   int total=0;long sum=0,squares=0,warm=0;
   for(int i=0;i<buffer.Length;i+=4){
    int alpha=buffer[i+3];if(alpha==0)continue;
    int r=buffer[i+2],g=buffer[i+1],b=buffer[i];
    int y=(54*r+183*g+19*b+128)>>8; // Approximate Rec.709 luma on encoded RGB.
    bands[y*6/256]+=alpha;
    total+=alpha;sum+=y*alpha;squares+=(long)y*y*alpha;
    warm+=(r-b)*alpha;
    cells[(r>>6)*16+(g>>6)*4+(b>>6)].Accumulate(r,g,b,alpha);
   }
   var a=new byte[Size];
   if(total==0){a[3]=255;a[Mean]=a[Warmth]=a[9]=a[10]=a[11]=128;a[12]=255;return new PhotoTone(a);}
   int acc=0,prev=0;
   for(int j=0;j<6;j++){
    acc+=bands[j];int next=Fraction(acc,total);
    a[j]=(byte)(next-prev);prev=next;
   }
   double mean=(double)sum/total;
   a[Mean]=(byte)Math.Round(mean);
   a[Contrast]=(byte)Math.Round(Math.Sqrt(Math.Max(0,(double)squares/total-mean*mean)));
   a[Warmth]=(byte)(128+warm/(2*total)); // Red-blue bias, not physical Kelvin.
   Extract(cells,total,a);
   return new PhotoTone(a);
  }

  // Soft preferences. Very bright areas matter at night, even in a dark photo.
  // Continuous mean and spread keep sparse histogram boundaries from dominating.
  static readonly int[] target={0,156,188,100,45};
  static readonly int[] contrast={0,39,52,48,31};
  static readonly int[] warmth={0,16,0,28,-9};
  static readonly int[][] weights={null,
   new[]{-20,-10,3,14,10,-4},new[]{-24,-14,-2,7,17,13},
   new[]{-5,10,14,6,-6,-17},new[]{16,14,1,-17,-32,-44}};
  public int Score(int period){
   int tone=0;
   for(int i=0;i<6;i++)tone+=data[i]*weights[period][i];
   int temp=Math.Min(22,Math.Abs(Temperature-warmth[period])/(period==1||period==3?2:4));
   return 85+tone/255-Math.Abs(Brightness-target[period])/2
    -Math.Abs(Spread-contrast[period])/4-temp;
  }
  static int Nearest(Swatch[] a,Swatch[] b){
   int sum=0;
   foreach(var left in a){
    if(left.Share==0)continue;
    int best=int.MaxValue;
    foreach(var right in b){
     if(right.Share==0)continue;
     int angle=Math.Abs(left.Hue-right.Hue);
     int strength=Math.Min(96,Math.Min(left.Chroma,right.Chroma));
     int hue=Math.Min(angle,360-angle)*strength/192;
     int distance=hue+Math.Abs(left.Chroma-right.Chroma)/5+Math.Abs(left.Share-right.Share)/8;
     best=Math.Min(best,distance);
    }
    sum+=best*left.Share;
   }
   return sum/255;
  }
  public int Similarity(PhotoTone other){
   int light=Math.Abs(Brightness-other.Brightness),contrast=Math.Abs(Spread-other.Spread);
   int saturationGap=Math.Abs(saturation-other.saturation);
   if(Math.Min(saturation,other.saturation)<18)
    return 100-Math.Min(175,light*2/3+contrast/4+saturationGap/6);
   int colors=(Nearest(swatches,other.swatches)+Nearest(other.swatches,swatches))/2;
   return 100-Math.Min(175,colors+light/3+contrast/5+saturationGap/8+Math.Abs(Temperature-other.Temperature)/5);
  }
 }

 sealed class Palette {
  internal const int Edge=64;
  internal const string CacheName="colors-v2.txt";
  readonly Dictionary<string,PhotoTone> values=new Dictionary<string,PhotoTone>(StringComparer.OrdinalIgnoreCase);
  Dictionary<string,PhotoTone> saved,active;
  string cache;
  bool dirty;
  public int Count{get{return values.Count;}}
  internal int Samples{get;private set;}

  // Obtain metadata from the same open local file as the decoder. ChangeTime
  // also invalidates an in-place edit that restores LastWriteTime and length.
  [StructLayout(LayoutKind.Sequential)] struct Basic {
   public long Created,Accessed,Written,Changed;
   public uint Attributes;
  }
  [StructLayout(LayoutKind.Sequential)] struct Identity {
   public ulong Volume,Low,High;
  }
  [DllImport("kernel32.dll",ExactSpelling=true)]
  static extern bool GetFileInformationByHandleEx(SafeFileHandle h,int kind,out Basic info,uint size);
  [DllImport("kernel32.dll",ExactSpelling=true)]
  static extern bool GetFileInformationByHandleEx(SafeFileHandle h,int kind,out Identity info,uint size);
  internal static string FileKey(FileStream stream){
   Basic b;Identity id;
   if(!GetFileInformationByHandleEx(stream.SafeFileHandle,0,out b,40)||
      !GetFileInformationByHandleEx(stream.SafeFileHandle,18,out id,24)||
      (id.Low==0&&id.High==0)||b.Changed==0)return null;
   return Library.Digest(string.Format(System.Globalization.CultureInfo.InvariantCulture,
    "{0:X}|{1:X}|{2:X}|{3:X}|{4:X}|{5:X}|{6:X}",id.Volume,id.Low,id.High,b.Created,b.Written,b.Changed,stream.Length));
  }
  static string Pack(string key,PhotoTone tone){
   var text=key+" "+tone.Encode();
   return text+" "+Library.Digest(text);
  }
  internal void Begin(string profile){
   cache=Path.Combine(Local.Folder(profile),CacheName);
   saved=new Dictionary<string,PhotoTone>();active=new Dictionary<string,PhotoTone>();
   try{
    if(!File.Exists(cache)||!Local.Ordinary(cache))return;
    using(var fs=new FileStream(cache,FileMode.Open,FileAccess.Read,FileShare.Read)){
     if(fs.Length>820000){dirty=true;return;}
     using(var reader=new StreamReader(fs,System.Text.Encoding.UTF8,false)){
      string line;int n=0;
      while((line=reader.ReadLine())!=null){
       if(++n>8000){dirty=true;break;}
       if(line.Length!=100||line[35]!=' '||line[64]!=' '||
          Library.Digest(line.Substring(0,64))!=line.Substring(65)){dirty=true;continue;}
       var tone=PhotoTone.Parse(line.Substring(36,28));
       if(tone!=null)saved[line.Substring(0,35)]=tone;
       else dirty=true;
      }
     }
    }
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  internal bool Reuse(string file,string key){
   PhotoTone tone;
   if(key==null||(!saved.TryGetValue(key,out tone)&&!active.TryGetValue(key,out tone)))return false;
   values[file]=active[key]=tone;return true;
  }
  internal void Add(string file,string key,BitmapSource image){
   var tone=PhotoTone.Sample(image);values[file]=tone;Samples++;
   if(key!=null){active[key]=tone;dirty=true;}
  }
  internal void Finish(bool keepPrevious=false){
   try{
    if(keepPrevious)foreach(var entry in saved){
     if(active.Count>=8000)break;
     if(!active.ContainsKey(entry.Key))active.Add(entry.Key,entry.Value);
    }
    if((dirty||saved.Count!=active.Count)&&(!File.Exists(cache)||Local.Ordinary(cache))){
     var lines=new List<string>(active.Count);
     foreach(var pair in active){if(lines.Count>=8000)break;lines.Add(Pack(pair.Key,pair.Value));}
     Local.Write(cache,lines);
    }
   }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.ComponentModel.Win32Exception){}
   saved=active=null;
  }
  public static int Period(int hour){return hour<6||hour>=23?4:hour<11?1:hour<18?2:3;}
  public static string Label(int hour){return new[]{"",L.T("Утро","Morning"),L.T("День","Day"),L.T("Вечер","Evening"),L.T("Ночь","Night")}[Period(hour)];}
  public int TimeScore(string file,int hour){
   PhotoTone tone;
   return file!=null&&values.TryGetValue(file,out tone)?tone.Score(Period(hour)):0;
  }
  internal PhotoTone Tone(string file){
   PhotoTone tone;
   return file!=null&&values.TryGetValue(file,out tone)?tone:null;
  }
  public int Match(string left,string right){
   PhotoTone a,b;
   if(left==null||right==null||!values.TryGetValue(left,out a)||!values.TryGetValue(right,out b))return 0;
   return a.Similarity(b);
  }
 }
}
