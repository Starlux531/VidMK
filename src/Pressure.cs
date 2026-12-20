using System;
using System.Windows;
using System.Windows.Media;

namespace VidMK {
    // One envelope per gauge. Sampling can change its target, never its frame rate.
    internal struct PressureCue {
        internal const double Threshold=90;
        const double Rise=.42,Hold=.45,Fall=.62;
        bool high;
        double from,start;

        public void Update(double? percent,double now,bool motion) {
            bool next=percent>=Threshold;
            if(!motion || !percent.HasValue) {
                high=next;
                Settle();
            } else if(next!=high) {
                from=At(now);
                // Ignore a brief dip below the line. A sustained dip still clears at 89.9%.
                start=now+(next?0:Hold);
                high=next;
            }
        }
        public void Settle() {from=high?1:0;}
        public double At(double now) {
            double target=high?1:0;
            if(from==target || now<=start) return from;
            double u=(now-start)/(high?Rise:Fall);
            if(u>=1) return target;
            return from+(target-from)*u*u*(3-2*u);
        }
    }

    internal sealed partial class Meter {
        // All recurring motion uses Phase (3.6 s). The inactive path needs no extra clock.
        static double Pulse(double t) { return .5-.5*Math.Cos(t*4*Math.PI); }
        static Color Blend(Color a,Color b,double amount) {
            return Color.FromArgb((byte)(a.A+(b.A-a.A)*amount),(byte)(a.R+(b.R-a.R)*amount),
                (byte)(a.G+(b.G-a.G)*amount),(byte)(a.B+(b.B-a.B)*amount));
        }
        static SolidColorBrush Tint(SolidColorBrush cold,SolidColorBrush hot,double amount) {
            if(amount<=0) return cold;
            if(amount>=1) return hot;
            var result=new SolidColorBrush(Blend(cold.Color,hot.Color,amount));
            result.Freeze();return result;
        }

        // A shared brush lets the readout follow the same transition without changing text metrics.
        readonly SolidColorBrush readout=new SolidColorBrush();
        Color baseColor,hotColor;
        internal Brush Readout(SolidColorBrush normal) {
            baseColor=normal.Color;
            hotColor=(skin.Id==Look.Forge?ember:(int)skin.Id<5?gold:terracotta).Color;
            ShadeReadout();
            return readout;
        }
        void ShadeReadout() {
            Color next=Blend(baseColor,hotColor,heat);
            if(next!=readout.Color) readout.Color=next;
        }

        // Tide keeps the original data line intact below 90%. Light only its high-water band.
        static readonly Pen waterline=new Pen(Skin.Paint("C9FFCB8F"),1) {
            DashStyle=new DashStyle(new double[]{4,4},0)
        };
        static readonly Brush horizon=Skin.Linear("00FF7359","00FF7359",90,1,"48FF9259");
        static readonly Brush beacon=Skin.Glow("DCFF8051",.5,.5,.5,.5);
        static readonly SolidColorBrush gold=Skin.Paint("FFD080"),ember=Skin.Paint("FF624F");
        void HighTide(DrawingContext dc,double w,double h,double t) {
            double y=h*(1-PressureCue.Threshold/100);
            dc.PushOpacity(heat);
            dc.DrawRectangle(horizon,null,new Rect(0,0,w,Math.Max(4,.19*h)));
            dc.DrawLine(waterline,new Point(0,y),new Point(w,y));
            dc.PushClip(new RectangleGeometry(new Rect(0,0,w,y+1.3)));
            dc.DrawGeometry(null,new Pen(gold,2.5){LineJoin=PenLineJoin.Round},tideLine);
            dc.Pop();
            double r=10+8*Pulse(t);
            dc.DrawEllipse(beacon,null,lastPoint,r,r);
            dc.DrawEllipse(null,new Pen(gold,1.3),lastPoint,r*.67,r*.67);
            dc.DrawEllipse(gold,null,lastPoint,4,4);
            dc.DrawEllipse(Brushes.White,null,lastPoint,2,2);
            dc.Pop();
        }

        // Forge: the outer redline is fixed to the last tenth of the dial.
        static readonly Geometry redline=Geometry.Parse("M242.11 85.08 A119 119 0 0 1 248.93 120.85");
        void Redline(DrawingContext dc,double v,double t) {
            var tip=Polar(130,125,89,182+176*v);
            double r=12+7*Pulse(t);
            dc.PushOpacity(heat);
            dc.DrawGeometry(null,new Pen(ember,3.5),redline);
            dc.DrawEllipse(beacon,null,tip,r,r);
            dc.DrawEllipse(pale,null,tip,3,3);
            dc.Pop();
        }

