using System;
using System.Windows;
using System.Windows.Media;

namespace Duo {
 enum GuideMode { Off, Lines, Snap }

 // Geometry is in preview DIPs. First and Second are rounded monitor pixels.
 struct Guide {
  internal bool Found,Spacing,Shared;
  internal double Delta,Target,Line,Start,End,GapFrom,GapTo,Gap2From,Gap2To;
  internal bool Exact,HideMarks;
  internal int First,Second;
  internal Rect LabelA,LabelB;
  internal bool Labels {get{return Spacing&&LabelA.Width>0&&LabelB.Width>0;}}
 }
 static class WidgetGuides {
  internal const double Reach=3,Release=5;
  internal static bool Magnetic(GuideMode mode,bool ctrl){
   return mode!=GuideMode.Off&&((mode==GuideMode.Snap)!=ctrl);
  }
  static double Start(Rect r,bool y){return y?r.Top:r.Left;}
  static double End(Rect r,bool y){return y?r.Bottom:r.Right;}
  static double At(Rect r,bool y,int anchor){
   return anchor==0?(Start(r,y)+End(r,y))/2:anchor==1?Start(r,y):End(r,y);
  }
  static bool Aligned(Rect a,Rect b,Rect moving,bool y,double limit){
   for(int f=0;f<3;f++){
    double x=At(a,y,f),z=At(b,y,f),v=At(moving,y,f);
    if(Math.Abs(x-z)<=1.5&&Math.Abs(v-(x+z)/2)<=limit)return true;
   }
   return false;
  }
  // Prefer a gap on a tie. A previously captured target gets a slightly larger release radius.
  static double Score(Guide g,Guide held){
   return !g.Found?double.MaxValue:held.Found&&held.Spacing==g.Spacing&&Math.Abs(held.Target-g.Target)<.01?-1:Math.Abs(g.Delta);
  }
  static void Consider(ref Guide best,Guide g,Guide held,Rect moving,bool y,double span){
   double score=Score(g,held),previous=Score(best,held);
   if(Math.Abs(g.Delta)>(score<0?Release:Reach)||Start(moving,y)+g.Delta<-.001||End(moving,y)+g.Delta>span+.001)return;
   // A row already defined by two neighbours beats a closer edge on just one.
   if(best.Found&&previous>=0&&score>=0&&g.Shared!=best.Shared){
    if(g.Shared)best=g;
   }else if(score<previous-.001||(Math.Abs(score-previous)<.001&&g.Spacing&&!best.Spacing))best=g;
  }
  // Scale conversion can put identical half-pixel gaps on opposite sides of a rounding boundary.
  static int Pixels(double gap,double pixelsPerDip){
   return (int)Math.Floor(gap*pixelsPerDip+.5+1e-7);
  }
  // Box zero is the only movable widget.
  internal static Guide Find(Rect[] boxes,int count,bool y,double span,double cross,Guide held,double pixelsPerDip=1){
   var best=new Guide();
   if(count<1||span<=0||cross<=0)return best;
   Rect moving=boxes[0];
   for(int f=0;f<3;f++){
    double v=At(moving,y,f);
    for(int i=1;i<=count;i++){
     bool screen=i==count;
     double line=screen?(f==0?span/2:f==1?0:span):At(boxes[i],y,f);
     if(Math.Abs(line-v)>Release)continue;
     double low=Start(moving,!y),high=End(moving,!y);int aligned=0;
     if(!screen){
      for(int j=1;j<count;j++)if(Math.Abs(At(boxes[j],y,f)-line)<.5){
       aligned++;low=Math.Min(low,Start(boxes[j],!y));high=Math.Max(high,End(boxes[j],!y));
      }
     }
     Consider(ref best,new Guide{Found=true,Shared=aligned>=2,Delta=line-v,Target=Start(moving,y)+line-v,
      Start=screen?0:Math.Max(0,low-8),End=screen?cross:Math.Min(cross,high+8),Line=line},held,moving,y,span);
    }
   }
   for(int i=1;i<count;i++)for(int j=i+1;j<count;j++){
    Rect a=boxes[i],b=boxes[j];
    if(Start(a,y)>Start(b,y)){var swap=a;a=b;b=swap;}
    double gap=Start(b,y)-End(a,y);
    if(gap<=0||!Aligned(a,b,moving,!y,Reach))continue;
    double size=End(moving,y)-Start(moving,y);
    bool before=At(moving,y,0)<At(a,y,0),after=At(moving,y,0)>At(b,y,0);
    double target=before?Start(a,y)-gap-size:after?End(b,y)+gap:End(a,y)+(gap-size)/2;
    double delta=target-Start(moving,y);
    if(Math.Abs(delta)>Release)continue;
    Rect first=before?moving:a,mid=before?a:after?b:moving,last=after?moving:b;
    if(End(first,y)>=Start(mid,y)||End(mid,y)>=Start(last,y))continue;
    bool blocked=false;
    for(int k=1;k<count;k++)if(k!=i&&k!=j&&End(boxes[k],y)>Start(first,y)&&Start(boxes[k],y)<End(last,y)
       &&End(boxes[k],!y)>Start(moving,!y)&&Start(boxes[k],!y)<End(moving,!y))blocked=true;
    if(blocked)continue;
    double low=Math.Min(Start(a,!y),Math.Min(Start(b,!y),Start(moving,!y)));
    double high=Math.Max(End(a,!y),Math.Max(End(b,!y),End(moving,!y)));
    Consider(ref best,new Guide{Found=true,Spacing=true,Shared=true,Delta=delta,Target=target,Start=low,End=high,
     GapFrom=End(first,y),GapTo=Start(mid,y),Gap2From=End(mid,y),Gap2To=Start(last,y)},held,moving,y,span);
   }
   if(best.Spacing){
    best.First=Pixels(best.GapTo-best.GapFrom,pixelsPerDip);
    best.Second=Pixels(best.Gap2To-best.Gap2From,pixelsPerDip);
    best.Exact=best.First==best.Second;
    PlaceMarks(ref best,boxes,count,y,span,cross);
   }else best.Exact=best.Found&&Math.Abs(best.Delta*pixelsPerDip)<.5;
   return best;
  }
  static bool Clear(Rect area,Rect[] boxes,int count,bool y,double span,double cross){
   if(area.Left<2||area.Top<2||area.Right>(y?cross:span)-2||area.Bottom>(y?span:cross)-2)return false;
   area.Inflate(2,2);
   for(int i=0;i<count;i++)if(area.IntersectsWith(boxes[i]))return false;
   return true;
  }
  static Rect Bar(bool y,double a,double b,double v){
   return y?new Rect(v-5,a-1,10,b-a+2):new Rect(a-1,v-5,b-a+2,10);
  }
  static Rect Caption(bool y,double a,double b,double v,int side,double width){
   double center=(a+b)/2;
   return y?new Rect(v+(side<0?-width-7:7),center-10,width,20):
    new Rect(center-width/2,v+(side<0?-27:7),width,20);
  }
  static void PlaceMarks(ref Guide g,Rect[] boxes,int count,bool y,double span,double cross){
   // Try both sides before falling back to plain ticks or to the footer alone.
   double low=g.Start,high=g.End;
   g.HideMarks=true;
   double width=Math.Max(g.First,g.Second)>=1000?54:46;
   bool room=Math.Min(g.GapTo-g.GapFrom,g.Gap2To-g.Gap2From)>=(y?22:width);
   for(int side=-1;side<=1;side+=2){
    double v=side<0?low-10:high+10;
    if(!Clear(Bar(y,g.GapFrom,g.GapTo,v),boxes,count,y,span,cross)||
       !Clear(Bar(y,g.Gap2From,g.Gap2To,v),boxes,count,y,span,cross))continue;
    if(g.HideMarks){g.Start=v;g.HideMarks=false;}
    if(!room)return;
    var a=Caption(y,g.GapFrom,g.GapTo,v,side,width);
    var b=Caption(y,g.Gap2From,g.Gap2To,v,side,width);
    if(a.IntersectsWith(b)||!Clear(a,boxes,count,y,span,cross)||!Clear(b,boxes,count,y,span,cross))continue;
    g.Start=v;g.LabelA=a;g.LabelB=b;return;
   }
  }
 }

