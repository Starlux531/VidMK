using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace VidMK {
    internal partial class Panel {
        readonly GraphicsReader graphics=new GraphicsReader();
        GpuSample latest;
        bool polling,closed,videoWarned,changing,pinned;
        ComboBox target;
        CheckBox frames,record;
        Frames reader;
        double interval,longest;
        SessionLog output;
        internal static string DiagnosisReminder {get{return L.T("请将记录结果交由您的AI智能体诊断");}}
        LoginStartup login;
        bool gpuReceived, gpuDelayed;
        string frameStatus="—",frameNote="勾选帧间隔后开始采集，需要管理员权限。";
        string recordError;
        Func<string> savedSummary;
        string savedFile;
        void LocateRecord() {
            if(savedFile==null)return;
            try {
                if(!File.Exists(savedFile))throw new FileNotFoundException(L.T("文件已被移动或删除。"));
                string explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
                using(var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    explorer,"/select,\""+savedFile+"\""){UseShellExecute=false})) {}
            } catch(Exception ex) { Status(L.T("无法定位记录文件"),ex.Message); }
        }
        GpuApp selection;
        GpuApp Current(GpuSample sample) {
            if(sample==null || selection==null) return null;
            return sample.Apps.FirstOrDefault(a=>a.Pid==selection.Pid && a.Name==selection.Name);
        }
        void SetupMonitoring() {
            target=Get<ComboBox>("Target");
            frames=Get<CheckBox>("FrameCheck");
            frames.IsEnabled=false;
            record=Get<CheckBox>("Record");
            target.SelectionChanged+=(s,e)=>{
                if(changing) return;
                frames.IsChecked=false;
                selection=target.SelectedItem as GpuApp;
                pinned=selection!=null;
                ShowSelection();
            };
            frames.Checked+=(s,e)=>{
                try {
                    if(selection==null) throw new InvalidOperationException(L.T("请先选择进程。"));
                    reader=new Frames(selection.Pid);
                    pinned=true;
                    FrameText("等待中","等待所选进程提交画面…");
                } catch(Exception ex) {
                    frames.IsChecked=false;
                    RecordSample(memory,latest,"frames_unavailable",null,"帧间隔采集未开启 · "+ex.GetType().Name);
                    FrameText("未开启",ex.Message); Status(L.T("未开启帧时间采集"),ex.Message);
                }
            };
            frames.Unchecked+=(s,e)=>{
                if(reader!=null) { reader.Dispose(); reader=null; }
                interval=longest=0;
                FrameText("—","勾选帧间隔后开始采集，需要管理员权限。");
            };
            var locate=Get<Button>("LocateRecord");
            locate.Click+=(s,e)=>LocateRecord();
            record.Checked+=(s,e)=>{
                savedFile=recordError=null;savedSummary=null;
                locate.Visibility=Visibility.Collapsed;
                try {
                    output=new SessionLog(folder,memory,latest==null?null:latest.Card);
                    RefreshRecordLanguage();
                    RecordSample(memory,latest,"open",null);
                } catch(Exception ex) { RecordError(ex); }
            };
            record.Unchecked+=(s,e)=>{
                var log=output;output=null;
                if(log==null)return;
                try {
                    using(log) { log.Finish();savedSummary=log.SummaryDisplay(); }
                    savedFile=Path.GetFullPath(log.FileName);
                    RefreshRecordLanguage();
                    locate.Visibility=Visibility.Visible;
                } catch(Exception ex) { RecordError(ex);return; }
                if(closed && tray!=null) {
                    if(MessageBox.Show(DiagnosisReminder+"\n\n"+L.T("CSV 已保存在本机。是否在文件资源管理器中定位文件？"),
                        "VidMK · "+L.T("记录已保存"),MessageBoxButton.YesNo,MessageBoxImage.Information,MessageBoxResult.No)
                        ==MessageBoxResult.Yes)LocateRecord();
                } else if(!closed) ShowDetails();
            };
        }
        void RecordError(Exception ex) {
            var log=output;output=null;
            if(log!=null)try { log.Dispose(); } catch(IOException) {}
            record.IsChecked=false;
            savedFile=null;savedSummary=null;
            recordError=ex.Message;
            RefreshRecordLanguage();
            if(!closed) ShowDetails();
        }
        void RefreshRecordLanguage() {
            var path=Get<TextBlock>("RecordPath");
            if(output!=null) {
                path.ToolTip=output.FileName+"\n"+L.T("最后一行是本次摘要，筛选 note 非空的行可查看异常和优化结果。");
                Set("RecordPath",L.T("正在记录")+" · "+output.FileName);
            } else if(savedFile!=null) {
                Set("RecordPath",L.T("已保存")+" · "+DiagnosisReminder);
                path.ToolTip=savedFile+"\n"+savedSummary();
            } else if(recordError!=null) {
                path.ToolTip=recordError;
                Set("RecordPath",L.T("记录已停止")+" · "+recordError);
            }
        }
        void RecordSample(Memory m,GpuSample gpu,string action,double? dedicated,string note=null) {
            if(output==null)return;
            try {
                var app=Current(gpu);
                bool captured=reader!=null && app!=null && app.Pid==reader.Pid;
                output.Write(m,gpu,app,captured?interval:0,captured?longest:0,reader!=null,
                    Limit,autoStrong.IsChecked==true?"强力":autoGentle.IsChecked==true?"温和":"关闭",action,dedicated,note);
            } catch(Exception ex) { RecordError(ex); }
        }
        void StopMonitoring() {
            closed=true;
            record.IsChecked=false;
            frames.IsChecked=false;
        }
        async void PollGraphics(Memory ram) {
            if(polling || closed) return;
            polling=true;
            try {
                var sessionAtPoll=output;
                int watch=sessionAtPoll!=null && selection!=null?selection.Pid:0;
                var sample=await Task.Run(()=>graphics.Read(watch));
                if(closed) return;
                DisplayGpu(sample);
                if(output==sessionAtPoll)RecordSample(ram,sample,"sample",null);
            } catch(Exception) {
                if(!closed) {
                    gpuDelayed=true;
                    Set("CardName",L.T("暂时无法更新 GPU 监测。"));
                }
            } finally { polling=false; }
        }
