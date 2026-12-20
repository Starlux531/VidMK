using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace VidMK {
    internal enum FeedbackOutcome { Success, Partial, Interrupted, Error, NoWork }

    // One phase describes a complete round trip. It never drives the worker,
    // holds its lock or changes a monitor value.
    internal sealed partial class OptimizationArt : FrameworkElement {
        readonly Rect[] metrics=new Rect[2],plots=new Rect[2],buttons=new Rect[2];
        readonly Meter[] meters;
        readonly double[] launch=new double[2];
        Skin skin;
        bool motion,heavy,working,landing;
        int generation;
        DrawingGroup outgoing;
        FeedbackOutcome outcome;
        static DependencyProperty ClockProperty(string name,double initial) {
            return DependencyProperty.Register(name,typeof(double),typeof(OptimizationArt),
                new FrameworkPropertyMetadata(initial,FrameworkPropertyMetadataOptions.AffectsRender));
        }
        static readonly DependencyProperty Position=ClockProperty("Position",0),ResultTime=ClockProperty("ResultTime",1);
        internal static int Cycle(bool strong) {return strong?2550:2850;}

        public OptimizationArt(Meter ram,Meter video) {
            meters=new[]{ram,video};
            IsHitTestVisible=false;Focusable=false;
        }
        Brush accentGlow;
        public void Use(Skin value) {
            if(landing)Reset();
            skin=value;outgoing=null;accentGlow=Glow(value.Tone);
            InvalidateVisual();
        }
        public void ArrangeArt(Rect a,Rect b,Rect mild,Rect strong,Rect first,Rect second) {
            metrics[0]=a;metrics[1]=b;
            first.Offset(a.X,a.Y);second.Offset(b.X,b.Y);
            plots[0]=first;plots[1]=second;
            buttons[0]=mild;buttons[1]=strong;
            InvalidateVisual();
        }
        public bool Motion {
            get {return motion;}
            set {
                if(value==motion)return;
                motion=value;
                if(!motion)Reset();
                else if(working)Run();
            }
        }
        public void Start(bool strong) {
            // Rapid repeats may overlap the previous visual tail. Cross-fade it
            // without queueing or slowing down the new user action.
            outgoing=motion && landing?VisualTreeHelper.GetDrawing(this):null;
            heavy=strong;working=true;landing=false;
            if(motion)Run();
        }
        void Run() {
            generation++;
            for(int i=0;i<2;i++)launch[i]=meters[i].Reading;
            BeginAnimation(ResultTime,null);
            var cycle=Animate(0,Cycle(heavy));
            cycle.RepeatBehavior=RepeatBehavior.Forever;
            BeginAnimation(Position,cycle);
        }
        static DoubleAnimation Animate(double start,double ms) {
            var animation=new DoubleAnimation(start,1,TimeSpan.FromMilliseconds(Math.Max(1,ms)));
            Timeline.SetDesiredFrameRate(animation,60);
            return animation;
        }
        public void Finish(FeedbackOutcome result) {
            if(!working)return;
            outcome=result;working=false;
            if(!motion){Reset();return;}
            landing=true;
            double from=(double)GetValue(Position);
            int run=generation;
            double rest=(1-from)*Cycle(heavy);
            bool completed=result==FeedbackOutcome.Success || result==FeedbackOutcome.Partial;
            // Keep both the position and its speed. If interrupted, dim the
            // active drawing over 260 ms and show the actual outcome separately.
            var tail=Animate(from,rest);
            var status=Animate(0,700);
            var last=completed && rest>700?tail:status;
            last.Completed+=(s,e)=>{if(generation==run)Reset();};
            BeginAnimation(Position,tail);
            BeginAnimation(ResultTime,status);
        }
        void Reset() {
            generation++;landing=false;outgoing=null;
            BeginAnimation(Position,null);
            BeginAnimation(ResultTime,null);
            InvalidateVisual();
        }
#if PROBE
        internal Action FrameDrawn;
        internal bool Working {get{return working;}}
        internal FeedbackOutcome Outcome {get{return outcome;}}
        internal double Phase {get{return (double)GetValue(Position);}}
        internal void Illustrate(bool strong,double phase) {
            motion=true;heavy=strong;working=true;landing=false;
            for(int i=0;i<2;i++)launch[i]=meters[i].Reading;
            BeginAnimation(Position,null);SetValue(Position,phase);InvalidateVisual();
        }
        internal void ClearIllustration() {working=false;motion=false;Reset();SetValue(Position,0.0);}
#endif
        const double Tau=Math.PI*2;
        static double Clamp(double t) {return Math.Min(1,Math.Max(0,t));}
        static double Smooth(double t) {t=Clamp(t);return t*t*(3-2*t);}
        static double Envelope(double t,double rise,double fall) {
            return Smooth(t/rise)*Smooth((1-t)/fall);
        }
        // Integral of a raised-cosine speed ramp, identical to the approved preview.
        // Speed and acceleration both vanish at each end.
        static double Travel(double t) {
            const double ramp=.245;
            if(t<=0)return 0;if(t>=1)return 1;
            if(t>.5)return 1-Travel(1-t);
            if(t>=ramp)return (t-ramp*.5)/(1-ramp);
            return .5*(t-ramp/Math.PI*Math.Sin(Math.PI*t/ramp))/(1-ramp);
        }
        static double Return(double t) {return .5-.5*Math.Cos(Tau*Clamp(t));}
        static double Stagger(double t,double index,double span) {return Clamp((t-span*index)/(1-span));}
        static Point Spot(Rect r,double x,double y) {return new Point(r.X+r.Width*x,r.Y+r.Height*y);}
        static Point At(Point p,double angle,double r) {return new Point(p.X+r*Math.Cos(angle),p.Y+r*Math.Sin(angle));}
        static void Line(DrawingContext dc,Brush color,double w,Point a,Point b) {
            dc.DrawLine(new Pen(color,w){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},a,b);
        }
        static void Path(DrawingContext dc,Point[] p,Brush fill,Pen pen) {
            var shape=new StreamGeometry();
            using(var ctx=shape.Open()) {
                ctx.BeginFigure(p[0],fill!=null,fill!=null);
                for(int i=1;i<p.Length;i++)ctx.LineTo(p[i],true,false);
            }
            dc.DrawGeometry(fill,pen,shape);
        }
        static readonly Geometry star=Geometry.Parse("M0 -1C.09 -.26 .18 -.12 .76 0C.18 .12 .09 .26 0 1C-.09 .26 -.18 .12 -.76 0C-.18 -.12 -.09 -.26 0 -1Z");
        static readonly Geometry heart=Geometry.Parse("M0 1C-.25 .72 -1 .24 -1 -.32C-1 -.95 -.27 -1 0 -.49C.27 -1 1 -.95 1 -.32C1 .24 .25 .72 0 1Z");
        static readonly Geometry petal=Geometry.Parse("M0 -1Q.88 -.06 0 1Q-.88 -.06 0 -1Z");
        static void Stamp(DrawingContext dc,Geometry shape,Point p,double scale,double degrees,Brush fill) {
            if(scale<.02)return;
            var matrix=Matrix.Identity;
            matrix.Scale(scale,scale);matrix.Rotate(degrees);matrix.Translate(p.X,p.Y);
            dc.PushTransform(new MatrixTransform(matrix));dc.DrawGeometry(fill,null,shape);dc.Pop();
        }
        static Brush Glow(string rgb) {
            return Glow(Skin.Paint(rgb));
        }
        static Brush Glow(SolidColorBrush c) {
            var b=new RadialGradientBrush(c.Color,Skin.Alpha(c,0).Color);
            b.GradientStops.Add(new GradientStop(Skin.Alpha(c,.58).Color,.27));
            b.GradientStops.Add(new GradientStop(Skin.Alpha(c,.17).Color,.63));
            b.Freeze();return b;
        }
        static void Halo(DrawingContext dc,Point p,double radius,Brush color,double opacity) {
            if(opacity<.002||radius<.1)return;
            dc.PushOpacity(Clamp(opacity));dc.DrawEllipse(color,null,p,radius,radius);dc.Pop();
        }
        protected override void OnRender(DrawingContext dc) {
            if(!motion||(!working&&!landing)||skin==null||buttons[0].Width<2)return;
#if PROBE
            if(FrameDrawn!=null)FrameDrawn();
#endif
            double t=(double)GetValue(Position),status=(double)GetValue(ResultTime);
            if(outgoing!=null) {
                double mix=Smooth(t*Cycle(heavy)/180);
                if(mix<1){dc.PushOpacity(1-mix);dc.DrawDrawing(outgoing);dc.Pop();}
                else outgoing=null;
            }
            var box=buttons[heavy?1:0];
            bool abort=landing && outcome!=FeedbackOutcome.Success && outcome!=FeedbackOutcome.Partial;
            double fade=abort?1-Smooth(status*700/260):1;
            if(t>0 && t<1 && fade>0){
                dc.PushOpacity(fade);
                ButtonLight(dc,box,t);
                for(int i=0;i<2;i++){
                    var chart=plots[i];var r=metrics[i];
                    if(skin.Id==Look.Orbit){Orbit(dc,chart,t,i);continue;}
                    double phase=Stagger(t,i,.018);
                    double alpha=Envelope(phase,.13,.18);
                    if(alpha<.001)continue;
                    dc.PushOpacity(alpha);
                    dc.PushClip(new RectangleGeometry(r,Math.Min(skin.Radius,12),Math.Min(skin.Radius,12)));
                    switch(skin.Id){
                        case Look.Tide: Breaker(dc,chart,phase);break;
                        case Look.Forge: Ignition(dc,chart,phase);break;
                        case Look.Phosphor: Sweep(dc,chart,phase);break;
                        case Look.Rouge: Bloom(dc,chart,phase,r);break;
                        case Look.Aqua: Bubbles(dc,chart,phase);break;
                        case Look.Press: Print(dc,chart,phase);break;
                        case Look.Plan: Blueprint(dc,chart,phase);break;
                        case Look.Candy: Celebrate(dc,chart,phase,i);break;
                        case Look.Pine: Breeze(dc,chart,phase);break;
                    }
                    dc.Pop();dc.Pop();
                }
                dc.Pop();
            }
            if(landing && status>0 && status<1)Result(dc,box,status);
        }
        // Travel the actual perimeter, including square, rounded and pill buttons.
        static readonly Brush pinkGlow=Glow("ECB0FF"),whiteGlow=Glow("FFF0FF");
        static readonly SolidColorBrush alert=Skin.Paint("EF9757");
        void ButtonLight(DrawingContext dc,Rect box,double t) {
            double env=Envelope(t,.095,.22);
            bool orbit=skin.Id==Look.Orbit;
            double half=box.Height/2;
            double corner=skin.Id==Look.Pine||skin.Id==Look.Candy||skin.Id==Look.Rouge?
                half:Math.Min(half,skin.Radius);
            double straight=box.Width/2-corner,side=half-corner,arc=Math.PI*corner/2;
            var mid=Spot(box,.5,.5);
            double d=Return(t)*(straight+side+arc)*2;
            double x,y;
            if(d<straight){x=d;y=half;}
            else if(d<straight+arc){
                double a=(d-straight)/corner;
                x=straight+corner*Math.Sin(a);y=side+corner*Math.Cos(a);
            } else if(d<straight+arc+side*2){x=box.Width/2;y=side-(d-straight-arc);}
            else if(d<straight+arc*2+side*2){
                double a=(d-straight-arc-side*2)/corner;
                x=straight+corner*Math.Cos(a);y=-side-corner*Math.Sin(a);
            } else {x=2*(straight+side+arc)-d;y=-half;}
            var edge=orbit?ice:skin.Tone;
            var mark=orbit?Brushes.White:skin.Ink;
            if(skin.Id==Look.Press && heavy)mark=skin.Accent;
            if(skin.Id==Look.Plan || skin.Id==Look.Aqua)mark=heavy?skin.Accent:skin.Ink;
            dc.DrawRoundedRectangle(null,new Pen(Skin.Alpha(edge,env*(heavy?.72:.46)),1.65),box,corner,corner);
            for(int i=-1;i<=1;i+=2){
                var p=new Point(mid.X+i*x,mid.Y+y);
                if(orbit)Halo(dc,p,heavy?24:18,heavy?pinkGlow:whiteGlow,env*(heavy?.54:.44));
                else Halo(dc,p,heavy?18:14,accentGlow,env*.55);
                if(skin.Id==Look.Phosphor||skin.Id==Look.Plan||skin.Id==Look.Press)
                    dc.DrawRectangle(Skin.Alpha(mark,env),null,new Rect(p.X-3*env,p.Y-3*env,6*env,6*env));
                else Stamp(dc,skin.Id==Look.Candy?heart:skin.Id==Look.Pine?petal:star,p,env*6,skin.Id==Look.Pine?i*38:0,Skin.Alpha(mark,env));
            }
        }
        void Result(DrawingContext dc,Rect box,double t) {
            bool ok=outcome==FeedbackOutcome.Success;
            bool stop=outcome==FeedbackOutcome.Interrupted || outcome==FeedbackOutcome.NoWork;
            var ink=heavy?skin.Ink:skin.Contrast;
            if(skin.Id==Look.Plan)ink=heavy?skin.Contrast:skin.Tone;
            if(skin.Id==Look.Press && heavy)ink=skin.Back;
            double body=Envelope(t,.22,.48);
            double r=Math.Min(9,box.Width*.047)*(.72+.28*body);
            var p=Spot(box,box.Width<155?.9:.86,.5);
            dc.PushOpacity(body);
            dc.DrawEllipse(null,new Pen(ok||stop?ink:alert,1.4),p,r,r);
            if(ok) {
                Line(dc,ink,1.6,new Point(p.X-r*.5,p.Y),new Point(p.X-r*.1,p.Y+r*.4));
                Line(dc,ink,1.6,new Point(p.X-r*.1,p.Y+r*.4),new Point(p.X+r*.53,p.Y-r*.42));
            }else if(stop)Line(dc,ink,1.6,new Point(p.X-r*.5,p.Y),new Point(p.X+r*.5,p.Y));
            else {
                Line(dc,ink,1.6,new Point(p.X,p.Y-r*.53),new Point(p.X,p.Y+r*.04));
                dc.DrawEllipse(ink,null,new Point(p.X,p.Y+r*.46),1,1);
            }
            dc.Pop();
        }
    }
}
