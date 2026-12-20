using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace VidMK {
    internal sealed class VideoCard {
        public string Name, Key;
        public double Total;
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Desc {
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name;
            public uint Vendor, Device, SubSystem, Revision;
            public UIntPtr Dedicated, System, Shared;
            public uint Low, High, Flags;
        }
        [DllImport("dxgi.dll")]
        static extern int CreateDXGIFactory1(ref Guid iid,out IntPtr factory);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int EnumAdapters1(IntPtr factory,uint index,out IntPtr adapter);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int GetDesc1(IntPtr adapter,out Desc desc);
        static Delegate Method(IntPtr obj,int slot,Type type) {
            return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size),type);
        }
        // Match DXGI and Windows performance instances by adapter LUID, never by GPU index.
        public static VideoCard Find() {
            Guid iid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
            IntPtr factory;
            Marshal.ThrowExceptionForHR(CreateDXGIFactory1(ref iid,out factory));
            VideoCard best=null;
            try {
                var next=(EnumAdapters1)Method(factory,12,typeof(EnumAdapters1));
                for(uint i=0;i<64;i++) {
                    IntPtr adapter;
                    if(next(factory,i,out adapter)<0) break;
                    try {
                        var read=(GetDesc1)Method(adapter,10,typeof(GetDesc1));
                        Desc desc;
                        if(read(adapter,out desc)<0 || (desc.Flags&2)!=0) continue;
                        double gib=desc.Dedicated.ToUInt64()/1073741824.0;
                        if(best==null || gib>best.Total)
                            best=new VideoCard { Name=desc.Name,Total=gib,
                                Key=String.Format("luid_0x{0:x8}_0x{1:x8}_phys_0",desc.High,desc.Low) };
                    } finally { Marshal.Release(adapter); }
                }
            } finally { Marshal.Release(factory); }
            return best;
        }
    }
    internal sealed class GpuApp {
        public int Pid;
        public string Name {get;set;}
        public double Dedicated, Shared;
        public double? WorkingSetMiB, PrivateBytesMiB;
        public override string ToString() { return Name+"   ·   "+Pid; }
    }
    internal sealed class GpuSample {
        public VideoCard Card;
        public double Dedicated, Shared;
        public double? Load;
        public List<GpuApp> Apps=new List<GpuApp>();
        public bool ProcessesAvailable;
        public double Percent { get { return Card.Total>0 ? Dedicated*100/Card.Total : 0; } }
    }
    internal sealed class GraphicsReader {
        VideoCard card;
        static InstanceDataCollectionCollection Category(string name) {
            return new PerformanceCounterCategory(name).ReadCategory();
        }
        public static double? DedicatedNow(VideoCard gpu) {
            if(gpu==null) return null;
            try {
                return Category("GPU Adapter Memory")["Dedicated Usage"][gpu.Key].RawValue/1073741824.0;
            } catch { return null; }
        }
        public GpuSample Read(int watchedPid=0) {
            try {
                if(card==null) card=VideoCard.Find();
                if(card==null) return null;
                var counts=Category("GPU Adapter Memory");
                var snap=new GpuSample { Card=card,
                    Dedicated=counts["Dedicated Usage"][card.Key].RawValue/1073741824.0,
                    Shared=counts["Shared Usage"][card.Key].RawValue/1073741824.0 };
                try {snap.Load=Engines(Category("GPU Engine")["Running Time"],card.Key);} catch { prior=null; }
                try {
                    var counters=Category("GPU Process Memory");
                    double? working=null,privateMiB=null;
                    var names=new Dictionary<int,string>();
                    foreach(var p in Process.GetProcesses()) using(p) {
                        try {
                            names[p.Id]=p.ProcessName;
                            // Use the same process snapshot already taken for the GPU list.
                            if(p.Id==watchedPid && watchedPid!=0) {
                                working=p.WorkingSet64/1048576.0;
                                privateMiB=p.PrivateMemorySize64/1048576.0;
                            }
                        } catch (InvalidOperationException) {} catch (System.ComponentModel.Win32Exception) {}
                    }
                    foreach(InstanceData row in counters["Dedicated Usage"].Values) {
                        string key=row.InstanceName;
                        int split=key.IndexOf("_luid_",StringComparison.OrdinalIgnoreCase);
                        int pid;
                        if(split<5 || !key.EndsWith("_"+card.Key,StringComparison.OrdinalIgnoreCase)
                            || !int.TryParse(key.Substring(4,split-4),out pid) || pid<=0) continue;
                        var shared=counters["Shared Usage"][key];
                        if(shared==null || (row.RawValue==0 && shared.RawValue==0)) continue;
                        string name;
                        if(!names.TryGetValue(pid,out name)) continue;
                        snap.Apps.Add(new GpuApp { Pid=pid,Name=name,Dedicated=row.RawValue/1048576.0,Shared=shared.RawValue/1048576.0,
                            WorkingSetMiB=pid==watchedPid?working:null,PrivateBytesMiB=pid==watchedPid?privateMiB:null });
                    }
                    snap.Apps=snap.Apps.OrderByDescending(a=>a.Dedicated).ToList();
                    snap.ProcessesAvailable=true;
                } catch { snap.Apps.Clear(); }
                return snap;
            } catch { card=null; prior=null; return null; }
        }
        Dictionary<string,long> prior;
        long last;
        double? Engines(InstanceDataCollection rows,string key) {
            var now=new Dictionary<string,long>();
            var engines=new Dictionary<string,long>();
            long tick=Stopwatch.GetTimestamp();
            string marker="_"+key+"_eng_";
            foreach(InstanceData row in rows.Values) {
                string id=row.InstanceName;
                int pos=id.IndexOf(marker,StringComparison.OrdinalIgnoreCase);
                if(pos<0) continue;
                now[id]=row.RawValue;
                long previous;
                if(prior==null || !prior.TryGetValue(id,out previous)) continue;
                string engine=id.Substring(pos);
                long total;
                engines.TryGetValue(engine,out total);
                engines[engine]=total+Math.Max(0,row.RawValue-previous);
            }
            double elapsed=(tick-last)/(double)Stopwatch.Frequency;
            prior=now; last=tick;
            if(engines.Count==0 || elapsed<=0 || elapsed>10) return null;
            // Running Time is expressed in 100 ns ticks. Report the busiest engine.
            return Math.Min(100,engines.Values.Max()/(elapsed*100000.0));
        }
    }
}
