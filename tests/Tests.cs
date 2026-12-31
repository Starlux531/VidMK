using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VidMK {
    partial class Tests {
        static void Check(bool condition,string reason) {
            if (!condition) throw new Exception(reason);
        }
        static int Worker() {
            byte[] bytes=new byte[96*1024*1024];
            for (int i=0;i<bytes.Length;i+=4096) bytes[i]=123;
            Console.WriteLine("ready");
            if (!Console.In.ReadLineAsync().Wait(30000)) return 2;
            for (int i=0;i<bytes.Length;i+=4096) if (bytes[i]!=123) return 1;
            return 0;
        }
        static void CheckTrim() {
            var start=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"worker"){
                UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true, RedirectStandardOutput=true };
            using (var child=Process.Start(start))
            using (var owner=WindowsIdentity.GetCurrent()) {
                try {
                    Check(child.StandardOutput.ReadLine()=="ready","worker");
                    var protect=new Protection("a.exe，PROBE.exe;other");
                    var allow=new Protection("");
                    var result=new Result();
                    Check(!Cleaner.TryOne(child.Id,protect,owner.User,false,result),"exclusion");
                    var dry=Cleaner.Background(allow,true);
                    Console.WriteLine("Read-only scan: {0} eligible",dry.Eligible);
                    Check(dry.Done==0 && dry.Names.Contains("Probe.exe"),"preview worker");
                    child.Refresh();
                    long before=child.WorkingSet64;
                    Check(Cleaner.TryOne(child.Id,allow,owner.User,false,result) && result.Done==1,"trim");
                    Thread.Sleep(300);
                    child.Refresh();
                    long after=child.WorkingSet64;
                    Console.WriteLine("Test worker working set: {0:F2} -> {1:F2} MiB",before/1048576.0,after/1048576.0);
                    Check(before-after>64*1024*1024,"working set reduction");
                } finally {
                    child.StandardInput.WriteLine("done");
                    Check(child.WaitForExit(10000) && child.ExitCode==0,"data verification");
                }
            }
        }
        static void Render(Panel panel,string name,int width,int height,double scale) {
            var view=(FrameworkElement)panel.Window.Content;
            view.Measure(new Size(width,height));
            view.Arrange(new Rect(0,0,width,height));
            view.UpdateLayout();
            var bitmap=new RenderTargetBitmap((int)(width*scale),(int)(height*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            bitmap.Render(view);
            var file=new PngBitmapEncoder(); file.Frames.Add(BitmapFrame.Create(bitmap));
            using (var f=File.Create("build/"+name+".png")) file.Save(f);
        }
        static Panel ReferencePanel() {
            GpuSample gpu;
            return ReferencePanel(out gpu);
        }
        static Panel ReferencePanel(out GpuSample gpu) {
            var p=new Panel(Path.Combine("build","ReferenceTest"));
            p.Get<CheckBox>("Motion").IsChecked=true;
            p.Get<RadioButton>("AutoGentle").IsChecked=true;
            p.Get<TextBlock>("Policy").Visibility=Visibility.Collapsed;
            p.Get<TextBlock>("Status").Text="就绪 · 每 250 毫秒采样";
            p.Get<TextBlock>("Detail").Text="";
            p.Display(new Memory{Total=31.2,Available=8.74,Committed=36.4,Limit=83.2});
            p.Get<TextBlock>("Policy").Visibility=Visibility.Collapsed;
            gpu=new GpuSample { Card=new VideoCard{Name="NVIDIA GeForce RTX 4080 SUPER",Total=15.7},Dedicated=9.58,Shared=.84,Load=78 };
            int i=0;
            foreach(string name in new[]{"X-Plane","NVIDIA Overlay","Chrome","Discord","桌面窗口管理器"}) {
                gpu.Apps.Add(new GpuApp{Pid=i+1,Name=name,Dedicated=new double[]{8076,593,416,214,175}[i],Shared=new double[]{530,18,127,46,28}[i]});
                i++;
            }
            foreach(var name in new[]{"Windows Terminal","资源管理器","Steam","Spotify","Photos"})
                gpu.Apps.Add(new GpuApp{Pid=100+gpu.Apps.Count,Name=name,Dedicated=200-13*gpu.Apps.Count,Shared=73-5*gpu.Apps.Count});
            p.DisplayGpu(gpu);
            p.Get<TextBlock>("FrameValue").Text="16.7 ms";
            p.Get<TextBlock>("Live").Text="12:00:00  ·  实时监测";
            ((Meter)p.Get<Border>("RamChart").Child).SeedTrace(new double[]{50,49,50,49,44,46,43,36,39,37,36,37,25,27,28,22,24,29,28,22,19,16,22,24,21,22,16,20,18,18,17,21,17,19,18,18});
            ((Meter)p.Get<Border>("VideoChart").Child).SeedTrace(new double[]{47,46,39,39,42,36,33,32,38,39,32,33,34,24,23,27,28,25,20,26,27,29,23,24,22,28,26,28,25,26,24,24,19,21,23,22});
            return p;
        }
        static void CheckAlerts() {
            var folder=Path.Combine("build","AlertTests",Guid.NewGuid().ToString("N"));
            var p=new Panel(folder);
            var box=p.Get<CheckBox>("SystemAlerts");
            Check(box.IsChecked==true,"system alerts enabled by default");
            var gpu=new GpuSample {Card=new VideoCard{Name="GPU",Total=20},Dedicated=19};
            p.DisplayGpu(gpu);p.DisplayGpu(gpu);
            Check(p.NotificationCount==1,"single warning at 95%");
            gpu.Dedicated=17;p.DisplayGpu(gpu);
            box.IsChecked=false;box.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var saved=new Panel(folder);
            Check(saved.Get<CheckBox>("SystemAlerts").IsChecked==false,"mute saved immediately");
            var normal=new Memory{Total=32,Available=20,Committed=23,Limit=80};
            var high=new Memory{Total=32,Available=3,Committed=75,Limit=80};
            var root=(FrameworkElement)p.Window.Content;
            var stage=p.Get<Canvas>("Stage");
            var slot=p.Get<Grid>("AlertSlot");
            var v=p.Get<Border>("VideoWarning");
            var c=p.Get<Border>("Warning");
            foreach(var skin in Skin.All) {
                p.Get<ComboBox>("Skin").SelectedItem=skin;
                foreach(var width in new[]{484,540,736,900}) {
                    int height=width==484?351:640;
                    gpu.Dedicated=17;p.DisplayGpu(gpu);p.Display(normal);
                    root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
                    double before=stage.ActualHeight;
                    gpu.Dedicated=19;p.DisplayGpu(gpu);p.Display(high);
                    root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
                    Check(p.Get<TextBlock>("Status").Text=="悬停查看建议","stale ready status");
                    Check(v.Visibility==Visibility.Visible && c.Visibility==Visibility.Visible &&
                          stage.ActualHeight==before && c.TranslatePoint(new Point(c.ActualWidth,0),slot).X<=slot.ActualWidth+1 &&
                          v.DesiredSize.Width<=v.ActualWidth+6 && c.DesiredSize.Width<=c.ActualWidth+6,
                          "alert layout "+skin.Id+" "+width+" slot "+slot.ActualWidth+" badges "+v.ActualWidth+" "+c.ActualWidth);
                    if((skin.Id==Look.Orbit || skin.Id==Look.Candy) && (width==484||width==736))
                        Render(p,"alerts-"+skin.Id+width,width,height,1);
                }
            }
            Check(p.NotificationCount==1,"muted warnings reached the tray");
            box.IsChecked=true;box.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            p.DisplayGpu(gpu);
            Check(p.NotificationCount==1,"do not replay a muted warning");
            gpu.Dedicated=17;p.DisplayGpu(gpu);
            gpu.Dedicated=19;p.DisplayGpu(gpu);
            Check(p.NotificationCount==2 && new Panel(folder).Get<CheckBox>("SystemAlerts").IsChecked==true,"rearm alerts");
            Console.WriteLine("PASS mute, persistence, rearm and 40 dual-alert layouts");
        }
        static void CheckReferences() {
            var p=ReferencePanel();
            var picker=p.Get<ComboBox>("Skin");
            var layer=p.Get<Canvas>("Page").Children.OfType<OptimizationArt>().Single();
            foreach(var s in Skin.All) {
                picker.SelectedItem=s;
                Render(p,"short-"+s.Id,736,492,1);
                Render(p,"tall-"+s.Id,728,1015,1);
                Render(p,"mini-"+s.Id,484,351,1);
                Render(p,"reference-"+s.Id,736,710,1);
                foreach(bool strong in new[]{false,true}) {
                    CheckEnvelope(layer,strong,s.Id+" "+(strong?"strong":"gentle"));
                    layer.Illustrate(strong,.32);
                    Render(p,"action-"+s.Id+(strong?"-strong":"-gentle"),736,710,1);
                    layer.ClearIllustration();
                }
                Render(p,"wide-"+s.Id,992,645,1);
                Render(p,"narrow-"+s.Id,484,944,1);
            }
            Console.WriteLine("10 reference scenes, 20 action styles rendered");
        }
        static void CheckSkins() {
            var folder=Path.Combine("build","AppearanceTest");
            Directory.CreateDirectory(folder);
            string file=Path.Combine(folder,"appearance.txt");
            File.WriteAllText(file,"invalid");
            var p=new Panel(folder);
            var picker=p.Get<ComboBox>("Skin");
            Check(picker.Items.Count==10 && picker.SelectedIndex==0,"fallback skin");
            p.Get<CheckBox>("Motion").IsChecked=true;
            var gpu=new GpuSample { Card=new VideoCard{Name="NVIDIA GeForce RTX 4080 SUPER",Total=15.7}, Dedicated=9.58,Shared=.84,Load=78 };
            int i=0;
            foreach(string name in new[]{"X-Plane","NVIDIA Overlay","Chrome","Discord","桌面窗口管理器"}) {
                gpu.Apps.Add(new GpuApp{Pid=++i,Name=name,Dedicated=8076.0/(i*i*i),Shared=530.0/i});
            }
            p.Display(new Memory{Total=31.2,Available=8.74,Committed=36.4,Limit=83.2});
            p.DisplayGpu(gpu);
            p.Get<ComboBox>("Target").SelectedItem=gpu.Apps[1];
            p.Get<Slider>("Threshold").Value=88;
            p.Get<RadioButton>("AutoGentle").IsChecked=true;
            p.Get<TextBox>("Exclude").Text="TestApp";
            p.Get<CheckBox>("Record").IsChecked=true;
            p.Get<CheckBox>("Motion").IsChecked=false;
            foreach(var s in Skin.All) {
                picker.SelectedItem=s;
                var saved=new Panel(folder);
                Check(saved.Get<ComboBox>("Skin").SelectedItem==s && saved.Get<CheckBox>("Motion").IsChecked==false,"skin restore "+s.Name);
                Check(p.Get<RadioButton>("AutoGentle").IsChecked==true && p.Get<ComboBox>("Target").SelectedItem==gpu.Apps[1] &&
                    p.Get<Slider>("Threshold").Value==88 && p.Get<TextBox>("Exclude").Text=="TestApp" &&
                    p.Get<CheckBox>("Record").IsChecked==true,"keep state "+s.Name);
                Render(p,s.Id.ToString(),874,766,1);
                Render(p,"small-"+s.Id,484,880,1.25);
                var credit=p.Get<TextBlock>("Credit");
                var mark=p.Get<System.Windows.Shapes.Rectangle>("CompanyMark");
                Check(mark.OpacityMask!=null && System.Windows.Automation.AutomationProperties.GetName(mark)=="TechCore.SZX" &&
                    p.Get<TextBlock>("CompanyName").Text=="TechCore.SZX" &&
                    credit.Text=="by Jack Bluesonar" && credit.TranslatePoint(new Point(credit.ActualWidth,0),p.Get<CheckBox>("Motion")).X<0,"branding "+s.Id);
                Render(p,"large-"+s.Id,874,766,1.5);
            }
            p.Get<CheckBox>("Record").IsChecked=false;
            foreach(var s in Skin.All) {
                picker.SelectedItem=s;
                Render(p,"saved-"+s.Id,484,440,1.25);
                var info=p.Get<DockPanel>("RecordInfo");
                var btn=p.Get<Button>("LocateRecord");
                var text=p.Get<TextBlock>("RecordPath");
                Check(btn.ActualWidth>=60 && text.Text.Contains(Panel.DiagnosisReminder) &&
                    text.ActualWidth+btn.ActualWidth<=info.ActualWidth &&
                    text.ActualHeight>=14 && info.ActualHeight<=p.Get<ScrollViewer>("Notices").ActualHeight+1,"save notice "+s.Id);
            }
            Console.WriteLine("10 skins, live state, CSV reminder, restore and DPI rendering PASS");
        }
        static async System.Threading.Tasks.Task MeasureUI(Panel panel,Meter view,int period,int duration,GraphicsReader reader,bool high=false) {
            var process=Process.GetCurrentProcess();
            var frames=new System.Collections.Generic.List<double>();
            var clock=Stopwatch.StartNew();
            view.FrameDrawn=()=>frames.Add(clock.Elapsed.TotalMilliseconds);
            double cpu=process.TotalProcessorTime.TotalMilliseconds;
            int polls=0;
            while(clock.ElapsedMilliseconds<duration) {
                if(period>0) {
                    var ram=Memory.Read();
                    if(high) ram.Available=ram.Total*(polls%2==0?.064:.079);
                    panel.Display(ram);
                    var gpu=await System.Threading.Tasks.Task.Run(()=>reader.Read());
                    Check(gpu!=null,"GPU read during FPS test");
                    if(high) gpu.Dedicated=gpu.Card.Total*(polls%2==0?.91:.930);
                    panel.DisplayGpu(gpu);
                    polls++;
                }
                int wait=(period==0 ? duration : period*polls)-(int)clock.ElapsedMilliseconds;
                if(wait>0) await System.Threading.Tasks.Task.Delay(wait);
            }
            view.FrameDrawn=null;
            double elapsed=clock.Elapsed.TotalMilliseconds;
            double cost=(process.TotalProcessorTime.TotalMilliseconds-cpu)*100/elapsed/Environment.ProcessorCount;
            double fps=frames.Count*1000/elapsed;
            Check(frames.Count>1,"chart not drawing");
            var gaps=frames.Skip(1).Select((t,i)=>t-frames[i]).OrderBy(x=>x).ToArray();
            Console.WriteLine("{0} poll={1}ms manualReads={2} CPU={3:F3}% fps={4:F1} p95={5:F1}ms max={6:F1}ms",
                ((Skin)panel.Get<ComboBox>("Skin").SelectedItem).Id,period==0?Panel.SampleMilliseconds:period,polls,cost,fps,gaps[(int)(gaps.Length*.95)],gaps.Last());
            Check(fps>=30,"animation rate below 30 fps");
        }
        static int CheckMotion(bool benchmark,bool soak,bool high=false) {
            var app=new Application();
            var panel=new Panel(Path.Combine("build","MotionTest"));
            var w=panel.Window;
            w.ShowActivated=false;
            w.ShowInTaskbar=false;
            w.WindowStartupLocation=WindowStartupLocation.Manual;
            w.Left=-8000; w.Top=-8000;
            var picker=panel.Get<ComboBox>("Skin");
            var motion=panel.Get<CheckBox>("Motion");
            var view=panel.Get<Border>("RamChart").Child as Meter;
            w.ContentRendered+=async (s,e)=>{
                try {
                    motion.IsChecked=true;
                    panel.Display(Memory.Read());
                    panel.DisplayGpu(new GpuSample{Card=new VideoCard{Name="Test",Total=16},Dedicated=11,Load=56});
                    picker.IsDropDownOpen=true;
                    await System.Threading.Tasks.Task.Delay(220);
                    Check(picker.IsDropDownOpen && ((ComboBoxItem)picker.ItemContainerGenerator.ContainerFromIndex(9)).ActualHeight>0,"skin popup");
                    picker.IsDropDownOpen=false;
                    var language=panel.Get<ComboBox>("Language");
                    language.IsDropDownOpen=true;
                    await System.Threading.Tasks.Task.Delay(220);
                    Check(language.IsDropDownOpen && ((ComboBoxItem)language.ItemContainerGenerator.ContainerFromIndex(0)).ActualHeight>0,"language popup");
                    language.SelectedIndex=2;
                    language.IsDropDownOpen=false;
                    Check(panel.Get<TextBlock>("GentleLabel").Text=="Gentle","English switch");
                    language.SelectedIndex=0;
                    var reader=new GraphicsReader();
                    if(benchmark) {
                        picker.SelectedIndex=(int)Look.Candy;
                        panel.DisplayGpu(await System.Threading.Tasks.Task.Run(()=>reader.Read()));
                        await System.Threading.Tasks.Task.Delay(700);
                        foreach(int period in new[]{2000,1000,500,250,125,100})
                            await MeasureUI(panel,view,period,8000,reader);
                    }
                    Check(panel.Get<RadioButton>("Off").IsChecked==true,"benchmark automatic mode");
                    if(high) {
                        var video=(Meter)panel.Get<Border>("VideoChart").Child;
                        for(int i=0;i<Skin.All.Length;i++) {
                            picker.SelectedIndex=i;
                            int frames=0;
                            video.FrameDrawn=()=>frames++;
                            await MeasureUI(panel,view,Panel.SampleMilliseconds,3250,reader,true);
                            video.FrameDrawn=null;
                            Check(view.Intensity==1 && video.Intensity==1 && frames>=98,"dual high pressure "+i);
                        }
                        motion.IsChecked=false;
                        Check(!view.Motion && !video.Motion && view.Intensity==1 && video.Intensity==1,"high still frame");
                        motion.IsChecked=true;
                        w.WindowState=WindowState.Minimized;
                        await System.Threading.Tasks.Task.Delay(180);
                        Check(!view.Motion && !video.Motion,"high minimize");
                        w.WindowState=WindowState.Normal;
                        await System.Threading.Tasks.Task.Delay(160);
                        Check(view.Motion && video.Motion && view.Intensity==1 && video.Intensity==1,"high restore");
                        Console.WriteLine("PASS high RAM and VRAM, real counters with synthetic usage, motion off and restore");
                        app.Shutdown(0);
                        return;
                    }
                    panel.StartSampling();
                    await System.Threading.Tasks.Task.Delay(500);
                    int samples=panel.GpuSamples;
                    var watch=Stopwatch.StartNew();
                    for(int i=0;i<10;i++) {
                        picker.SelectedIndex=(i+1)%10;
                        panel.Display(Memory.Read());
                        await System.Threading.Tasks.Task.Delay(125);
                        Check(view.Motion && view.HasAnimatedProperties,"animation disabled "+i);
                        await MeasureUI(panel,view,0,soak?5000:1600,reader);
                    }
                    if(soak) {
                        await System.Threading.Tasks.Task.Delay(6000);
                        await MeasureUI(panel,view,0,6500,reader);
                    }
                    double hz=(panel.GpuSamples-samples)/watch.Elapsed.TotalSeconds;
                    Console.WriteLine("Successful GPU reads {0:F2} Hz in {1:F1} s",hz,watch.Elapsed.TotalSeconds);
                    Check(hz>3.7 && hz<4.3,"sample timing");
                    motion.IsChecked=false;
                    Check(view.Phase==1 && !view.Motion,"motion off");
                    motion.IsChecked=true;
                    picker.SelectedIndex=3;
                    w.WindowState=WindowState.Minimized;
                    await System.Threading.Tasks.Task.Delay(160);
                    Check(!view.Motion && view.Phase==1,"minimize");
                    w.WindowState=WindowState.Normal;
                    await System.Threading.Tasks.Task.Delay(140);
                    Check(view.Motion,"restore");
                    Console.WriteLine("Skin menu, live animations, motion off, minimize/restore PASS");
                    app.Shutdown(0);
                } catch(Exception ex) { Console.WriteLine(ex); app.Shutdown(1); }
            };
            return app.Run(w);
        }
        static void BenchmarkReader() {
            var reader=new GraphicsReader();
            var proc=Process.GetCurrentProcess();
            for(int k=0;k<3;k++) reader.Read();
            foreach(int ms in new[]{2000,1000,500,250,125,100}) {
                int gen=GC.CollectionCount(0);
                double cpu=proc.TotalProcessorTime.TotalMilliseconds;
                var clock=Stopwatch.StartNew();
                var times=new System.Collections.Generic.List<double>();
                int apps=0;
                while(clock.ElapsedMilliseconds<8000) {
                    double start=clock.Elapsed.TotalMilliseconds;
                    var ram=Memory.Read();
                    var gpu=reader.Read();
                    Check(gpu!=null && gpu.ProcessesAvailable && ram.Total>0,"sample");
                    apps=gpu.Apps.Count;
                    times.Add(clock.Elapsed.TotalMilliseconds-start);
                    int wait=ms*times.Count-(int)clock.ElapsedMilliseconds;
                    if(wait>0) Thread.Sleep(wait);
                }
                var elapsed=clock.Elapsed.TotalMilliseconds;
                var cost=proc.TotalProcessorTime.TotalMilliseconds-cpu;
                times.Sort();
                Console.WriteLine("{0}ms samples={1} GPUapps={2} avg={3:F2}ms p95={4:F2}ms CPU={5:F3}% singleCPU={6:F1}% gen0={7}",
                    ms,times.Count,apps,times.Average(),times[(int)(times.Count*.95)],cost*100/elapsed/Environment.ProcessorCount,cost*100/elapsed,GC.CollectionCount(0)-gen);
            }
        }
        static void CheckChannel(bool elevated) {
            using(var session=new StrongSession()) {
                session.Connect(elevated);
                session.Run(); session.Run();
                bool failed=false;
                try { session.Run(); }
                catch (InvalidOperationException ex) { failed=ex.Message.Contains("00000017"); }
                Check(failed && !session.Alive,"session error propagation");
            }
            Console.WriteLine("Helper handshake, two mock operations and error handling PASS");
        }
        [STAThread]
        static int Main(string[] args) {
            try {
                if(args.Length==3 && args[0]=="--frames") return Frames.Serve(args);
                if(args.Length==1 && args[0]=="--lifetime")return LifetimeTests();
                if(args.Length==1 && LifetimeId!=null) {
                    if(args[0]=="--lifetime-start")return DesktopSession.Open(new[]{LoginStartup.Argument});
                    if(args[0]=="--lifetime-show")return DesktopSession.Open(new string[0]);
                    if(args[0]==DesktopSession.TrayRecovery || args[0]==DesktopSession.Recovery)return DesktopSession.Open(args);
                }
                if(args.Length==1 && args[0]=="--frame-check") {
                    var application=new Application();
                    var indicator=new TextBlock {Foreground=Brushes.White,FontSize=16,Margin=new Thickness(15)};
                    var w=new Window { Width=315, Height=120,Title="VidMK · 帧时间测试",Content=indicator,
                        Background=Brushes.DarkSlateGray,ShowActivated=false,ShowInTaskbar=false };
                    int count=0;
                    double last=0;
                    using(var probe=new Frames(Process.GetCurrentProcess().Id)) {
                        var timer=new System.Windows.Threading.DispatcherTimer();
                        timer.Interval=TimeSpan.FromMilliseconds(24);
                        timer.Tick+=(s,e)=>{
                            indicator.Text="帧时间采样测试   "+(++count);
                            if(count%35==0) {
                                try {
                                    double maximum;
                                    double current=probe.Read(out maximum);
                                    Console.WriteLine("Frame interval {0:F3} ms",current);
                                    if(current>0) last=current;
                                } catch(Exception ex) {Console.WriteLine(ex.Message); timer.Stop(); w.Close(); return;}
                            }
                            if(count>=280) { timer.Stop(); w.Close(); }
                        };
                        timer.Start();
                        application.Run(w);
                    }
                    return last>0 ? 0 : 1;
                }
                if (args.Length==3 && args[0]=="--strong-session") {
                    int requests=0;
                    return StrongSession.Serve(args,()=>++requests<=2 ? 0 : 23);
                }
                if(args.Length==1 && args[0]=="--check-admin-channel") {
                    CheckChannel(true); return 0;
                }
                if(args.Length==1 && args[0]=="--reader") { BenchmarkReader(); return 0; }
                if(args.Length==1 && (args[0]=="--motion" || args[0]=="--benchmark" || args[0]=="--soak")) return CheckMotion(args[0]=="--benchmark",args[0]=="--soak");
                if(args.Length==3 && args[0]=="--sequence") { new Application();Sequence(int.Parse(args[1]),args[2]=="1");return 0; }
                if(args.Length==1 && args[0]=="--csv")return CsvTest();
                if(args.Length==1 && args[0]=="--window")return WindowTests();
                if(args.Length==1 && args[0]=="--alerts"){new Application();CheckAlerts();return 0;}
                if(args.Length==1 && args[0]=="--languages"){ new Application(); Languages(true);return 0; }
                if(args.Length==1 && args[0]=="--layout"){ new Application(); CheckLayouts();return 0; }
                if(args.Length==1 && args[0]=="--feedback")return CheckFeedback();
                if(args.Length==1 && args[0]=="--pressure-motion")return CheckMotion(false,false,true);
                if(args.Length==1 && args[0]=="--pressure"){new Application(); CheckPressure(true);return 0;}
                if(args.Length==1 && args[0]=="--references") { new Application(); CheckReferences(); return 0; }
                if(args.Length==1 && args[0]=="--skins") { new Application(); CheckSkins(); return 0; }
                if (args.Length>0) return Worker();
                var mem=Memory.Read();
                Console.WriteLine("RAM {0:F1} free / {1:F1}, commit {2:F1} / {3:F1} GiB", mem.Available,mem.Total,mem.Committed,mem.Limit);
                Check(mem.Total>=mem.Available && mem.Available>0 && mem.Limit>=mem.Committed,"stats");
                CheckChannel(false);
                var guard=new Guard();
                for(int i=0;i<10;i+=2) Check(!guard.Due(i,85,85,false),"gentle early");
                Check(guard.Due(10,86,85,false),"gentle late");
                guard.Ran(10,false);
                Check(guard.Remaining(10,true)==0,"gentle must not block strong");
                for(int i=12;i<55;i+=2) Check(!guard.Due(i,88,85,false),"gentle cooldown");
                Check(guard.Due(56,90,85,false),"gentle repeat");
                guard.Ran(56,true);
                for(int i=58;i<1256;i+=2) Check(!guard.Due(i,90,85,true),"strong cooldown");
                Check(guard.Due(1256,85,85,true),"strong repeat");
                Check(!guard.Due(1258,84.9,85,true),"recovery");
                Check(!guard.Due(1260,85,85,true) && !guard.Due(1814,85,85,true),"sleep reset");
                for(int i=1816;i<1844;i+=2) Check(!guard.Due(i,85,85,true),"strong early");
                Check(guard.Due(1844,85,85,true),"strong late");
                Check(Cleaner.StopBatch(4,true,99,85) && Cleaner.StopBatch(2,true,82,85)
                    && !Cleaner.StopBatch(1,true,82.1,85) && Cleaner.StopBatch(8,false,99,85),"batch caps");
                Check(Cleaner.Quiet(400,0) && !Cleaner.Quiet(400,17),"active process filter");
                Check(Panel.ParseLimit("10")==90 && Panel.ParseLimit("85")==85 && Panel.ParseLimit("0")==85,"settings");
                string order="";
                Check(GlobalTrim.Sequence(i=>{order+=i;return 0;})==0 && order=="234","strong sequence");
                order="";
                Check(GlobalTrim.Sequence(i=>{order+=i;return i==3?9:0;})==9 && order=="23","stop on failure");
                var rules=new Protection("Fenix.exe,飞行工具, foo.bar");
                foreach(var name in new[]{"X-Plane","X-Plane 12","FlightSimulator2024","FlightSimulator","DCS","Prepar3D","FENIX","飞行工具","foo.bar","vPilot","xPilot","navigraph charts"})
                    Check(rules.Skip(name),name);
                Check(!rules.Skip("someApp"),"filter too broad");
                CheckTrim();
                var frame=new Intervals();
                frame.Accept("ProcessID,SwapChainAddress,MsBetweenPresents");
                frame.Accept("22,abc,10.0");frame.Accept("22,abc,16");frame.Accept("22,xyz,350");
                double longest;
                Check(Intervals.Unpack(frame.Take(),out longest)==13 && longest==16 && frame.Take()==0,"frame sampling");
                var graphics=new GraphicsReader();
                var gpu=graphics.Read();
                Thread.Sleep(300);
                gpu=graphics.Read();
                if(gpu!=null) {
                    Console.WriteLine("GPU {0} {1:F2}/{2:F2} GiB shared {3:F2} load {4:F1}% apps {5}",
                        gpu.Card.Name,gpu.Dedicated,gpu.Card.Total,gpu.Shared,gpu.Load,gpu.Apps.Count);
                    Check(gpu.Dedicated>=0 && gpu.Shared>=0 && (!gpu.Load.HasValue || gpu.Load>=0 && gpu.Load<=100),"gpu");
                }
                CheckCsv();
                new Application();
                CheckAlerts();
                var testFolder=Path.Combine("build","MonitoringTest");
                var panel=new Panel(testFolder);
                panel.Display(mem);
                Check(panel.Get<RadioButton>("Off").IsChecked==true,"default off");
                panel.DisplayGpu(null);
                Check(panel.Get<Button>("Strong").IsEnabled && panel.Get<TextBlock>("Video").Text=="—","fallback");
                panel.DisplayGpu(gpu);
                Render(panel,"preview",590,891,1);
                foreach(string field in new[]{"Video","GpuLoad","Target","Ranks","FrameCheck","Gentle","Strong"}) {
                    var c=panel.Get<FrameworkElement>(field);
                    Check(c.ActualHeight>0 && c.TranslatePoint(new Point(0,c.ActualHeight),(UIElement)panel.Window.Content).Y<810,field+" visible");
                }
                var fake=new GpuSample{Card=new VideoCard{Name="GPU Test",Total=16},Dedicated=15.4,Shared=2.1,Load=98};
                fake.Apps.Add(new GpuApp{Pid=123,Name="录屏进程 - Very long process name example",Dedicated=9300,Shared=122});
                fake.Apps.Add(new GpuApp{Pid=456,Name="X-Plane",Dedicated=6100,Shared=530});
                panel.DisplayGpu(fake);
                Check(panel.Get<Border>("VideoWarning").Visibility==Visibility.Visible &&
                    ((GpuApp)panel.Get<ComboBox>("Target").SelectedItem).Pid==456,"gpu pressure");
                var combo=panel.Get<ComboBox>("Target");
                combo.SelectedItem=fake.Apps[0];
                panel.DisplayGpu(fake);
                Check(((GpuApp)combo.SelectedItem).Pid==123,"keep selected app");
                panel.Get<CheckBox>("Record").IsChecked=true;
                panel.Get<CheckBox>("Record").IsChecked=false;
                var log=Directory.GetFiles(Path.Combine(testFolder,"Logs"),"*.csv").OrderBy(x=>x).Last();
                var lines=File.ReadAllLines(log);
                Check(lines.Length==5 && lines[3].Split(',')[10]=="123" && lines[0]==SessionLog.Header && lines[4].Contains(",summary,"),"CSV integration");
                panel.DisplayGpu(gpu);
                Render(panel,"details",590,891,1.5);
                panel.DisplayGpu(fake);
                panel.Get<Expander>("More").IsExpanded=true;
                panel.Get<TextBox>("Exclude").Text="Code.exe，录屏工具.exe, obs64.exe";
                panel.Get<RadioButton>("AutoGentle").IsChecked=true;
                Check(panel.Get<TextBlock>("Policy").Text.Contains("82%"),"automatic target");
                panel.Window.FontSize=16;
                panel.Display(new Memory {Total=128,Available=4,Limit=160,Committed=150});
                Check(panel.Get<Border>("Warning").Visibility==Visibility.Visible,"warning");
                Render(panel,"expanded",484,1270,1.25);
                Render(panel,"compact",484,355,1.25);
                CheckSkins();
                CheckPositionMath();
                CheckPressure(false);
                Languages(false);
                CheckLayouts();
                Console.WriteLine("PASS");
                return 0;
            } catch (Exception ex) {Console.WriteLine(ex); return 1;}
        }
    }
}
