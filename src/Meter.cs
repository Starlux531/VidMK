using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace VidMK {
    // Both cards keep their own one-minute history, including while another skin is selected.
    internal sealed partial class Meter : FrameworkElement {
        readonly bool video;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly List<Point> history=new List<Point>();
        double Now {
            get {
#if PROBE
                if(frameTime.HasValue) return frameTime.Value;
#endif
                return clock.Elapsed.TotalSeconds;
            }
        }
        double? sample;
        PressureCue pressure;
        double heat;
        double previous,transitionStart;
        const double TransitionSeconds=Panel.SampleMilliseconds*.8/1000;
        bool motion;
        Skin skin;
        Typeface face;
        public bool Compact {get; set;}
        public double PressSize {get;set;}
        static readonly SolidColorBrush pale=Skin.Paint("FFF3C9"),brown=Skin.Paint("504637"),innerRim=Skin.Paint("82715C"),
            rim=Skin.Paint("24F4CDFF"),starDots=Skin.Paint("80DF93FF"),milk=Skin.Paint("FFF1F9"),
            stripe=Skin.Paint("EE6BB3"),blush=Skin.Paint("F784B7"),pink=Skin.Paint("FCB4DA"),
            water=Skin.Paint("991AA4AB"),ice=Skin.Paint("D1FFFFFF"),dialGlass=Skin.Paint("FAD5E7"),
            layer=Skin.Paint("A698FF"),blank=Skin.Paint("BAFFFFFF"),side=Skin.Paint("184033AF");
        static readonly Brush planet=PlanetBrush();
        static readonly Brush glass=Skin.Linear("4A7FC9C9","E9FFFF",20,128.0/172);
        static readonly Color waveTop=Skin.Paint("88F2ED").Color,waveBottom=Skin.Paint("2BA5A6").Color;
        static readonly Brush shadowLip=Skin.Linear("320A5353","000A5353",90);
        static readonly Brush deepWater=Skin.Paint("073339");
        static readonly Pen tidalGrid=WaveGrid();
        static Pen WaveGrid() {
            var pen=new Pen(Skin.Paint("18FFFFFF"),1){DashStyle=new DashStyle(new double[]{3,4},0)};
            pen.Freeze();return pen;
        }
        static Brush PlanetBrush() {
            var g=new RadialGradientBrush(Skin.Paint("633286").Color,Skin.Paint("21102E").Color){
                Center=new Point(.3,0),GradientOrigin=new Point(.3,0),RadiusX=1,RadiusY=1};
            g.Freeze();return g;
        }
        public Meter(bool isVideo) { video=isVideo; ClipToBounds=true; }
        static readonly DependencyProperty PhaseProperty=DependencyProperty.Register("Phase",typeof(double),typeof(Meter),
            new FrameworkPropertyMetadata(1.0,FrameworkPropertyMetadataOptions.AffectsRender));
        internal double Phase { get { return (double)GetValue(PhaseProperty); } }
        // The ambient clock runs independently of the monitoring timer. Sampling never restarts it.
        public bool Motion {
            get { return motion; }
            set {
                if(motion==value) return;
                motion=value;
                if(value) {
                    var cycle=new DoubleAnimation(0,1,TimeSpan.FromSeconds(3.6)) { RepeatBehavior=RepeatBehavior.Forever };
                    Timeline.SetDesiredFrameRate(cycle,60);
                    BeginAnimation(PhaseProperty,cycle);
                } else {
                    previous=sample.GetValueOrDefault();
                    pressure.Settle();
                    BeginAnimation(PhaseProperty,null);
                    InvalidateVisual();
                }
            }
        }
        public void Use(Skin value) {
            skin=value;
            face=new Typeface(new FontFamily(value.Font),FontStyles.Normal,
                value.Id==Look.Orbit?FontWeights.Light:value.Id==Look.Press?FontWeights.Black:FontWeights.Bold,FontStretches.Normal);
            label=null;reserved=null;
            tidePath=null;
            previous=sample.GetValueOrDefault();
            transitionStart=Now;
            InvalidateVisual();
        }
        public void Sample(double? pct) {
            double now=Now;
            previous=Value;
            transitionStart=now;
            pressure.Update(pct,now,motion);
            sample=pct.HasValue ? (double?)Math.Min(1,Math.Max(0,pct.Value/100)) : null;
            if(!motion || !sample.HasValue) previous=sample.GetValueOrDefault();
            history.RemoveAll(p=>p.X<now-64);
            if(sample.HasValue) history.Add(new Point(now,sample.Value));
            else history.Clear();
            tidePath=null;
            if(!motion || !sample.HasValue) InvalidateVisual();
        }
        internal double Reading {get{return Value;}}
        double Value {
            get {
                double target=sample.GetValueOrDefault();
                if(!motion) return target;
                double remaining=Math.Max(0,1-(Now-transitionStart)/TransitionSeconds);
                return target+(previous-target)*remaining*remaining;
            }
        }
        static void Line(DrawingContext dc,Brush color,double width,double x,double y,double x2,double y2) {
            dc.DrawLine(new Pen(color,width),new Point(x,y),new Point(x2,y2));
        }
        static void Shape(DrawingContext dc,Brush fill,Pen pen,params Point[] points) {
            var geometry=new StreamGeometry();
            using(var g=geometry.Open()) {
                g.BeginFigure(points[0],fill!=null,fill!=null);
                for(int i=1;i<points.Length;i++) g.LineTo(points[i],true,false);
            }
            geometry.Freeze(); dc.DrawGeometry(fill,pen,geometry);
        }
        FormattedText label,reserved;
        double labelSize,labelWidth,labelDpi,labelPercent;
        FormattedText Text(string content,Typeface type,double size,Brush ink) {
            return new FormattedText(content,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,type,size,ink,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        }
        FormattedText Percent(double size,double maxWidth) {
            double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
            double percent=sample.HasValue ? Math.Round(sample.Value*100) : -1;
            if(label==null || labelPercent!=percent || labelSize!=size || labelWidth!=maxWidth || labelDpi!=dpi) {
                labelPercent=percent; labelSize=size; labelWidth=maxWidth; labelDpi=dpi;
                bool news=skin.Id==Look.Press;
                var fill=skin.Id==Look.Aqua ? deepWater : skin.Id==Look.Orbit || news ? skin.Ink:Readout(skin.Accent);
                label=Text(percent>=0?percent.ToString("F0")+(news?"":"%"):"—",face,size,fill);
                if(label.Width>maxWidth)label.SetFontSize(size*maxWidth/label.Width);
                if(skin.Id==Look.Orbit) reserved=Text(video?"VRAM":"RAM",new Typeface("Segoe UI"),12,skin.Sub);
                if(news) reserved=Text(percent>=0?"%":"",face,size*.45,fill);
            }
            return label;
        }
        static void Center(DrawingContext dc,FormattedText t,double x,double y) {
            dc.DrawText(t,new Point(x-t.Width/2,y-t.Height/2));
        }
#if PROBE
        internal Action FrameDrawn;
        internal void SeedTrace(double[] points) {
            history.Clear();
            double now=Now;
            for(int i=0;i<points.Length;i++)history.Add(new Point(now-60+60.0*i/(points.Length-1),1-points[i]/60.0));
            tidePath=null;InvalidateVisual();
        }
#endif
        protected override void OnRender(DrawingContext dc) {
            double w=ActualWidth,h=ActualHeight;
            if(skin==null || w<15 || h<10) return;
#if PROBE
            if(FrameDrawn!=null) FrameDrawn();
#endif
            double v=Value,t=Phase;
            double level=pressure.At(Now);
            if(heat!=level) {heat=level;ShadeReadout();}
            switch(skin.Id) {
                case Look.Tide: Tide(dc,w,h,t); break;
                case Look.Forge: Dial(dc,w,h,v,t);break;
                case Look.Phosphor: Terminal(dc,w,h,v,t);break;
                case Look.Rouge: Crest(dc,w,h,t);break;
                case Look.Orbit: Orbit(dc,w,h,v,t);break;
                case Look.Aqua: Water(dc,w,h,v,t);break;
                case Look.Press: Headline(dc,w,h,t);break;
                case Look.Plan: Layers(dc,w,h,v,t);break;
                case Look.Candy: Pet(dc,w,h,v,t);break;
                case Look.Pine: Landscape(dc,w,h,t);break;
            }
        }
        DrawingGroup tidePath;
        StreamGeometry tideLine;
        double pathWidth,pathHeight;
        Point lastPoint;
        void Tide(DrawingContext dc,double w,double h,double t) {
            for(int i=0;i<3;i++) {
                double y=(17+i*19)*h/60;
                dc.DrawLine(tidalGrid,new Point(0,y),new Point(w,y));
            }
            if(history.Count<1 || !sample.HasValue) return;
            double end=history[history.Count-1].X;
            if(tidePath==null || pathWidth!=w || pathHeight!=h) BuildTidePath(w,h,end);
            double shift=motion ? Math.Max(-Panel.SampleMilliseconds/1000.0,end-Now)*w/60 : 0;
            dc.PushTransform(new TranslateTransform(shift,0));
            dc.DrawDrawing(tidePath);
            if(motion) dc.DrawEllipse(Skin.Alpha(skin.Accent,.3*Math.Pow(Math.Sin(Math.PI*t),2)),null,lastPoint,5+7*t,5+7*t);
            if(motion||history.Count==1)dc.DrawEllipse(skin.Accent,null,lastPoint,3.3,3.3);
            if(heat>0) HighTide(dc,w,h,t);
            dc.Pop();
        }
        void BuildTidePath(double right,double h,double end) {
            pathWidth=right; pathHeight=h;
            var color=skin.Accent;
            var trace=new StreamGeometry();
            var area=new StreamGeometry();
            Point last=new Point();
            using(var g=trace.Open()) using(var a=area.Open()) {
                for(int i=0;i<history.Count;i++) {
                    var p=history[i];
                    double x=Math.Min(right,right-(end-p.X)*right/60);
                    var pt=new Point(x,h*(1-p.Y));
                    if(i==0 || p.X-history[i-1].X>5) {
                        if(i>0) a.LineTo(new Point(last.X,h),false,false);
                        g.BeginFigure(pt,false,false);
                        a.BeginFigure(new Point(x,h),true,true);
                    } else g.LineTo(pt,true,false);
                    a.LineTo(pt,false,false); last=pt;
                }
                a.LineTo(new Point(last.X,h),false,false);
            }
            lastPoint=last;
            tidePath=new DrawingGroup();
            using(var dc=tidePath.Open()) {
                dc.DrawGeometry(new LinearGradientBrush(Skin.Alpha(color,.46).Color,Skin.Alpha(color,0).Color,90),null,area);
                dc.DrawGeometry(null,new Pen(color,2.4){LineJoin=PenLineJoin.Round},trace);
            }
            tidePath.Freeze();
            tideLine=trace;
        }
        void Terminal(DrawingContext dc,double w,double h,double v,double t) {
            double gap=Math.Min(w/96,Compact?1:w>600?3:2);
            double pitch=(w+gap)/48;
            int on=(int)Math.Round(v*48);
            Brush amber=heat>0?Tint(skin.Accent,gold,heat):skin.Accent;
            Brush red=heat>0?Tint(skin.Accent,ember,heat):skin.Accent;
            for(int i=0;i<48;i++) {
                Brush cell=i>=on?skin.Well:i>=42?red:i>=33?amber:skin.Accent;
                dc.DrawRectangle(cell,null,new Rect(i*pitch,0,pitch-gap,h));
            }
            if(heat>0) Scan(dc,on*pitch-gap,h,t);
            if(motion) dc.DrawRectangle(Skin.Alpha(skin.Ink,.5*Math.Sin(t*Math.PI)),null,new Rect(t*w,0,3,h));
        }
        static Point Polar(double cx,double cy,double r,double degrees) {
            double a=degrees*Math.PI/180;
            return new Point(cx+Math.Cos(a)*r,cy+Math.Sin(a)*r);
        }
        static readonly Geometry dialArc=Geometry.Parse("M45 120 A85 85 0 0 1 215 120");
        void Dial(DrawingContext dc,double w,double h,double v,double t) {
            dc.PushTransform(new ScaleTransform(w/260,h/122));
            var active=new Pen(skin.Accent,3);
            var idle=new Pen(brown,3);
            var hot=heat>0?new Pen(Tint(skin.Accent,ember,heat),3):active;
            double shine=motion?Math.Min(1,Math.Min(t,1-t)*12):0;
            shine*=shine*(3-2*shine);
            for(int i=0;i<=60;i++) {
                double angle=182+176*i/60.0;
                var tick=i/61.0<v?(i>=45?hot:active):idle;
                var a=Polar(130,125,113,angle);
                var b=Polar(130,125,i%5==0?92:98,angle);
                dc.DrawLine(tick,a,b);
                if(shine>0 && Math.Abs(i-60*t)<6)
                    dc.DrawLine(new Pen(Skin.Alpha(pale,shine*Math.Exp(-Math.Pow((i-60*t)/2.25,2))),3),a,b);
            }
            dc.DrawGeometry(null,new Pen(innerRim,1),dialArc);
            if(heat>0) Redline(dc,v,t);
            if(sample.HasValue)dc.DrawLine(new Pen(pale,3),Polar(130,125,89,182+176*v),Polar(130,125,55,182+176*v));
            dc.Pop();
            double size=Math.Min(Compact?26:36,h*.42);
            Center(dc,Percent(size,w*.53),w/2,h-size*.54);
        }
        static readonly Geometry fanLines=Geometry.Parse("M4 47L60 75 116 47M4 54L48 76M116 54L72 76");
        void Crest(DrawingContext dc,double w,double h,double t) {
            dc.PushTransform(new ScaleTransform(w/120,h/78));
            for(int i=0;i<13;i++) {
                int n=Math.Abs(i-6);
                double x=12+8*i,y=3+n*6;
                double lift=motion?Math.Sin(Math.PI*2*t+i*.5)*1.6:0;
                double light=heat*(.5-.5*Math.Cos(t*4*Math.PI-n*.88));
                var tip=new Point(x,y+lift);
                var bottom=new Point(x,y+60-n*5);
                Shape(dc,Skin.Alpha(skin.Accent,1-n*.09),null,tip,new Point(x+3,y+22),bottom,new Point(x-3,y+22));
                if(heat>0) {
                    dc.PushOpacity(heat*.62+.38*light);
                    Shape(dc,gilt,null,tip,new Point(x+3+light,y+22),bottom,new Point(x-3-light,y+22));
                    dc.Pop();
                }
            }
            dc.DrawGeometry(null,new Pen(skin.Accent,1),fanLines);
            if(heat>0) Gild(dc,t);
            dc.Pop();
        }
        void Orbit(DrawingContext dc,double w,double h,double v,double t) {
            var c=new Point(86,86);
            dc.PushTransform(new ScaleTransform(w/172,h/172));
            for(int i=0;i<60;i++) {
                var p=Polar(86,86,82,i*6+(motion?24*t:0));
                dc.DrawEllipse(starDots,null,p,.8,.85);
            }
            dc.DrawEllipse(planet,null,c,60,60);
            if(heat>0) {
                dc.PushOpacity(heat);
                dc.DrawEllipse(eclipse,null,c,60,60);
                dc.Pop();
            }
            dc.DrawEllipse(null,new Pen(rim,6),c,68,68);
            var pen=new Pen(skin.Accent,6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            Point end=Polar(86,86,68,360*v-90);
            // Share one arc between the ambient stroke and the lit stroke during a fade.
            Geometry arc=null;
            if(v>.99999) arc=new EllipseGeometry(c,68,68);
            else if(v>.00001) {
                var path=new StreamGeometry();
                using(var g=path.Open()) {
                    g.BeginFigure(new Point(86,18),false,false);
                    g.ArcTo(end,new Size(68,68),0,v>.5,SweepDirection.Clockwise,true,true);
                }
                arc=path;
            }
            if(arc!=null) {
                if(heat<1) dc.DrawGeometry(null,pen,arc);
                if(heat>0) {
                    dc.PushOpacity(heat);
                    dc.DrawGeometry(null,new Pen(solar,6) {StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},arc);
                    dc.Pop();
                    Corona(dc,end,t);
                }
            }
            if(sample.HasValue) dc.DrawEllipse(Brushes.White,null,end,6,6);
            Center(dc,Percent(Compact?35:44,107),86,74);
            Center(dc,reserved,86,111);
            dc.Pop();
        }
        void Headline(DrawingContext dc,double w,double h,double t) {
            var n=Percent(PressSize,w<245?w*.72:w-148);
            double length=n.Width+reserved.Width-PressSize*.065;
            var block=new Rect(0,(h-12)*.54,length,(h-12)*.46);
            dc.DrawRectangle(Tint(skin.Accent,marker,heat),null,block);
            if(motion) dc.DrawRectangle(Skin.Alpha(Brushes.White,.5*Math.Sin(t*Math.PI)),null,new Rect(length*t,block.Y,Math.Min(9,length*(1-t)),block.Height));
            dc.PushTransform(new ScaleTransform(.935,1));
            dc.DrawText(n,new Point(-3,(h-12-n.Height)/2-1+PressSize*.055));
            dc.Pop();
            dc.DrawText(reserved,new Point(n.Width*.935-5,-3+PressSize*.102));
            Line(dc,skin.Ink,4,0,h-2,w,h-2);
            if(heat>0) HazardRule(dc,w,h,t);
        }
        static readonly Brush[] bubbles={Skin.Paint("66C4FFFF"),Skin.Paint("77FFFFFF"),Skin.Paint("99FFFFFF")};
        void Water(DrawingContext dc,double w,double h,double v,double t) {
            var box=new Rect(2.5,2.5,w-5,h-5);
            var capsule=new RectangleGeometry(box,50,50);
            dc.DrawGeometry(glass,null,capsule);
            dc.PushClip(capsule);
            dc.PushTransform(new TranslateTransform(5,5));
            dc.PushTransform(new ScaleTransform((w-10)/120,(h-10)/160));
            double y=160*(1-v);
            for(int i=0;i<2;i++) {
                var wave=new StreamGeometry();
                using(var g=wave.Open()) {
                    g.BeginFigure(new Point(-5,166),true,true);
                    for(int j=0;j<=44;j++) {
                        double x=-6+j*3;
                        double z=y+Math.Sin((x+7)*Math.PI/70+2*Math.PI*t)*(i==0?-7.2:8)*Math.Min(1,Math.Min(v,1-v)*20);
                        g.LineTo(new Point(x,z),false,false);
                    }
                    g.LineTo(new Point(126,166),false,false);
                }
                if(i==0) dc.DrawGeometry(Tint(water,orangeWater,heat),null,wave);
                else {
                    var fill=new LinearGradientBrush(Blend(waveTop,peach,heat),Blend(waveBottom,citrus,heat),90) {
                        MappingMode=BrushMappingMode.Absolute,StartPoint=new Point(0,y-8),EndPoint=new Point(0,y+162)};
                    dc.DrawGeometry(fill,null,wave);
                }
            }
            if(heat>0) Effervescence(dc,t,y);
            double drift=motion?Math.Sin(t*Math.PI*2):0;
            dc.DrawEllipse(bubbles[0],null,new Point(26+drift*2,y+58-6*drift),6,6);
            dc.DrawEllipse(bubbles[1],null,new Point(85,y+42+9*drift),3,3);
            dc.DrawEllipse(bubbles[2],null,new Point(33,y+45-7*drift),2.4,2.4);
            dc.Pop();dc.Pop();
            dc.DrawRectangle(shadowLip,null,new Rect(0,4,w,12));
            dc.Pop();
            dc.DrawGeometry(null,new Pen(ice,5),capsule);
            Center(dc,Percent(34,w*(sample>=.995?.74:.88)),w/2,h/2);
        }
        void Layers(DrawingContext dc,double w,double h,double v,double t) {
            dc.PushTransform(new ScaleTransform(w/138,h/128));
            dc.PushTransform(new TranslateTransform(0,4));
            var line=new Pen(skin.Accent,.95);
            int hot=(int)Math.Floor(v*10+.5);
            var upper=Tint(layer,apricot,heat);
            var edge=Tint(skin.Accent,terracotta,heat);
            for(int i=0;i<10;i++) {
                double y=91-i*7;
                Shape(dc,i<hot?(i>=7?upper:layer):blank,line,new Point(7,y),new Point(57,y-23),new Point(107,y),
                    new Point(107,y+4),new Point(57,y+27),new Point(7,y+4));
                Shape(dc,null,line,new Point(7,y),new Point(57,y+23),new Point(107,y));
                dc.DrawLine(line,new Point(57,y+23),new Point(57,y+27));
                Shape(dc,i<hot?(i>=7?edge:skin.Accent):side,null,new Point(57,y+23),new Point(107,y),new Point(107,y+4),new Point(57,y+27));
            }
            dc.DrawGeometry(null,new Pen(skin.Accent,.8),rulers);
            if(heat>0) Contours(dc,t);
            if(motion) dc.DrawEllipse(skin.Accent,null,new Point(119,58.5+42*Math.Cos(t*2*Math.PI)),2,2);
            dc.Pop();dc.Pop();
        }
        static readonly Geometry rulers=Geometry.Parse("M119 16V101 M114 16h10 M114 101h10 M4 120h104 M7 116v8M107 116v8");
        static readonly Geometry Cat=Geometry.Parse("M18 36 20 10Q23 6 40 23H59Q78 6 80 12L81 41 C98 57 90 80 71 82H26 C1 80 5 49 18 36Z");
        static readonly Geometry Rabbit=Geometry.Parse("M24 36 Q14 -7 32 4 Q43 10 42 33 H55 Q52 -1 67 3 Q81 4 71 38 C98 57 90 80 71 82H26 C1 80 5 49 24 36Z");
        static readonly Geometry Smile=Geometry.Parse("M42 55q3 6 7 0q4 6 7 0");
        static readonly Geometry Paws=Geometry.Parse("M19 76q5-9 13 2t-10 6z M68 77q4-10 13-1t-9 8z");
        internal static Rect PetBounds(double w,double h,bool stacked) {
            double region=stacked?w:w*.44;
            double room=h-16-(stacked?Math.Min(112,51+h*.18):0);
            double scale=Math.Max(.14,Math.Min(region/99,room/91));
            return new Rect((region-98*scale)/2,(room-84*scale)/2+1,98*scale,84*scale);
        }
        void Pet(DrawingContext dc,double w,double h,double v,double t) {
            var pet=PetBounds(w,h,Compact);
            double scale=pet.Width/98;
            double hop=motion?3*Math.Pow(Math.Sin((t+(video?.18:0))*Math.PI),2):0;
            dc.PushTransform(new TranslateTransform(pet.X,pet.Y-hop*scale));
            dc.PushTransform(new ScaleTransform(scale,scale));
            var outline=new Pen(skin.Ink,3.2){LineJoin=PenLineJoin.Round};
            dc.DrawGeometry(video?pink:milk,outline,video?Rabbit:Cat);
            double blink=1+4*Math.Min(1,Math.Abs(t-(video?.65:.35))/.028);
            var cheek=Tint(blush,flush,heat);
            dc.DrawEllipse(cheek,null,new Point(25,58),7+heat,4+heat);
            dc.DrawEllipse(cheek,null,new Point(73,58),7+heat,4+heat);
            dc.DrawEllipse(skin.Ink,null,new Point(34,48),3+heat,blink);
            dc.DrawEllipse(skin.Ink,null,new Point(63,48),3+heat,blink);
            var ink=new Pen(skin.Ink,2.4){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            if(heat<1) {
                dc.PushOpacity(1-heat);
                dc.DrawGeometry(null,ink,Smile);
                dc.Pop();
            }
            if(heat>0) Worried(dc,t,ink,blink);
            dc.DrawGeometry(milk,new Pen(skin.Ink,2.6),Paws);
            dc.Pop();dc.Pop();
            double y=h-12;
            var bar=new Rect(0,y,w,10);
            dc.DrawRoundedRectangle(dialGlass,null,bar,5,5);
            dc.PushClip(new RectangleGeometry(bar,5,5));
            dc.PushClip(new RectangleGeometry(new Rect(0,y,w*v,10)));
            dc.DrawRectangle(Tint(skin.Accent,sweet,heat),null,bar);
            var pen=new Pen(Tint(stripe,sugar,heat),8);
            for(double p=-23+(t*4%1)*22.63;p<w;p+=22.63)
                dc.DrawLine(pen,new Point(p,y+10),new Point(p+10,y));
            dc.Pop();dc.Pop();
        }
        static readonly DrawingGroup hills=Scene(false),shore=Scene(true);
        static readonly Geometry birds=Geometry.Parse("M112 42q7-7 14 0q6-7 12-6M96 27q4-4 9 0q2-4 7-4");
        static readonly Geometry reflections=Geometry.Parse("M130 100h85m-66 7h108m-103 10h31m17 5h60M39 132h203");
        static readonly Pen flight=new Pen(Skin.Paint("5A7B4B"),1),ripple=new Pen(Skin.Paint("98B092"),1);
        static DrawingGroup Scene(bool video,bool sunset=false) {
            var group=new DrawingGroup();
            using(var dc=group.Open()) {
                Action<string,string,string> path=(d,c,warm)=>dc.DrawGeometry(Skin.Paint(sunset?warm:c),null,Geometry.Parse(d));
                if(sunset) dc.DrawRectangle(Skin.Glow("FFCC83",.7,.25,.48,.67),null,new Rect(0,0,290,140));
                if(video) {
                    dc.DrawEllipse(Skin.Paint(sunset?"F88243":"E1E7C7"),null,new Point(207,42),26,26);
                    path("M0 85 L68 60 119 75 190 46 223 65 290 30V100H0Z","D0E1C3","FAD199");
                    path("M0 100Q34 73 83 78T203 82L290 49V140H0Z","94B394","E89663");
                    path("M0 96Q89 86 149 92T290 89V140H0Z","D8E7CC","FFE0A4");
                    path("M174 144Q201 127 233 122T290 90V146Z","668E5B","B7603E");
                    path("M239 123l7-48 7 48M251 121l11-69 12 69M277 118l6-41 5 41","466E42","73402B");
                } else {
                    dc.DrawEllipse(Skin.Paint(sunset?"F66E35":"B6CC92"),null,new Point(193,29),18,18);
                    path("M0 116Q38 73 75 90T147 55T216 44L290 14V142H0Z","D4E3BE","F9CC90");
                    path("M0 131Q42 98 94 108T167 90T222 70L290 37V142H0Z","AEC996","E39152");
                    path("M86 145L139 131Q169 101 198 110T290 78V145Z","82A97D","B85837");
                    for(int n=0;n<20;n++) {
                        double x=128+n*8.5,y=134-(x-128)*.33+Math.Sin(n*.4)*5,h=8+n*17%28;
                        Shape(dc,Skin.Alpha(Skin.Paint(sunset?"793020":"396134"),.33+(n%3)*.13),null,
                            new Point(x,y-h),new Point(x-6,y),new Point(x+6,y));
                    }
                }
            }
            group.Freeze();return group;
        }
        void Landscape(DrawingContext dc,double w,double h,double t) {
            dc.PushTransform(new ScaleTransform(w/290,h/140));
            dc.DrawDrawing(video?shore:hills);
            if(heat>0) Autumn(dc,t);
            double move=motion?Math.Sin(t*2*Math.PI):0;
            dc.PushTransform(new TranslateTransform((video?4:2)*move,video?0:-1.7*move));
            dc.DrawGeometry(null,video?ripple:flight,video?reflections:birds);
            if(heat>0) {
                dc.PushOpacity(heat);
                dc.DrawGeometry(null,duskInk,video?reflections:birds);
                dc.Pop();
            }
            dc.Pop();dc.Pop();
        }
    }
}
