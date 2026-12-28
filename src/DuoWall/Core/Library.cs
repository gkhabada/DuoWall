using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media.Imaging;

namespace Duo {
 // A scan retains only safe, localizable diagnostics, never exception messages.
 enum SkipReason { Path, NotLocal, Blocked, Access, Read, Incomplete, FileSize, Format, Damaged, Dimensions, Pixels, Ratio }
 sealed class ImageProblem:IOException {
  internal readonly SkipReason Reason;
  internal readonly long Value;
  internal ImageProblem(SkipReason reason,long value=0):base(SkippedPhoto.Describe(reason,value)){
   Reason=reason;Value=value;
  }
 }
 sealed class SkippedPhoto {
  internal readonly string File;
  internal readonly SkipReason Reason;
  readonly long value;
  internal SkippedPhoto(string path,SkipReason reason,long actual=0){File=path;Reason=reason;value=actual;}
  internal string Message{get{return Describe(Reason,value);}}
  internal static string Describe(SkipReason reason,long value){
   switch(reason){
    case SkipReason.Path:return L.T("Путь длиннее 259 символов.","Path exceeds 259 characters.");
    case SkipReason.NotLocal:return L.T("Ссылка или файл не хранится локально.","Link or file unavailable offline.");
    case SkipReason.Blocked:return L.T("Не удалось загрузить фото при показе.","Could not load the photo during playback.");
    case SkipReason.Access:return L.T("Нет доступа к файлу.","Access denied.");
    case SkipReason.Read:return L.T("Файл занят или недоступен.","File is busy or unavailable.");
    case SkipReason.Incomplete:return L.T("Файл пуст или слишком короткий.","Empty or incomplete file.");
    case SkipReason.FileSize:return L.T("Размер файла превышает 64 МБ.","File exceeds 64 MB.");
    case SkipReason.Format:return L.T("Не удалось распознать JPEG, PNG или BMP.","Unrecognized format. Expected JPEG, PNG or BMP.");
    case SkipReason.Dimensions:return L.T("Сторона длиннее 16 384 пикселей.","A side exceeds 16,384 pixels.");
    case SkipReason.Pixels:
     if(value<80050000)return L.T("Больше 80 Мп.","Over 80 MP.");
     var mp=(value/1000000.0).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture);
     return L.T(mp.Replace('.',',')+" Мп при лимите 80 Мп.",mp+" MP exceeds the 80 MP limit.");
    case SkipReason.Ratio:return L.T("Соотношение сторон больше 8 к 1.","Aspect ratio exceeds 8 to 1.");
    default:return L.T("Не удалось декодировать изображение.","Could not decode the image.");
   }
  }
  internal static SkippedPhoto FromError(string file,Exception e){
   var problem=e as ImageProblem;
   if(problem!=null)return new SkippedPhoto(file,problem.Reason,problem.Value);
   if(e is UnauthorizedAccessException)return new SkippedPhoto(file,SkipReason.Access);
   if(e is IOException&&!(e is FileFormatException))return new SkippedPhoto(file,SkipReason.Read);
   return new SkippedPhoto(file,SkipReason.Damaged);
  }
 }
 static class Local {
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
  static extern bool MoveFileEx(string from,string to,int flags);
  internal static bool ValidFolderPath(string path){
   return !string.IsNullOrWhiteSpace(path)&&path.Length>=3&&path[1]==':'&&path[2]=='\\'&&
    path.IndexOf(':',2)<0&&path.IndexOfAny(Path.GetInvalidPathChars())<0&&
    !path.Contains("/")&&!path.Contains("*")&&!path.Contains("?")&&((path[0]>='A'&&path[0]<='Z')||(path[0]>='a'&&path[0]<='z'));
  }
  public static string Folder(string path) {
   if(!ValidFolderPath(path))
    throw new IOException(L.T("Выберите локальную папку на компьютере.","Choose a folder on this PC."));
   var dir=new DirectoryInfo(path);
   if(new DriveInfo(dir.Root.Name).DriveType!=DriveType.Fixed)throw new IOException(L.T("Поддерживаются только локальные постоянные диски.","Only fixed local drives are supported."));
   var parts=new Stack<DirectoryInfo>();
   for(var d=dir;d!=null;d=d.Parent)parts.Push(d);
   foreach(var d in parts)
    if(!d.Exists||(d.Attributes&FileAttributes.ReparsePoint)!=0)
     throw new IOException(L.T("Папка недоступна или содержит ссылку. Выберите другую.","This folder is unavailable or contains a link. Choose another."));
   return dir.FullName.Length==3 ? dir.FullName : dir.FullName.TrimEnd('\\');
  }
  public static bool Ordinary(string f){
   return (File.GetAttributes(f)&(FileAttributes.ReparsePoint|FileAttributes.Directory|FileAttributes.Offline))==0;
  }
  public static string[] Lines(string f) {
   if(!File.Exists(f))return new string[0];
   if(!Ordinary(f)||new FileInfo(f).Length>4194304)throw new IOException(L.T("Не удалось прочитать файл настроек.","Could not read the settings file."));
   return File.ReadAllLines(f,Encoding.UTF8);
  }
  public static void Write(string file,IEnumerable<string> lines){
   var dir=Folder(Path.GetDirectoryName(file));
   var tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
   try{
    using(var s=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
    using(var writer=new StreamWriter(s,new UTF8Encoding(false))){
     foreach(var line in lines)writer.WriteLine(line);
     writer.Flush();s.Flush(true);
    }
    if(!MoveFileEx(tmp,file,9))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
  }
  internal static void CheckDimensions(int w,int h){
   if(w<1||h<1)throw new ImageProblem(SkipReason.Damaged);
   if(w>16384||h>16384)throw new ImageProblem(SkipReason.Dimensions);
   if((long)w*h>80000000L)throw new ImageProblem(SkipReason.Pixels,(long)w*h);
   if(Math.Max(w,h)>Math.Min(w,h)*8)throw new ImageProblem(SkipReason.Ratio);
  }
  public static BitmapSource Decode(string path,int width,Palette analysis=null,int screenHeight=0){
   if(path.Length>=260||path.IndexOf(':',2)>=0)throw new IOException(L.T("Недопустимый путь изображения.","Invalid image path."));
   Folder(Path.GetDirectoryName(path));
   if(!Ordinary(path))throw new ImageProblem(SkipReason.NotLocal);
   using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
    if(stream.Length<32)throw new ImageProblem(SkipReason.Incomplete);
    if(stream.Length>67108864)throw new ImageProblem(SkipReason.FileSize);
    // Keep the extension allowlist. Select a built-in decoder by bytes on this same handle.
    if(!Library.Extension(path))throw new ImageProblem(SkipReason.Format);
    int sig=stream.ReadByte()*256+stream.ReadByte();
    bool jpeg=sig==0xffd8&&stream.ReadByte()==0xff;
    bool png=sig==0x8950&&stream.ReadByte()==0x4e&&stream.ReadByte()==0x47&&
     stream.ReadByte()==13&&stream.ReadByte()==10&&stream.ReadByte()==26&&stream.ReadByte()==10;
    stream.Position=0;
    BitmapDecoder decoder;
    var opt=BitmapCreateOptions.IgnoreColorProfile|BitmapCreateOptions.DelayCreation;
    if(jpeg)decoder=new JpegBitmapDecoder(stream,opt,BitmapCacheOption.None);
    else if(png)decoder=new PngBitmapDecoder(stream,opt,BitmapCacheOption.None);
    else if(sig==0x424d)decoder=new BmpBitmapDecoder(stream,opt,BitmapCacheOption.None);
    else throw new ImageProblem(SkipReason.Format);
    var frame=decoder.Frames[0];
    int w=frame.PixelWidth,h=frame.PixelHeight;
    CheckDimensions(w,h);
    // Validate the header even on a cache hit. Sample the original through the
    // same read-only handle, so a replacement cannot mix pixels and metadata.
    string key=null;
    if(analysis!=null){
     key=Palette.FileKey(stream);
     if(analysis.Reuse(path,key))return null;
     width=Palette.Edge;
    }
    // In the tray the shell renders the original. Don't allocate a second bitmap here.
    if(width==0)return null;
    stream.Position=0;
    var image=new BitmapImage();
    image.BeginInit();image.StreamSource=stream;image.CacheOption=BitmapCacheOption.OnLoad;
    image.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
    if(screenHeight>0){
     // Bound each temporary bitmap, including unusually tall and wide photos.
     var scale=Math.Min(1,Math.Max(width/(double)w,screenHeight/(double)h));
     scale=Math.Min(scale,Math.Sqrt(4400000.0/((long)w*h)));
     image.DecodePixelWidth=Math.Max(1,(int)Math.Round(w*scale));
    }else if(analysis!=null&&h>w)image.DecodePixelHeight=Math.Min(h,width);
    else image.DecodePixelWidth=Math.Min(w,width);
    image.EndInit();image.Freeze();
    if(analysis!=null)analysis.Add(path,key,image);
    return image;
   }
  }
  public static BitmapSource Preview(string path,int width){
   return Decode(path,width);
  }
 }
 class Options {
  public string Wide="",Tall="";
  public int Theme,Minutes=30;
  public Transition Motion;
  public GuideMode Guides=GuideMode.Lines;
  public bool Alternate=true;
  public bool Fit,Battery,Shuffle=true,Daylight=true,Colors=false,Quiet=true;
  public int[] Keys={0x0327,0,0,0,0};
  public void Read(string file){
   Parse(Local.Lines(file));
  }
  public void Parse(string[] lines){
   foreach(var row in lines){
    if(row.Length<2)continue;
    var value=row.Substring(1);int v;
    switch(row[0]){
     case 'W':Wide=value;break;
     case 'T':Tall=value;break;
     case 'E':if(int.TryParse(value,out v)&&v>=0&&Enum.IsDefined(typeof(Transition),v))Motion=(Transition)v;break;
     case 'G':if(value=="0"||value=="1"||value=="2")Guides=(GuideMode)(value[0]-'0');break;
     case 'U':Alternate=value=="1";break;
     case 'L':if(int.TryParse(value,out v)&&v>=0&&v<=2)Theme=v;break;
     case 'M':if(int.TryParse(value,out v)&&v>=1&&v<=1440)Minutes=v;break;
     case 'A':Fit=value=="1";break;
     case 'B':Battery=value=="1";break;
     case 'K':if(value=="1")Keys[0]=0;break;
     case 'S':Shuffle=value=="1";break;
     case 'D':Daylight=value=="1";break;
     case 'C':Colors=value=="1";break;
     case 'Q':Quiet=value=="1";break;
     case 'H':
      var codes=value.Split(',');
      for(int i=0;i<Keys.Length&&i<codes.Length;i++)
       if(int.TryParse(codes[i],out v)&&(v==0||Valid(v)))Keys[i]=v;
      break;
    }
   }
  }
  public static bool Valid(int v){
   int k=v&255,mod=v>>8;
   return mod>=1&&mod<=7&&(mod&3)!=0&&((k>=0x25&&k<=0x28)||(k>=48&&k<=57)||(k>=65&&k<=90)||(k>=112&&k<=122)||k==32);
  }
  public void Save(string p){Local.Write(p,Lines());}
  public string[] Lines(){return new[]{"W"+Wide,"T"+Tall,"L"+Theme,"M"+Minutes,Fit?"A1":"A0",Battery?"B1":"B0","H"+string.Join(",",Keys),Shuffle?"S1":"S0",Daylight?"D1":"D0",Colors?"C1":"C0",Quiet?"Q1":"Q0","E"+(int)Motion,Alternate?"U1":"U0","G"+(int)Guides};}
 }
 class Scene {
  public readonly string Wide,Tall;
  public Scene(string w,string t){Wide=w;Tall=t;}
  public string At(bool tall){return tall?Tall:Wide;}
  public bool Same(Scene p){return p!=null&&Wide==p.Wide&&Tall==p.Tall;}
  public static string Title(string f){
   if(f==null)return L.T("Нет изображений","No photos");
   var s=Path.GetFileNameWithoutExtension(f);
   int pos=s.IndexOf(" - ",StringComparison.Ordinal),n;
   return pos>0&&int.TryParse(s.Substring(0,pos),out n)?s.Substring(pos+3):s;
  }
 }
 // Each block offsets the vertical deck by one. Until an index is used for
 // the first time, it may swap with another unused index of the same deck.
 // Later, reorder only within the intersection of both current screen rounds.
 class Rotation {
  readonly string[] a,b;
  readonly int[] ai,bi;
  readonly int m,n,block;
  readonly List<int> slots=new List<int>();
  readonly Random random;
  public Palette Palette=new Palette();
  public int Position{get;private set;}
  public readonly int Total,Seed;
  public Rotation(string[] horizontal,string[] vertical,bool shuffle,int seed){
   Seed=seed;random=new Random(seed);
   a=horizontal.Length>0?horizontal:new string[]{null};
   b=vertical.Length>0?vertical:new string[]{null};
   m=a.Length;n=b.Length;Total=m*n;
   int x=m,y=n;while(y!=0){int t=x%y;x=y;y=t;}
   block=Total/x;
   ai=Enumerable.Range(0,m).ToArray();bi=Enumerable.Range(0,n).ToArray();
   if(shuffle){Mix(ai);Mix(bi);}
  }
  void Mix(int[] deck){
   for(int i=deck.Length-1;i>0;i--){int j=random.Next(i+1);var t=deck[i];deck[i]=deck[j];deck[j]=t;}
  }
  public string Serialize(){
   return Seed+";"+Position+";"+string.Join(",",slots)+";"+string.Join(",",ai)+";"+string.Join(",",bi);
  }
  static int[] Indices(string data,int lo,int hi,int count){
   var seen=new HashSet<int>();var list=new List<int>();
   if(data.Length>0)foreach(string token in data.Split(',')){
    int i;if(!int.TryParse(token,out i)||i<lo||i>=hi||!seen.Add(i))return null;
    list.Add(i);
   }
   return list.Count==count?list.ToArray():null;
  }
  int End(int p){return Math.Min(p-p%m+m,p-p%n+n);}
  public bool Resume(string serialized){
   var data=serialized.Split(';');int p;
   if(data.Length!=5||!int.TryParse(data[1],out p)||p<0||p>Total)return false;
   int start=Math.Max(p-p%m,p-p%n);
   int remaining=p<Math.Max(m,n)||p==start?0:End(p)-p;
   var rest=Indices(data[2],start,End(p),remaining);
   var left=Indices(data[3],0,m,m);var right=Indices(data[4],0,n,n);
   if(rest==null||left==null||right==null)return false;
   left.CopyTo(ai,0);right.CopyTo(bi,0);
   slots.Clear();slots.AddRange(rest);Position=p;return true;
  }
  int Rank(string file,string previous,string other,Options opt,int hour){
   int score=file!=null&&file==previous?-2000:0;
   if(opt.Daylight)score+=Palette.TimeScore(file,hour);
   if(opt.Colors)score+=Palette.Match(file,other);
   return score;
  }
  string Choose(string[] deck,int[] indices,string prev,string other,Options opt,int hour){
   int i=Position%deck.Length;
   if(Position<deck.Length){
    int best=i,score=int.MinValue;
    for(int j=i;j<indices.Length;j++){
     int rank=Rank(deck[indices[j]],prev,other,opt,hour);
     if(opt.Shuffle&&(opt.Daylight||opt.Colors))rank+=random.Next(47);
     if(rank>score){best=j;score=rank;}
     if(!opt.Daylight&&!opt.Colors&&rank>=0)break;
    }
    int swap=indices[i];indices[i]=indices[best];indices[best]=swap;
   }
   return deck[indices[i]];
  }
  public Scene Next(Scene prev,Options options,int hour){
   if(Position>=Total)throw new InvalidOperationException();
   string lastW=prev==null?null:prev.Wide,lastT=prev==null?null:prev.Tall;
   if(Position<Math.Max(m,n)){
    string known=Position>=n?b[bi[Position%n]]:null;
    string w=Choose(a,ai,lastW,known,options,hour);
    string v=Choose(b,bi,lastT,w,options,hour);
    Position++;return new Scene(w,v);
   }
   if(slots.Count==0)slots.AddRange(Enumerable.Range(Position,End(Position)-Position));
   int shift=Position/block,best=0,score=int.MinValue;
   for(int k=0;k<slots.Count;k++){
    int t=slots[k];
    string w=a[ai[t%m]],v=b[bi[(t+shift)%n]];
    int rank=Rank(w,lastW,v,options,hour)+Rank(v,lastT,null,options,hour);
    if(options.Shuffle)rank+=random.Next(54);
    if(rank>score){best=k;score=rank;}
    if(!options.Shuffle&&!options.Daylight&&!options.Colors&&rank>=0)break;
   }
   int time=slots[best];slots.RemoveAt(best);Position++;
   return new Scene(a[ai[time%m]],b[bi[(time+shift)%n]]);
  }
 }
 class Library {
  public readonly string[] Wide,Tall;
  public readonly string WidePath,TallPath;
  readonly List<Scene> history=new List<Scene>(),forward=new List<Scene>();
  readonly string state,id,legacy;
  readonly Options options;
  public readonly Palette Colors=new Palette();
  public Scene Current;
  public Rotation Cycle;
  readonly List<SkippedPhoto> skipped=new List<SkippedPhoto>();
  public int Skipped{get{return skipped.Count;}}
  public bool Any{get{return Wide.Length+Tall.Length>0;}}
  public bool HasBack{get{return history.Count!=0;}}
  public static bool Extension(string f){
   return f.EndsWith(".jpg",StringComparison.OrdinalIgnoreCase)||f.EndsWith(".jpeg",StringComparison.OrdinalIgnoreCase)||
    f.EndsWith(".png",StringComparison.OrdinalIgnoreCase)||f.EndsWith(".bmp",StringComparison.OrdinalIgnoreCase);
  }
  public static string Digest(string text){
   using(var sha=System.Security.Cryptography.SHA256.Create())
    return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text)),0,12);
  }
  internal static string[] Scan(string path,HashSet<string> invalid,Palette Colors,List<SkippedPhoto> skipped){
   var list=new List<string>();
   foreach(string f in Directory.EnumerateFiles(path)){
    if(!Extension(f))continue;
    try{
     if(f.Length>=260){skipped.Add(new SkippedPhoto(f,SkipReason.Path));continue;}
     if(invalid.Contains(f)){skipped.Add(new SkippedPhoto(f,SkipReason.Blocked));continue;}
     Local.Decode(f,0,Colors);
     list.Add(f);
    }catch(Exception e){
     if(!(e is IOException||e is UnauthorizedAccessException||e is FormatException||e is NotSupportedException||e is ArgumentException||e is COMException))throw;
     skipped.Add(SkippedPhoto.FromError(f,e));
    }
    if(list.Count>4000)throw new IOException(L.T("Выберите папку, где не более 4 000 изображений.","Choose a folder with up to 4,000 images."));
   }
   return list.OrderBy(f=>f,StringComparer.OrdinalIgnoreCase).ToArray();
  }
  public Library(string wide,string tall,string home,Options opt,HashSet<string> invalid):this(wide,tall,home,opt,invalid,null){}
  internal Library(string wide,string tall,string home,Options opt,HashSet<string> invalid,PhotoIndex index){
   options=opt;WidePath=Local.Folder(wide);TallPath=Local.Folder(tall);
   if(index==null){
    Colors.Begin(home);
    Wide=Scan(WidePath,invalid,Colors,skipped);
    Tall=String.Equals(WidePath,TallPath,StringComparison.OrdinalIgnoreCase)?Wide:Scan(TallPath,invalid,Colors,skipped);
    Colors.Finish();
   }else{
    Colors=index.Colors;Wide=index.Files[WidePath];Tall=index.Files[TallPath];
   }
   string hash=Digest((WidePath+"\n"+TallPath).ToUpperInvariant());
   state=Path.Combine(home,"queue-v4-"+hash+".txt");
   legacy=Path.Combine(home,"screens-"+hash+".txt");
   id=Digest(string.Join("\n",Wide)+"\n|\n"+string.Join("\n",Tall));
  }
  public string[] Deck(bool tall){return tall?Tall:Wide;}
  public void Start(Library old){
   LoadSelection(old);
   // The monitor turn belongs to playback, not to the current photo cycle.
   if(!nextTall.HasValue)nextTall=(Cycle.Seed&1)!=0;
   if(old==null||old.id==id)return;
   // A saved queue for the new folder pair may have a different picture
   // on the monitor whose folder the user did not change.
   var before=Current;
   if(string.Equals(WidePath,old.WidePath,StringComparison.OrdinalIgnoreCase))Select(false,old.Current.Wide);
   if(string.Equals(TallPath,old.TallPath,StringComparison.OrdinalIgnoreCase))Select(true,old.Current.Tall);
   if(Current!=before)Rebase();
   if(options.Shuffle){
    // Rebuilding one collection must not reset the other display.
    if(Wide.SequenceEqual(old.Wide))manual[0]=old.manual[0];
    if(Tall.SequenceEqual(old.Tall))manual[1]=old.manual[1];
   }
  }
  void LoadSelection(Library old){
   string progress=null,stamp=null,w=null,v=null,turn=null,wideRest=null,tallRest=null;
   bool interrupted=false;
   if(old!=null)nextTall=old.nextTall;
   if(old!=null&&old.state==state){
    w=old.Current.Wide;v=old.Current.Tall;
    if(id==old.id){
     Current=old.Current;Cycle=old.Cycle;Cycle.Palette=Colors;
     pairInterrupted=old.pairInterrupted;manual[0]=old.manual[0];manual[1]=old.manual[1];
     history.AddRange(old.history);forward.AddRange(old.forward);return;
    }
   }else if(File.Exists(state)||File.Exists(legacy)){
    foreach(var line in Local.Lines(File.Exists(state)?state:legacy)){
     if(line.Length<2)continue;
     var s=line.Substring(1);
     switch(line[0]){
      case 'W':w=s;break;
      case 'T':v=s;break;
      case 'I':stamp=s;break;
      case 'R':progress=s;break;
      case 'N':turn=s;break;
      case 'P':interrupted=s=="1";break;
      case 'X':wideRest=s;break;
      case 'Y':tallRest=s;break;
     }
    }
   }
   var horizontal=Deck(false);var vertical=Deck(true);
   int seed;
   if(stamp==id&&progress!=null&&int.TryParse(progress.Split(';')[0],out seed)&&
    (horizontal.Length==0||horizontal.Contains(w))&&(vertical.Length==0||vertical.Contains(v))){
    Cycle=new Rotation(horizontal,vertical,options.Shuffle,seed);
    Cycle.Palette=Colors;
    if(Cycle.Resume(progress)){
     Current=new Scene(horizontal.Length==0?null:w,vertical.Length==0?null:v);
     if(turn=="0"||turn=="1")nextTall=turn=="1";
     manual[0]=ReadRest(horizontal,wideRest);
     manual[1]=ReadRest(vertical,tallRest);
     pairInterrupted=interrupted||manual[0]!=null||manual[1]!=null;
     return;
    }
   }
   Restart();
   if(old!=null&&old.state==state){
    Current=new Scene(horizontal.Contains(w)?w:Current.Wide,vertical.Contains(v)?v:Current.Tall);
    Rebase();
   }
  }
  readonly Random random=new Random();
  readonly List<string>[] manual=new List<string>[2];
  void ResetManual(){manual[0]=manual[1]=null;}
  // Translate between the remaining list used by a pair and the seen set
  // used by other layouts, only when the monitor's deck is unchanged.
  internal HashSet<string> Shown(bool tall){
   var rest=manual[tall?1:0];
   if(rest==null)return new HashSet<string>{Current.At(tall)};
   var shown=new HashSet<string>(Deck(tall));
   shown.ExceptWith(rest);
   return shown;
  }
  internal void ResumeRound(bool tall,HashSet<string> shown){
   var rest=Deck(tall).Where(f=>!shown.Contains(f)&&f!=Current.At(tall)).ToList();
   ShuffleRest(rest);
   manual[tall?1:0]=rest;
  }
  void ShuffleRest(List<string> rest){
   for(int k=rest.Count-1;k>0;k--){
    int j=random.Next(k+1);
    var tmp=rest[k];rest[k]=rest[j];rest[j]=tmp;
   }
  }
  public void Rebase(){ResetManual();history.Clear();forward.Clear();Cycle=NewCycle();pairInterrupted=false;}
  public void Remix(){
   var before=Current;
   Rebase();
   Current=Cycle.Next(before,options,DateTime.Now.Hour);
  }
  public void Restart(){
   Rebase();
   Current=Cycle.Next(null,options,DateTime.Now.Hour);
  }
  Rotation NewCycle(){return new Rotation(Deck(false),Deck(true),options.Shuffle,Guid.NewGuid().GetHashCode()){Palette=Colors};}
  // Keep the remaining independent selections across restarts without storing
  // extra file paths. They are only restored for an identical folder snapshot.
  static List<string> ReadRest(string[] deck,string data){
   if(data==null||data.Length>deck.Length*5)return null;
   var rest=new List<string>();
   if(data=="-")return rest;
   var seen=new HashSet<int>();
   foreach(string token in data.Split(',')){
    int index;
    if(!int.TryParse(token,out index)||index<0||index>=deck.Length||!seen.Add(index))return null;
    rest.Add(deck[index]);
   }
   return rest;
  }
  public void Save(){
   var lines=new List<string>{"I"+id,"W"+Current.Wide,"T"+Current.Tall,"R"+Cycle.Serialize()};
   if(nextTall.HasValue)lines.Add(nextTall.Value?"N1":"N0");
   if(pairInterrupted)lines.Add("P1");
   for(int i=0;i<2;i++){
    if(manual[i]==null)continue;
    var deck=Deck(i==1);
    var indices=manual[i].Select(f=>Array.BinarySearch(deck,f,StringComparer.OrdinalIgnoreCase));
    lines.Add((i==0?"X":"Y")+(manual[i].Count==0?"-":string.Join(",",indices)));
   }
   Local.Write(state,lines);
  }

  bool? nextTall;
  bool pairInterrupted;
  public bool? NextScreen(bool wideConnected,bool tallConnected,bool single=false){
   if(!single&&!options.Alternate)return null;
   bool wide=wideConnected&&Wide.Length>1,tall=tallConnected&&Tall.Length>1;
   if(!wide&&!tall)return null;
   if(!wide||!tall)return tall;
   return nextTall;
  }
  public void AdvanceTimer(bool wideConnected,bool tallConnected,bool single=false){
   // Ordered playback keeps its legacy combination sequence. A manual
   // change can interrupt it, requiring a replacement on one side.
   if(!single&&!options.Alternate){
    var previous=Current;
    Step(false,pairInterrupted);
    // A replacement may already be the last remaining pair in a block.
    if(Current==previous&&(Wide.Length>1||Tall.Length>1))Step(false);
    return;
   }
   var target=NextScreen(wideConnected,tallConnected,single);
   if(!target.HasValue)return;
   var before=Current;
   Single(target.Value);
   if(Current!=before)nextTall=!target.Value;
  }
  public void Select(bool tall,string file){
   if(!(tall?Tall:Wide).Contains(file)||file==Current.At(tall))return;
   manual[tall?1:0]=null;
   CommitSingle(tall,file);
  }
  void CommitSingle(bool tall,string file){
   pairInterrupted=true;
   forward.Clear();Push(tall?new Scene(Current.Wide,file):new Scene(file,Current.Tall));
  }
  void Push(Scene p){history.Add(Current);if(history.Count>150)history.RemoveAt(0);Current=p;}
  public void Single(bool tall){
   string file=PickSingle(tall,Current.At(!tall));
   if(file!=Current.At(tall))CommitSingle(tall,file);
  }
  string PickSingle(bool tall,string other){
   var deck=Deck(tall);
   var current=Current.At(tall);
   if(deck.Length<2)return current;
   if(!options.Shuffle&&!options.Daylight&&!options.Colors)return deck[(Array.IndexOf(deck,current)+1)%deck.Length];
   int i=tall?1:0;
   var rest=manual[i];
   if(rest==null||rest.Count==0||(rest.Count==1&&rest[0]==current)){
    bool first=rest==null;
    rest=manual[i]=new List<string>(deck);
    if(first)rest.Remove(current);
    if(options.Shuffle)ShuffleRest(rest);
   }
   int pos=0,score=int.MinValue;
   var reference=options.Colors?Colors.Tone(other):null;
   int period=Palette.Period(DateTime.Now.Hour);
   for(int k=0;k<rest.Count;k++){
    if(rest[k]==current)continue;
    if(!options.Daylight&&reference==null){pos=k;break;}
    var tone=Colors.Tone(rest[k]);
    int rank=options.Shuffle?random.Next(47):0;
    if(tone!=null&&reference!=null)rank+=tone.Similarity(reference);
    if(tone!=null&&options.Daylight)rank+=tone.Score(period);
    if(rank>score){pos=k;score=rank;}
   }
   string chosen=rest[pos];rest.RemoveAt(pos);
   return chosen;
  }
  bool ChangesBoth(Scene scene){
   return (Wide.Length<2||scene.Wide!=Current.Wide)&&(Tall.Length<2||scene.Tall!=Current.Tall);
  }
  public void Step(bool prev,bool requireBoth=false){
   if(prev||!options.Shuffle)ResetManual();
   if(prev){
    if(HasBack){forward.Add(Current);Current=history.Last();history.RemoveAt(history.Count-1);pairInterrupted=true;}
    return;
   }
   if(forward.Count>0){
    var p=forward.Last();
    if(!requireBoth||ChangesBoth(p)){forward.RemoveAt(forward.Count-1);Push(p);return;}
    forward.Clear();
   }
   // A group change consumes the same two independent bags as manual
   // changes and alternating ticks, even when their lengths differ.
   if(options.Shuffle){
    bool tallFirst=random.Next(2)==1;
    var first=PickSingle(tallFirst,Deck(!tallFirst).Length==1?Current.At(!tallFirst):null);
    var second=PickSingle(!tallFirst,first);
    var scene=tallFirst?new Scene(second,first):new Scene(first,second);
    if(!scene.Same(Current))Push(scene);
    return;
   }
   bool finished=Cycle.Position==Cycle.Total;
   if(finished)Cycle=NewCycle();
   var next=Cycle.Next(Current,options,DateTime.Now.Hour);
   // After single-screen actions the next pair can contain the current photo.
   // Repair only the repeated side, recording one history entry for the button.
   pairInterrupted=false;
   if(requireBoth&&!ChangesBoth(next)){
    string wide=next.Wide==Current.Wide?PickSingle(false,next.Tall):next.Wide;
    string tall=next.Tall==Current.Tall?PickSingle(true,wide):next.Tall;
    next=new Scene(wide,tall);
    ResetManual();
   }
   if(!next.Same(Current))Push(next);
  }
 }
}
