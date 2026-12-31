using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace VidMK {
    // The chart and labels have independent lifetimes. A 60 Hz drawing never
    // recreates the text or changes a measurement, and a skin change keeps the history.
    internal sealed class MetricCard {
        readonly Window owner;
        readonly Border host,frame,plot;
        readonly Canvas surface=new Canvas();
        readonly Meter meter;
        readonly TextBlock title,kind,number,unit,total,pct,first,second,time;
        readonly Run firstLabel=new Run(),firstValue=new Run(),secondLabel=new Run(),secondValue=new Run();
        readonly bool video;
        Skin skin;
        string value="—",capacity="",detail1="—",detail2="—";
        double? percent;
        double w,h,viewport;
        bool compact,wide,horizontal;
        public Rect GraphRect {get;private set;}
        static readonly FontFamily body=new FontFamily("Segoe UI, Microsoft YaHei UI"),
            mono=new FontFamily("Consolas, Microsoft YaHei UI"),serif=new FontFamily("Georgia, Microsoft YaHei UI");

        public MetricCard(Window window,Border parent,Meter art,bool isVideo) {
            owner=window;host=parent;meter=art;video=isVideo;
            host.Child=surface;
            frame=new Border {IsHitTestVisible=false};
            surface.Children.Add(frame);
            plot=new Border {Child=meter,IsHitTestVisible=false};
            surface.Children.Add(plot);
            owner.RegisterName(video?"VideoChart":"RamChart",plot);
            title=Text(L.T(video?"专用显存":"物理内存"));
            kind=Text(video?"VRAM":"RAM");
            number=Text("—",video?"Video":"Used");
            total=Text("",video?"VideoTotal":"Physical");
            unit=Text("GiB");
            pct=Text("—");
            first=Text("",video?"Shared":"Available"); second=Text("",video?"GpuLoad":"Commit");
            first.Inlines.Add(firstLabel);first.Inlines.Add(firstValue);
            second.Inlines.Add(secondLabel);second.Inlines.Add(secondValue);
            time=Text(L.T("最近 60 秒"));
        }
        TextBlock Text(string value,string name=null) {
            var item=new TextBlock {Text=value,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,
                VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false};
            surface.Children.Add(item);
            if(name!=null) owner.RegisterName(name,item);
            return item;
        }
        public void Read(double? used,double? size,double? percentUsed,string a,string b,string hint) {
            meter.Sample(percentUsed);
            string current=used.HasValue?used.Value.ToString("F2"):"—";
            string limit=size.HasValue&&size.Value>0?size.Value.ToString("F1"):"";
            double? p=percentUsed.HasValue?(double?)Math.Round(percentUsed.Value):null;
            if(percentUsed>=PressureCue.Threshold)
                hint=L.T(video?"专用显存":"物理内存")+" · "+L.T("占用较高")+" (≥ "+PressureCue.Threshold+"%)\n"+hint;
            if((host.ToolTip as string)!=hint) {
                host.ToolTip=hint;
                AutomationProperties.SetHelpText(host,hint);
            }
            if(current==value && capacity==limit && percent==p && a==detail1 && b==detail2) return;
            value=current;capacity=limit;percent=p;detail1=a;detail2=b;
            WriteText();
        }
        public void Use(Skin s) {
            skin=s; meter.Use(s);
            Set(title,L.T(video?"专用显存":"物理内存"));
            Set(time,L.T("最近 60 秒"));
            Set(kind,video?"VRAM":"RAM");
            var id=s.Id;
            frame.Effect=null; frame.Background=null;frame.BorderBrush=null;
            frame.BorderThickness=new Thickness(0);
            frame.CornerRadius=new CornerRadius(s.Radius);
            switch(id) {
                case Look.Tide: break;
                case Look.Forge:
                    frame.Background=Skin.Paint("100F0D");
                    frame.BorderBrush=Skin.Paint("4C3D2A");frame.BorderThickness=new Thickness(1);
                    frame.CornerRadius=new CornerRadius(5);break;
                case Look.Candy:
                    frame.Background=s.Well;frame.BorderBrush=s.Ink;frame.BorderThickness=new Thickness(2);
                    frame.Effect=new DropShadowEffect {Color=s.Ink.Color,Direction=307,ShadowDepth=5,BlurRadius=0,Opacity=1};break;
                case Look.Pine: frame.Background=Skin.Paint("F1F5E7");break;
                case Look.Rouge:
                    frame.Background=Skin.Linear("359D3633","009D3633",90);
                    frame.BorderBrush=Skin.Paint("40FFA999");frame.BorderThickness=new Thickness(1);
                    break;
                case Look.Aqua:
                    frame.Background=Skin.Paint("9CF5FFFF");frame.BorderBrush=Skin.Paint("D9FFFFFF");
                    frame.CornerRadius=new CornerRadius(27);frame.BorderThickness=new Thickness(1);break;
                case Look.Plan:
                    frame.BorderBrush=s.Accent;frame.CornerRadius=new CornerRadius(0);
                    frame.BorderThickness=new Thickness(video?1:0,1,0,1);break;
                case Look.Press:
                    frame.BorderBrush=s.Ink;frame.BorderThickness=new Thickness(0,0,0,1);break;
            }
            WriteText();
        }
        static void Set(TextBlock t,string s) {if(t.Text!=s)t.Text=s;}
        static void Set(Run t,string s) {if(t.Text!=s)t.Text=s;}
        void WriteText() {
            Look id=skin.Id;
            bool fraction=horizontal || id==Look.Forge || id==Look.Phosphor || id==Look.Rouge || id==Look.Orbit || id==Look.Plan;
            string suffix=value=="—"?"":" GiB";
            Set(number,fraction?value+(capacity==""?"":" / "+capacity)+suffix:id==Look.Press?value+suffix:value);
            Set(unit,suffix.Length==0?"":"GiB");
            Set(total,capacity==""?"":(id==Look.Tide?"/ ":L.T("共")+" ")+capacity+" GiB");
            Set(pct,percent.HasValue?percent.Value.ToString("F0")+"%":"—");
            Set(firstLabel,(!horizontal&&id==Look.Pine&&capacity!=""?L.T("共")+" "+capacity+" GiB　":"")+L.T(video?"共享":"可用")+" ");
            Set(firstValue,detail1);
            Set(secondLabel,L.T(video?"GPU 负载":"提交")+" ");
            Set(secondValue,detail2);
            if(w>0) ArrangeText();
        }
        static void Place(FrameworkElement item,Rect box) {
            Canvas.SetLeft(item,box.Left);Canvas.SetTop(item,box.Top);
            item.Width=box.Width;item.Height=box.Height;
        }
        static void Box(FrameworkElement item,double x,double y,double width,double height) {
            Place(item,new Rect(x,y,Math.Max(1,width),Math.Max(1,height)));
        }
        void Chart(double x,double y,double width,double height) {
            GraphRect=new Rect(x,y,Math.Max(1,width),Math.Max(1,height));
            Place(plot,GraphRect);
        }
        void Style(TextBlock t,Brush fill,FontFamily font,double size,FontWeight weight) {
            t.FontSize=size; t.FontWeight=weight;t.Foreground=fill;t.FontFamily=font;
            t.FontStyle=FontStyles.Normal; t.TextAlignment=TextAlignment.Left;
        }
        static double Natural(TextBlock item) {
            item.Visibility=Visibility.Visible;
            item.Width=Double.NaN;item.Height=Double.NaN;
            item.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            return Math.Ceiling(item.DesiredSize.Width);
        }
        // Align by the vertical centre of the line box, independently of the font's ascent.
        void Put(TextBlock item,double x,double centre,double available,TextAlignment align=TextAlignment.Left) {
            item.Visibility=Visibility.Visible;
            item.TextAlignment=align;
            double width=Natural(item);
            if(width>available+1 && item.FontSize>11) {
                item.FontSize=Math.Max(11,Math.Floor(available*item.FontSize/width*2)/2);
                Natural(item);
            }
            Box(item,x,centre-item.DesiredSize.Height/2,available,item.DesiredSize.Height+1);
        }
        void Tag(double x,double y,bool center=false,bool abbr=true) {
            if(title.Text==kind.Text)abbr=false;
            double tw=Natural(title)+2,kw=abbr?Natural(kind)+2:0;
            if(center)x=(w-tw-(abbr?kw+8:0))/2;
            Put(title,x,y,tw);
            if(abbr) Put(kind,x+tw+8,y+1,kw);
        }
        void Mini(double x,double y,double available,bool centered=false) {
            double length1=Natural(first)+2,length2=Natural(second)+2;
            if(length1+length2+8>available) {
                first.FontSize=second.FontSize=11;
                length1=Natural(first)+2;length2=Natural(second)+2;
            }
            if(length1+length2+3>available) {
                Put(first,x,y-8,available,TextAlignment.Center);
                Put(second,x,y+7,available,TextAlignment.Center);
                return;
            }
            if(centered) {
                double pad=Math.Max(0,(available-length1-length2-14)/2);
                x+=pad;available-=2*pad;
            }
            Put(first,x,y,length1);
            Put(second,x+available-length2,y,length2,TextAlignment.Right);
        }
        double Amount(double x,double y,double available,double size,bool center) {
            number.FontSize=size;
            double nw=Natural(number)+1,uw=Natural(unit)+1;
            if(nw+uw+6>available) {
                number.FontSize=Math.Max(15,Math.Floor(size*(available-uw-6)/nw));
                nw=Natural(number)+1;
            }
            if(center)x+=Math.Max(0,(available-nw-uw-5)/2);
            Put(number,x,y,nw);
            Put(unit,x+nw+4,y+number.FontSize*.255,uw);
            return x+nw+uw+4;
        }
        public void Layout(Size size,double width,bool large,bool small) {
            w=size.Width;h=size.Height;viewport=width;wide=large;compact=small;
            Look id=skin.Id;
            bool before=horizontal;
            horizontal=id==Look.Rouge?h<233:id==Look.Aqua?h<300:id==Look.Tide?h<146||w<300:
                id==Look.Pine?h<130||w<292:id==Look.Press?h<132||w<292:
                id==Look.Forge?h<(small?207:187):id==Look.Plan?h<(small?256:145):
                id==Look.Orbit?h<247||wide:id==Look.Phosphor && (w<viewport*.55 || w<437 || h<73);
            Box(frame,0,0,w,h);
            if(skin.Id==Look.Tide) frame.Background=Skin.Linear("183963","0E2341",22,w/h);
            if(id==Look.Rouge) {
                double corner=horizontal?20:Math.Min(w/2,110);
                frame.CornerRadius=new CornerRadius(corner,corner,4,4);
            }
            meter.Compact=small;
            plot.Effect=skin.Id==Look.Aqua?new DropShadowEffect{Color=Skin.Paint("0A5353").Color,Opacity=.12,BlurRadius=18,ShadowDepth=8,Direction=270}:null;
            if(skin.Id==Look.Pine && !horizontal) {
                var mask=new LinearGradientBrush(Colors.Transparent,Colors.Black,0);
                mask.EndPoint=new Point(.58,0);mask.Freeze();
                plot.OpacityMask=mask;
                plot.Clip=new RectangleGeometry(new Rect(-10,-10,w*.62+10,h+8),7,7);
            } else {plot.OpacityMask=null;plot.Clip=null;}
            if(before!=horizontal)WriteText();else ArrangeText();
        }
        // A short card keeps its artwork and puts the readouts beside it.
        void Horizontal(Look id) {
            bool ring=id==Look.Orbit,stack=id==Look.Plan,fan=id==Look.Rouge;
            bool water=id==Look.Aqua,press=id==Look.Press,terminal=id==Look.Phosphor;
            bool dial=id==Look.Forge;
            double pad=w<260?7:13;
            double available=Math.Min(w*.5,w-133);
            double d=Math.Min(h-14,available-2*pad);
            double gw=d,gh=d;
            if(fan || terminal || dial || press) {
                gw=Math.Min(available-pad,(h-25)*(dial?2:1.5));
                gh=terminal?Math.Min(h*.32,39):dial?gw*.47:gw*.65;
            } else if(water)gw=Math.Min(d,(h-15)*.74);
            else if(stack)gh=d*128/138;
            else if(id==Look.Pine || id==Look.Tide) {
                gh=h-12;gw=available-pad;
            }
            if(press)meter.PressSize=Math.Min(62,gw*.36);
            if(dial)meter.Compact=true;
            Chart((available-gw)/2,(h-gh)/2,gw,gh);
            double x=available+4,length=w-x-pad;
            double dy=Math.Min(32,(h-18)/4.5),y=h/2-1.8*dy;
            title.FontSize=length<150?13:14;
            Put(title,x,y,length-50);
            if(!ring && !water && !dial && !press) {
                pct.FontSize=16;
                Put(pct,x+length-49,y,49,TextAlignment.Right);
            }
            number.FontSize=length<145?12:14;number.FontWeight=FontWeights.DemiBold;
            Put(number,x,y+dy*1.23,length);
            Put(first,x,y+dy*2.48,length);
            Put(second,x,y+dy*3.52,length);
        }
        void ArrangeText() {
            var s=skin;
            Look id=s.Id;
            var font=s.Font=="Consolas"?mono:body;
            foreach(var t in new[]{title,kind,number,unit,total,pct,first,second,time}) {
                t.Visibility=Visibility.Collapsed;
                Style(t,s.Sub,font,12,FontWeights.Normal);
            }
            Style(title,s.Ink,id==Look.Rouge||id==Look.Pine?serif:font,14,FontWeights.DemiBold);
            Style(kind,s.Sub,mono,12,FontWeights.Normal);
            Style(number,s.Ink,font,14,FontWeights.Normal);
            Style(pct,s.Tone,font,24,FontWeights.Bold);
            firstValue.Foreground=secondValue.Foreground=s.Ink;
            firstValue.FontWeight=secondValue.FontWeight=id==Look.Pine?FontWeights.Normal:FontWeights.DemiBold;
            if(horizontal) Horizontal(id);
            else switch(id) {
                case Look.Tide: {
                    Tag(19,27);
                    Put(time,w-130,27,111,TextAlignment.Right);
                    number.FontWeight=FontWeights.Bold;unit.FontSize=13;
                    double fs=Math.Min(Math.Min(48,viewport*.05),h*.24);
                    double center=43+fs*.54;
                    double edge=Amount(19,center,w-192,fs,false);
                    Put(total,edge+7,center+number.FontSize*.25,Math.Max(65,w-103-edge));
                    Put(pct,w-92,center,73,TextAlignment.Right);
                    double lineHeight=Math.Max(20,h-center-fs*.62-42);
                    Chart(0,h-lineHeight-37,w,lineHeight);
                    Mini(19,h-20,w-38);break;
                }
                case Look.Forge: {
                    Tag(16,22,compact);
                    number.FontSize=compact?12:13;
                    Put(number,compact?5:115,compact?43:22,compact?w-10:w-131,compact?TextAlignment.Center:TextAlignment.Right);
                    double top=compact?52:33;
                    double bottom=h-39;
                    double dw=Math.Min(w-21,(bottom-top)/.47);
                    Chart((w-dw)/2,(top+bottom-dw*.47)/2,dw,dw*.47);
                    Mini(10,h-(compact?25:23),w-20,true);break;
                }
                case Look.Phosphor: {
                    double x=w<490?76:101;
                    double dy=(h-74)/2;
                    Style(kind,s.Accent,mono,compact?15:18,FontWeights.Bold);
                    Style(title,s.Sub,body,12,FontWeights.Normal);
                    if(title.Text==kind.Text)Put(kind,0,26+dy,x-6);
                    else { Put(kind,0,16+dy,x-6);Put(title,0,38+dy,x-6); }
                    pct.FontSize=compact?22:27;
                    Put(pct,w-66,26+dy,66,TextAlignment.Right);
                    Chart(x,12+dy*.4,w-x-(compact?61:79),28+dy*1.15);
                    number.FontWeight=FontWeights.Bold;number.FontSize=12;
                    Put(number,x,60+dy*1.7,Math.Min(133,w-x-(compact?232:247)));
                    Mini(w-(compact?228:243)-2,60+dy*1.7,compact?228:243);
                    break;
                }
                case Look.Rouge: {
                    double start=(h-(compact?215:wide?257:248))/2-2;
                    double fh=compact?49.4:63.7;
                    Chart((w-(compact?76:98))/2,start,compact?76:98,fh);
                    title.FontSize=wide?16:14;
                    Put(title,4,start+fh+19,w-8,TextAlignment.Center);
                    kind.Foreground=s.Tone;Set(kind,video?(title.Text=="VRAM"?"G P U":"V R A M"):"R A M");
                    Put(kind,4,start+fh+40,w-8,TextAlignment.Center);
                    Style(pct,Skin.Paint("FFF3E8"),serif,compact?33:42,FontWeights.Normal);
                    pct.FontStyle=FontStyles.Italic;
                    double py=start+fh+(compact?68:82);
                    Put(pct,4,py,w-8,TextAlignment.Center);
                    Style(number,s.Accent,serif,wide?15:13,FontWeights.Normal);
                    double ny=py+(compact?30:42);
                    Put(number,4,ny,w-8,TextAlignment.Center);
                    first.FontSize=second.FontSize=wide?12:11;
                    Put(first,4,ny+26,w-8,TextAlignment.Center);
                    Put(second,4,ny+47,w-8,TextAlignment.Center);
                    break;
                }
                case Look.Orbit: {
                    double d=Math.Min(w-25,h-110);
                    Chart((w-d)/2,(h-106-d)/2,d,d);
                    number.FontSize=14;
                    double t=GraphRect.Bottom+19;
                    Tag(0,t,true,!compact);
                    Put(number,0,t+28,w,TextAlignment.Center);
                    Put(first,0,t+52,w,TextAlignment.Center);
                    Put(second,0,t+73,w,TextAlignment.Center);break;
                }
                case Look.Aqua: {
                    bool two=wide && w>=231;
                    double nh=wide?48:45;
                    double mh=two?17:40;
                    double glass=172+Math.Max(0,h-345)*.59;
                    double spread=(h-20-glass-nh-mh)/5-.5;
                    Tag(0,spread+10,true,false);
                    double y=2*spread+20;
                    double diameter=Math.Min(w-18,128+(glass-172)*.37);
                    Chart((w-diameter)/2,y,diameter,glass);
                    double ny=y+glass+spread;
                    number.FontWeight=FontWeights.Bold;
                    Amount(3,ny+12,w-6,wide?26:23,true);
                    Put(total,0,ny+37,w,TextAlignment.Center);
                    if(two) Mini(7,h-spread-9,w-14,true);
                    else {
                        Put(first,3,h-spread-32,w-6,TextAlignment.Center);
                        Put(second,3,h-spread-9,w-6,TextAlignment.Center);
                    }
                    break;
                }
                case Look.Press: {
                    Tag(0,10);
                    double fs=Math.Min((h-62)/.96,compact?54:Math.Min(110,Math.Max(60,viewport*.09)));
                    double cy=(h-12)/2;
                    double rowH=fs*.96+12;
                    double y=cy-rowH/2;
                    Chart(0,y,w,rowH);
                    meter.PressSize=fs;
                    number.FontWeight=FontWeights.DemiBold;
                    Put(number,w-118,y+rowH-39,118,TextAlignment.Right);
                    Put(total,w-118,y+rowH-20,118,TextAlignment.Right);
                    Mini(0,h-22,w);break;
                }
                case Look.Plan: {
                    double dw=compact?Math.Min(w-24,h-149):Math.Min(Math.Min(h-10,w-169),210);
                    double gap=Math.Max(4,(w-dw-10-130-16)/3);
                    Chart(compact?(w-dw)/2:8+gap,compact?16:(h-dw*128/138)/2,dw,dw*128/138);
                    double x=compact?0:8+dw+10+2*gap;
                    double aw=compact?w:w-x-5;
                    double t=compact?GraphRect.Bottom+19:(h-109)/2;
                    var alignment=compact?TextAlignment.Center:TextAlignment.Left;
                    Tag(x,t,compact);
                    pct.FontSize=34;
                    Put(pct,x,t+35,aw,alignment);
                    number.FontWeight=FontWeights.DemiBold;
                    Put(number,x,t+72,aw,alignment);
                    Put(first,x,t+90,aw,alignment);
                    Put(second,x,t+110,aw,alignment);
                    break;
                }
                case Look.Candy: {
                    bool stacked=h>=242 && h>w*.86;
                    meter.Compact=stacked;
                    double pad=w<280?11:17;
                    double top=Math.Min(34,h*.135);
                    Tag(pad,top,false,w>=262);
                    Style(pct,s.Ink,body,14,FontWeights.Bold);
                    Put(pct,w-pad-53,top,53,TextAlignment.Right);
                    number.FontWeight=FontWeights.ExtraBold;
                    unit.FontSize=w<270?11:13;
                    double inset=top+Math.Min(17,h*.09);
                    double axis=h-(w<305?Math.Min(23,h*.163):Math.Min(32,h*.132));
                    double bar=axis-(w<305?Math.Min(30,h*.202):Math.Min(36,19+h*.038));
                    Chart(pad,inset,w-2*pad,bar+12-inset);
                    double x=stacked?pad:w*.47,ww=w-pad-x;
                    double size=stacked?Math.Min(39,h*.098):Math.Min(Math.Min(44,h*.164),ww*.215);
                    double cy=stacked?bar-1.73*size-5:(inset+bar)*.5-size*.37;
                    Amount(x,cy,ww,size,true);
                    Put(total,x,cy+Math.Max(18,size*.86),ww,TextAlignment.Center);
                    Mini(pad,axis,w-2*pad);break;
                }
                case Look.Pine: {
                    Chart(w*.38,2,w*.62,h-2);
                    double t=h/2-45;
                    Tag(17,t);
                    number.FontFamily=unit.FontFamily=serif;
                    unit.FontSize=13;
                    double edge=Amount(17,t+36,Math.Min(170,w-98),38,false);
                    Style(pct,s.Tone,serif,16,FontWeights.Bold);
                    Put(pct,edge+7,t+44,65);
                    Put(first,17,t+67,w-33);
                    Put(second,17,t+88,w-33);break;
                }
            }
            if(pct.Visibility==Visibility.Visible) pct.Foreground=meter.Readout((SolidColorBrush)pct.Foreground);
        }
    }
}
