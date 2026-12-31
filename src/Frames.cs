using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Globalization;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Reflection;
using System.Collections.Generic;
using System.Threading;

namespace VidMK {
    // Present intervals are averaged per swap chain. Use the most active chain in each window.
    internal sealed class Intervals {
        int index=-1,chain=-1;
        readonly Dictionary<string,List<double>> buckets=new Dictionary<string,List<double>>();
        public void Accept(string line) {
            if(String.IsNullOrEmpty(line)) return;
            string[] fields=line.Split(',');
            if(index<0) {
                index=Array.FindIndex(fields,f=>f.Trim().Equals("MsBetweenPresents",StringComparison.OrdinalIgnoreCase));
                chain=Array.FindIndex(fields,f=>f.Trim().Equals("SwapChainAddress",StringComparison.OrdinalIgnoreCase));
                return;
            }
            double value;
            if(fields.Length<=Math.Max(index,chain) ||
               !double.TryParse(fields[index],NumberStyles.Float,CultureInfo.InvariantCulture,out value) ||
               !(value>0 && value<=60000)) return;
            string id=chain<0 ? "" : fields[chain];
            lock(buckets) {
                List<double> values;
                if(!buckets.TryGetValue(id,out values)) buckets[id]=values=new List<double>();
                values.Add(value);
            }
        }
        // One aligned 64-bit update keeps the mean and maximum in the same one-second window.
        public long Take() {
            lock(buckets) {
                List<double> active=null;
                foreach(var values in buckets.Values)
                    if(active==null || values.Count>active.Count)active=values;
                buckets.Clear();
                if(active==null)return 0;
                double sum=0,maximum=0;
                foreach(double v in active){sum+=v;maximum=Math.Max(v,maximum);}
                return ((long)Math.Round(maximum*1000)<<32) | (uint)Math.Round(sum*1000/active.Count);
            }
        }
        public static double Unpack(long pair,out double maximum) {
            maximum=(pair>>32)/1000.0;
            return (uint)pair/1000.0;
        }
    }

    // The main process stays unprivileged. A separate, opt-in reader runs a pinned PresentMon build.
    internal sealed class Frames : IDisposable {
        static readonly string tool=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PresentMon-2.6.1-x64.exe");
        const string expected="809c339627136cb618b1c702a330045614d90bed42a9a4c74f0d817d8142845a";
        readonly MemoryMappedFile map;
        readonly MemoryMappedViewAccessor view;
        readonly Process helper;
        public readonly int Pid;
        static string Channel(Guid key) { return @"Local\VidMKFrames_"+key.ToString("N"); }
        public Frames(int pid) {
            if(!File.Exists(tool)) throw new IOException(L.T("缺少可选的 PresentMon 2.6.1。"));
            Pid=pid;
            var key=Guid.NewGuid();
            map=MemoryMappedFile.CreateNew(Channel(key),32);
            view=map.CreateViewAccessor();
            view.Write(0,Environment.TickCount);
            try {
                helper=Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
                    "--frames "+pid+" "+key.ToString("N")) {
                    UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden
                });
                view.Write(0,Environment.TickCount);
            } catch { Dispose(); throw; }
        }
        public double Read(out double maximum) {
            if(helper.HasExited) throw new IOException(helper.ExitCode==13 ? L.T("PresentMon 校验失败。") :
                L.F("帧时间采集结束，返回码 {0}。",helper.ExitCode));
            view.Write(0,Environment.TickCount);
            return Intervals.Unpack(view.ReadInt64(8),out maximum);
        }
        public void Dispose() {
            view.Write(4,1);
            view.Dispose(); map.Dispose();
            if(helper!=null) helper.Dispose();
        }
        static ProcessStartInfo Info(string args) {
            return new ProcessStartInfo(tool,args) {
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
                WorkingDirectory=Path.GetDirectoryName(tool)
            };
        }
        public static int Serve(string[] args) {
            try {
                Guid key;
                int pid;
                if(!Int32.TryParse(args[1],out pid) || pid<=0 || !Guid.TryParseExact(args[2],"N",out key)) return 87;
                using(var map=MemoryMappedFile.OpenExisting(Channel(key)))
                using(var view=map.CreateViewAccessor())
                using(var target=Process.GetProcessById(pid))
                using(var file=File.Open(tool,FileMode.Open,FileAccess.Read,FileShare.Read))
                using(var sha=SHA256.Create()) {
                    if(!String.Equals(BitConverter.ToString(sha.ComputeHash(file)).Replace("-",""),expected,
                        StringComparison.OrdinalIgnoreCase)) return 13;
                    string session=" --session_name VidMK_"+Guid.NewGuid().ToString("N");
                    var meter=new Intervals();
                    using(var p=new Process()) {
                        p.StartInfo=Info("--process_id "+pid+session+
                            " --output_stdout --v1_metrics --no_track_input --no_track_gpu --no_track_display --no_console_stats --terminate_on_proc_exit");
                        p.OutputDataReceived+=(s,e)=>meter.Accept(e.Data);
                        p.Start();
                        p.BeginOutputReadLine(); p.BeginErrorReadLine();
                        try {
                            while(!p.WaitForExit(1000)) {
                                if(target.HasExited || view.ReadInt32(4)!=0 ||
                                   unchecked((uint)(Environment.TickCount-view.ReadInt32(0)))>20000) return 0;
                                view.Write(8,meter.Take());
                            }
                            return p.ExitCode;
                        } finally {
                            if(!p.HasExited) {
                                using(var stop=Process.Start(Info("--terminate_existing_session"+session))) stop.WaitForExit(4000);
                            }
                        }
                    }
                }
            } catch { return 1; }
        }
    }
}
