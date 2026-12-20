using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VidMK {
    internal sealed partial class Meter {
        double? frameTime;
        internal void Seek(double seconds,double phase) {
            frameTime=seconds;
            motion=true;
            SetValue(PhaseProperty,phase);
            InvalidateVisual();
        }
        internal double Intensity {get{return pressure.At(Now);}}

        // Compare drawings at the same reading and phase, changing only the high-usage layer.
        internal int[] Pixels(bool suppress=false) {
            var saved=pressure;
            try {
                if(suppress) pressure=new PressureCue();
                InvalidateVisual();UpdateLayout();
                int w=(int)Math.Ceiling(ActualWidth),h=(int)Math.Ceiling(ActualHeight);
                var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
                image.Render(this);
                int[] data=new int[w*h];
                image.CopyPixels(data,w*4,0);
                return data;
            } finally {pressure=saved;InvalidateVisual();}
        }
    }

    partial class Tests {
        static void CheckTransition() {
            var cue=new PressureCue();
            cue.Update(89.999,0,true);
            Check(cue.At(1)==0,"raw percentage");
            cue.Update(90,1,true);
            Check(cue.At(1)==0 && cue.At(1.01)<.01 && Math.Abs(cue.At(1.21)-.5)<.0001,"gentle attack");
            cue.Update(93,1.25,true);
            Check(cue.At(1.43)==1,"high samples must not restart the effect");
            cue.Update(89.9,1.5,true);
            cue.Update(90,1.75,true);
            Check(cue.At(1.75)==1,"short dip at threshold");
            cue.Update(89.9,2,true);
            cue.Update(89.8,2.25,true);
            Check(cue.At(2.45)==1 && Math.Abs(cue.At(2.76)-.5)<.0001,"smooth recovery");
            double midway=cue.At(2.84);
            cue.Update(95,2.84,true);
            Check(midway==cue.At(2.84) && cue.At(3.3)==1,"reverse without a jump");
            cue.Update(0,3.5,true);
            Check(cue.At(4.56)<.01 && cue.At(4.58)==0,"return to baseline");
            cue.Update(100,5,false);
            Check(cue.At(5)==1,"motion off still has a visual cue");
            cue.Update(null,6,true);
            Check(cue.At(6)==0,"clear missing data");
        }

        static void PressureReadings(Panel p,GpuSample gpu,double ram,double video) {
            p.Display(new Memory {Total=31.2,Available=31.2*(100-ram)/100,Committed=41.6,Limit=83.2});
            gpu.Dedicated=gpu.Card.Total*video/100;
            p.DisplayGpu(gpu);
            p.Get<TextBlock>("Policy").Visibility=Visibility.Collapsed;
            p.Get<TextBlock>("FrameValue").Text="16.7 ms";
            p.Get<TextBlock>("Live").Text="12:00:00  ·  实时监测";
        }

        static void CheckPressure(bool export) {
            CheckTransition();
            GpuSample gpu;
            var p=ReferencePanel(out gpu);
            var a=(Meter)p.Get<Border>("RamChart").Child;
            var b=(Meter)p.Get<Border>("VideoChart").Child;
            var root=(FrameworkElement)p.Window.Content;
            var picker=p.Get<ComboBox>("Skin");
            var layer=p.Get<Canvas>("Page").Children.OfType<OptimizationArt>().Single();
            var message=p.Get<CheckBox>("SystemAlerts");
            message.IsChecked=true;
            gpu.Load=100;
            PressureReadings(p,gpu,90,89.999);
            Check(a.Intensity==1 && b.Intensity==0,"RAM independent of GPU load and VRAM");
            PressureReadings(p,gpu,69,90);
            Check(a.Intensity==0 && b.Intensity==1,"VRAM independent of RAM");
            Check(p.NotificationCount==0 && p.Get<Border>("VideoWarning").Visibility!=Visibility.Visible,
                "a high gauge must not send an alert below 95%");
            Check(AutomationProperties.GetHelpText(p.Get<Border>("VideoPanel")).Contains("占用较高") &&
                !AutomationProperties.GetHelpText(p.Get<Border>("RamPanel")).Contains("占用较高"),"accessible pressure hint");
            message.IsChecked=false;
            PressureReadings(p,gpu,96,96);
            Check(a.Intensity==1 && b.Intensity==1 && p.NotificationCount==0 &&
                p.Get<Border>("VideoWarning").Visibility==Visibility.Visible,"muting keeps gauge and in-app warning");
            p.Display(new Memory{Total=32,Available=14,Committed=79,Limit=80});
            p.DisplayGpu(null);
            Check(a.Intensity==0 && b.Intensity==0,"commit and missing video data");
            gpu.Load=78;
            var size=new Size(736,710);
            int count=0;
            foreach(var skin in Skin.All) {
                picker.SelectedItem=skin;
                a.Motion=b.Motion=false;
                PressureReadings(p,gpu,70,65);
                root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
                var fixedControls=new FrameworkElement[]{a,b,p.Get<Button>("Gentle"),p.Get<Button>("Strong"),p.Get<Canvas>("Stage")};
                var before=fixedControls.Select(x=>Bounds(x,root)).ToArray();
                PressureReadings(p,gpu,94,92);
                a.SeedTrace(new double[]{38,36,31,33,27,29,24,22,14,16,12,7,8,4,5,3,3.6});
                b.SeedTrace(new double[]{51,48,49,44,36,39,31,32,28,22,23,21,16,14,11,7,4.8});
                root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
                Check(before.SequenceEqual(fixedControls.Select(x=>Bounds(x,root))),skin.Id+" pressure shifted layout");
                foreach(var meter in new[]{a,b}) {
                    string name=skin.Id+(meter==a?" RAM":" VRAM");
                    Check(meter.Intensity==1 && !meter.Motion && !meter.HasAnimatedProperties,name+" still frame");
                    var still=meter.Pixels();
                    Check(still.SequenceEqual(meter.Pixels()),name+" moving with motion off");
                    meter.Seek(100+(int)skin.Id,.129);
                    var high=meter.Pixels();
                    int changed=high.Where((color,i)=>color!=still[i]).Count();
                    var normal=meter.Pixels(true);
                    Check(changed>10 && high.Where((color,i)=>color!=normal[i]).Count()>20,name+" ineffective cue");
                    meter.Seek(100+(int)skin.Id,0);
                    var start=meter.Pixels();
                    meter.Seek(100+(int)skin.Id,1);
                    var end=meter.Pixels();
                    Check(start.Where((color,i)=>color!=end[i]).Count()<start.Length*.01,name+" cycle seam");
                    meter.Seek(100+(int)skin.Id,.313);
                    count++;
                }
                if(export) {
                    Render(p,"pressure-"+skin.Id,736,710,1);
                    foreach(bool strong in new[]{false,true}) {
                        layer.Illustrate(strong,.32);
                        Render(p,"pressure-action-"+skin.Id+(strong?"-strong":"-gentle"),736,710,1);
                        Check(a.Intensity==1 && b.Intensity==1 && !layer.IsHitTestVisible,skin.Id+" pressure + action");
                        layer.ClearIllustration();
                    }
                    Render(p,"pressure-small-"+skin.Id,484,351,1.25);
                    Render(p,"pressure-wide-"+skin.Id,992,645,1.5);
                    a.Motion=b.Motion=false;
                    PressureReadings(p,gpu,100,100);
                    Render(p,"pressure-max-"+skin.Id,484,351,1);
                }
            }
            Console.WriteLine("PASS 90% entry, smooth reversals, independent RAM/VRAM, missing data, {0} live and still gauges",count);
        }
    }
}