        // Phosphor: sweep a bank of chevrons along the last lit cells, never past the reading.
        static readonly Brush cutout=Skin.Paint("AF211208");
        void Scan(DrawingContext dc,double length,double h,double t) {
            if(length<8) return;
            double step=Math.Min(length*.048,Math.Min(14,h*.45));
            double x=length-3.6*step;
            dc.PushOpacity(heat);
            dc.PushClip(new RectangleGeometry(new Rect(x,0,3.6*step,h)));
            var nib=new Pen(cutout,step*.30){LineJoin=PenLineJoin.Miter};
            for(int i=-1;i<4;i++) {
                double left=x+(i+t*6%1)*step;
                Shape(dc,null,nib,new Point(left,h*.19),new Point(left+step*.54,h*.5),new Point(left,h*.81));
            }
            dc.Pop();dc.Pop();
        }

        // Rouge: on the silk fan, light travels from the spine to the gold leaf tips.
        static readonly Brush gilt=Skin.Linear("FFF4BB","FA5939",90,1,"FFB43E");
        static readonly Geometry jewel=Geometry.Parse("M0 -1L.75 0 0 1 -.75 0Z");
        static void Stamp(DrawingContext dc,Geometry shape,Brush fill,double x,double y,double r) {
            dc.PushTransform(new MatrixTransform(r,0,0,r,x,y));
            dc.DrawGeometry(fill,null,shape);
            dc.Pop();
        }
        void Gild(DrawingContext dc,double t) {
            dc.PushOpacity(heat);
            dc.DrawGeometry(null,new Pen(gold,1.35),fanLines);
            for(int n=0;n<3;n++) {
                double k=.5-.5*Math.Cos(4*Math.PI*t-n*.95);
                double x=14+11*n,y=17-n*5-2*k,r=2+k*2;
                Stamp(dc,jewel,gold,x,y,r);
                Stamp(dc,jewel,gold,120-x,y,r);
            }
            dc.Pop();
        }

        // Orbit: keep the measured arc and its white endpoint. The outer comet is independent.
        static readonly Brush eclipse=Skin.Linear("903950","2C123F",64,1,"562041");
        static readonly Brush solar=Skin.Linear("FFE298","FF576F",64,1,"FF9361");
        static readonly Brush starlight=Skin.Glow("CBFFAB61",.5,.5,.5,.5);
        static readonly Geometry flare=Geometry.Parse("M0 -1Q.09 -.09 .8 0Q.09 .09 0 1Q-.09 .09 -.8 0Q-.09 -.09 0 -1Z");
        static readonly Brush[] tail={Skin.Paint("FFFFDFB4"),Skin.Paint("DAFFC692"),Skin.Paint("B5FFA178"),
            Skin.Paint("94FF906F"),Skin.Paint("73FF846C"),Skin.Paint("53FF765F"),Skin.Paint("33FF675A")};
        void Corona(DrawingContext dc,Point end,double t) {
            dc.PushOpacity(heat);
            double radius=13+6*Pulse(t);
            dc.DrawEllipse(starlight,null,end,radius,radius);
            double a=360*t+(video?108:-30);
            for(int j=1;j<=tail.Length;j++) {
                var b=Polar(86,86,78,a-6*j);
                double size=2.05-.17*j;
                dc.DrawEllipse(tail[j-1],null,b,size,size);
            }
            var head=Polar(86,86,78,a);
            dc.DrawEllipse(starlight,null,head,9,9);
            Stamp(dc,flare,pale,head.X,head.Y,5.4+1.8*Pulse(t));
            dc.Pop();
        }

        // Aqua: two columns of tiny bubbles outside the numeric readout.
        static readonly Color peach=Skin.Paint("FFDE91").Color,citrus=Skin.Paint("FF785F").Color;
        static readonly SolidColorBrush orangeWater=Skin.Paint("BBED6842");
        void Effervescence(DrawingContext dc,double t,double surface) {
            dc.PushOpacity(heat);
            for(int i=0;i<10;i++) {
                double u=(i*.381966+t*(i%3==0?1:2))%1;
                double x=(i%2==0?14:106)+6*Math.Sin(2*Math.PI*u+i);
                double y=158+(surface+6-158)*u,r=(2+i%4)*Math.Sin(u*Math.PI);
                dc.DrawEllipse(bubbles[i%3],null,new Point(x,y),r,r);
            }
            dc.Pop();
        }

