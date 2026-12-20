using System;
using System.Windows;
using System.Windows.Media;

namespace VidMK {
    internal sealed partial class OptimizationArt {
        static readonly SolidColorBrush ice=Skin.Paint("F5E7FF"),purple=Skin.Paint("E7A3FF"),
            periwinkle=Skin.Paint("B1C0FF"),core=Skin.Paint("FFF5FF");
        static readonly Brush violetGlow=Glow("D495FF"),blueGlow=Glow("96AEFF");
        readonly Point[] trail=new Point[39];

        // Project into the same 172-unit circle used by Meter. During an actual
        // release a reading can change; ease the return toward the live marker.
        struct Track {
            public Point Center;
            public double Angle,Radius,Direction,Rise,Drift;
            public double Bearing(double u) {
                return Angle+Tau*(Direction*Travel(u)+Drift*Smooth((u-.42)/.58));
            }
            public Point PositionAt(double u) {
                return At(Center,Bearing(u),Radius+Rise*Envelope(u,.32,.32));
            }
        }
        void Orbit(DrawingContext dc,Rect a,double time,int index) {
            var center=Spot(a,.5,.5);
            double r=a.Width*68/172;
            double t=(time-.018*index)/.808;
            double current=meters[index].Reading;
            if(time<.025)launch[index]=current;
            double drift=current-launch[index];
            var path=new Track{Center=center,Radius=r,Angle=Tau*launch[index]-Math.PI/2,
                Direction=1,Rise=heavy?14:10,Drift=drift};
            double bloom=Envelope(t,.30,.31);
            if(heavy && bloom>.0001) {
                double outer=r+4+11*bloom;
                for(int k=0;k<4;k++) {
                    double width=k==3?.9:18-6*k;
                    var c=k==3?ice:purple;
                    dc.DrawEllipse(null,new Pen(Skin.Alpha(c,bloom*(k==3?.43:.045+.045*k)),width),center,outer,outer);
                }
                var reverse=path;reverse.Direction=-1;reverse.Rise=1;
                Comet(dc,reverse,t);
            }
            Comet(dc,path,t);
            double energy=Envelope(t/.24,.32,.68)+.88*Envelope((t-.835)/.315,.52,.48);
            var home=path.PositionAt(t>.5?1:0);
            Halo(dc,home,21,pinkGlow,.56*energy);
            Stamp(dc,star,home,energy*10,0,Skin.Alpha(Brushes.White,energy));
        }
        void Comet(DrawingContext dc,Track path,double t) {
            var color=path.Direction>0?purple:periwinkle;
            var now=path.PositionAt(t);
            double delay=heavy?.132:.113;
            double wake=Smooth(t/.24)*Smooth((1+delay-t)/.29);
            if(wake>.001){
                for(int j=0;j<=38;j++)trail[j]=path.PositionAt(t-delay*j/38);
                for(int k=38;k>0;k-=2){
                    double f=1-(k-1)/38.0;
                    double alpha=wake*f*f*Envelope(t-delay*(k-1)/38,.18,.18);
                    if(alpha<.003)continue;
                    double width=.22+.78*f;
                    Line(dc,Skin.Alpha(color,.095*alpha),11*width,trail[k],trail[k-2]);
                    Line(dc,Skin.Alpha(color,.36*alpha),5*width,trail[k],trail[k-2]);
                    Line(dc,Skin.Alpha(core,.94*alpha),2*width,trail[k],trail[k-2]);
                }
            }
            double g=Envelope(t,.13,.17),lift=Envelope(t,.24,.22);
            Halo(dc,now,12+14*lift,path.Direction>0?violetGlow:blueGlow,.83*g);
            Halo(dc,now,5+6*lift,whiteGlow,.85*g);
            Stamp(dc,star,now,(heavy?11.5:9.5)*g,13*Math.Sin(Tau*Travel(t)),Skin.Alpha(Brushes.White,g));
            for(int i=0;i<(heavy?10:6);i++){
                double u=t-.017-i*.014;
                double spread=Envelope(u,.30,.32);
                if(spread<.001)continue;
                double extra=Math.Sin(i*8.37+.45+u*4)*(heavy?9:5);
                var p=At(path.Center,path.Bearing(u),path.Radius+(path.Rise+extra)*spread);
                double twinkle=.55+.45*Math.Cos(Tau*(2*u+i*.377));
                double size=(i%3==0?3.9:2.2)*(.46+.54*twinkle)*spread;
                Stamp(dc,star,p,size,8,Skin.Alpha(i%2!=0?core:color,spread*(.36+.58*twinkle)));
            }
        }
    }
}
