using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Duo {
 sealed class DayTimes {
  internal const int LegacyCount=27;
  static readonly Lazy<DayTimes[]> Places=new Lazy<DayTimes[]>(Read);
  internal static int Count{get{return Places.Value.Length;}}
  internal static DayTimes Get(int index){return Places.Value[index];}
  internal readonly int Id,Offset;
  readonly string ru,en,regionRu,regionEn,source;
  readonly double latitude,longitude;
  readonly Lazy<short[,]> calendar;
  readonly int block;
  internal string Name{get{return L.T(ru,en);}}
  internal string Region{get{return L.T(regionRu,regionEn);}}
  internal string Zone{get{return "UTC+"+Offset;}}
  internal bool HasPrayers{get{return calendar!=null;}}
  bool TwoYears{get{return source=="rt"||source=="rb";}}
  internal string SourceName{get{
   switch(source){
    case "rd":return L.T("Муфтият РД","Dagestan Muftiate");
    case "rb":return L.T("ДУМ Башкортостана","Bashkortostan DUM");
    case "rt":return L.T("ДУМ Татарстана","Tatarstan DUM");
    case "nn":return L.T("ДУМ Нижегородской обл.","Nizhny Novgorod DUM");
    case "cd":return L.T("ЦДУМ России","Central DUM of Russia");
    default:return L.T("Нет расписания","No schedule");
   }
  }}
  internal string Source{get{
   if(!HasPrayers)return SourceName;
   return SourceName+" · "+(source=="rd"?L.T("без указания года","undated"):TwoYears?"2026–2027":"2026");
  }}
  internal bool Covers(DateTime day){
   return source=="rd"?!(day.Month==2&&day.Day==29):HasPrayers&&(day.Year==2026||day.Year==2027&&TwoYears);
  }
  internal DateTime Local(DateTime now){
   return DateTime.SpecifyKind(now.ToUniversalTime().AddHours(Offset),DateTimeKind.Unspecified);
  }
  static string Fold(string value){
   return new string(value.ToLowerInvariant().Replace('ё','е').Where(char.IsLetterOrDigit).ToArray());
  }
  readonly string keyRu,keyEn,keyRegion,aliases;
  DayTimes(int id,string[] fields,int start,short[,] legacy){
   Id=id;ru=fields[1];en=fields[2];
   regionRu=legacy!=null?"Дагестан":fields[3];
   regionEn=legacy!=null?"Dagestan":fields[4];
   Offset=legacy!=null?3:int.Parse(fields[5],CultureInfo.InvariantCulture);
   latitude=double.Parse(fields[legacy!=null?3:6],CultureInfo.InvariantCulture);
   longitude=double.Parse(fields[legacy!=null?4:7],CultureInfo.InvariantCulture);
   if(!(latitude>40&&latitude<75&&longitude>18&&longitude<180&&Offset>=2&&Offset<=12))throw new InvalidDataException();
   source=legacy!=null?"rd":fields[8];block=start;
   if(legacy!=null)calendar=new Lazy<short[,]>(()=>legacy);
   else if(TwoYears||source=="cd"||source=="nn")calendar=new Lazy<short[,]>(LoadCalendar);
   else if(source!="-")throw new InvalidDataException();
   keyRu=Fold(ru);keyEn=Fold(en);
   keyRegion=Fold(regionRu)+" "+Fold(regionEn);
   aliases=ru=="Москва"?"moskva msk мск":ru=="Санкт-Петербург"?"spb спб петербург питер stpetersburg sanktpeterburg":
    ru=="Даг-Огни"?"дагестанскиеогни":ru=="Хасавюрт"?"hasavyurt":ru=="Хунзах"?"hunzah hunzakh":ru=="Екатеринбург"?"ekaterinburg":"";
  }
  internal static IEnumerable<DayTimes> Search(string query,bool prayer,int[] recent){
   string q=Fold(query);
   var all=Places.Value.Where(p=>!prayer||p.HasPrayers);
   if(q.Length==0){
    var top=recent.Select(Get).Where(p=>!prayer||p.HasPrayers);
    return top.Concat(all.Where(p=>!recent.Contains(p.Id)).OrderBy(p=>p.Name,StringComparer.CurrentCultureIgnoreCase));
   }
   return all.Where(p=>p.keyRu.Contains(q)||p.keyEn.Contains(q)||p.aliases.Contains(q)||p.keyRegion.Contains(q))
    .OrderBy(p=>p.keyRu==q||p.keyEn==q?0:p.keyRu.StartsWith(q,StringComparison.Ordinal)||p.keyEn.StartsWith(q,StringComparison.Ordinal)||p.aliases.Contains(q)?1:
       p.keyRu.Contains(q)||p.keyEn.Contains(q)?2:3).ThenBy(p=>p.Name,StringComparer.CurrentCultureIgnoreCase);
  }
  static Stream Resource(string name){return typeof(DayTimes).Assembly.GetManifestResourceStream(name+".txt");}
  static DayTimes[] Read(){
   var list=new List<DayTimes>();
   using(var reader=new StreamReader(Resource("Dagestan"))){
    string line;
    while((line=reader.ReadLine())!=null){
     if(!line.StartsWith("@",StringComparison.Ordinal))throw new InvalidDataException();
     var table=new short[365,5];
     ReadDays(reader,table,0,true);
     list.Add(new DayTimes(list.Count,line.Split(' '),0,table));
    }
   }
   if(list.Count!=LegacyCount)throw new InvalidDataException();
   using(var reader=new StreamReader(Resource("Places"))){
    string line;int start=0;
    while((line=reader.ReadLine())!=null){
     var fields=line.Split('|');
     if(fields.Length!=9||fields[0]!=list.Count.ToString(CultureInfo.InvariantCulture))throw new InvalidDataException();
     var town=new DayTimes(list.Count,fields,start,null);
     list.Add(town);
     if(town.HasPrayers)start+=town.TwoYears?2:1;
    }
   }
   return list.ToArray();
  }
  // Each year is a 10-character header followed by 365 fixed-width ASCII lines.
  // Seek to this city only. Verify its identity before accepting either year.
  short[,] LoadCalendar(){
   int years=TwoYears?2:1;
   var table=new short[365*years,5];
   using(var stream=Resource("Schedules")){
    stream.Position=10;
    int newline=stream.ReadByte()=='\r'?2:1;
    stream.Position=(long)block*(10+newline+365*(29+newline));
    using(var reader=new StreamReader(stream,Encoding.ASCII,false)){
     for(int y=0;y<years;y++){
      string header=string.Format(CultureInfo.InvariantCulture,"@{0:0000} {1}",Id,2026+y);
      if(reader.ReadLine()!=header)throw new InvalidDataException();
      ReadDays(reader,table,y*365,false);
     }
    }
   }
   return table;
  }
  static void ReadDays(StreamReader reader,short[,] table,int start,bool legacy){
   for(int day=start;day<start+365;day++){
    var row=reader.ReadLine().Split(' ');
    if(row.Length!=(legacy?6:5))throw new InvalidDataException();
    int prior=-1;
    for(int k=0;k<row.Length;k++){
     int col=legacy&&k>0?k-1:k;
     string t=row[k];
     bool skip=legacy&&k==1;
     if((legacy||k==1)&&t=="--:--"){if(!skip)table[day,col]=-1;continue;}
     if(t.Length!=5||t[2]!=':'||t[0]<'0'||t[0]>'2'||t[1]<'0'||t[1]>'9'||
        t[3]<'0'||t[3]>'5'||t[4]<'0'||t[4]>'9')throw new InvalidDataException();
     int value=((t[0]-'0')*10+t[1]-'0')*60+(t[3]-'0')*10+t[4]-'0';
     if(value>=(!legacy&&k==4?1560:1440)||value<=prior)throw new InvalidDataException();
     if(!skip)table[day,col]=(short)value;
     prior=value;
    }
   }
  }
  internal static string Time(int value){
   return value<0?"—":(value/60%24).ToString("00",CultureInfo.InvariantCulture)+":"+(value%60).ToString("00",CultureInfo.InvariantCulture);
  }
  internal int Prayer(DateTime day,int index){
   if(!Covers(day))return -1;
   int row=day.DayOfYear-1+(source=="rd"?(day.Month>2&&DateTime.IsLeapYear(day.Year)?-1:0):365*(day.Year-2026));
   return calendar.Value[row,index];
  }
  // 4 can be yesterday's Isha just after midnight. 5 is tomorrow's Fajr.
  internal int Next(DateTime local,out int delay){
   int now=local.Hour*60+local.Minute;
   delay=-1;
   if(!Covers(local))return -1;
   if(now<120&&source!="rd"){
    int carried=Prayer(local.AddDays(-1),4)-1440;
    if(carried>now){delay=carried-now;return 4;}
   }
   for(int i=0;i<5;i++){
    int t=Prayer(local,i);
    if(t<0)return -1;
    if(t>now){delay=t-now;return i;}
   }
   int first=Prayer(local.AddDays(1),0);
   if(first<0)return -1;
   delay=1440+first-now;return 5;
  }
  DateTime date;
  int rise,set;
  // Approximate solar noon and apparent horizon. A pair of equal bounds denotes
  // polar night, a full 1440 minutes denotes polar day. Keep midnight crossings.
  internal void Solar(DateTime local,out int sunrise,out int sunset){
   if(date!=local.Date){
    date=local.Date;
    double g=2*Math.PI*(local.DayOfYear-1)/(DateTime.IsLeapYear(local.Year)?366:365);
    double e=229.18*(.000075+.001868*Math.Cos(g)-.032077*Math.Sin(g)-.014615*Math.Cos(2*g)-.040849*Math.Sin(2*g));
    double decl=.006918-.399912*Math.Cos(g)+.070257*Math.Sin(g)-.006758*Math.Cos(2*g)+.000907*Math.Sin(2*g)-.002697*Math.Cos(3*g)+.00148*Math.Sin(3*g);
    double lat=latitude*Math.PI/180;
    double cos=(Math.Cos(90.833*Math.PI/180)-Math.Sin(lat)*Math.Sin(decl))/(Math.Cos(lat)*Math.Cos(decl));
    double noon=720+60*Offset-4*longitude-e,half=720*Math.Acos(Math.Min(1,Math.Max(-1,cos)))/Math.PI;
    rise=(int)Math.Round(noon-half);set=(int)Math.Round(noon+half);
   }
   sunrise=rise;sunset=set;
  }
 }
}
