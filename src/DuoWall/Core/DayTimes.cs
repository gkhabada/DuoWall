using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;

namespace Duo {
 // The official tables have month/day indexing, no year and no leap-day row.
 sealed class DayTimes {
  internal const int Count=27;
  static readonly Lazy<DayTimes[]> Places=new Lazy<DayTimes[]>(Read);
  internal static DayTimes Get(int index){return Places.Value[index];}
  readonly string ru,en;
  readonly double latitude,longitude;
  readonly short[,] minutes=new short[365,6];
  internal string Name{get{return L.T(ru,en);}}
  DayTimes(string[] city){
   ru=city[1];en=city[2];
   latitude=double.Parse(city[3],CultureInfo.InvariantCulture);
   longitude=double.Parse(city[4],CultureInfo.InvariantCulture);
  }
  static DayTimes[] Read(){
   var list=new List<DayTimes>();
   using(var stream=typeof(DayTimes).Assembly.GetManifestResourceStream("Dagestan.txt"))
   using(var reader=new StreamReader(stream)){
    string line;
    while((line=reader.ReadLine())!=null){
     if(!line.StartsWith("@",StringComparison.Ordinal))throw new InvalidDataException();
     var place=new DayTimes(line.Split(' '));
     for(int d=0;d<365;d++){
      var row=reader.ReadLine().Split(' ');
      int prior=-1;
      if(row.Length!=6)throw new InvalidDataException();
      for(int k=0;k<6;k++){
       if(row[k]=="--:--"){place.minutes[d,k]=-1;continue;}
       string token=row[k];
       if(token.Length!=5||token[2]!=':'||token[0]<'0'||token[0]>'2'||token[1]<'0'||token[1]>'9'||
        token[3]<'0'||token[3]>'5'||token[4]<'0'||token[4]>'9')throw new InvalidDataException();
       int value=((token[0]-'0')*10+token[1]-'0')*60+(token[3]-'0')*10+token[4]-'0';
       if(value>=1440)throw new InvalidDataException();
       if(value<=prior)throw new InvalidDataException();
       place.minutes[d,k]=(short)value;prior=value;
      }
     }
     list.Add(place);
    }
   }
   if(list.Count!=Count)throw new InvalidDataException();
   return list.ToArray();
  }
  internal static string Time(int value){
   return value<0?"—":(value/60).ToString("00",CultureInfo.InvariantCulture)+":"+(value%60).ToString("00",CultureInfo.InvariantCulture);
  }
  internal int Prayer(DateTime day,int index){
   if(day.Month==2&&day.Day==29)return -1;
   int row=day.DayOfYear-1-(day.Month>2&&DateTime.IsLeapYear(day.Year)?1:0);
   return minutes[row,index==0?0:index+1];
  }
  internal int Next(DateTime local,out int delay){
   int now=local.Hour*60+local.Minute;
   delay=-1;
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
  // NOAA fractional year, apparent horizon, Dagestan UTC+3. Not used for prayer times.
  internal void Solar(DateTime local,out int sunrise,out int sunset){
   if(date!=local.Date){
    date=local.Date;
    double g=2*Math.PI*(local.DayOfYear-1)/(DateTime.IsLeapYear(local.Year)?366:365);
    double e=229.18*(.000075+.001868*Math.Cos(g)-.032077*Math.Sin(g)-.014615*Math.Cos(2*g)-.040849*Math.Sin(2*g));
    double decl=.006918-.399912*Math.Cos(g)+.070257*Math.Sin(g)-.006758*Math.Cos(2*g)+.000907*Math.Sin(2*g)-.002697*Math.Cos(3*g)+.00148*Math.Sin(3*g);
    double lat=latitude*Math.PI/180;
    double angle=Math.Acos((Math.Cos(90.833*Math.PI/180)-Math.Sin(lat)*Math.Sin(decl))/(Math.Cos(lat)*Math.Cos(decl)));
    double noon=720+180-4*longitude-e,half=720*angle/Math.PI;
    rise=(int)Math.Round(noon-half);set=(int)Math.Round(noon+half);
   }
   sunrise=rise;sunset=set;
  }
 }
}
