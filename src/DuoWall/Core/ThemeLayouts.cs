using System;
using System.Windows;

namespace Duo {
 // The four columns are independent even when a user mixes styles.
 static class ThemeLayouts {
  internal const int SolarPath=11;
  internal static Size Measure(WidgetOptions o,int part){
   int id=o.Styles[part];
   if(part==0){
    if(o.Analog)return id==9?new Size(172,214):new Size(172,172);
    switch(id){
     case 2:case 4:case 6:case 13:case 14:return new Size(172,172);
     case 1:return new Size(224,90);
     case 5:return new Size(280,105);
     case 7:return new Size(224,94);
     case 9:return new Size(202,160);
     case 10:return new Size(242,125);
     case SolarPath:return new Size(224,128);
     case 12:return new Size(224,114);
     case 15:return new Size(224,94);
     default:return new Size(224,108);
    }
   }
   if(part==1){
    if(o.Format==2)return id==14?new Size(224,224):new Size(224,198);
    if(o.Format==1)return new Size(224,id==3?32:id==7?56:id==6?84:id==13?78:id==15?60:100);
    switch(id){
     case 1:return new Size(224,30);
     case 2:return new Size(162,172);
     case 4:return new Size(47,204);
     case 8:return new Size(224,104);
     case 9:return new Size(202,102);
     case 10:return new Size(242,36);
     case 12:return new Size(224,98);
     default:return new Size(224,52);
    }
   }
   if(part==2){
    if(o.SunMode==2){
     if(id==14)return new Size(224,224);
     if(id==7)return new Size(360,104);
     if(id==15)return new Size(164,110);
     return new Size(224,100);
    }
    if(id==13&&o.SunMode==1)return new Size(154,154);
    return new Size(224,o.SunMode==0?46:id==9?54:id==2||id==3?76:id==8?72:65);
   }
   if(o.PrayerMode==2)return id==9?new Size(224,302):id==14?new Size(224,224):new Size(224,198);
   if(o.PrayerMode==1)return new Size(224,76);
   if(id==13)return new Size(150,162);
   if(id==15)return new Size(164,110);
   return new Size(224,id==5||id==8||id==4?68:id==10?62:80);
  }
  // A matched pair shares an edge. Dragging, resizing or changing either
  // widget separates the two panels again without storing a new profile flag.
  internal static bool ArchPair(WidgetOptions o,double w,double h){
   if(!o.Clock||!o.Calendar||o.Analog||o.Depth||o.Format!=0||o.Styles[0]!=9||o.Styles[1]!=9||
      o.Scale[0]!=o.Scale[1]||o.Colors[0]!=o.Colors[1]||o.Position[0].X!=o.Position[1].X)return false;
   var clock=o.Bounds(0,w,h);
   double k=clock.Width/202;
   return clock.Bottom+102*k<=h&&Math.Abs(o.Position[1].Y*h-clock.Bottom-51*k)<8*k;
  }
  internal static bool Nested(WidgetOptions o,int other,Rect clock,Rect panel,double w,double h){
   if(other==1)return ArchPair(o,w,h);
   // The centre below the golden arc is empty, with the times at its edges.
   return other==2&&o.Styles[0]==7&&o.Styles[2]==7&&o.SunMode==2&&!o.Analog&&
    clock.Left>panel.Left+panel.Width*.27&&clock.Right<panel.Right-panel.Width*.27&&
    clock.Top>panel.Top+panel.Height*.55;
  }
  // Each triple gives centre X, centre Y and width on a 960x540 or 480x854 canvas.
  // Never apply a composition during profile loading or single-widget style changes.
  static readonly int[][] Wide={
   null,
   new[]{480,156,385, 480,259,246, 180,445,233, 782,439,217},
   new[]{355,213,268, 622,213,252, 355,400,268, 622,400,252},
   new[]{480,184,440, 480,322,440, 368,399,214, 592,399,214},
   new[]{255,204,288, 444,203,57, 212,439,191, 409,439,191},
   new[]{480,214,550, 480,71,268, 365,393,220, 595,393,220},
   new[]{266,267,340, 664,167,326, 664,301,302, 664,397,302},
   new[]{480,239,265, 480,361,342, 480,167,679, 480,442,270},
   new[]{288,247,340, 655,170,286, 655,289,286, 655,390,286},
   new[]{222,161,266, 222,333,266, 222,443,269, 752,284,272},
   new[]{305,239,475, 309,62,475, 163,440,217, 436,440,225},
   null,
   new[]{480,252,386, 480,105,234, 350,411,224, 612,411,224},
   new[]{303,260,345, 682,153,346, 601,336,174, 782,329,151},
   new[]{357,149,232, 603,149,232, 357,394,232, 603,394,232},
   new[]{480,153,404, 480,292,404, 378,416,193, 582,416,193}
  };
  static readonly int[][] Tall={
   null,
   new[]{240,185,334, 240,275,220, 252,650,230, 240,731,205},
   new[]{240,203,268, 240,461,216, 240,640,268, 240,738,268},
   new[]{240,207,400, 240,333,400, 240,594,264, 240,705,264},
   new[]{213,257,269, 388,254,54, 240,599,191, 240,659,191},
   new[]{240,209,442, 240,99,240, 240,580,260, 240,670,260},
   new[]{240,225,330, 240,495,345, 240,622,324, 240,724,324},
   new[]{240,351,257, 240,473,350, 240,210,436, 240,598,320},
   new[]{240,213,304, 240,452,285, 240,568,285, 240,664,285},
   new[]{240,127,237, 240,281,237, 240,384,262, 240,609,260},
   new[]{240,261,405, 240,106,405, 240,606,240, 240,676,240},
   null,
   new[]{240,355,353, 240,195,235, 240,570,241, 240,666,241},
   new[]{240,219,320, 240,462,333, 138,639,184, 333,631,172},
   new[]{123,285,220, 357,285,220, 123,519,220, 357,519,220},
   new[]{240,184,393, 240,326,393, 139,574,184, 341,574,184}
  };
  static readonly int[] CalendarMode={0,0,0,1,0,0,1,1,0,0,0,1,0,1,2,1};
  internal static WidgetOptions Preview(WidgetOptions current,int id,double w,double h,WidgetLight light,bool fit){
   if(id<1||id>WidgetOptions.StyleCount||id==SolarPath||w<=0||h<=0)return null;
   bool tall=h>w;
   var spec=(tall?Tall:Wide)[id];
   var o=current.Copy();
   o.Style=id;
   o.Analog=id==2||id==8||id==13||id==14;
   o.Format=CalendarMode[id];
   o.PrayerMode=id==9||id==14?2:0;
   o.SunMode=id==7||id==14||id==15?2:1;
   double unit=tall?480:540;
   for(int i=0;i<WidgetOptions.Parts;i++){
    o.Position[i]=new Point(spec[i*3]/(tall?480.0:960),spec[i*3+1]/(tall?854.0:540));
    double percent=41000.0*spec[i*3+2]/(unit*o.Natural(i).Width);
    o.Scale[i]=Math.Max(0,Math.Min(WidgetOptions.Sizes.Length-1,(int)Math.Round((percent-25)/5)));
   }
   // Narrow displays or an aligned horizon can reduce the available space.
   for(int pass=0;pass<WidgetOptions.Sizes.Length;pass++){
    int overlap=o.Conflicts(w,h,light,fit,Math.Min(w,h)*.003);
    if(overlap==0)return o;
    for(int i=0;i<WidgetOptions.Parts;i++)if((overlap&(1<<i))!=0&&o.Scale[i]>0)o.Scale[i]--;
   }
   return null;
  }
 }
}
