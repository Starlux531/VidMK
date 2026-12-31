using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace VidMK {
    // One append-only file per checked interval. Retain the original 14 columns in order.
    internal sealed class SessionLog : IDisposable {
        internal const string Header="local_time,event,ram_used_gib,ram_available_gib,commit_gib,commit_limit_gib,"+
            "vram_used_gib,vram_total_gib,gpu_shared_gib,gpu_load_pct,process_id,process_vram_mib,process_shared_mib,frame_interval_ms,"+
            "ram_used_pct,commit_pct,commit_free_gib,vram_used_pct,process_working_set_mib,process_private_mib,frame_max_ms,note";
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        readonly StreamWriter writer;
        readonly Stopwatch elapsed=Stopwatch.StartNew();
        readonly Peak ram=new Peak(),commit=new Peak(),video=new Peak(),frame=new Peak();
        public readonly string FileName;
        int samples,ends,failures,lastPid,lastLimit;
        string mode,pending;
        long lastSample;
        bool highRam,highCommit,highVram,longFrame,missingGpu,tracking;
        bool first=true,everTracked;
        readonly List<string> signals=new List<string>();
        void Signal(string text) {
            if(!signals.Contains(text))signals.Add(text);
        }

        sealed class Peak {
            double? best;
            DateTime stamp;
            public void Take(double value,DateTime time,bool minimum=false) {
                if(best.HasValue && (minimum?value>=best:value<=best))return;
                best=value;stamp=time;
            }
            public string Describe(string unit) {
                return best.HasValue ? N(best)+" "+unit+" @ "+stamp.ToString("MM-dd HH:mm:ss.fff",Inv) : "无读数";
            }
        }

        bool needCard;
        public SessionLog(string folder,Memory initial,VideoCard card) {
            string dir=Path.Combine(folder,"Logs");
            Directory.CreateDirectory(dir);
            string stem=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff",Inv);
            FileName=Path.Combine(dir,stem+".csv");
            for(int i=1;File.Exists(FileName);i++)FileName=Path.Combine(dir,stem+"-"+i+".csv");
            writer=new StreamWriter(new FileStream(FileName,FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(true));
            try {
                writer.AutoFlush=true;
                writer.WriteLine(Header);
                NoteRow("ai_prompt",DiagnosticContext.Prompt);
                NoteRow("system",DiagnosticContext.Describe(initial,card));
                needCard=card==null;
            }
            catch { writer.Dispose();throw; }
        }

        static string N(double? value) {
            return value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value)
                ? value.Value.ToString("0.####",Inv) : "";
        }
        static string Field(string text) {
            if(String.IsNullOrEmpty(text))return "";
            return "\""+text.Replace("\r"," ").Replace("\n"," ").Replace("\"","\"\"")+"\"";
        }
        void Band(List<string> notes,ref bool active,double value,double start,double reset,string label) {
            if(!active && value>=start) {
                active=true;Signal(label+" ≥ "+N(start)+"%");notes.Add(label+"达到 "+N(start)+"%");
            } else if(active && value<reset) {
                active=false;notes.Add(label+"回落至 "+N(reset)+"% 以下");
            }
        }

        public void Write(Memory m,GpuSample gpu,GpuApp app,double mean,double longest,bool frameOn,
            int limit,string autoMode,string kind,double? freshVram,string note) {
            if(needCard && gpu!=null && gpu.Card!=null) {
                NoteRow("system_update",DiagnosticContext.Graphics(gpu.Card));
                needCard=false;
            }
            var time=DateTime.Now;
            var notes=new List<string>();
            if(!String.IsNullOrEmpty(note))notes.Add(note);
            bool sample=kind=="sample";
            bool measured=sample || kind=="open";
            bool ramOK=m.Total>0 && m.Limit>0;
            double? dedicated=kind.EndsWith("_start") || kind.EndsWith("_end") ? freshVram :
                gpu==null?(double?)null:gpu.Dedicated;
            double? pct=gpu!=null && gpu.Card.Total>0 ? dedicated*100/gpu.Card.Total : null;
            int pid=app==null?0:app.Pid;
            if(measured) {
                long now=elapsed.ElapsedMilliseconds;
                if(sample) {
                    samples++;
                    if(now-lastSample>=1000) {
                        notes.Add("采样间隔 "+(now-lastSample)+" ms");
                        Signal("采样间隔 ≥ 1 秒");
                    }
                }
                lastSample=now;
                if(first)notes.Add("VidMK "+typeof(SessionLog).Assembly.GetName().Version.ToString(3)+" · 250 ms");
                if(first || mode!=autoMode || lastLimit!=limit) {
                    notes.Add("自动优化 "+autoMode+" · 内存阈值 "+limit+"%");
                    mode=autoMode;lastLimit=limit;
                }
                if(first || tracking!=frameOn)notes.Add(frameOn?"帧间隔采集已开启":"帧间隔采集未开启");
                tracking=frameOn;everTracked|=frameOn;
                if(!first && pid!=lastPid) {
                    notes.Add("关注 PID "+(lastPid==0?"无":lastPid.ToString())+" → "+(pid==0?"无":pid.ToString()));
                    longFrame=false;
                }
                lastPid=pid;
                if(gpu==null)Signal("GPU 读数缺失");
                if((gpu==null)!=missingGpu)notes.Add(gpu==null?"GPU 读数中断":"GPU 读数恢复");
                missingGpu=gpu==null;
                if(ramOK) {
                    Band(notes,ref highRam,m.UsedPercent,limit,limit-3,"物理内存使用率");
                    Band(notes,ref highCommit,m.CommitPercent,90,85,"系统提交率");
                }
                if(pct.HasValue)Band(notes,ref highVram,pct.Value,95,90,"专用显存使用率");
                if(pid!=0 && longest>0) {
                    frame.Take(longest,time);
                    if(!longFrame && longest>=100) {
                        notes.Add("检测到长帧 ≥ 100 ms");
                        Signal("帧提交间隔 ≥ 100 ms");
                    }
                    longFrame=longest>=100;
                } else longFrame=false;
                first=false;
            }
            if(ramOK) {
                ram.Take(m.Available,time,true);
                commit.Take(m.Limit-m.Committed,time,true);
            }
            if(dedicated.HasValue)video.Take(dedicated.Value,time);
            if(kind.EndsWith("_start"))pending=kind;
            if(kind.EndsWith("_end")) {
                if(pending==null)notes.Add("开始时尚未记录");
                pending=null;ends++;
            }
            if(kind.EndsWith("_error") || kind.EndsWith("_cancel")) {
                pending=null;failures++;
            }
            writer.WriteLine(String.Join(",",time.ToString("yyyy-MM-dd HH:mm:ss.fff",Inv),kind,
                ramOK?N(m.Total-m.Available):"",ramOK?N(m.Available):"",ramOK?N(m.Committed):"",ramOK?N(m.Limit):"",
                N(dedicated),gpu==null?"":N(gpu.Card.Total),gpu==null?"":N(gpu.Shared),gpu==null?"":N(gpu.Load),
                app==null?"":pid.ToString(Inv),app==null?"":N(app.Dedicated),app==null?"":N(app.Shared),
                app!=null && mean>0?N(mean):"",ramOK?N(m.UsedPercent):"",ramOK?N(m.CommitPercent):"",
                ramOK?N(m.Limit-m.Committed):"",N(pct),app==null?"":N(app.WorkingSetMiB),app==null?"":N(app.PrivateBytesMiB),
                app!=null && longest>0?N(longest):"",Field(String.Join("；",notes))));
        }

        // Capture only the immutable display values. The language can change after the file is closed.
        TimeSpan length;
        internal Func<string> SummaryDisplay() {
            string duration=TimeSpan.FromSeconds(Math.Floor(length.TotalSeconds)).ToString("c",Inv);
            string lowRam=ram.Describe("GiB"),lowCommit=commit.Describe("GiB"),peak=video.Describe("GiB");
            string longest=everTracked?frame.Describe("ms"):"—";
            int count=samples,done=ends,errors=failures;
            string open=pending;
            var flags=signals.ToArray();
            return ()=>{
                var lines=new List<string>{duration+" · "+L.F("{0} 次定时采样",count)};
                foreach(string signal in flags) {
                    var parts=signal.Split(new[]{" ≥ "},StringSplitOptions.None);
                    lines.Add(L.T(parts[0])+(parts.Length==1 ? "" : " ≥ "+(parts[1]=="1 秒"?"1 s":parts[1])));
                }
                foreach(var pair in new[]{new[]{"可用内存最低",lowRam},new[]{"提交剩余额度最低",lowCommit},
                        new[]{"专用显存最高",peak},new[]{"最长帧提交间隔",longest}})
                    lines.Add(L.T(pair[0])+" "+(pair[1]=="无读数"?"—":pair[1]));
                lines.Add(L.F("优化复测 {0} 次，取消或出错 {1} 次",done,errors));
                if(open!=null)lines.Add(L.T("停止记录时尚未复测")+" "+open);
                return String.Join("\n",lines);
            };
        }
        public string Finish() {
            length=elapsed.Elapsed;
            string duration=(length.Days==0?"":length.Days+" 天 ")+length.ToString(@"hh\:mm\:ss",Inv);
            string summary="时长 "+duration+" · "+samples+" 次定时采样"+
                "；监测标记 "+(signals.Count==0?"无":String.Join("、",signals))+
                "；可用内存最低 "+ram.Describe("GiB")+"；提交剩余额度最低 "+commit.Describe("GiB")+
                "；专用显存最高 "+video.Describe("GiB")+"；最长帧提交间隔 "+(everTracked?frame.Describe("ms"):"未开启采集")+
                "；优化复测 "+ends+" 次，取消或出错 "+failures+" 次"+(pending==null?"":"；停止记录时尚未复测 "+pending);
            NoteRow("summary",summary);
            return summary;
        }

        // Keep one rectangular CSV, including context and summary rows.
        void NoteRow(string kind,string note) {
            var row=new string[Header.Split(',').Length];
            row[0]=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff",Inv);
            row[1]=kind;row[row.Length-1]=Field(note);
            writer.WriteLine(String.Join(",",row));
        }
        public void Dispose() { writer.Dispose(); }
    }
}
