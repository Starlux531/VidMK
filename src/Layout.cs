using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VidMK {
    internal partial class Panel {
        static void Place(FrameworkElement item,Rect r) {
            Canvas.SetLeft(item,r.X);Canvas.SetTop(item,r.Y);
            item.Width=r.Width;item.Height=r.Height;
        }
        void Place(string name,Rect r) { Place(Get<FrameworkElement>(name),r); }
        static double Part(double available,double ratio) { return Math.Round(available*ratio/(1+ratio)); }
        static Rect Area(double x,double y,double w,double h) {return new Rect(x,y,Math.Max(1,w),Math.Max(1,h));}

        static double ClampSize(double value,double low,double high) {
            return Math.Max(low,Math.Min(high,value));
        }

        // Only window dimensions and theme determine the dashboard bounds.
        // Transient text is measured on its own canvas, never by the outer grid.
        void LayoutSkin() {
            if(currentSkin==null)return;
            var shell=Get<Grid>("Shell");
            double width=shell.ActualWidth,height=shell.ActualHeight;
            if(width<415 || height<160)return;
            var id=currentSkin.Id;
            bool tiny=width<646,large=width>=846;
            double margin=large?25:tiny?16:18;
            if(id==Look.Phosphor)margin=21;
            if(id==Look.Candy || id==Look.Press)margin=tiny?16:24;
            if(id==Look.Rouge)margin=tiny?21:30;
            Header(width,margin,large,tiny);
            double bottom=ClampSize((height-370)/25+4,4,16);
            Get<StackPanel>("Footer").Margin=new Thickness(margin,6,margin,bottom);
            FitFooter(width-2*margin);

            var stage=Get<Canvas>("Stage");
            if(stage.ActualWidth<410 || stage.ActualHeight<100)return;
            var board=Get<Canvas>("Page");
            // Reflow at native size first. Only scale the whole group for very small
            // work areas, or when both dimensions leave enough room for larger type.
            double scale=Math.Min(stage.ActualHeight/348,Math.Max(1,
                Math.Min(stage.ActualWidth/815,stage.ActualHeight/680)));
            var zoom=board.LayoutTransform as ScaleTransform;
            if(scale==1)board.LayoutTransform=Transform.Identity;
            else if(zoom==null || zoom.ScaleX!=scale)board.LayoutTransform=new ScaleTransform(scale,scale);
            double actual=Math.Floor(stage.ActualWidth/scale);
            double h=Math.Floor(stage.ActualHeight/scale);
            board.Width=actual;board.Height=h;
            bool small=actual<646,wide=actual>=846;
            double inset=Math.Round(margin/scale);
            double space=actual-2*inset;
            double gap=ClampSize(Math.Round((h-348)*.04+8),8,26);
            double colGap=wide?22:small?12:16;
            double half=(space-colGap)/2;
            var plate=Get<Border>("SharedPlate");
            var rule=Get<Border>("Rule");
            var fine=Get<Border>("FineRule");
            var jewel=Get<Border>("Jewel");
            var dashes=Get<Rectangle>("Dashes");
            plate.Visibility=rule.Visibility=fine.Visibility=jewel.Visibility=dashes.Visibility=Visibility.Collapsed;
            plate.Background=rule.Background=fine.Background=null;
            plate.BorderThickness=new Thickness(0);plate.CornerRadius=new CornerRadius(0);
            bool tide=id==Look.Tide, pine=id==Look.Pine, press=id==Look.Press;
            bool console=id==Look.Phosphor,forge=id==Look.Forge,plan=id==Look.Plan;
            bool orbit=id==Look.Orbit,aqua=id==Look.Aqua,deco=id==Look.Rouge;
            bool framed=forge||plan||console;
            bool vertical=small && h>=660;
            bool side=!small && h>=445 && (tide||press||pine||aqua||deco);
            bool splitControls=!small && (tide || pine || forge || plan);
            double end=h-8;
            double buttonH=ClampSize(Math.Round(39+(h-348)*.044),39,65);
            Rect ram,video,focus,rank,actions,settings;
            if(splitControls) {
                double line=half<412?Math.Max(61,buttonH):buttonH;
                var left=Area(inset,end-line,half,line);
                var right=Area(left.Right+colGap,left.Top,half,line);
                actions=forge||plan?right:left;
                settings=forge||plan?left:right;
            } else if(press||console||aqua||forge||plan) {
                actions=Area(inset,end-buttonH,space,buttonH);
                settings=Area(inset,actions.Top-gap-34,space,34);
            } else {
                settings=Area(inset,end-34,space,34);
                actions=Area(inset,settings.Top-gap-buttonH,space,buttonH);
            }
            double area=Math.Min(settings.Top,actions.Top)-gap;
            if(side) {
                // These skins pair a graph column with a process column.
                double left=Part(space-colGap,tide?1.38:deco?1.10:wide?1.4:1.15);
                if(aqua||deco) {
                    ram=Area(inset,0,(left-12)/2,area);
                    video=Area(ram.Right+12,0,ram.Width,area);
                } else {
                    ram=Area(inset,0,left,(area-gap)/2);
                    video=Area(inset,ram.Bottom+gap,left,ram.Height);
                }
                double rx=inset+left+colGap,rw=space-left-colGap;
                if(press)Rule(rule,Area(rx-colGap/2,0,1,area),currentSkin.Ink);
                double fh=Math.Round((area-gap)*(tide||aqua?.5:.44));
                focus=Area(rx,0,rw,fh);
                rank=Area(rx,fh+gap,rw,area-gap-fh);
                if(deco||pine)Rule(fine,Area(rx,fh+gap/2,rw,1),currentSkin.Hair);
                if(deco)Ornament(rule,jewel,inset,area+gap/2,space);
                if(pine)Rule(rule,Area(inset,area+gap/2,space,1),currentSkin.Hair);
            } else {
                double trim=framed?ClampSize((h-348)*.068,0,15):0;
                double pool=area-gap-2*trim-(vertical?gap:0);
                // Reserve room for the selector and five rows before growing the artwork.
                double ratio=vertical?(aqua||tide?.52:console?.37:.46):
                    console?.44:orbit&&!wide?.59:plan?.47:.53;
                double upper=Math.Round(ClampSize(pool*ratio,118,pool-(vertical?252:126)));
                double top=upper+gap;
                if((console && upper>=148) || (vertical && (tide||press||pine))) {
                    double mid=Math.Min(14,gap);
                    ram=Area(inset,0,space,(upper-mid)/2);
                    video=Area(inset,ram.Bottom+mid,space,ram.Height);
                } else {
                    double sep=plan?0:forge?6:colGap;
                    ram=Area(inset,0,(space-sep)/2,upper);
                    video=Area(ram.Right+sep,0,ram.Width,upper);
                }
                if(framed)Shared(Area(inset,top,space,area-top),id);
                double padding=framed?(small?9:15):0;
                double x=inset+padding,y=top+trim;
                double free=space-2*padding,rows=area-top-2*trim;
                if(vertical) {
                    double fh=Math.Round((rows-gap)*.46);
                    if(plan||console) {
                        rank=Area(x,y,free,rows-gap-fh);
                        focus=Area(x,rank.Bottom+gap,free,fh);
                    } else {
                        focus=Area(x,y,free,fh);
                        rank=Area(x,focus.Bottom+gap,free,rows-gap-fh);
                    }
                } else {
                    var a=Area(x,y,(free-colGap)/2,rows);
                    var b=Area(a.Right+colGap,y,a.Width,rows);
                    focus=console||plan?b:a;
                    rank=console||plan?a:b;
                }
            }
            Place("RamPanel",ram);Place("VideoPanel",video);
            ramCard.Layout(ram.Size,actual,wide,small);
            videoCard.Layout(video.Size,actual,wide,small);
            StyleDataPanel("TargetPanel",focus,small);
            StyleDataPanel("RankPanel",rank,small);
            double opGap=orbit?16:10;
            var first=Area(actions.Left,actions.Top,(actions.Width-opGap)/2,actions.Height);
            var second=Area(first.Right+opGap,actions.Top,first.Width,actions.Height);
            Place("Gentle",first);Place("Strong",second);
            ArrangeModes(settings);
            PositionNotice(width,margin,stage.ActualHeight,Math.Min(settings.Top,actions.Top)*scale);
            foreach(string key in new[]{"Gentle","Strong"}) {
                var label=Get<TextBlock>(key+"Label");
                label.MaxWidth=Math.Max(55,first.Width-(console?57:42));
                label.TextTrimming=TextTrimming.CharacterEllipsis;
                label.FontSize=first.Width<180?14:15;
            }
            Place(feedback,Area(0,0,actual,h));
            feedback.ArrangeArt(ram,video,first,second,ramCard.GraphRect,videoCard.GraphRect);
        }
        double Header(double width,double padding,bool wide,bool small) {
            var skin=currentSkin;
            Look id=skin.Id;
            bool forge=id==Look.Forge, terminal=id==Look.Phosphor, deco=id==Look.Rouge;
            double h=forge?(wide?83:79):terminal?70:deco?92:id==Look.Press?84:
                id==Look.Candy?72:id==Look.Tide?(wide?71:65):id==Look.Plan?(wide?68:64):(wide?68:64);
            double y=forge?(wide?38:34):terminal?37:deco?41:id==Look.Press?39:id==Look.Candy?38:wide?38:34;
            if(small && id==Look.Plan)h=63;
            var banner=Get<Canvas>("Banner");
            var availableHeight=Get<Grid>("Shell").ActualHeight;
            double spread=ClampSize((availableHeight-410)/240,0,1);
            h=Math.Round(h*spread+(1-spread)*(deco?67:forge||id==Look.Press?61:52));
            y=Math.Round(y*spread+(1-spread)*25);
            banner.Height=h;
            var shell=Get<Grid>("Shell");
            if((backgroundSkin!=skin || backgroundW!=width || backgroundH!=shell.ActualHeight) && shell.ActualHeight>0) {
                backgroundSkin=skin; backgroundW=width; backgroundH=shell.ActualHeight;
                Window.Resources["Backdrop"]=skin.Background(width,backgroundH);
            }
            var logo=Get<TextBlock>("Logo");
            logo.Text=terminal?"> VidMK_":"VidMK";
            logo.FontSize=forge?22:terminal?(small?17:19):deco?32:id==Look.Press?(small?32:38):id==Look.Pine||id==Look.Candy?28:23;
            Get<TextBlock>("Monitor").Visibility=Show(forge&&(!small||width>=514));
            var ident=Get<StackPanel>("Wordmark");
            ident.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            double x=padding+(terminal?13:0);
            double logoWidth=Math.Ceiling(ident.DesiredSize.Width);
            bool center=deco&&!small;
            Canvas.SetLeft(ident,center?(width-logoWidth)/2:x);
            Canvas.SetTop(ident,y-ident.DesiredSize.Height/2);
            Canvas.SetLeft(Get<StackPanel>("Brand"),center?padding:x+logoWidth+(small?11:19));
            Canvas.SetTop(Get<StackPanel>("Brand"),y-16.5);
            Place("BannerFill",Area(padding,y-19,width-2*padding,38));
            var tools=Get<StackPanel>("HeaderTools");
            Canvas.SetTop(tools,y-15);
            bool stripe=forge&&width>=816;
            Canvas.SetRight(tools,padding+(stripe?124:terminal?13:0));
            var stripes=Get<Border>("Stripes");
            stripes.Visibility=Show(stripe);
            Canvas.SetRight(stripes,padding);Canvas.SetTop(stripes,y-8.5);
            var lang=Get<ComboBox>("Language");
            var clockPanel=Get<StackPanel>("Clock");
            var skinLabel=Get<TextBlock>("SkinCaption");
            var brand=Get<StackPanel>("Brand");
            brand.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            double anchor=center?Canvas.GetLeft(ident)+logoWidth:Canvas.GetLeft(brand)+brand.DesiredSize.Width;
            double room=width-Canvas.GetRight(tools)-anchor-7;
            motion.Margin=new Thickness(0,0,small?6:10,0);
            motion.FontSize=small?11:12;
            motion.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            double free=room-motion.DesiredSize.Width;
            lang.Tag=free<220?"CompactLanguage":"Language";
            lang.Width=free<220?54:76;
            free-=lang.Width+6;
            bool compact=free<152;
            skins.Tag=free<76?"SwatchOnly":compact?"CompactSkin":null;
            skins.Width=free<76?46:Math.Min(compact?116:156,free);
            free-=skins.Width;
            skinLabel.Visibility=Visibility.Visible;
            skinLabel.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            skinLabel.Visibility=Show(free>=skinLabel.DesiredSize.Width+4);
            if(skinLabel.Visibility==Visibility.Visible)free-=skinLabel.DesiredSize.Width;
            clockPanel.Visibility=Show(free>=clockPanel.Width+20 && width>=(deco?930:id==Look.Press?890:740));
            var caption=Get<TextBlock>("PressCaption");
            tools.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            double available=Canvas.GetLeft(brand)+brand.DesiredSize.Width+10;
            double middle=width-Canvas.GetRight(tools)-tools.DesiredSize.Width-10-available;
            caption.Visibility=Show(id==Look.Press && middle>=162);
            double captionWidth=Math.Min(middle,186);
            double captionStart=Math.Max(available,Math.Min((width-captionWidth)/2,available+middle-captionWidth));
            Place(caption,Area(captionStart,y-10,captionWidth,20));
            var top=Get<Border>("TopRule");
            var jewel=Get<Border>("TopJewel");
            top.Visibility=jewel.Visibility=Visibility.Collapsed;
            if(forge || id==Look.Press) {
                top.Visibility=Visibility.Visible;
                Place(top,Area(padding,h-(forge?14:15),width-2*padding,forge?3:4));
            } else if(deco) Ornament(top,jewel,padding,h-14,width-2*padding);
            return h;
        }
        Skin backgroundSkin;
        double backgroundW,backgroundH;
        static void Rule(Border bar,Rect box,Brush ink) {
            Place(bar,box);bar.Background=ink;bar.Visibility=Visibility.Visible;
        }
        void Ornament(Border bar,Border jewel,double x,double y,double width) {
            Rule(bar,Area(x,y,width,1),currentSkin.Flourish());
            Place(jewel,Area(x+width/2-31,y-9,62,19));jewel.Visibility=Visibility.Visible;
        }
        void Shared(Rect r,Look id) {
            if(id==Look.Phosphor) {
                var outline=Get<Rectangle>("Dashes");
                outline.Visibility=Visibility.Visible;Place(outline,r);return;
            }
            var b=Get<Border>("SharedPlate");
            Place(b,r);b.Visibility=Visibility.Visible;
            b.BorderThickness=id==Look.Plan?new Thickness(1):new Thickness(0,1,0,0);
            b.BorderBrush=id==Look.Plan?currentSkin.Tone:Skin.Paint("695943");
            b.CornerRadius=new CornerRadius(id==Look.Plan?0:6);
            b.Background=id==Look.Plan?(Brush)Skin.Paint("B3FDFDFF"):Skin.Linear("3C352D","2D2823",90);
        }
        void StyleDataPanel(string name,Rect rect,bool small) {
            var b=Get<Border>(name);
            var s=currentSkin;
            var id=s.Id;
            bool card=id==Look.Candy || id==Look.Orbit || id==Look.Aqua || id==Look.Tide;
            double pad=card?(id==Look.Candy?15:id==Look.Aqua?16:18):0;
            pad=Math.Min(pad,Math.Max(7,(rect.Width-215)/2));
            b.Padding=new Thickness(pad,0,pad,0);
            b.CornerRadius=new CornerRadius(id==Look.Orbit?18:s.Radius);
            b.BorderThickness=new Thickness(id==Look.Candy?2:id==Look.Orbit?1:0);
            b.BorderBrush=id==Look.Orbit?Skin.Paint("25E5AFFF"):s.Ink;
            b.Background=id==Look.Orbit?Skin.Paint("E8281835"):id==Look.Aqua?Skin.Paint("BFFAFFFF"):
                card?s.Surface:Brushes.Transparent;
            b.Effect=id==Look.Candy?Shadow(0,5,307,s.Ink.Color,1):
                id==Look.Aqua?Shadow(23,7,270,Skin.Paint("093F42").Color,.07):null;
            Place(b,rect);
            double width=rect.Width-2*pad-b.BorderThickness.Left*2;
            double height=rect.Height-b.BorderThickness.Top*2;
            if(name=="RankPanel")ranking.Layout(width,height);
            else {
                var selector=Get<ComboBox>("Target");
                double extra=ClampSize((height-133)*.19,0,35);
                selector.Margin=new Thickness(0,Math.Round(5+extra),0,Math.Round(5+extra));
                selector.Height=Math.Round(ClampSize(30+extra*.48,30,46));
                selector.FontSize=width<228?12:Math.Min(16,13+Math.Floor(extra/10));
                double fs=width<220?16:Math.Min(21,18+Math.Floor(extra/9));
                Get<TextBlock>("TargetMemory").FontSize=Get<TextBlock>("FrameValue").FontSize=fs;
                var frame=Get<CheckBox>("FrameCheck");
                frame.Content=" "+L.T("帧间隔");
                frame.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
                if(frame.DesiredSize.Width+55>(width-7)/2)frame.Content=" ms";
            }
        }
        void FitFooter(double width) {
            var controls=new Control[]{Get<ToggleButton>("Exclusions"),Get<CheckBox>("SystemAlerts"),
                Get<CheckBox>("LaunchAtLogin"),Get<CheckBox>("Record")};
            // Reserve a stable slot for two warnings, also with longer translations.
            for(int i=0;i<4;i++) {
                controls[3].SetCurrentValue(ContentControl.ContentProperty,i==3?" CSV":" "+L.T("记录 CSV"));
                double used=0;
                foreach(var item in controls) {
                    item.Margin=new Thickness(item==controls[0]?0:i==0?12:i==1?6:4,0,0,0);
                    item.FontSize=i>=2?11:12;
                    item.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
                    used+=item.DesiredSize.Width;
                }
                if(used<=width-140)break;
            }
        }
        void ArrangeModes(Rect rect) {
            bool split=rect.Width<412 && rect.Height>=60;
            double mode=currentSkin.Font=="Consolas"?242:234;
            var title=Get<TextBlock>("AutoTitle");
            title.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            double tabWidth=Math.Max(38,(mode-title.DesiredSize.Width-6)/3);
            foreach(string name in new[]{"Off","AutoGentle","AutoStrong"}) {
                var option=Get<RadioButton>(name);
                option.FontSize=13;
                option.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
                if(option.DesiredSize.Width+3>tabWidth)option.FontSize=Math.Max(10,Math.Floor(13*tabWidth/(option.DesiredSize.Width+3)));
            }
            double y=split?rect.Y:rect.Y+(rect.Height-34)/2;
            Place("Modes",Area(rect.X,y,mode,34));
            if(split) Place("LimitField",Area(rect.X,rect.Bottom-23,rect.Width,26));
            else Place("LimitField",Area(rect.X+mode+16,y+4,rect.Width-mode-16,26));
        }
    }
}