#if PROBE
        internal int GpuSamples;
#endif
        internal void DisplayGpu(GpuSample gpu) {
#if PROBE
            if(gpu!=null) GpuSamples++;
#endif
            latest=gpu;
            gpuReceived=true;gpuDelayed=false;
            bool ok=gpu!=null;
            string model=GpuCaption();
            string shared=ok?Size(gpu.Shared):"—";
            string load=ok && gpu.Load.HasValue?gpu.Load.Value.ToString("F0")+"%":"—";
            string summary=!ok?L.T("暂无显存数据"):gpu.Card.Total<=0?L.T("无独立显存容量"):
                String.Format("{0} {1:F2} / {2:F1} GiB  ·  {3:F0}%",L.T("专用显存"),gpu.Dedicated,gpu.Card.Total,gpu.Percent);
            videoCard.Read(ok?(double?)gpu.Dedicated:null,ok?(double?)gpu.Card.Total:null,
                ok&&gpu.Card.Total>0?(double?)gpu.Percent:null,shared,load,model+"\n"+summary+"　"+L.T("共享")+" "+shared+"　"+L.T("GPU 负载")+" "+load);
            bool high=ok && gpu.Card.Total>=1 && gpu.Percent>=95;
            Alert(true,high?(double?)gpu.Percent:null);
            if(high && !videoWarned) {
                Notify(L.T("专用显存使用率已达 95%"),L.T("可在显存监控区查看占用较高的程序。"),Forms.ToolTipIcon.Warning);
                videoWarned=true;
            } else if(ok && gpu.Percent<90) videoWarned=false;
            RefreshTrayUsage();
            var apps=ok ? gpu.Apps : new System.Collections.Generic.List<GpuApp>();
            if(!target.IsDropDownOpen) {
                var selected=Current(gpu);
                if(selected==null) pinned=false;
                if(!pinned && reader==null) {
                    var simulator=apps.FirstOrDefault(a=>a.Name.StartsWith("X-Plane",StringComparison.OrdinalIgnoreCase));
                    if(simulator!=null) selected=simulator;
                }
                if(selected==null) {
                    frames.IsChecked=false;
                    selected=apps.FirstOrDefault(a=>a.Pid==lastForeground) ?? apps.FirstOrDefault();
                }
                selection=selected;
                changing=true;
                try {
                    // The picker displays only name and PID. Avoid rebuilding it on every counter read.
                    var items=target.ItemsSource as System.Collections.Generic.List<GpuApp>;
                    var sorted=apps.OrderBy(a=>a.Name).ThenBy(a=>a.Pid).ToList();
                    if(items==null || items.Count!=sorted.Count ||
                        sorted.Where((a,i)=>a.Pid!=items[i].Pid || a.Name!=items[i].Name).Any()) {
                        items=sorted;
                        target.ItemsSource=items;
                    }
                    target.SelectedItem=selected==null ? null : items.FirstOrDefault(a=>a.Pid==selected.Pid && a.Name==selected.Name);
                } finally { changing=false; }
            }
            ShowSelection();
            if(reader!=null) {
                try {
                    interval=reader.Read(out longest);
                    FrameText(interval>0?interval.ToString("0.##")+" ms":"等待中",
                        interval>0?String.Format("{0:F2} ms　·　{1:F1} FPS",interval,1000/interval):"等待所选进程提交画面…");
                } catch(Exception ex) {
                    frames.IsChecked=false;
                    RecordSample(memory,latest,"frames_stopped",null,"帧间隔采集已停止 · "+ex.GetType().Name);
                    FrameText("已停止",ex.Message); Status(L.T("帧时间采集已停止"),ex.Message);
                }
            }
        }
        void ShowSelection() {
            var app=Current(latest);
            frames.IsEnabled=app!=null;
            ranking.Show(latest==null?null:latest.Apps,app);
            Set("TargetMemory",app==null?"—":app.Dedicated.ToString("F0")+" MiB");
            string text=app==null?L.T("暂时没有所选进程的 GPU 数据"):
                String.Format("{0}\n{1} {2:F0} MiB　{3} {4:F0} MiB",app,L.T("专用"),app.Dedicated,L.T("共享"),app.Shared);
            Get<StackPanel>("AppMemory").ToolTip=text;
            Get<ComboBox>("Target").ToolTip=text;
        }
        void FrameText(string current,string note) {
            frameStatus=current;frameNote=note;
            RefreshFrameLanguage();
        }
        void RefreshFrameLanguage() {
            bool localized=frameStatus=="等待中" || frameStatus=="未开启" || frameStatus=="已停止";
            Set("FrameValue",localized?L.T(frameStatus):frameStatus);
            Set("FrameRate",interval>0 && reader!=null?(1000/interval).ToString("F0")+" FPS":"");
            Get<TextBlock>("FrameValue").ToolTip=frameStatus=="—" || frameStatus=="等待中" ? L.T(frameNote) : frameNote;
        }
        string GpuCaption() {
            string model=latest!=null ? latest.Card.Name : L.T("Windows GPU 计数器暂不可用");
            string simple=model.Replace("NVIDIA GeForce ","").Replace("AMD Radeon ","Radeon ");
            Set("CardName",simple);
            Set("PressCaption",L.T("内存观察")+"　/　"+simple);
            Get<TextBlock>("CardName").ToolTip=model;
            return model;
        }
        void RefreshTrayUsage() {
            if(tray==null)return;
            string video=latest!=null && latest.Card.Total>0 ? latest.Percent.ToString("F0")+"%" : "—";
            string text=String.Format("VidMK | RAM {0:F0}% | VRAM {1} | {2} {3:F0}%",
                memory.UsedPercent,video,L.T("提交"),memory.CommitPercent);
            // .NET Framework limits NotifyIcon.Text to 63 UTF-16 characters.
            tray.Text=text.Length<=63 ? text : String.Format("VidMK | RAM {0:F0}% | VRAM {1}",memory.UsedPercent,video);
        }
        // Only paint existing state. Replaying DisplayGpu would sample, notify and switch processes.
        internal void RefreshMonitorLanguage() {
            RefreshAlertLanguage();
            RefreshRecordLanguage();
            RefreshFrameLanguage();
            if(login!=null) login.Refresh();
            if(gpuReceived) {
                GpuCaption();
                ShowSelection();
                RefreshTrayUsage();
            }
            if(gpuDelayed) Set("CardName",L.T("暂时无法更新 GPU 监测。"));
        }
    }
}
