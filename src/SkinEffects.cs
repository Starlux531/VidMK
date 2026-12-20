using System;
using System.Windows;
using System.Windows.Media;

namespace VidMK {
    internal sealed partial class OptimizationArt {
        static readonly SolidColorBrush gold=Skin.Paint("FFE9A2"),foam=Skin.Paint("D5FFFF"),
            berry=Skin.Paint("F56DA9"),blue=Skin.Paint("8D82FF"),moss=Skin.Paint("73955B");
        static readonly Brush amber=Glow("FFBE61"),mist=Glow("BBFFFF"),rose=Glow("FFB09A");
        static double Bell(double x){return Math.Exp(-x*x);}

        // The foam follows the crest out and back, then sinks into the baseline.
        void Breaker(DrawingContext dc,Rect a,double t) {
            int count=heavy?3:1;
            for(int j=count-1;j>=0;j--){
                double u=Stagger(t,j*.5,.19),life=Envelope(u,.23,.27);
                if(life<.001)continue;
                double cx=.08+.84*Return(u);
                if(j==1)cx=1-cx;
                double height=(heavy?.55:.41)*life*(1-j*.15);
                var points=new Point[65];
                for(int i=0;i<65;i++){
                    double x=i/64.0;
                    double rise=height*Bell((x-cx)*(heavy?7:5));
                    double y=.89-rise-life*.035*Math.Sin(x*15-Tau*u+j);
                    points[i]=Spot(a,x,y);
                }
                var ink=j==0?foam:skin.Accent;
                Path(dc,points,null,new Pen(Skin.Alpha(ink,life*(j==0?.94:.8)),j==0?2.1:1.7));
                var top=Spot(a,cx,.89-height);
                Halo(dc,top,14,mist,.56*life);
                for(int i=0;i<9;i++){
                    double lift=Return(Stagger(u,i/8.0,.24)*2%1);
                    double x=cx+(i-4)*.014*lift;
                    double y=.89-height-life*lift*(.11+.06*(i%3));
                    double r=(1.15+.68*(i%3))*life*lift;
                    dc.DrawEllipse(foam,null,Spot(a,x,y),r,r);
                }
            }
        }
        // Follow the dial's real 61 tick positions, including its compact scaling.
        void Ignition(DrawingContext dc,Rect a,double t) {
            dc.PushTransform(new TranslateTransform(a.Left,a.Top));
            dc.PushTransform(new ScaleTransform(a.Width/260,a.Height/122));
            var center=new Point(130,125);
            double turn=Return(t);
            for(int j=0;j<(heavy?2:1);j++) {
                double head=heavy?.5+(j==0?1:-1)*.48*turn:.02+.96*turn;
                for(int k=0;k<=60;k++){
                    double delta=(k/60.0-head);
                    double v=Bell(delta*18);
                    if(v<.005)continue;
                    double angle=Math.PI*(182+176*k/60.0)/180;
                    Line(dc,Skin.Alpha(gold,v),3.3,At(center,angle,111),At(center,angle,k%5==0?91:97));
                }
                double bearing=Math.PI*(182+176*head)/180;
                var p=At(center,bearing,111);
                Halo(dc,p,19,amber,.87);
                Stamp(dc,star,p,9,0,core);
                if(heavy)for(int i=0;i<12;i++) {
                    double u=Stagger(t,i/11.0,.24);
                    double spark=Return((u*2)%1);
                    double direction=bearing+(i-5.5)*.041*spark;
                    double radius=112+spark*(8+i%5*3);
                    var begin=At(center,direction,112);
                    var end=At(center,direction,radius);
                    if(end.Y<3 || end.X<2 || end.X>258)continue;
                    double alpha=spark*Smooth((end.Y-3)/6)*Smooth(Math.Min(end.X-2,258-end.X)/7);
                    Line(dc,Skin.Alpha(i%2==0?gold:skin.Accent,alpha),1.3,begin,end);
                }
            }
            dc.Pop();dc.Pop();
        }
        void Sweep(DrawingContext dc,Rect a,double t) {
            double pitch=a.Width/48;
            for(int k=0;k<(heavy?2:1);k++){
                double x=heavy?.5+(k==0?1:-1)*.48*Return(t):.02+.96*Return(t);
                for(int j=0;j<48;j++){
                    double b=Bell(((j+.5)/48.0-x)*12);
                    if(b<.005)continue;
                    double h=a.Height+6*b;
                    var pos=Spot(a,(j+.5)/48,.5);
                    var segment=new Rect(pos.X-pitch*.42,pos.Y-h*.5,pitch*.84,h);
                    dc.DrawRectangle(Skin.Alpha(skin.Accent,.7*b),null,segment);
                    if(b>.64)dc.DrawRectangle(Skin.Alpha(skin.Ink,.72*Smooth((b-.64)/.36)),null,segment);
                }
                Line(dc,skin.Ink,2.3,Spot(a,x,-.16),Spot(a,x,1.16));
                if(heavy)for(int j=0;j<13;j++){
                    double f=Stagger(t,(j*7%13)/12.0,.29);
                    double spread=Return((2*f)%1);
                    double px=.5+(k==0?1:-1)*(.025+.44*Return(f));
                    double dy=(j%2==0?1:-1)*(.24+.56*spread);
                    var q=Spot(a,px,.5+dy);
                    double side=4*spread;
                    dc.DrawRectangle(skin.Ink,null,new Rect(q.X-side/2,q.Y-side/2,side,side));
                }
            }
        }
        void Bloom(DrawingContext dc,Rect a,double t,Rect card) {
            var center=Spot(a,.5,1);
            double height=Math.Min(center.Y-card.Top-12,a.Height*(heavy?1.69:1.34));
            double width=Math.Min(card.Width*.5-14,height*.94);
            for(int row=0;row<(heavy?2:1);row++){
                int count=row==0?13:12;
                for(int j=0;j<count;j++){
                    double side=2*j/(double)(count-1)-1;
                    double u=Stagger(t,.68*Math.Abs(side)+.32*row,.24);
                    double open=Return(u);
                    double angle=side*(.35+.7*open);
                    double scale=.35+(.65-row*.24)*open;
                    var p=new Point(center.X+Math.Sin(angle)*width*scale,center.Y-Math.Cos(angle)*height*scale);
                    var ink=row==0?skin.Accent:skin.Ink;
                    double size=open*Math.Min(heavy?11:9,width*.145);
                    if(row==0)Halo(dc,p,12,rose,.22*open);
                    Stamp(dc,petal,p,size,angle*180/Math.PI,ink);
                    if(heavy && row==0)Stamp(dc,star,At(p,angle-Math.PI/2,10*open),3.6*open,20,core);
                }
            }
        }
        // The bubbles rise on the glass edges and trace the other side of a
        // narrow oval back down. Keep the percentage clear even at three digits.
        void Bubbles(DrawingContext dc,Rect a,double t) {
            int count=heavy?26:12;
            for(int i=0;i<count;i++){
                double u=Stagger(t,(i*11%count)/(double)(count-1),.38);
                double h=Return(u);
                double y=.91-h*(.57+.068*(i%6));
                double side=i%2==0?1:-1;
                double away=Bell((y-.5)*6);
                double x=.5+side*(.24+.044*(i%4)+.07*Math.Sin(Tau*u)+.19*away);
                double r=(2.6+i%5)*Envelope(u,.24,.26)*(.86+.14*Math.Cos(Tau*2*u));
                if(r<.05)continue;
                var p=Spot(a,x,y);
                dc.DrawEllipse(Skin.Alpha(foam,.72),new Pen(Skin.Alpha(skin.Accent,.64),Math.Min(1,r)),p,r,r);
                dc.DrawEllipse(Brushes.White,null,new Point(p.X-r*.3,p.Y-r*.3),r*.26,r*.26);
            }
            if(heavy)for(int i=0;i<3;i++){
                double u=Stagger(t,i*.5,.24);
                double ripple=Return(u);
                dc.DrawEllipse(null,new Pen(Skin.Alpha(skin.Accent,.5*ripple),1.3),
                    Spot(a,.5,.055),ripple*(74-i*12),ripple*(12-i*2));
            }
        }
        static void InkMark(DrawingContext dc,Point p,Brush b,double w,double h) {
            double slant=h*.28;
            Path(dc,new[]{new Point(p.X+slant-w,p.Y-h/2),new Point(p.X+slant+w,p.Y-h/2),
                new Point(p.X-slant+w,p.Y+h/2),new Point(p.X-slant-w,p.Y+h/2)},b,null);
        }
        void Print(DrawingContext dc,Rect a,double t) {
            int count=heavy?9:5;
            for(int j=0;j<count;j++){
                double u=Stagger(t,j/(double)(count-1),.17);
                double grow=Envelope(u,.12,.15);
                double travel=Return(u);
                double x=a.X+13+(a.Width-26)*travel;
                var fill=j%2==0?skin.Accent:skin.Ink;
                InkMark(dc,new Point(x,a.Bottom-2),fill,4*grow,(heavy?18:12)*grow);
                if(heavy)InkMark(dc,new Point(a.Left+a.Right-x,a.Y-3),fill,4*grow,6*grow);
            }
        }
        void Blueprint(DrawingContext dc,Rect a,double t) {
            int count=heavy?5:2;
            for(int i=0;i<count;i++){
                double u=Stagger(t,i/(double)(count-1),.35);
                double lift=Return(u);
                double y=.773-lift*(.53-.032*i),x=57.0/138;
                double half=.36+(heavy?.044:.02)*lift;
                var plane=new[]{Spot(a,x-half,y),Spot(a,x,y-.18),Spot(a,x+half,y),Spot(a,x,y+.18)};
                double level=Envelope(u,.2,.25);
                Path(dc,plane,Skin.Alpha(blue,.24*level),new Pen(Skin.Alpha(skin.Accent,.94*level),1.6));
                if(heavy && level>.002)foreach(var p in plane){
                    double s=2.35*level;
                    dc.DrawRectangle(skin.Back,new Pen(skin.Accent,level),new Rect(p.X-s,p.Y-s,2*s,2*s));
                }
            }
        }
        void Celebrate(DrawingContext dc,Rect a,double t,int index) {
            bool stacked=meters[index].Compact;
            var pet=Meter.PetBounds(a.Width,a.Height,stacked);
            double center=a.X+pet.X+pet.Width/2;
            double scale=pet.Width/98;
            int count=heavy?16:8;
            for(int i=0;i<count;i++){
                double sign=i%2==0?1:-1;
                double u=Stagger(t,(i*5%count)/(double)(count-1),.35);
                double jump=Return(u);
                double limit=sign<0?center-a.Left+4:(stacked?a.Right:a.Left+a.Width/2)-center-9;
                double range=Math.Max(3,Math.Min(limit-36*scale,heavy?38:26));
                double dx=36*scale+range*(jump*(.56+(i%4)*.105)+.17*Math.Sin(Math.PI*u*2));
                double y=pet.Y+scale*(65-jump*(30+4*(i%7))+6*Math.Sin(Tau*u));
                var p=new Point(center+sign*dx,a.Top+y);
                var icon=heavy&&i%3!=0?star:heart;
                double size=Math.Min(1,scale)*(5+i%5)*Envelope(u,.3,.3)*(.78+.22*jump);
                Stamp(dc,icon,p,size,sign*23*Math.Sin(Tau*u),i%2==index?skin.Accent:berry);
                if(heavy)Stamp(dc,petal,new Point(p.X+sign*5,p.Y+10),size*.59,360*Travel(u),skin.Ink);
            }
        }
        void Breeze(DrawingContext dc,Rect a,double t) {
            int count=heavy?21:9;
            for(int i=0;i<count;i++){
                double u=Stagger(t,(i*5%count)/(double)(count-1),.29);
                double drift=Return(u);
                double x=.94-.61*drift*(.63+.071*(i%6));
                double y=.2+(i%6)*.112+.12*Math.Sin(Tau*u)+.055*Math.Sin(Tau*u*2+i);
                var p=Spot(a,x,y);
                var ink=i%3==1?skin.Accent:i%3==2?moss:Brushes.White;
                double angle=Travel(u)*(heavy?540:180)+i*21;
                Stamp(dc,petal,p,Envelope(u,.29,.29)*(4+i%5),angle,ink);
            }
            if(heavy)for(int j=0;j<3;j++) {
                var points=new Point[26];
                double u=Stagger(t,j*.5,.21),s=Return(u);
                for(int i=0;i<points.Length;i++){
                    double v=i/25.0;
                    points[i]=Spot(a,.96-.62*s*v,.28+j*.16+s*.068*Math.Sin(Tau*(v-u)));
                }
                Path(dc,points,null,new Pen(Skin.Alpha(Brushes.White,.87*s),1.55));
            }
        }
    }
}