 // Keep layout and hit area fixed when emphasis changes.
 sealed class WidgetHandle : System.Windows.Controls.Border {
  static readonly Pen edge=PenFor(Color.FromArgb(210,9,38,53),1);
  static readonly Pen focus=PenFor(Color.FromRgb(90,249,217),1.1);
  static readonly Pen moving=PenFor(Color.FromRgb(90,249,217),2);
  static Pen PenFor(Color color,double width){
   var p=new Pen(new SolidColorBrush(color),width);p.Freeze();return p;
  }
  bool dragging;
  internal bool Dragging{
   get{return dragging;}
   set{if(value!=dragging){dragging=value;InvalidateVisual();}}
  }
  protected override void OnRender(DrawingContext dc){
   if(BorderBrush!=Brushes.Aquamarine){base.OnRender(dc);return;}
   var rect=new Rect(RenderSize);
   dc.DrawRectangle(Background,null,rect);
   double r=CornerRadius.TopLeft;
   rect.Inflate(dragging?1.5:1.05,dragging?1.5:1.05);
   dc.DrawRoundedRectangle(null,edge,rect,r+1,r+1);
   rect=new Rect(RenderSize);
   dc.DrawRoundedRectangle(null,dragging?moving:focus,rect,r,r);
  }
 }

 // One hit-test transparent surface for the active drag. No desktop windows, timers or pixel reads.
 sealed class GuideLayer : FrameworkElement {
  internal Guide X,Y;
  internal Rect[] Boxes;
  internal int Count;
  static Pen Stroke(Color color,double width,bool dashed){
   var pen=new Pen(new SolidColorBrush(color),width);
   if(dashed)pen.DashStyle=new DashStyle(new double[]{3,3},0);
   pen.Freeze();return pen;
  }
  static readonly Pen outline=Stroke(Color.FromArgb(202,7,31,43),3.1,false);
  static readonly Pen line=Stroke(Color.FromRgb(110,255,225),1.5,false);
  static readonly Pen hint=Stroke(Color.FromRgb(110,255,225),1.5,true);
  static readonly Pen gold=Stroke(Color.FromRgb(255,220,128),1.7,false);
  static readonly Pen nearGold=Stroke(Color.FromRgb(255,220,128),1.7,true);
  static readonly Brush badge=outline.Brush;
  static readonly Typeface type=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
  readonly FormattedText[] captions=new FormattedText[2];
  readonly int[] values={-1,-1};
  void Caption(DrawingContext dc,Rect box,int value,int slot){
   if(values[slot]!=value){
    double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
    captions[slot]=new FormattedText(value+" px",System.Globalization.CultureInfo.InvariantCulture,
     System.Windows.FlowDirection.LeftToRight,type,11.5,gold.Brush,dpi);
    values[slot]=value;
   }
   var text=captions[slot];
   dc.DrawRoundedRectangle(badge,null,box,5,5);
   dc.DrawText(text,new Point(box.X+(box.Width-text.Width)/2,box.Y+(box.Height-text.Height)/2));
  }
  internal GuideLayer(){IsHitTestVisible=false;ClipToBounds=true;}
  static Point Pt(bool y,double u,double v){return y?new Point(v,u):new Point(u,v);}
  static void Interval(DrawingContext dc,bool y,double a,double b,double v,Pen pen){
   dc.DrawLine(pen,Pt(y,a,v),Pt(y,b,v));
   dc.DrawLine(pen,Pt(y,a,v-4),Pt(y,a,v+4));
   dc.DrawLine(pen,Pt(y,b,v-4),Pt(y,b,v+4));
  }
  // Keep the text readable. Draw up to each widget boundary, including the ends of the line.
  void AxisLine(DrawingContext dc,Guide g,bool y,Pen pen){
   double from=g.Start;
   for(int step=0;step<=Count&&from<g.End;step++){
    double next=g.End,resume=g.End;
    for(int i=0;i<Count;i++){
     Rect box=Boxes[i];
     if(g.Line<=(y?box.Top:box.Left)+2||g.Line>=(y?box.Bottom:box.Right)-2)continue;
     double a=(y?box.Left:box.Top)+3,b=(y?box.Right:box.Bottom)-3;
     if(b<=from||b<=a||a>=next)continue;
     next=a;resume=b;
    }
    if(next>from)dc.DrawLine(pen,Pt(y,g.Line,from),Pt(y,g.Line,next));
    from=resume;
   }
  }
  void Draw(DrawingContext dc,Guide g,bool y){
   if(!g.Found||g.HideMarks)return;
   for(int pass=0;pass<2;pass++){
    Pen pen=pass==0?outline:g.Spacing?(g.Exact?gold:nearGold):(g.Exact?line:hint);
    if(g.Spacing){
     Interval(dc,y,g.GapFrom,g.GapTo,g.Start,pen);
     Interval(dc,y,g.Gap2From,g.Gap2To,g.Start,pen);
    }else AxisLine(dc,g,y,pen);
   }
  }
  protected override void OnRender(DrawingContext dc){
   Draw(dc,X,false);Draw(dc,Y,true);
   var gap=X.Spacing?X:Y;
   if(gap.Labels){Caption(dc,gap.LabelA,gap.First,0);Caption(dc,gap.LabelB,gap.Second,1);}
  }
 }
}