        // Press: a moving hazard rule occupies the same strip as the original underline.
        static readonly SolidColorBrush marker=Skin.Paint("FF9252");
        void HazardRule(DrawingContext dc,double w,double h,double t) {
            var strip=new Rect(0,h-5,w,5);
            dc.PushOpacity(heat);
            dc.PushClip(new RectangleGeometry(strip));
            dc.DrawRectangle(marker,null,strip);
            var pen=new Pen(skin.Ink,6);
            for(double x=-16+t*6%1*16;x<w;x+=16)
                dc.DrawLine(pen,new Point(x-3,h+3),new Point(x+8,h-8));
            dc.Pop();dc.Pop();
        }

        // Plan: a pair of contour lines spreads across the roof in isometric projection.
        static readonly SolidColorBrush terracotta=Skin.Paint("BE371D"),apricot=Skin.Paint("FFBD80");
        static readonly Geometry floor=Geometry.Parse("M-1 0L0 -.46L1 0 0 .46Z");
        void Contours(DrawingContext dc,double t) {
            dc.PushOpacity(heat);
            for(int i=0;i<2;i++) {
                double u=(2*t+i*.5)%1;
                double r=6+41*u;
                dc.PushOpacity(Math.Sin(Math.PI*u));
                dc.PushTransform(new MatrixTransform(r,0,0,r,57,28));
                dc.DrawGeometry(null,new Pen(terracotta,1.8/r),floor);
                dc.Pop();dc.Pop();
            }
            Shape(dc,terracotta,null,new Point(119,10),new Point(125,16),new Point(119,22),new Point(113,16));
            dc.Pop();
        }

        // Candy: change the expression, without changing the mascot's silhouette or bounds.
        static readonly Geometry brows=Geometry.Parse("M28 41 Q33 41 37 37 M60 37 Q64 41 69 41");
        static readonly Geometry sweat=Geometry.Parse("M0 -1.35Q-1.35 .28 -.72 .81 Q0 1.55 .72 .81 Q1.35 .28 0 -1.35Z");
        static readonly SolidColorBrush dew=Skin.Paint("42C8E3"),flush=Skin.Paint("FF6372"),
            sweet=Skin.Paint("E74247"),sugar=Skin.Paint("FFA065");
        void Worried(DrawingContext dc,double t,Pen ink,double blink) {
            double u=(2*t+(video?.25:0))%1;
            double pulse=Pulse(t);
            dc.PushOpacity(heat);
            dc.DrawGeometry(null,ink,brows);
            dc.DrawEllipse(skin.Ink,null,new Point(49,58),4.3,4.3+1.5*pulse);
            dc.DrawEllipse(flush,null,new Point(49,60+pulse),2.65,1.55);
            dc.DrawEllipse(Brushes.White,null,new Point(33,48-.3*blink),1.22,.24*blink);
            dc.DrawEllipse(Brushes.White,null,new Point(62,48-.3*blink),1.22,.24*blink);
            var rays=new Pen(ember,3.5){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            dc.DrawLine(rays,new Point(5,14-3*pulse),new Point(11,21));
            dc.DrawLine(rays,new Point(2,26-1.5*pulse),new Point(10,28));
            double y=32+17*u,r=4.8*Math.Sin(Math.PI*u);
            Stamp(dc,sweat,dew,74,y,r);
            dc.DrawEllipse(Brushes.White,null,new Point(74-.36*r,y+.28*r),r*.2,r*.28);
            dc.Pop();
        }

        // Pine: the same landscape at sunset, with leaves gliding across the distant ridges.
        static readonly DrawingGroup duskHills=Scene(false,true),duskShore=Scene(true,true);
        static readonly Geometry leaf=Geometry.Parse("M-1 .32Q-.46 -.74 1 -.32 Q.38 .77 -1 .32Z");
        static readonly Brush russet=Skin.Paint("C15832"),honey=Skin.Paint("E99431");
        static readonly Pen duskInk=new Pen(Skin.Paint("AB5536"),1.2);
        void Autumn(DrawingContext dc,double t) {
            dc.PushOpacity(heat);
            dc.DrawDrawing(video?duskShore:duskHills);
            for(int i=0;i<5;i++) {
                double u=(t+i*.23)%1;
                double x=274-118*u+12*Math.Sin(2*Math.PI*u+i);
                double y=7+(i*17%37)+58*u+4*Math.Cos(4*Math.PI*u+i);
                Stamp(dc,leaf,i%2==0?russet:honey,x,y,(4+i%3)*Math.Sin(Math.PI*u));
            }
            dc.Pop();
        }
    }
}
