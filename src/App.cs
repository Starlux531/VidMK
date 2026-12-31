using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("VidMK")]
[assembly: AssemblyFileVersion("1.0.2.0")]
[assembly: AssemblyInformationalVersion("1.0.2")]
[assembly: AssemblyVersion("1.0.2.0")]
[assembly: AssemblyProduct("VidMK")]
[assembly: AssemblyCompany("TechCore.SZX")]
[assembly: AssemblyDescription("VidMK by Jack Bluesonar")]

namespace VidMK {
    internal class Program {
        [STAThread]
        public static int Main(string[] args) {
            try {
                if(args.Length==3 && args[0]=="--frames") return Frames.Serve(args);
                if (args.Length==3 && args[0]=="--strong-session") return StrongSession.Serve(args,GlobalTrim.Strong);
                if (args.Length==1 && args[0]=="--strong-once") return GlobalTrim.Strong();
                return DesktopSession.Open(args);
            } catch (Exception ex) {
                MessageBox.Show(ex.GetBaseException().Message,L.T("VidMK · 启动失败"));
                return 1;
            }
        }
        internal static int Run(Application app,Window window,bool startup) {
            return startup ? app.Run() : app.Run(window);
        }
    }

    internal partial class Panel {
        public readonly Window Window;
        readonly RadioButton off,autoGentle,autoStrong;
        StrongSession session;
        int lastForeground;
        readonly int ownId=Process.GetCurrentProcess().Id;
        readonly TextBox exclude;
        readonly Slider threshold;
        readonly Button gentle, strong, preview;
        readonly Guard guard=new Guard();
        readonly Stopwatch clock=Stopwatch.StartNew();
        internal const int SampleMilliseconds=250;
        readonly DispatcherTimer timer=new DispatcherTimer();
        readonly string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VidMK");
        WindowMemory placement;
        Forms.NotifyIcon tray;
        Forms.ToolStripMenuItem trayBackground;
        Forms.ToolStripItem trayOpen,trayExit;
        bool? activeRelease;
        bool busy, warned;
        Memory memory;
        int Limit { get { return (int)threshold.Value; } }
        double Now { get { return clock.Elapsed.TotalSeconds; } }

