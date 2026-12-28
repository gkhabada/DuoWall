using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Duo {
 sealed partial class WidgetFace {
  // Geometry is expressed in a 224-unit frame with a top-left origin.
  // Only the artwork is cached. Dates, times and selected rows stay live.
  DrawingGroup landscape;
  int landscapeMode;
  double landscapeHeight;
  void DrawPanel(int style,Size size,int color,bool darkInk){
   var panel=new Panel(this,style,color,darkInk);
   dc.PushTransform(new TranslateTransform(-112,-size.Height/2));
   panel.Draw(part,size.Height);
   dc.Pop();
  }
  sealed partial class Panel {
   readonly WidgetFace owner;
   readonly WidgetOptions opt;
   readonly int style;
   readonly bool dark,halo;
   readonly double backgroundAlpha;
   readonly DateTime now;
   readonly CultureInfo culture;
   DrawingContext c;
   Brush ink,soft,mark,reverse,paper,edge,tint,glow;
   bool Amber{get{return style==ThemeLayouts.Amber;}}
   bool Sunset{get{return style==ThemeLayouts.Sunset;}}
   bool Atlas{get{return style==ThemeLayouts.Atlas;}}
   bool AuroraIce{get{return style==ThemeLayouts.Ice;}}
   bool SoftDial{get{return Surf||AuroraIce;}}
   bool Elbrus{get{return style==ThemeLayouts.Panorama;}}
   bool Surf{get{return style==ThemeLayouts.Surf;}}
   bool PanoramaPanel{get{return Elbrus||Surf;}}
   bool HoneyMeadow{get{return style==ThemeLayouts.Herbarium;}}
   bool Camellia{get{return style==ThemeLayouts.Etude;}}
   bool Orbit{get{return style==ThemeLayouts.SolarPath;}}
   bool Poster{get{return style==ThemeLayouts.Poster;}}
   bool Crescent{get{return style==ThemeLayouts.Mihrab;}}
   bool Continuous{get{return Amber||Crescent;}}
   bool Dotted{get{return Sunset||Atlas;}}
   bool LandscapePanel{get{return Continuous||Dotted;}}
   static readonly Typeface book=new Typeface("Arial"),starke=new Typeface(new FontFamily("Arial"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),
    din=new Typeface("Bahnschrift"),serif=new Typeface("Cambria"),thin=new Typeface("Segoe UI Semilight");
   static readonly Brush red=Paint(0xfb582b),coal=Paint(0x141619),seal=Paint(0xc9432d);
   static readonly System.Collections.Generic.Dictionary<string,Brush> paints=new System.Collections.Generic.Dictionary<string,Brush>();
   static readonly Brush lightGlass=linear(.64,1,"#EAF8FBFF","#CDE6F4FF","#E0C2DAEB"),
    darkGlass=linear(.62,1,"#DA193651","#D40B263E","#D4092034"),
    glassRim=linear(.76,1,"#FAFFFFFF","#7BC0E9FA","#4B9CBED4","#DAE6F8FF");
   static readonly Brush iceSkyNight=Surface("#ED0A1C38","#EB1C485D",75),iceSkyDay=Surface("#F0F6FFFF","#E2D6EAFF",75),
    iceSkyEdge=Surface("#F2FFFFFF","#77B7EFFF",65);
   static readonly Brush ringNight=Surface("#F21A1D34","#F2101427",68),
    ringDay=Surface("#F8FFFBF7","#F8F6F7FF",75);
   static readonly Brush crescentNight=Surface("#FF1D3056","#FD0B132C",80),crescentDay=Surface("#FFF3F4FC","#FFDBE4F4",80);
   static readonly Brush elbrusNight=Surface("#FF10243D","#FD334D76",85),elbrusDay=Surface("#FEFAFCFF","#F9C6DEFA",86),
    surfNight=Surface("#FF0F2841","#FC2E4C73",90),surfDay=Surface("#FFCEDFFF","#FFFCECE3",90);
   static readonly Brush meadowNight=Surface("#FD143B2E","#FE214F3C",90),meadowDay=Surface("#FFF3F9CC","#FFDCEDBF",90);
   static readonly Brush atlasNight=Surface("#FA102B31","#F219413B",35),atlasDay=Surface("#FCF9F5E4","#F6DAE8D5",60);
   static readonly Brush amberNight=Surface("#FA482615","#FC21130F",70),
    amberDay=Surface("#FCFFEBCA","#F9FFDB9E",73),
    sunsetNight=Surface("#FC302334","#FA502D31",88),sunsetDay=Surface("#FEFFF1DB","#FDEDB996",95);
   static Brush Surface(string top,string bottom,double angle){
    var brush=Fade(top,bottom,angle);brush.Freeze();return brush;
   }
   Brush HourColor{get{return B(dark?"#FFAC80":"#B24922");}}
   Brush MinuteColor{get{return B(dark?"#90BEFF":"#3667AA");}}
   Brush HourRest{get{return B(dark?"#8D6462":"#CDAFA5");}}
   Brush MinuteRest{get{return B(dark?"#586D91":"#A4B7D2");}}
   // Only fixed palette literals are passed here, on the WPF dispatcher.
   static Brush B(string code){
    Brush b;
    if(!paints.TryGetValue(code,out b)){
     b=(SolidColorBrush)new BrushConverter().ConvertFrom(code);b.Freeze();paints.Add(code,b);
    }
    return b;
   }
   static Brush linear(double x,double y,params string[] cols){
    var b=new LinearGradientBrush{StartPoint=new Point(1-x,1-y),EndPoint=new Point(x,y)};
    for(int i=0;i<cols.Length;i++)b.GradientStops.Add(new GradientStop(((SolidColorBrush)B(cols[i])).Color,i/(cols.Length-1.0)));
    b.Freeze();return b;
   }
   static Brush Fade(string a,string b,double angle=90){
    return new LinearGradientBrush(((SolidColorBrush)B(a)).Color,((SolidColorBrush)B(b)).Color,angle);
   }
   static Pen P(Brush b,double w){return RoundedPen(b,w);}
   void line(double x,double y,double x2,double y2,Brush b,double w=1){c.DrawLine(P(b,w),new Point(x,y),new Point(x2,y2));}
   void dot(double x,double y,double r,Brush b){c.DrawEllipse(b,null,new Point(x,y),r,r);}
   void round(double x,double y,double w,double h,double r,Brush b){c.DrawRoundedRectangle(b,null,new Rect(x,y,w,h),r,r);}
   void begin(double x,double y){c.PushTransform(new TranslateTransform(x,y));}
   void end(){c.Pop();}
   internal Panel(WidgetFace face,int id,int color,bool darkInk){
    owner=face;opt=face.opt;now=face.now;c=face.dc;culture=face.culture;style=id;
    backgroundAlpha=opt.BackgroundOpacity[face.part]/100.0;
    halo=backgroundAlpha==0;
    dark=color!=0||halo||ThemeLayouts.SharedTone(id)?!darkInk:id==3;
    reverse=dark?Dark:White;
    switch(id){
     case 1:
      ink=dark?White:Dark;soft=B(dark?"#E2EBF2":"#2A4050");
      mark=dark?Gold:Strong[6];edge=B(dark?"#70F8FBFF":"#66364F59");
      paper=B(dark?"#C70D2332":"#B9F8FBFF");tint=B(dark?"#35FFD592":"#1E844216");break;
     case 2:
      ink=dark?Paper:Charcoal;soft=B(dark?"#DCDCD2":"#434944");
      paper=dark?Charcoal:Paper;mark=red;reverse=Charcoal;edge=B(dark?"#71929B97":"#6339423D");break;
     case 3:
      ink=B(dark?"#F8F9FA":"#15171A");soft=B(dark?"#C3C9D0":"#404347");
      paper=dark?B("#1B1E22"):Paper;mark=dark?soft:red;edge=B(dark?"#808890":"#8E8B83");reverse=coal;break;
     case 4:
      ink=dark?Paper:Charcoal;paper=dark?Charcoal:Paper;
      soft=B(dark?"#DFD4C0":"#564E44");mark=dark?Apricot:B("#BD3C29");reverse=dark?Charcoal:White;
      edge=B(dark?"#A38E74":"#978876");tint=B(dark?"#24FFE6BE":"#17C9432D");break;
     case ThemeLayouts.Ice:
      paper=dark?iceSkyNight:iceSkyDay;
      ink=B(dark?"#F5FBFF":"#08293E");soft=B(dark?"#D1E6F4":"#325267");
      mark=B(dark?"#83F4E4":"#00655E");reverse=B(dark?"#072538":"#FAFEFF");
      glow=B(dark?"#BFFFF6":"#007F74");edge=B(dark?"#A4BDEAFF":"#995B90A6");
      tint=B(dark?"#338DFFF2":"#1E009989");break;
     case ThemeLayouts.Panorama:
     case ThemeLayouts.Surf:
      paper=Surf?(dark?surfNight:surfDay):(dark?elbrusNight:elbrusDay);
      ink=B(dark?"#F5F7FF":"#132D46");soft=B(dark?"#D3DFEF":"#395371");
      mark=Surf?B(dark?"#FFCA9B":"#993A21"):B(dark?"#FFCF9F":"#A63327");
      reverse=B(dark?"#112940":"#FFF9ED");glow=B(dark?"#FFDFB5":"#C9432D");
      edge=B(dark?"#96BDD1F4":"#906584A8");tint=B(dark?"#2CF3BE85":"#1DE66233");
      break;
     case ThemeLayouts.Herbarium:
      paper=dark?meadowNight:meadowDay;
      ink=B(dark?"#F5FBE9":"#14392E");soft=B(dark?"#D3E5CF":"#3E5A41");
      mark=B(dark?"#FFDB75":"#184936");reverse=B(dark?"#163328":"#FBFFEC");
      tint=B(dark?"#24C9F699":"#18639B44");edge=B(dark?"#8CB6CCAB":"#8B526C4B");
      glow=B(dark?"#FFF0A3":"#7A480B");break;
     case ThemeLayouts.Etude:
      glow=B(dark?"#FFE6BE":"#963350");
      paper=B(dark?"#F7322436":"#F9F4E8F4");
      ink=B(dark?"#FFF6F4":"#302333");soft=B(dark?"#E8D6E4":"#604559");
      mark=B(dark?"#FFDBAC":"#753853");reverse=B(dark?"#372039":"#FFF5F5");
      tint=B(dark?"#28F8C7DE":"#19A04268");edge=B(dark?"#A8DFB5D3":"#9A88596A");
      break;
     case ThemeLayouts.SolarPath:
      paper=B(dark?"#E8172F43":"#EDF1EDDD");
      ink=B(dark?"#F7F9FA":"#102635");soft=B(dark?"#D1DCE3":"#415360");
      mark=B(dark?"#FFDF8D":"#754109");reverse=B(dark?"#142638":"#FFFEF3");
      tint=B(dark?"#21FFCF67":"#18B3640F");edge=B(dark?"#A4B7CADA":"#92485561");
      glow=B(dark?"#FFDA73":"#A3510C");break;
     case ThemeLayouts.Poster:
      paper=B(dark?"#F111212B":"#F9FFF0C4");
      ink=dark?Butter:B("#152735");soft=B(dark?"#E2D9C2":"#495050");
      mark=B(dark?"#FFD078":"#76511B");glow=mark;
      tint=B(dark?"#28FFDD8A":"#25BD7F24");edge=B(dark?"#97E6CE9F":"#98645039");
      break;
     case ThemeLayouts.Mihrab:
      paper=dark?crescentNight:crescentDay;
      ink=B(dark?"#F8F5EC":"#162748");soft=B(dark?"#CFD7F1":"#465472");
      mark=B(dark?"#FFDB96":"#80511B");glow=B(dark?"#FFE2AC":"#995820");
      reverse=B(dark?"#102138":"#FFFEF3");tint=B(dark?"#34F5CA79":"#22AC823B");
      edge=B(dark?"#8CA6B5E4":"#8E637597");break;
     case ThemeLayouts.Atlas:
      paper=dark?atlasNight:atlasDay;
      ink=B(dark?"#F2FFE2":"#193A31");soft=B(dark?"#BDD4C7":"#425C50");
      mark=B(dark?"#BEF69C":"#204E40");reverse=B(dark?"#113126":"#ECFFF1");
      glow=B(dark?"#FEA078":"#B8401D");tint=B(dark?"#32A2E898":"#2261B790");
      edge=B(dark?"#90A1D8B7":"#99609377");break;
     case ThemeLayouts.Amber:
     case ThemeLayouts.Sunset:
      reverse=B(dark?"#3B2111":"#FFF6DB");tint=B(dark?"#27FFCE82":"#1CA85613");
      if(Amber){
       paper=dark?amberNight:amberDay;
       ink=B(dark?"#FFF8ED":"#341C11");mark=B(dark?"#FFCA71":"#8E3B0E");glow=B(dark?"#FFAC49":"#C3570C");
       soft=B(dark?"#E5CDB8":"#694634");edge=B(dark?"#99E4B869":"#98AB712A");
      }else{
       paper=dark?sunsetNight:sunsetDay;
       ink=B(dark?"#FFF7E9":"#3C2130");mark=B(dark?"#FFD096":"#94391F");glow=B(dark?"#FFA464":"#C34314");
       soft=B(dark?"#F4D6C7":"#633638");edge=B(dark?"#AEFFD398":"#AD9F4628");
      }
      break;
     case 6:
      ink=B(dark?"#F8F9FF":"#161936");soft=B(dark?"#CAD0E5":"#464B66");
      mark=B(dark?"#F7CE90":"#F9CD83");reverse=B("#1B2032");
      tint=B(dark?"#36FFB386":"#29B94B27");edge=B(dark?"#43BEC3F9":"#EBFFFFFF");
      paper=dark?ringNight:ringDay;break;
     default:
      ink=B(dark?"#F8FBFF":"#0C2436");soft=B(dark?"#D5E7F5":"#334F67");
      mark=dark?Butter:Strong[4];reverse=dark?B("#0B2843"):White;
      edge=B(dark?"#88C0E9FA":"#78576A95");tint=B(dark?"#24FFF0C4":"#18433D91");paper=dark?darkGlass:lightGlass;break;
    }
    if(color!=0)ink=face.fg;
   }
   void text(string s,double x,double y,double size,Brush color,Typeface font=null,int align=0,double width=999,bool highlight=false){
    if(halo&&owner.part!=0&&!highlight){
     if(font==Plain)font=Bold;
     if(color==soft)color=ink;
    }
    var t=new FormattedText(s,culture,FlowDirection.LeftToRight,font??Plain,size,color,1);
    double k=Math.Min(1,width/Math.Max(1,t.Width));
    begin(x,y);c.PushTransform(new ScaleTransform(k,k));
    var origin=new Point(align==0?-t.Width/2:align==1?-t.Width:0,-t.Height/2-size*.038);
    if(halo&&owner.part!=0){
     // A small outline keeps text legible over busy photos. Skip text on solid highlights.
     if(!highlight){
      var contour=t.BuildGeometry(origin);
      c.DrawGeometry(null,P(B(dark?"#AE0B2030":"#C2FAFDFF"),Math.Min(2.4,size*.15)),contour);
     }
    }else if(halo){
     var path=t.BuildGeometry(origin);
     c.DrawGeometry(null,P(B(dark?"#210F1716":"#30F8FBFF"),7.5),path);
     c.DrawGeometry(null,P(B(dark?"#450B283D":"#58F8FBFF"),4),path);
     c.DrawGeometry(null,P(B(dark?"#7C102038":"#84F8FBFF"),1.6),path);
    }
    c.DrawText(t,origin);end();end();
   }
   void Shine(double x,double y,double rx,double ry,string hex){
    var col=((SolidColorBrush)B(hex)).Color;
    c.DrawEllipse(new RadialGradientBrush(col,Color.FromArgb(0,col.R,col.G,col.B)),null,new Point(x,y),rx,ry);
   }
   internal void Draw(int part,double h){
    int mode=part==0?(opt.Analog?2:opt.Twelve?1:0)+(opt.Seconds?3:0):
     part==1?6+opt.Format:part==2?9+opt.SunMode:12+opt.PrayerMode;
    // Composite the frost, paper, artwork, rim and dial as one layer. Keep text,
    // hands, highlights and the clock animation outside this opacity scope.
    if(!halo&&(style!=3||part==0&&opt.Analog)){
     BeginBackground();
     Background(mode,h);
     if(part==0&&opt.Analog)DialSurface(h/2);
     EndBackground();
    }
    switch(part){
     case 0:Clock(h);break;
     case 1:Calendar(h);break;
     case 2:Sun(h);break;
     case 3:Prayer(h);break;
    }
   }
   void BeginBackground(){if(backgroundAlpha<1)c.PushOpacity(backgroundAlpha);}
   void EndBackground(){if(backgroundAlpha<1)c.Pop();}
   void Background(int id,double h){
    double radius=ThemeLayouts.PanelRadius(style);
    double inset=LandscapePanel||Poster||Orbit||Camellia||HoneyMeadow||PanoramaPanel||AuroraIce?.5:style==1?.45:style==2?.4:style==5?.55:style==6?.4:.3;
    Geometry shape=new RectangleGeometry(new Rect(inset,inset,224-inset*2,h-inset*2),radius,radius);
    if(style==1&&id<6&&opt.Analog)shape=new EllipseGeometry(new Point(112,h/2),h/2-.6,h/2-.6);
    if(ThemeLayouts.SharedTone(style)&&owner.frost!=null)c.DrawGeometry(owner.frost,null,shape);
    if(style==5)c.PushClip(shape);
    var border=PanoramaPanel?P(PanoramaEdge,.82):HoneyMeadow?P(MeadowEdge,.82):Camellia?P(CamelliaEdge,.82):Orbit?P(B(dark?"#42E8EDF2":"#3D7E7C6A"),.82):
     Poster?P(B(dark?"#44FFF0C4":"#44292C34"),.82):
     Crescent?P(SkyEdge,.85):Atlas?P(ContourInk,.82):style==6?P(edge,.75):null;
    c.DrawGeometry(paper,border,shape);
    if(Poster){
     if(id==8||id==14){
      double y=35+(h-190)*(id==8?.17:.105);
      line(16,y,208,y,edge,.85);
     }else if(id==9)line(112,12,112,h-12,edge,1);
    }else if(style==1){
     c.DrawGeometry(Fade(dark?"#14F8FBFF":"#31FFFFFF",dark?"#090D2332":"#0DF8FBFF",70),null,shape);
     c.DrawGeometry(null,P(Fade("#DBFFFFFF","#4AFFFFFF",68),.85),shape);
     c.PushClip(shape);c.DrawEllipse(Fade("#28FFFFFF","#00FFFFFF",92),null,new Point(44,-24),196,55);end();
    }else if(style==4||LandscapePanel||Camellia||HoneyMeadow||PanoramaPanel||AuroraIce){
     int key=style*32+(dark?16:0)+id;
     if(owner.landscape==null||owner.landscapeMode!=key||owner.landscapeHeight!=h){
      var group=new DrawingGroup();
      using(var context=group.Open()){
       c=context;
       if(AuroraIce)Aurora(h,id<6);
       else if(PanoramaPanel)PanoramaArt(id,h);
       else if(HoneyMeadow)MeadowArt(id,h);
       else if(Camellia)CamelliaArt(id,h);
       else if(Crescent)CrescentArt(id,h);
       else if(Atlas)AtlasArt(id,h);
       else if(Amber||Sunset)SunsetArt(id,h);
       else Landscape(id,h);
      }
      c=owner.dc;group.Freeze();owner.landscape=group;owner.landscapeMode=key;owner.landscapeHeight=h;
     }
     c.PushClip(shape);c.DrawDrawing(owner.landscape);end();
     if(AuroraIce)c.DrawGeometry(null,P(iceSkyEdge,1.15),shape);
     if(Amber||Sunset)c.DrawGeometry(null,P(B(dark?"#50FFDEAA":"#73FFFAE3"),.9),shape);
    }else if(style==5){
     Shine(39,0,131,32,dark?"#427AB8D5":"#BBFFFFFF");
     Shine(192,h,92,32,dark?"#456AB0DA":"#8CF9FEFF");
     c.DrawRoundedRectangle(null,P(B(dark?"#28000B15":"#203A5871"),1),new Rect(2,2,220,h-4),radius-1.3,radius-1.3);
     end();c.DrawGeometry(null,P(glassRim,1.12),shape);
    }
   }
   void Ridge(double h,double height,Brush fill,double freq,double phase){
    var g=new StreamGeometry();
    using(var a=g.Open()){
     a.BeginFigure(new Point(-1,h+1),true,true);
     for(int i=-1;i<227;i++){
      double x=i/224.0;
      a.LineTo(new Point(i,h-height*(.56+.31*Math.Sin(x*freq+phase)+.1*Math.Sin(21*x+phase)+.046*Math.Cos(32*x))),false,false);
     }
     a.LineTo(new Point(226,h+1),false,false);
    }
    c.DrawGeometry(fill,null,g);
   }
   Brush PanoramaEdge{get{return B(dark?"#56CEDBFF":"#5A849EC0");}}
   void Aurora(double h,bool big){
    double depth=big?40:Math.Min(23,h*.23);
    Shine(185,h,126,depth*1.6,dark?"#6A4D7BFE":"#56728DFC");
    Shine(22,0,125,depth,dark?"#4448D9CC":"#5A66DEDF");
    for(int j=0;j<3;j++){
     var g=new StreamGeometry();double dy=h+j*depth*.108;
     using(var t=g.Open()){
      t.BeginFigure(new Point(-6,dy-depth*.74),true,true);
      t.BezierTo(new Point(74,dy+depth*.33),new Point(165,dy-depth*1.32),new Point(231,dy-depth*.54+j*depth*.36),true,false);
      t.LineTo(new Point(230,h+10),true,false);t.LineTo(new Point(-6,h+10),true,false);
     }
     c.DrawGeometry(Fade(j==0?"#5401B9B8":"#5923EECC","#12369BE6",92),null,g);
    }
    if(big){
     for(int j=0;j<15;j++)dot(18+(j*61)%187,9+(j*j*17)%19,j%4==0?1.1:.6,edge);
     line(181,11,181,21,mark);line(177,16,185,16,mark);
    }
   }
   void PanoramaArt(int id,double h){
    bool clock=id<6,dial=clock&&id%3==2;
    if(Surf){Sea(h,clock?(dial?10:29):id==11?12:9,clock&&!dial);return;}
    if(clock&&!dial){
     Shine(86,h-23,156,56,dark?"#AFDD8E89":"#D7FFD1A2");
     dot(57,h-29,13,B(dark?"#FFFFC59D":"#FFFFF6DD"));
    }
    Peaks(h,clock?(dial?20:41):id==14||id==8?13:10,clock);
   }
   void Poly(Brush fill,params double[] coords){
    var g=new StreamGeometry();
    using(var a=g.Open()){
     a.BeginFigure(new Point(coords[0],coords[1]),true,true);
     for(int i=2;i<coords.Length;i+=2)a.LineTo(new Point(coords[i],coords[i+1]),true,false);
    }
    c.DrawGeometry(fill,null,g);
   }
   void Peaks(double h,double height,bool strong){
    begin(0,h);c.PushTransform(new ScaleTransform(1,height/60));
    Brush back=B(dark?"#7288AD":"#96B5D9"),front=B(dark?"#15263E":"#5273A3"),side=B(dark?"#394F78":"#7295C3");
    if(!strong)c.PushOpacity(.57);
    Poly(back,-1,2,-1,-30,18,-22,35,-27,46,-22,63,-29,75,-35,84,-36,101,-52,111,-54,120,-44,132,-42,147,-53,155,-53,163,-43,171,-40,187,-25,192,-28,208,-22,226,-32,226,2);
    Poly(side,14,2,63,-29,75,-35,84,-36,101,-52,106,-42,98,-31,104,-33,122,-16,155,-53,163,-43,171,-40,187,-25,204,2);
    Poly(B(dark?"#D5E4F6":"#FFFDF5"),65,-29,85,-38,101,-52,111,-54,120,-44,132,-42,147,-53,155,-53,164,-43,171,-40,187,-25,163,-36,154,-45,157,-38,148,-41,136,-32,140,-42,130,-36,115,-41,111,-49,110,-39,99,-44,95,-34,89,-35,80,-26,83,-33);
    Poly(front,-2,-37,17,-28,28,-27,58,-16,82,-18,110,-10,123,-12,146,-8,172,-17,185,-16,209,-23,225,-39,225,2,-2,2);
    if(!strong)end();
    end();end();
   }
   void Sea(double h,double depth,bool full){
    double water=h-depth;
    if(!full){
     for(int j=0;j<2;j++){
      var path=new StreamGeometry();
      using(var p=path.Open()){
       p.BeginFigure(new Point(-1,h+1),true,true);
       for(int i=0;i<80;i++){
        double x=i*3;
        double y=water+depth*(.18+j*.40+.19*Math.Sin(x*.07+j*2.7)+.095*Math.Cos(x*.145+j));
        p.LineTo(new Point(x,y),true,false);
       }
       p.LineTo(new Point(230,h+1),true,false);
      }
      c.DrawGeometry(j==0?B(dark?"#995584B0":"#AAACC7E4"):B(dark?"#DD1C3856":"#CA7DA4CA"),null,path);
     }
     return;
    }
    Shine(112,water,176,depth*2.15,dark?"#C9CF7793":"#EFFF9A72");
    dot(112,water+2,depth*.84,B(dark?"#FFFFD6AA":"#FFFFF5CC"));
    c.DrawRectangle(Fade(dark?"#FF426389":"#FF9FBDDF",dark?"#FF152C4F":"#FF6289C0",90),null,new Rect(-1,water,226,depth+1));
    for(int j=0;j<11;j++){
     double a=(j+.4)/11,y=water+depth*a,x=112+Math.Sin(5*j)*a*7,w=depth*(.7-.58*a)*(.87+.22*Math.Cos(j*4));
     line(x-w,y,x+w,y,B(dark?"#D9FFC48C":"#FFFEF3CC"),1.4);
     double l=45+Math.Sin(6.7*j+5)*27,r=177+Math.Cos(j*5.2)*26;
     line(l,y,l+5+3*Math.Sin(j),y,PanoramaEdge,.8);
     line(r,y,r+6+4*Math.Cos(j*2.2),y,PanoramaEdge,.8);
    }
   }
   Brush MeadowEdge{get{return B(dark?"#55D3F9C3":"#55466A49");}}
   static readonly Geometry flowerDisk=BuildDisk();
   static Geometry BuildDisk(){
    var shape=new StreamGeometry();
    using(var g=shape.Open()){
     for(int i=0;i<180;i++){
      double a=2*Math.PI*i/180,r=.956+.044*Math.Cos(a*12);
      var p=new Point(r*Math.Cos(a),r*Math.Sin(a));
      if(i==0)g.BeginFigure(p,true,true);else g.LineTo(p,true,false);
     }
    }
    shape.Freeze();return shape;
   }
   void Bloom(double x,double y,double radius,Brush fill){
    begin(x,y);c.PushTransform(new ScaleTransform(radius,radius));
    c.DrawGeometry(fill,null,flowerDisk);end();end();
   }
   void Meadow(double h,double height,Brush fill,double phase){
    var shape=new StreamGeometry();
    using(var g=shape.Open()){
     g.BeginFigure(new Point(-1,h+1),true,true);
     for(int i=0;i<80;i++){
      double x=i*3;
      g.LineTo(new Point(x,h-height*(.58+.46*Math.Cos(x/39+phase)+.1*Math.Sin(x/18))),true,false);
     }
     g.LineTo(new Point(226,h+1),true,false);
    }
    c.DrawGeometry(fill,null,shape);
   }
   void MeadowArt(int id,double h){
    if(id<6){
     if(id%3!=2)Bloom(112,h*.44,Math.Min(h*.385,68),B(dark?"#324D8448":"#C6FFDB75"));
     Meadow(h,29,B(dark?"#8B679553":"#A2B0D584"),-.45);
     Meadow(h,18,B(dark?"#A67BBF83":"#BD6AAA73"),.62);
     Meadow(h,13,B(dark?"#FF173B2E":"#F4468059"),-.33);
     for(int j=0;j<6;j++){
      double x=j<3?10+j*10:189+(j-3)*11;
      double y=h-(19+Math.Cos(j*2.7)*7);
      line(x,h,x+1,y,B(dark?"#F5FBE9":"#14392E"),.75);dot(x+1,y,2.4,Honey);
     }
    }else{
     Meadow(h,12,tint,-.56);Meadow(h,8,MeadowEdge,1.16);
     if(id==8)RaySun(21,22,8,mark);
     if(id==11)Shine(109,18,134,85,dark?"#4BDAA945":"#91FFDC6C");
    }
   }
   Brush CamelliaEdge{get{return B(dark?"#51FAE4E7":"#55A07585");}}
   void CamelliaArt(int id,double h){
    if(id<6){
     if(id%3==2){Flower(1,0,58,true);Flower(221,h,58,true);}
     else Flower(199,h*.5,64,false);
    }else if(id==6)Flower(222,h,44,true);
    else if(id==7||id==8)Flower(212,-6,39,true);
    else if(id==14)Flower(111,h+3,67,true);
    else if(id==10||id==11)Flower(222,-8,32,true);
    else Flower(112,-12,25,true);
   }
   void Flower(double x,double y,double radius,bool fine){
    begin(x,y);
    Brush fill=fine?tint:B(dark?"#60F5BBDD":"#60C06A89"),stroke=fine?CamelliaEdge:mark;
    var pen=P(stroke,fine?.56:.78);
    var petal=new StreamGeometry();
    using(var g=petal.Open()){
     g.BeginFigure(new Point(0,-radius*.095),true,true);
     g.BezierTo(new Point(-radius*.29,-radius*.4),new Point(-radius*.13,-radius*.91),new Point(0,-radius),true,false);
     g.BezierTo(new Point(radius*.14,-radius*.88),new Point(radius*.3,-radius*.42),new Point(0,-radius*.095),true,false);
    }
    petal.Freeze();
    for(int j=0;j<12;j++){
     c.PushTransform(new RotateTransform(j*30+10));
     c.DrawGeometry(j%2==0?fill:tint,pen,petal);
     end();
    }
    dot(0,0,radius*.14,stroke);end();
   }
   void RaySun(double x,double y,double r,Brush b){
    dot(x,y,r*.54,b);
    for(int j=0;j<12;j++){
     double a=j*Math.PI/6,dx=r*Math.Sin(a),dy=r*Math.Cos(a);
     line(x+dx*.74,y+dy*.74,x+dx,y+dy,b,r*.095);
    }
   }
   Brush SkyEdge{get{return B(dark?"#498AABEE":"#405070AC");}}
   void Star(double x,double y,double r,Brush color){
    line(x-r*.64,y,x+r*.64,y,color,.85);
    line(x,y-r,x,y+r,color,1.05);
    dot(x,y,r*.33,color);
   }
   void CrescentArt(int id,double h){
    if(id<6){
     bool dial=id%3==2;
     Shine(181,42,110,101,dark?"#6A4D67B5":"#77FAFEFF");
     for(int i=0;i<32;i++){
      double x=(i*83+21)%216+4,y=(i*73+11)%(int)(h-14)+7;
      if(!dial&&x>15&&x<154&&y>h*.17&&y<h*.83)continue;
      if(i%5==1)Star(x,y,2.4,edge);else dot(x,y,.8,edge);
     }
     if(!dial){
      double y=h*.42;
      var moon=new CombinedGeometry(GeometryCombineMode.Exclude,
       new EllipseGeometry(new Point(183,y),23,23),new EllipseGeometry(new Point(192,y-8),22,22));
      c.DrawGeometry(Fade(dark?"#FFF6CF":"#CE8830",dark?"#E8AC59":"#804C16",63),null,moon);
      Star(192,y-4,5.5,mark);Star(206,y-27,3,mark);
     }
    }else{
     Shine(213,h,91,79,dark?"#424F75C3":"#7DFFFFFF");
     if(id==11){Star(31,21,3,edge);Star(193,21,3,edge);}
     if(id==8||id==14){
      double y=35+(h-190)*(id==8?.17:.105);
      line(16,y,208,y,SkyEdge,.8);
     }
    }
   }
   Brush ContourInk{get{return B(dark?"#35C6DBBB":"#30427057");}}
   // Construct each fixed set of contour paths once, on first use of Atlas.
   static class Contours {
    internal static readonly Geometry[] Low=Build(58,13),High=Build(52,12),Arc=Build(44,10),Left=Build(37,8),Right=Build(33,7);
    static Geometry[] Build(double radius,int count){
     var paths=new Geometry[count];
     for(int j=0;j<count;j++){
      var path=new StreamGeometry();double z=radius-4.1*j;
      using(var t=path.Open()){
       for(int k=0;k<110;k++){
        double a=k*Math.PI/55,t1=a+.05*j,rr=z*(1+.17*Math.Sin(3*t1)+.09*Math.Cos(4*a)+.06*Math.Cos(7*a+j*.08));
        var pt=new Point(rr*Math.Cos(a)*1.25-j*.74,rr*Math.Sin(a));
        if(k==0)t.BeginFigure(pt,false,true);else t.LineTo(pt,true,true);
       }
      }
      path.Freeze();paths[j]=path;
     }
     return paths;
    }
   }
   void Map(double x,double y,Geometry[] paths,Brush color){
    begin(x,y);
    var heavy=P(color,1.15);var fine=P(color,.57);
    for(int j=0;j<paths.Length;j++)c.DrawGeometry(null,j%5==1?heavy:fine,paths[j]);
    end();
   }
   void AtlasArt(int id,double h){
    if(id<6){Map(4,h+2,Contours.Low,edge);Map(220,-10,Contours.High,edge);}
    else if(id==11)Map(203,-3,Contours.Arc,ContourInk);
    else{Map(8,h+11,Contours.Left,ContourInk);Map(216,-14,Contours.Right,ContourInk);}
   }
   void SunsetArt(int id,double h){
    bool clock=id<6&&id%3!=2;
    if(Amber){
     double x=clock?189:216,y=clock?h*.165:0;
     Shine(x,y,clock?144:118,clock?129:83,dark?(clock?"#CDED7316":"#62DE6C18"):(clock?"#DBFF9637":"#6EFF962E"));
     if(clock){
      for(int j=0;j<48;j++){
       double a=j*Math.PI/24,u=Math.Cos(a),v=Math.Sin(a);
       double r=(v>0&&u<0)?(j%3==0?24:21):(j%3==0?36:28);
       line(x+u*15,y+v*15,x+u*r,y+v*r,B(dark?"#8CFFDA88":"#AAFFF1A3"),j%3==0?1.35:.85);
      }
      dot(x,y,11.5,B("#FFF2BE"));
     }
    }else{
     double u=clock?Math.Min(45,h*.31):id==8||id==14?13:id==7||id==13?10:8;
     if(clock){
      Shine(167,h-u*.62,146,u*2.15,dark?"#EBF3763E":"#F9FA9558");
      dot(165,h-u*.68,u*.49,B("#FFDA90"));
     }
     Ridge(h,u,dark?B("#D89F5350"):B("#CDD77954"),7,.3);
     Ridge(h,u*.77,dark?B("#FF623440"):B("#DEAF5443"),8.2,2);
     Ridge(h,u*.48,dark?B("#FF311F30"):B("#DB693542"),9.6,4);
    }
   }
   // Three ridges share the same ink palette and an irregular brush edge.
   void Hills(double y,double height,double depth,int layer,Brush pigment){
    var g=new StreamGeometry();
    using(var a=g.Open()){
     a.BeginFigure(new Point(-3,y+depth),true,true);
     for(int x=-3;x<=227;x++){
      double u=x/224.0;
      double lineY=0;
      if(layer==1)lineY=.11+.25*Math.Pow(Math.Cos(6.6*u-.4),2)+.18*Math.Cos(u*12)+.18*Math.Abs(Math.Cos(18*u));
      else lineY=.08+.27*Math.Pow(Math.Cos(4.0*u-.5),4)+.065*Math.Sin(12*u+4);
      if(layer==0)lineY=.7*Math.Exp(-Math.Pow((u-.666)*6.7,2))+.15*Math.Cos(u*16.5+1)+.27+.2*Math.Exp(-Math.Pow((u-.22)*11,2));
      double rough=(.024*Math.Sin(.62*x+layer)+.018*Math.Cos(x*2.83)+.025*Math.Cos(.31*x));
      a.LineTo(new Point(x,y-height*(lineY+rough)),false,false);
     }
     a.LineTo(new Point(227,y+depth),false,false);
    }
    c.DrawGeometry(pigment,null,g);
   }
   void Landscape(int id,double h){
    bool big=id<6,arc=id==11,monthView=id==8,week=id==7;
    double height=big?(id%3==2?h*.25:h*.36):arc?17:Math.Min(15,h*.17);
    if(big&&id%3!=2){
     double r=14;
     dot(37,h*.736,r,seal);
    }
    if(monthView||week)height=9;
    bool boldInk=big&&!((id%3)==2);
    Hills(h,height,1,0,B(dark?"#21FFE6BE":boldInk?"#3D454D47":"#19232E29"));
    Hills(h,height,1,1,B(dark?"#21FFE6BE":boldInk?"#6547514B":"#1E354139"));
    Hills(h,height,1,2,B(dark?"#1DFFE6BE":boldInk?"#B32A3532":"#24303935"));
    if(boldInk){
     var deep=B(dark?"#A3525149":"#EA2B3532");
     for(int j=0;j<52;j++){
      double x=j*4.5;
      double valley=Math.Pow(Math.Abs((x-115)/115),2.3);
      double top=h-(2+valley*15)*(1+.18*Math.Sin(j*.86));
      double ht=3+valley*9*(1+.6*Math.Cos(j*5));
      for(int z=0;z<6;z++){
       double w=(.31+.075*z)*Math.Sqrt(ht);
       double y=top+ht*(.17*z-.55);
       line(x,y-w*.9,x-w,y+w*.35,deep,.9);line(x,y-w*.9,x+w,y+w*.35,deep,.9);
      }
      line(x,top-ht*.55,x,h,deep,1.3);
     }
    }
   }
  }
 }
}
