using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VidMK {
    partial class Tests {
        static async Task Until(Func<bool> complete,string reason,int max=7000) {
            var watch=Stopwatch.StartNew();
            while(!complete() && watch.ElapsedMilliseconds<max) await Task.Delay(15);
            Check(complete(),reason);
        }

        // Use the normal click handlers, with the memory workers replaced by a controllable promise.
        static async Task ClickAndCheck(Panel panel,OptimizationArt layer,bool global,FeedbackOutcome expected,bool toggle,bool longRun=false) {
            string name=global?"Strong":"Gentle";
            string label=global?"强力优化":"温和优化";
            string which=((Skin)panel.Get<ComboBox>("Skin").SelectedItem).Id+" "+name;
            var action=panel.Get<Button>(name);
            var held=new TaskCompletionSource<bool>();
            int calls=0;
            bool mode=false;
            panel.SimulateRelease=strong=>{calls++;mode=strong;return held.Task;};
            action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!action.IsEnabled && !panel.Get<Button>(global?"Gentle":"Strong").IsEnabled && layer.Working,which+" lock");
            await Until(()=>calls!=0,which+" not started");
            Check(mode==global && calls==1,which+" mode");
            Check(panel.Get<TextBlock>(name+"Label").Text==label+"中…",which+" progress");
            action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(calls==1,which+" reentrant");
            await Task.Delay(100);
            var scroller=panel.Get<Canvas>("Stage");
            var bottom=action.TranslatePoint(new Point(0,action.ActualHeight),scroller).Y;
            Check(bottom<=scroller.ActualHeight+.5,which+" hidden during action "+bottom+" of "+scroller.ActualHeight);
            if(toggle) {
                var motion=panel.Get<CheckBox>("Motion");
                motion.IsChecked=false;
                Check(!layer.Motion && layer.Working && !layer.HasAnimatedProperties,which+" motion off");
                panel.Get<ComboBox>("Skin").SelectedIndex=(int)Look.Orbit;
                motion.IsChecked=true;
                Check(layer.Motion && layer.Working && layer.HasAnimatedProperties,which+" resume");
                panel.Window.WindowState=WindowState.Minimized;
                await Task.Delay(140);
                Check(!layer.Motion && layer.Working,which+" paused");
                panel.Window.WindowState=WindowState.Normal;
                await Task.Delay(160);
                Check(layer.Motion && layer.Working,which+" restored");
            }
            if(longRun) {
                double last=layer.Phase;
                bool wrapped=false;
                await Until(()=>{
                    double next=layer.Phase;
                    if(last>.9 && next<.1)wrapped=true;
                    last=next;
                    return wrapped && next>.18;
                },which+" did not loop");
                Check(layer.Working && !action.IsEnabled,which+" unlocked early");
            }
            if(expected==FeedbackOutcome.Interrupted)held.SetException(new Win32Exception(1223));
            else if(expected==FeedbackOutcome.Error)held.SetException(new InvalidOperationException("controlled failure"));
            else held.SetResult(true);
            await Until(()=>!layer.Working,which+" stuck");
            Check(layer.Outcome==expected && action.IsEnabled && panel.Get<TextBlock>(name+"Label").Text==label,which+" restore");
            string status=panel.Get<TextBlock>("Status").Text;
            Check(status.Contains(expected==FeedbackOutcome.Interrupted?"已取消":expected==FeedbackOutcome.Error?"操作失败":"完成"),which+" status "+status);
            if(longRun) {
                Check(layer.HasAnimatedProperties && layer.Phase>.15,which+" interrupted landing");
                await Until(()=>!layer.HasAnimatedProperties,which+" completion did not settle");
            }
            Console.WriteLine("{0} {1} PASS",which,expected);
        }

        // Render a short sequence directly from the same WPF visuals used by the application.
        // The preview does not start monitoring, request elevation or run a memory worker.
        static void Sequence(int index,bool global) {
            const int width=736,height=710,fps=60;
            var p=ReferencePanel();
            p.Get<ComboBox>("Skin").SelectedIndex=index;
            var view=(FrameworkElement)p.Window.Content;
            view.Measure(new Size(width,height));
            view.Arrange(new Rect(0,0,width,height));
            view.UpdateLayout();
            var layer=p.Get<Canvas>("Page").Children.OfType<OptimizationArt>().Single();
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            double loop=OptimizationArt.Cycle(global);
            int count=(int)Math.Round(loop*fps/1000.0)+1;
            var pixels=new byte[width*height*3];
            var file="build/feedback-"+index+"-"+(global?1:0)+".rgb";
            using(var stream=File.Create(file)) {
                for(int frame=0;frame<count;frame++) {
                    double phase=frame/(double)(count-1);
                    layer.Illustrate(global,phase);
                    view.UpdateLayout();
                    bitmap.Clear();
                    bitmap.Render(view);
                    new FormatConvertedBitmap(bitmap,PixelFormats.Rgb24,null,0).CopyPixels(pixels,width*3,0);
                    stream.Write(pixels,0,pixels.Length);
                }
            }
            Console.WriteLine("{0} {1} {2} frames",Skin.All[index].Id,global?"strong":"gentle",count);
        }

        static void CheckEnvelope(OptimizationArt layer,bool strong,string name) {
            int width=(int)Math.Ceiling(layer.ActualWidth),height=(int)Math.Ceiling(layer.ActualHeight);
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            var pixels=new byte[width*height*4];
            Func<double,long> coverage=phase=>{
                layer.Illustrate(strong,phase);
                layer.UpdateLayout();
                bitmap.Clear();
                bitmap.Render(layer);
                bitmap.CopyPixels(pixels,width*4,0);
                long sum=0;
                for(int i=3;i<pixels.Length;i+=4)sum+=pixels[i];
                return sum;
            };
            var peak=coverage(.5);
            Check(peak>10000 && coverage(0)==0 && coverage(1)==0,name+" open seam");
            Check(coverage(.01)<peak*.1 && coverage(.99)<peak*.1,name+" abrupt edge");
        }

        static Rect Bounds(FrameworkElement item,UIElement ancestor) {
            return new Rect(item.TranslatePoint(new Point(0,0),ancestor),new Size(item.ActualWidth,item.ActualHeight));
        }
        static void CheckLayouts() {
            var p=ReferencePanel();
            var picker=p.Get<ComboBox>("Skin");
            var shell=p.Get<Grid>("Shell");
            var scroller=p.Get<Canvas>("Stage");
            int count=0,errors=0;
            var sizes=new[]{new Size(484,944),new Size(500,740),new Size(590,891),new Size(645,944),
                new Size(646,710),new Size(680,710),new Size(736,710),new Size(740,710),new Size(752,710),
                new Size(845,710),new Size(846,645),new Size(855,645),new Size(883,645),new Size(900,645),
                new Size(930,645),new Size(992,645),new Size(1024,800),new Size(1350,880),new Size(1152,475),new Size(728,1015), new Size(736,492),new Size(484,351),new Size(484,480),
                new Size(562,592),new Size(640,650),new Size(736,351),new Size(660,574),new Size(1920,1000),new Size(1070,1400),new Size(484,545),new Size(484,765),new Size(484,610),new Size(484,830),
                new Size(645,775),new Size(646,491),new Size(667,553),new Size(742,577),new Size(752,604),new Size(812,652),
                new Size(845,600),new Size(846,558),new Size(999,448),new Size(1100,351),new Size(1880,1030)};
            foreach(var skin in Skin.All) {
                picker.SelectedItem=skin;
                foreach(bool large in new[]{false,true}) {
                    p.Display(new Memory {Total=large?512:31.2,Available=large?174.3:8.74,
                        Committed=large?274.8:36.4,Limit=large?1060:83.2});
                    var gpu=new GpuSample {Card=new VideoCard {Name="NVIDIA GeForce RTX 4080 SUPER",Total=large?128:15.7},
                        Dedicated=large?121:9.58,Shared=large?104.8:.84,Load=large?100:78};
                    gpu.Apps.Add(new GpuApp {Name="图形应用 Very long name",Pid=4312,Dedicated=large?117504:8076,Shared=large?76531:530});
                    for(int j=0;j<10;j++)gpu.Apps.Add(new GpuApp {Name="应用 "+j,Pid=50000+j,Dedicated=300-j,Shared=5});
                    p.DisplayGpu(gpu);
                    p.Get<TextBlock>("Policy").Visibility=Visibility.Collapsed;
                    foreach(var size in sizes) {
                        shell.Measure(size);
                        shell.Arrange(new Rect(new Point(),size));
                        shell.UpdateLayout();
                        var page=p.Get<Canvas>("Page");
                        var tools=Bounds(p.Get<StackPanel>("HeaderTools"),shell);
                        var mark=Bounds(p.Get<StackPanel>("Wordmark"),shell);
                        var brand=Bounds(p.Get<StackPanel>("Brand"),shell);
                        Action<bool,string> validate=(ok,title)=>{
                            if(!ok) {errors++;Console.WriteLine("{0} {1} {2}",skin.Id,size,title);}
                        };
                        validate(brand.Right+2<=tools.Left && mark.Right+2<=tools.Left && !mark.IntersectsWith(brand),
                            "header collision "+brand+" / "+mark+" / "+tools);
                        validate(tools.Right<=size.Width+1,"header clipped");
                        string[] controls={"RamPanel","VideoPanel","TargetPanel","RankPanel","Modes","LimitField","Gentle","Strong"};
                        for(int i=0;i<controls.Length;i++) {
                            var a=Bounds(p.Get<FrameworkElement>(controls[i]),page);
                            validate(a.X>=0 && a.Y>=0 && a.Bottom<=page.Height+1 && a.Right<=page.Width+1,
                                "bounds "+controls[i]+" "+a+" page "+page.Height+" viewport "+page.Width);
                            for(int j=0;j<i;j++) {
                                var intersection=Rect.Intersect(a,Bounds(p.Get<FrameworkElement>(controls[j]),page));
                                validate(intersection.Width<=1 || intersection.Height<=1,controls[i]+" overlaps "+controls[j]);
                            }
                        }
                        int rows=p.Get<StackPanel>("Ranks").Children.OfType<Grid>().Count(r=>r.Visibility==Visibility.Visible);
                        validate(rows>=5 && rows<=10,"visible rows "+rows);
                        var edge=page.TranslatePoint(new Point(page.Width,page.Height),scroller);
                        validate(Math.Abs(scroller.ActualHeight-edge.Y)<3 && Math.Abs(scroller.ActualWidth-edge.X)<3,
                            "board fit "+edge+" of "+scroller.RenderSize);
                        var rail=new[]{"Modes","LimitField","Gentle","Strong"}.Max(n=>Bounds(p.Get<FrameworkElement>(n),page).Bottom);
                        validate(page.Height-rail<24 && page.Height-rail>=1,"unused bottom "+(page.Height-rail));
                        foreach(var pair in new[]{new[]{"RankContent","RankPanel"},new[]{"FocusContent","TargetPanel"}}) {
                            var outer=p.Get<Border>(pair[1]);
                            var inner=Bounds(p.Get<StackPanel>(pair[0]),outer);
                            validate(inner.Y>=-1 && inner.Bottom<=outer.ActualHeight+1,"clipped "+pair[0]+" "+inner+" of "+outer.ActualHeight);
                        }
                        foreach(string name in new[]{"RamPanel","VideoPanel"}) {
                            var box=p.Get<Border>(name);
                            var children=((Canvas)box.Child).Children.OfType<TextBlock>().Where(t=>t.Visibility==Visibility.Visible).ToArray();
                            for(int i=0;i<children.Length;i++) {
                                var a=Bounds(children[i],box);
                                validate(a.X>=-1 && a.Y>=-1 && a.Right<=box.ActualWidth+1 && a.Bottom<=box.ActualHeight+2,
                                    name+" text outside "+children[i].Text+" "+a+" of "+box.ActualWidth+"x"+box.ActualHeight);
                                for(int j=0;j<i;j++) {
                                    var b=Bounds(children[j],box);
                                    var overlap=Rect.Intersect(a,b);
                                    validate(overlap.Width<=4 || overlap.Height<=6,name+" text overlap "+children[i].Text+" "+children[j].Text+" "+overlap);
                                }
                            }
                        }
                        count++;
                    }
                }
            }
            foreach(var skin in Skin.All) {
                picker.SelectedItem=skin;
                p.Get<Border>("VideoWarning").Visibility=Visibility.Visible;
                p.Get<TextBlock>("Detail").Text="复测结果 · Memory and dedicated GPU memory sample 12.34 → 10.23 GiB";
                foreach(bool more in new[]{false,true}) {
                    p.Get<Expander>("More").IsExpanded=more;
                    foreach(var size in new[]{new Size(484,351),new Size(736,492),new Size(728,1015)}) {
                        shell.Measure(size);
                        shell.Arrange(new Rect(new Point(),size));
                        shell.UpdateLayout();
                        var page=p.Get<Canvas>("Page");
                        var end=page.TranslatePoint(new Point(page.Width,page.Height),shell);
                        var foot=p.Get<StackPanel>("Footer").TranslatePoint(new Point(),shell);
                        Check(end.Y<=foot.Y+1 && end.Y>foot.Y-11 && end.X<=size.Width+1,skin.Id+" footer "+end+" "+foot);
                        count++;
                    }
                }
                p.Get<Expander>("More").IsExpanded=false;
                p.Get<Border>("VideoWarning").Visibility=Visibility.Collapsed;
                p.Get<TextBlock>("Detail").Text="";
            }
            Check(errors==0,errors+" layout errors");
            Console.WriteLine(count+" responsive layouts, 10 skins PASS");
        }

        static int CheckFeedback() {
            var app=new Application();
            var panel=new Panel(Path.Combine("build","InteractionTest"));
            var w=panel.Window;
            w.ShowActivated=false; w.ShowInTaskbar=false;
            w.WindowStartupLocation=WindowStartupLocation.Manual;
            w.Left=-8500;w.Top=-8500;
            var picker=panel.Get<ComboBox>("Skin");
            var layer=panel.Get<Canvas>("Page").Children.OfType<OptimizationArt>().Single();
            bool started=false;
            w.ContentRendered+=async (s,e)=>{
                if(started)return;
                started=true;
                try {
                    panel.Get<CheckBox>("Motion").IsChecked=true;
                    panel.Display(Memory.Read());
                    panel.DisplayGpu(await Task.Run(()=>new GraphicsReader().Read()));
                    Check(panel.Get<RadioButton>("Off").IsChecked==true,"default off");
                    // Exercise the live WPF window, not just disconnected layout trees.
                    var normal=new Size(w.Width,w.Height);
                    foreach(var style in Skin.All) {
                        picker.SelectedItem=style;
                        // Let the skin's entrance translation settle before measuring the resize.
                        await Task.Delay(320);
                        foreach(var outer in new[]{new Size(752,531),new Size(744,1054),new Size(500,390),normal}) {
                            w.Width=outer.Width;w.Height=outer.Height;
                            await Task.Delay(65);
                            w.UpdateLayout();
                            var stage=panel.Get<Canvas>("Stage");
                            var page=panel.Get<Canvas>("Page");
                            var corner=page.TranslatePoint(new Point(page.Width,page.Height),stage);
                            Check(Math.Abs(corner.Y-stage.ActualHeight)<3 && Math.Abs(corner.X-stage.ActualWidth)<3,style.Id+" live fit "+corner+" in "+stage.RenderSize);
                            foreach(string id in new[]{"Gentle","Strong","LimitField","Modes","RankPanel","TargetPanel"}) {
                                var ctrl=panel.Get<FrameworkElement>(id);
                                var b=ctrl.TranslatePoint(new Point(ctrl.ActualWidth,ctrl.ActualHeight),stage);
                                Check(b.Y<=stage.ActualHeight+1 && b.X<=stage.ActualWidth+1,style.Id+" live bounds "+id);
                            }
                        }
                    }
                    Console.WriteLine("40 live resizes PASS");
                    Console.WriteLine("Client {0} x {1}",panel.Get<Grid>("Shell").ActualWidth,panel.Get<Grid>("Shell").ActualHeight);
                    foreach(var skin in Skin.All) {
                        picker.SelectedItem=skin;
                        await Task.Delay(300);
                        var watch=Stopwatch.StartNew();
                        var proc=Process.GetCurrentProcess();
                        double cpu=proc.TotalProcessorTime.TotalMilliseconds;
                        int frames=0;
                        layer.FrameDrawn=()=>frames++;
                        await ClickAndCheck(panel,layer,false,FeedbackOutcome.Success,false);
                        await ClickAndCheck(panel,layer,true,FeedbackOutcome.Success,false);
                        layer.FrameDrawn=null;
                        double elapsed=watch.Elapsed.TotalMilliseconds;
                        double fps=frames*1000/elapsed;
                        double cost=(proc.TotalProcessorTime.TotalMilliseconds-cpu)*100/elapsed/Environment.ProcessorCount;
                        Console.WriteLine("{0} action frames={1} fps={2:F1} CPU={3:F3}%",skin.Id,frames,fps,cost);
                        Check(fps>=30,skin.Id+" low action frame rate");
                    }
                    picker.SelectedIndex=(int)Look.Orbit;
                    await ClickAndCheck(panel,layer,true,FeedbackOutcome.Success,false,true);
                    await ClickAndCheck(panel,layer,true,FeedbackOutcome.Interrupted,true);
                    await ClickAndCheck(panel,layer,false,FeedbackOutcome.Error,false);
                    await Task.Delay(1150);
                    Check(!layer.HasAnimatedProperties,"completion clock left running");
                    panel.Get<CheckBox>("Motion").IsChecked=false;
                    foreach(var outcome in new[]{FeedbackOutcome.Partial,FeedbackOutcome.NoWork}) {
                        layer.Start(false);
                        Check(layer.Working && !layer.HasAnimatedProperties,"motion must remain off");
                        layer.Finish(outcome);
                        Check(!layer.Working && layer.Outcome==outcome && !layer.HasAnimatedProperties,"quiet outcome "+outcome);
                    }
                    Console.WriteLine("20 action states, cancellation, failure, changing skins and minimize/restore PASS");
                    app.Shutdown(0);
                } catch(Exception ex) {Console.WriteLine(ex);app.Shutdown(1);}
            };
            return app.Run(w);
        }
    }
}