        public T Get<T>(string name) where T:FrameworkElement { return (T)Window.FindName(name); }
        void Set(string name,string text) {
            var t=Get<TextBlock>(name);
            if(t.Text!=text)t.Text=text;
        }
        static Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
        public Panel(string settingsDirectory=null) {
            if(settingsDirectory!=null) folder=settingsDirectory;
            L.Load(folder);
            using (var xaml=Resource("Main.xaml")) Window=(Window)XamlReader.Load(xaml);
            using (var icon=Resource("VidMK.ico"))
                Window.Icon=BitmapFrame.Create(icon,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            using(var stream=Resource("TaiCore.png")) {
                var mark=new BitmapImage();
                mark.BeginInit();
                mark.CacheOption=BitmapCacheOption.OnLoad;
                mark.DecodePixelWidth=192;
                mark.StreamSource=stream;
                mark.EndInit();
                mark.Freeze();
                var mask=new ImageBrush(mark){Stretch=Stretch.Uniform};
                mask.Freeze();
                Get<System.Windows.Shapes.Rectangle>("CompanyMark").OpacityMask=mask;
            }
            SetupLanguage();
            SetupSkins();
            SetupMonitoring();
            SetupAlerts();
            gentle=Get<Button>("Gentle"); strong=Get<Button>("Strong"); preview=Get<Button>("Preview");
            off=Get<RadioButton>("Off"); autoGentle=Get<RadioButton>("AutoGentle"); autoStrong=Get<RadioButton>("AutoStrong");
            exclude=Get<TextBox>("Exclude"); threshold=Get<Slider>("Threshold");
            Window.Width=Math.Max(Window.MinWidth,Math.Min(Window.Width,SystemParameters.WorkArea.Width-12));
            Window.Height=Math.Max(Window.MinHeight,Math.Min(Window.Height,SystemParameters.WorkArea.Height-12));
            gentle.Click+=(s,e)=>Release(false,false);
            strong.Click+=(s,e)=>Release(true,false);
            preview.Click+=(s,e)=>ShowPreview();
            threshold.ValueChanged+=(s,e)=>{ guard.Reset(); Policy(); };
            exclude.TextChanged+=(s,e)=>guard.Reset();
            off.Checked+=AutoChanged;
            autoGentle.Checked+=AutoChanged;
            autoStrong.Checked+=AutoChanged;
            SetupNotices();
            Policy();
        }
        internal bool EndingSession,ClosingDown,Started,InTray=true;
        EventWaitHandle showRequest;
        bool explicitExit;
        internal void ExitFromTray() {
            explicitExit=true;
            try { Window.Close(); }
            finally { explicitExit=false; }
        }
        internal void ReportRecovery(bool hidden) {
            Status(L.T("已恢复监测"),L.T("上次运行意外中断。自动优化、帧间隔采集和记录已关闭。"));
            if(hidden)Notify("VidMK · "+L.T("已恢复监测"),L.T("自动优化与记录已关闭，可打开窗口重新选择。"),Forms.ToolTipIcon.Info);
        }
        public void Start(EventWaitHandle request=null) {
            showRequest=request;
            Window.IsVisibleChanged+=(s,e)=>InTray=!Window.IsVisible;

            try {
                var path=Path.Combine(folder,"settings.txt");
                if(!File.Exists(path)) path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MillerMemory","settings.txt");
                if (File.Exists(path)) {
                    var settings=File.ReadAllLines(path);
                    if (settings.Length>=1) threshold.Value=ParseLimit(settings[0]);
                    if (settings.Length>=2) exclude.Text=settings[1];
                }
            } catch (Exception ex) { Status(L.T("无法读取排除项，请先检查设置"),ex.Message); }
            login=new LoginStartup(Get<CheckBox>("LaunchAtLogin"),Assembly.GetExecutingAssembly().Location,Status);
            Window.Activated+=(s,e)=>login.Refresh();
            var menu=new Forms.ContextMenuStrip();
            trayOpen=menu.Items.Add(L.T("打开 VidMK"),null,(s,e)=>Restore());
            trayBackground=new Forms.ToolStripMenuItem(L.T("温和优化"),null,(s,e)=>Release(false,false));
            menu.Items.Add(trayBackground);
            trayExit=menu.Items.Add(L.T("退出"),null,(s,e)=>ExitFromTray());
            tray=new Forms.NotifyIcon { Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),
                Text="VidMK 1.0.2",ContextMenuStrip=menu, Visible=true };
            tray.DoubleClick+=(s,e)=>Restore();
            tray.BalloonTipClicked+=(s,e)=>Restore();
            Window.StateChanged+=(s,e)=>{ if (Window.WindowState==WindowState.Minimized) Window.Hide(); };
            Window.Closing+=(s,e)=>{
                if(!EndingSession && busy) {
                    e.Cancel=true;
                    // WPF forbids Show/Activate until Closing has returned.
                    Window.Dispatcher.BeginInvoke(new Action(()=>{
                        if(closed)return;
                        Restore();
                        Status(L.T("请稍候"),L.T("操作完成后即可退出。"));
                    }));
                    return;
                }
                ClosingDown=true;
                DesktopSession.Log(folder,EndingSession?"sign-out":explicitExit?"tray-exit":"window-close");
                try {
                    Directory.CreateDirectory(folder);
                    File.WriteAllLines(Path.Combine(folder,"settings.txt"),new[]{ Limit.ToString(),
                        exclude.Text.Replace('\r',',').Replace('\n',',') });
                } catch (Exception ex) { MessageBox.Show(L.T("设置未能保存。")+"\n"+ex.Message,"VidMK"); }
                timer.Stop(); StopMonitoring(); CloseSession(); tray.Visible=false; tray.Dispose(); menu.Dispose();
            };
            taskbar=FindWindow("Shell_TrayWnd",null);
            refreshTray=taskbar==IntPtr.Zero;
            placement=new WindowMemory(Window,folder,Status);
            StartSampling();
        }
        internal void StartSampling() {
            // Follow monotonic deadlines so dispatcher and sampling work don't accumulate drift.
            long next=clock.ElapsedMilliseconds;
            EventHandler tick=(s,e)=>{
                Started=true;
                if(showRequest!=null && showRequest.WaitOne(0)) {
                    Restore();
                    RefreshTray();
                }
                CheckTray();
                Tick();
                long now=clock.ElapsedMilliseconds;
                next+=SampleMilliseconds;
                if(next<=now) next=now+SampleMilliseconds;
                timer.Interval=TimeSpan.FromMilliseconds(next-now);
            };
            timer.Tick+=tick;
            // The first asynchronous GPU read must also start on the running WPF dispatcher.
            timer.Interval=TimeSpan.FromMilliseconds(1);
            timer.Start();
        }
        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr FindWindow(string className,string title);
        IntPtr taskbar;
        long checkAt;
        bool refreshTray;
        void CheckTray() {
            if(tray==null || clock.ElapsedMilliseconds<checkAt)return;
            checkAt=clock.ElapsedMilliseconds+4000;
            IntPtr current=FindWindow("Shell_TrayWnd",null);
            if(current!=taskbar) {
                taskbar=current;
                refreshTray=true;
                return; // Let the replacement taskbar finish initializing.
            }
            if(current!=IntPtr.Zero && refreshTray)RefreshTray();
        }
        void RefreshTray() {
            if(tray==null || closed)return;
            try {
                tray.Visible=false;
                tray.Visible=true;
                refreshTray=false;
            } catch(System.ComponentModel.Win32Exception) { refreshTray=true; }
        }
        internal void Restore() {
            if(closed || ClosingDown)return;
            placement.Show();
            Window.Activate();
        }
        void Notify(string title,string note,Forms.ToolTipIcon type) {
            if(closed || systemAlerts.IsChecked!=true)return;
#if PROBE
            NotificationCount++;
            return;
#else
            if(tray==null)return;
            try { tray.ShowBalloonTip(6000,title,note,type); }
            catch(System.ComponentModel.Win32Exception) { refreshTray=true; }
#endif
        }
#if PROBE
        internal int NotificationCount;
#endif
        internal static int ParseLimit(string input) {
            int value;
            if(!int.TryParse(input,out value)) return 85;
            // Older builds saved the free percentage.
            if(value>=5 && value<=25) return 100-value;
            return value>=60 && value<=95 ? value : 85;
        }
        void CloseSession() {
            if(session!=null) { session.Dispose(); session=null; }
        }
        async void AutoChanged(object sender,RoutedEventArgs e) {
            guard.Reset();
            CloseSession();
            Policy();
            if(sender!=autoStrong) {
                Status(sender==off ? L.T("自动优化已关闭") : L.T("自动温和优化已开启"),
                    sender==off ? L.T("仍可随时点击上方按钮手动优化。") : L.T("仅本次运行有效，最小化后仍会监测内存。"));
                return;
            }
            Lock(true);
            try {
                if(MessageBox.Show(Window,L.T("本次运行期间，达到阈值后将自动清理全系统工作集、写回修改页并清空待机缓存。前台和排除名单中的程序也会受到影响，可能出现明显卡顿。\n\n开启后只申请一次管理员权限。确认开启吗？"),
                    L.T("VidMK · 自动强力优化"),MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) {
                    off.IsChecked=true;
                    return;
                }
                Status(L.T("正在开启自动强力优化…"),L.T("请确认 Windows 管理员权限提示。"));
                session=await Task.Run(()=>StrongSession.Start());
                Status(L.T("自动强力优化已开启"),L.T("仅本次运行有效。选择关闭或温和将结束管理员会话。"));
            } catch(Exception ex) {
                off.IsChecked=true;
                Status(L.T("自动强力优化未开启"),ex.Message);
            } finally { Lock(false); Policy(); }
        }
        void Policy() {
            Set("ThresholdText",L.F("阈值 {0}%",Limit));
            bool heavy=autoStrong.IsChecked==true;
            string policy=off.IsChecked==true ? L.T("选择温和或强力后生效，退出时自动关闭。") :
                heavy ? L.T("持续 30 秒触发，间隔 20 分钟。会影响所有程序。") :
                L.F("持续 10 秒触发，目标 {0}%。每轮至少间隔 45 秒。",Limit-3);
            double remaining=guard.Remaining(Now,heavy);
            if(!busy && off.IsChecked!=true && remaining>0)
                policy=L.F("冷却中，{0} 秒后可再次自动优化。",Math.Ceiling(remaining));
            Set("Policy",policy);
            Get<TextBlock>("Policy").Visibility=Show(off.IsChecked!=true);
            Get<DockPanel>("Modes").ToolTip=policy;
        }
        static string Size(double value) { return value.ToString("F2")+" GiB"; }
        public void Display(Memory m) {
            memory=m;
            string commit=String.Format("{0:F1} / {1:F1} GiB",m.Committed,m.Limit);
            string hint=L.F("已用 {0:F2} / {1:F1} GiB　可用 {2:F2} GiB\n系统提交 {3}（{4:F0}%）　剩余额度 {5:F2} GiB",
                m.Total-m.Available,m.Total,m.Available,commit,m.CommitPercent,Math.Max(0,m.Limit-m.Committed));
            ramCard.Read(m.Total-m.Available,m.Total,m.UsedPercent,Size(m.Available),commit,hint);

            Alert(false,m.CommitPercent>=90 ? (double?)m.CommitPercent : null);
            Set("Live",DateTime.Now.ToString("HH:mm:ss")+"  ·  "+L.T("实时监测"));
            Policy();

        }
        void Tick() {
            try {
                Display(Memory.Read());
                PollGraphics(memory);
                if (memory.CommitPercent>=90 && !warned) {
                    warned=true;
                    Notify(L.T("系统提交量接近上限"),L.T("请先保存工作，再关闭暂时不用的程序。"),Forms.ToolTipIcon.Warning);
                } else if (memory.CommitPercent<85) warned=false;
                int focus=Cleaner.Foreground();
                if(focus!=0 && focus!=ownId) lastForeground=focus;
                if(busy || off.IsChecked==true) return;
                bool heavy=autoStrong.IsChecked==true;
                if(heavy && (session==null || !session.Alive)) {
                    off.IsChecked=true;
                    Status(L.T("自动优化已关闭"),L.T("管理员会话已结束，请重新选择自动优化模式。"));
                    Notify(L.T("自动优化已关闭"),L.T("管理员会话已结束。"),Forms.ToolTipIcon.Warning);
                    return;
                }
                if(guard.Due(Now,memory.UsedPercent,Limit,heavy)) Release(heavy,true);
            } catch (Exception ex) {
                guard.Reset(); Set("Live",L.T("监测中断")); Status(L.T("读取内存失败"),ex.Message);
            }
        }
        void Lock(bool value) {
            busy=value;
            double a=gentle.Opacity,b=strong.Opacity;
            off.IsEnabled=autoGentle.IsEnabled=autoStrong.IsEnabled=threshold.IsEnabled=!value;
            gentle.IsEnabled=strong.IsEnabled=preview.IsEnabled=exclude.IsEnabled=!value;
            if(Moving) {
                FadeLock(gentle,a);FadeLock(strong,b);
            }
            if(trayBackground!=null) trayBackground.Enabled=!value;
        }
        async void ShowPreview() {
            if (busy) return;
            Lock(true);
            try {
                var rules=new Protection(exclude.Text);
                var result=await Task.Run(()=>Cleaner.Background(rules,true,false,85,lastForeground));
                string list=String.Join("\r\n",result.Names.GroupBy(s=>s,StringComparer.OrdinalIgnoreCase)
                    .OrderBy(g=>g.Key).Select(g=>g.Key+"    × "+g.Count()));
                var box=new TextBox { IsReadOnly=true, Text=list.Length==0 ? L.T("当前没有符合条件的后台进程。") : list,
                    Background=Window.Background,Foreground=Window.Foreground,
                    Padding=new Thickness(14), BorderThickness=new Thickness(0), TextWrapping=TextWrapping.Wrap,
                    VerticalScrollBarVisibility=ScrollBarVisibility.Auto,FontSize=14,FontFamily=Window.FontFamily };
                new Window {Owner=Window,Title=L.F("{0} · 候选进程 {1}",L.T("温和优化"),result.Eligible),
                    WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=380,Height=Math.Min(410,Window.Height),
                    Content=box,Icon=Window.Icon}.ShowDialog();
            } catch (Exception ex) { Status(L.T("无法预览"),ex.Message); }
            finally { Lock(false); }
        }
        static string ActionName(bool global,bool automatic) {
            string name=L.T(global?"强力优化":"温和优化");
            return automatic?L.F("自动{0}",name):name;
        }
        string ProgressMessage(bool global,bool automatic) {
            return L.F("正在执行{0}…  {1}",ActionName(global,automatic),
                L.T(global?"全局整理期间可能卡顿":"正在分批整理空闲后台"));
        }
        async void Release(bool global,bool automatic) {
            if (busy) return;
            Lock(true);
            var outcome=FeedbackOutcome.Interrupted;
            string mode=global?"strong":"gentle";
            string trigger=(automatic?"自动":"手动")+(global?"强力优化":"温和优化");
            try {
                if(!automatic) BeginReleaseVisual(global);
                var selectedCard=latest==null ? null : latest.Card;
                double? vramBefore=await Task.Run(()=>GraphicsReader.DedicatedNow(selectedCard));
                var before=Memory.Read();
                int limit=Limit;
                if(automatic && before.UsedPercent<limit) { guard.Reset(); return; }
                if(automatic) BeginReleaseVisual(global);
                string action=(automatic ? "自动" : "")+(global ? "强力优化" : "温和优化");
                RecordSample(before,latest,mode+"_start",vramBefore,trigger+"开始 · 阈值 "+limit+"%");
                Status(ProgressMessage(global,automatic),"");
                int processed=-1,failed=0;
                bool incomplete=false,nothingToDo=false;
#if PROBE
                if(SimulateRelease==null)throw new InvalidOperationException("No simulated release configured.");
                await SimulateRelease(global);
                action+="完成";
#else
                if (global) {
                    if(session!=null) await Task.Run(()=>session.Run());
                    else if(!automatic) await Task.Run(()=>StrongSession.Once());
                    else throw new InvalidOperationException(L.T("管理员会话已结束。"));
                    action+="完成";
                } else {
                    var rules=new Protection(exclude.Text);
                    int previous=lastForeground;
                    var result=await Task.Run(()=>Cleaner.Background(rules,false,automatic,limit,previous));
                    processed=result.Done; failed=result.Failed;
                    action+=" · 已处理 "+result.Done+" 个进程";
                    incomplete=result.Failed>0;
                    if (result.Failed>0) action+="，失败 "+result.Failed+" 个";
                    nothingToDo=result.Eligible==0;
                    if (nothingToDo) action="温和优化 · 暂无需要处理的后台进程";
                }
#endif
                guard.Ran(Now,global);
                await Task.Delay(1500);
                double? vramAfter=await Task.Run(()=>GraphicsReader.DedicatedNow(selectedCard));
                var after=Memory.Read();
                Display(after);
                string delta=String.Format("可用内存 {0:F2} → {1:F2} GiB（{2:+0.00;-0.00;0.00} GiB）",
                    before.Available,after.Available,after.Available-before.Available);
                if(vramBefore.HasValue && vramAfter.HasValue)
                    delta+=String.Format("　　专用显存占用 {0:F2} → {1:F2} GiB（{2:+0.00;-0.00;0.00} GiB）",vramBefore,vramAfter,vramAfter-vramBefore);
                outcome=incomplete ? FeedbackOutcome.Partial:nothingToDo ? FeedbackOutcome.NoWork:FeedbackOutcome.Success;
                string resultNote=(automatic?"自动":"手动")+" · "+action+(incomplete?"（部分失败）":"");
                string commitDelta=String.Format("系统提交 {0:F2} → {1:F2} GiB",before.Committed,after.Committed);
                RecordSample(after,latest,mode+"_end",vramAfter,resultNote+" · "+delta+"　"+commitDelta);
                // Keep diagnostics in the CSV's original language. Format UI at completion
                // so switching languages mid-operation also changes the final result.
                string name=ActionName(global,automatic);
                string resultText=nothingToDo ? L.T("暂无需要处理的后台进程") :
                    processed<0 ? L.F("{0}完成",name) : L.F("{0} · 已处理 {1} 个进程",name,processed);
                if(failed>0) resultText+=" · "+L.F("失败 {0} 个",failed);
                string details=L.F("可用内存 {0:F2} → {1:F2} GiB（{2:+0.00;-0.00;0.00} GiB）",
                    before.Available,after.Available,after.Available-before.Available);
                if(vramBefore.HasValue && vramAfter.HasValue)
                    details+="　　"+L.F("专用显存占用 {0:F2} → {1:F2} GiB（{2:+0.00;-0.00;0.00} GiB）",vramBefore,vramAfter,vramAfter-vramBefore);
                Status(DateTime.Now.ToString("HH:mm:ss")+"   "+resultText,details);
                if (!Window.IsVisible && (!automatic || global)) Notify(resultText,details,Forms.ToolTipIcon.Info);
            } catch (System.ComponentModel.Win32Exception ex) {
                outcome=ex.NativeErrorCode==1223 ? FeedbackOutcome.Interrupted : FeedbackOutcome.Error;
                RecordSample(memory,latest,mode+(ex.NativeErrorCode==1223?"_cancel":"_error"),null,
                    trigger+(ex.NativeErrorCode==1223?"已取消":"出错")+" · Win32 "+ex.NativeErrorCode);
                Status(ex.NativeErrorCode==1223 ? L.T("已取消强力优化") : L.T("操作失败"),ex.Message);
            } catch (Exception ex) {
                outcome=FeedbackOutcome.Error;
                var stopped=ex as StrongSession.FailureException;
                string reason=stopped!=null ? stopped.Diagnostic :
                    ex.GetType().Name+" · 0x"+ex.HResult.ToString("X8");
                RecordSample(memory,latest,mode+"_error",null,trigger+"出错 · "+reason);
                if(global && session!=null) off.IsChecked=true;
                Status(L.T("操作失败"),ex.Message);
                if (!Window.IsVisible) Notify(L.T("操作失败"),ex.Message,Forms.ToolTipIcon.Warning);
            } finally {
                Lock(false);
                EndReleaseVisual(global,outcome);
                Policy();
            }
        }
#if PROBE
        internal Func<bool,Task> SimulateRelease;
#endif
        static void FadeLock(Button button,double from) {
            button.BeginAnimation(UIElement.OpacityProperty,null);
            var fade=Transition(from,button.Opacity,180);
            fade.FillBehavior=FillBehavior.Stop;
            button.BeginAnimation(UIElement.OpacityProperty,fade);
        }
        internal void RefreshActionLanguage() {
            if(trayOpen!=null) {
                trayOpen.Text=L.T("打开 VidMK");
                trayBackground.Text=L.T("温和优化");
                trayExit.Text=L.T("退出");
            }
            foreach(bool global in new[]{false,true}) {
                var label=Get<TextBlock>(global?"StrongLabel":"GentleLabel");
                label.BeginAnimation(FrameworkElement.WidthProperty,null);
                label.Text=ActionText(global,activeRelease==global);
            }
            if(threshold!=null) Policy();
        }
        static string ActionText(bool global,bool active) {
            string name=L.T(global?"强力优化":"温和优化");
            return active ? L.F("{0}中…",name) : name;
        }
        void ActionLabel(bool global,bool active) {
            activeRelease=active?(bool?)global:null;
            var label=Get<TextBlock>(global?"StrongLabel":"GentleLabel");
            double from=label.ActualWidth;
            label.BeginAnimation(FrameworkElement.WidthProperty,null);
            label.Text=ActionText(global,active);
            if(!Moving||from<=0)return;
            label.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            var width=Transition(from,Math.Ceiling(label.DesiredSize.Width),180);
            width.FillBehavior=FillBehavior.Stop;
            label.ClipToBounds=true;
            label.BeginAnimation(FrameworkElement.WidthProperty,width);
        }
        void BeginReleaseVisual(bool global) {
            var offset=(TranslateTransform)(global?strong:gentle).RenderTransform;
            if(Moving)offset.BeginAnimation(TranslateTransform.YProperty,Transition(offset.Y,0,120));
            ActionLabel(global,true);
            feedback.Start(global);
        }
        void EndReleaseVisual(bool global,FeedbackOutcome outcome) {
            ActionLabel(global,false);
            feedback.Finish(outcome);
        }
    }
}
