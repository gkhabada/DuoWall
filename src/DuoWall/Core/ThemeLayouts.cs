using System;
using System.Windows;

namespace Duo {
 // The four columns are independent even when a user mixes styles.
 static class ThemeLayouts {
  internal const int Amber=7,Atlas=8,Mihrab=9,Poster=10,SolarPath=11,Etude=12,Herbarium=13,Panorama=14,Ice=15,Sunset=16,Surf=17;
  internal static bool UsesPanel(int id){return id>=1&&id<=WidgetOptions.StyleCount;}
  internal static bool SharedTone(int id){return id==1||id==5||id==6||id==Amber||id==Atlas||id==Mihrab||id==Poster||id==SolarPath||id==Etude||id==Herbarium||id==Panorama||id==Ice||id==Sunset||id==Surf;}
  internal static double PanelRadius(int style){
   switch(style){
    case Ice:return 30;
    case Panorama:return 17;
    case Surf:return 28;
    case Herbarium:case Amber:return 26;
    case Etude:return 18;
    case SolarPath:return 14;
    case Poster:return 16;
    case Atlas:return 20;
    case Sunset:return 19;
    case 1:return 24;
    case 2:return 10;
    case 3:return 5;
    case 4:return 12;
    case 6:return 22;
    default:return 23;
   }
  }
  internal static Size Measure(WidgetOptions o,int part){
   int id=o.Styles[part];
   int height=part==0?(o.Analog?150:id<=3?100:142):
    part==1?(o.Format==0?76:o.Format==1?94:190):
    part==2?(o.SunMode==0?52:o.SunMode==1?76:108):
    o.PrayerMode==0?76:o.PrayerMode==1?94:190;
   return new Size(224,height);
  }
  static bool PanelSet(WidgetOptions o){
   return UsesPanel(o.Style)&&o.Clock&&o.Calendar&&o.Sun&&o.Prayers&&!o.Depth&&
    o.Styles[1]==o.Style&&o.Styles[2]==o.Style&&o.Styles[3]==o.Style;
  }
  // Match column heights in the four-card landscape composition. Retain the
  // same 224-unit width, including for different sizes and clock formats.
  internal static Size Frame(WidgetOptions o,int part,double w,double h){
   if(w<=h||!PanelSet(o))return Measure(o,part);
   double a=Measure(o,0).Height,b=Measure(o,2).Height,d=Measure(o,1).Height,e=Measure(o,3).Height;
   if(o.Format==2&&o.PrayerMode==2){
    d=e=Math.Max(198,(o.Analog?144:o.Style<=3?104:142)+b+10);
    a=d-b-10;
   }else if(o.Format!=2&&o.PrayerMode!=2){
    a=d=o.Analog?(o.Style<=3?136:142):Math.Max(a,d);b=e=Math.Max(b,e);
   }else{
    double diff=d+e-a-b,extra=Math.Round(diff*(o.Analog?.52:.48));
    a+=extra;b+=diff-extra;
   }
   return new Size(224,part==0?a:part==1?d:part==2?b:e);
  }
  internal static WidgetOptions ArrangePanels(WidgetOptions o,double w,double h,WidgetLight light,bool fit){
   if(!PanelSet(o)||w<=0||h<=0)return null;
   for(int i=1;i<4;i++)if(o.Scale[i]!=o.Scale[0])return null;
   var result=o.Copy();
   double k=Math.Min(w,h)/410*WidgetOptions.Sizes[o.Scale[0]]/100.0;
   double a=Frame(o,0,w,h).Height,b=Frame(o,2,w,h).Height,d=Frame(o,1,w,h).Height,e=Frame(o,3,w,h).Height;
   if(h>=w){
    double total=a+b+d+e+30;
    if(total*k>h*.99)return null;
    double y=(h-total*k)/2;
    foreach(int i in o.Docked?new[]{0,2,1,3}:new[]{0,1,2,3}){
     double height=Frame(o,i,w,h).Height*k;
     result.Position[i]=new Point(.5,(y+height*.5)/h);y+=height+10*k;
    }
   }else{
    bool three=o.Format==2&&o.PrayerMode==2;
    double top=(h-(a+b+10)*k)/2;
    if(top<0||(three?692:458)*k>w*.99)return null;
    double left=three?w/2:Math.Min(w/2+104*k,w-247*k);
    result.Position[0]=new Point((left-(three?0:117*k))/w,(top+a*k/2)/h);
    result.Position[2]=new Point(result.Position[0].X,(top+(a+10+b/2)*k)/h);
    result.Position[1]=new Point((left+(three?-234:117)*k)/w,(top+d*k/2)/h);
    result.Position[3]=new Point((left+(three?234:117)*k)/w,(top+(three?e/2:d+10+e/2)*k)/h);
   }
   return result.Conflicts(w,h,light,fit)==0?result:null;
  }
  // Apply a complete layout only when explicitly requested.
  internal static WidgetOptions Preview(WidgetOptions current,int id,double w,double h,WidgetLight light,bool fit){
   if(id<1||id>WidgetOptions.StyleCount||w<=0||h<=0)return null;
   var o=current.Copy();
   o.Style=id;
   o.Analog=id==2||id==8||id==13||id==14;
   o.Format=2;o.SunMode=2;o.PrayerMode=1;
   for(int i=0;i<4;i++)o.Scale[i]=WidgetOptions.Normal;
   return o.Balanced(w,h,light,fit);
  }
 }
}
