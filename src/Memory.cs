using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace VidMK {
    internal struct Memory {
        public double Total, Available, Limit, Committed;
        public double UsedPercent { get { return 100 * (1 - Available / Total); } }
        public double CommitPercent { get { return 100 * Committed / Limit; } }

        [StructLayout(LayoutKind.Sequential)]
        struct Info {
            public uint Size;
            public UIntPtr Commit, Limit, Peak, Total, Available, Cache, Kernel, Paged, NonPaged, Page;
            public uint Handles, Processes, Threads;
        }
        [DllImport("psapi.dll", SetLastError=true)]
        static extern bool GetPerformanceInfo(out Info info, int size);
        public static Memory Read() {
            Info info;
            if (!GetPerformanceInfo(out info, Marshal.SizeOf(typeof(Info))))
                throw new Win32Exception();
            double unit = info.Page.ToUInt64() / 1073741824.0;
            if (unit <= 0 || info.Total == UIntPtr.Zero || info.Limit == UIntPtr.Zero)
                throw new InvalidOperationException(L.T("系统未返回有效的内存容量。"));
            return new Memory { Total=unit*info.Total.ToUInt64(), Available=unit*info.Available.ToUInt64(),
                Committed=unit*info.Commit.ToUInt64(), Limit=unit*info.Limit.ToUInt64() };
        }
    }

    // Elapsed time comes from a monotonic clock. A sleep or a stalled monitor breaks the streak.
    internal class Guard {
        double since = -1, previous = -1, lastRun = -3600, lastStrong = -3600;
        public void Reset() { since = previous = -1; }
        public void Ran(double now,bool strong) {
            Reset();
            lastRun=now;
            if(strong) lastStrong=now;
        }
        public static int Delay(bool strong) { return strong ? 30 : 10; }
        public double Remaining(double now, bool strong) {
            return Math.Max(0, (strong ? lastStrong+1200 : lastRun+45) - now);
        }
        public bool Due(double now, double used, int threshold, bool strong) {
            if (used < threshold) { Reset(); return false; }
            if (since < 0 || now - previous > 6) since = now;
            previous = now;
            return now - since >= Delay(strong) && Remaining(now,strong)==0;
        }
    }

    internal class Protection {
        // Compare executable names, including helper processes that run outside the simulator.
        static readonly string[] builtins = {
            "x-plane", "xplane", "flightsimulator", "microsoftflightsimulator", "fsx", "prepar3d",
            "aerofly", "dcs", "xpilot", "x-camera", "xpilot-plugin", "xswiftbus", "swiftguicore",
            "vpilot", "volanta", "navigraph", "littlenavmap", "simconnect", "fsuipc", "xpuipc",
            "activesky", "as_xp", "asxp", "simbrief", "vatspy", "beyondatc", "sayintentions",
            "couatl", "fslivetraffic", "fstraffic", "fsltl", "autoortho", "x-world", "xorganizer",
            "x-csl", "xenviro", "pilot2atc", "simtoolkitpro", "spad.neXt", "trackir", "opentrack",
            "vrserver", "vrcompositor", "vrdashboard", "ovr", "virtualdesktop", "steamvr",
            "explorer", "sihost", "taskhostw", "runtimebroker", "applicationframehost",
            "startmenuexperiencehost", "shellexperiencehost", "searchhost", "textinputhost",
            "ctfmon", "dwm", "fontdrvhost", "winlogon", "csrss", "conhost", "audiodg",
            "securityhealth", "nvcontainer", "nvidia", "radeon", "amdsoftware", "miller", "vidmk"
        };
        readonly string[] extra;
        public Protection(string input) {
            extra = input.Split(new[]{',','，',';','；','、','\n','\r'}, StringSplitOptions.RemoveEmptyEntries)
                .Select(s=>s.Trim()).Where(s=>s.Length>0).ToArray();
        }
        public bool Skip(string name) {
            return String.IsNullOrWhiteSpace(name)
                || builtins.Any(n=>name.StartsWith(n,StringComparison.OrdinalIgnoreCase))
                || extra.Any(n=>String.Equals(n,name,StringComparison.OrdinalIgnoreCase)
                    || String.Equals(n,name+".exe",StringComparison.OrdinalIgnoreCase));
        }
    }

    internal class Result {
        public int Done, Failed, Eligible;
        public readonly System.Collections.Generic.List<string> Names = new System.Collections.Generic.List<string>();
    }

    internal static class Cleaner {
        [DllImport("kernel32.dll", SetLastError=true)]
        static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern bool QueryFullProcessImageName(SafeProcessHandle proc, uint flags, StringBuilder name, ref int size);
        [DllImport("psapi.dll", SetLastError=true)]
        static extern bool EmptyWorkingSet(SafeProcessHandle proc);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
        [DllImport("advapi32.dll",SetLastError=true)]
        static extern bool OpenProcessToken(SafeProcessHandle proc,uint access,out SafeAccessTokenHandle token);

        const uint Query = 0x1000, SetQuota = 0x100;
        static readonly string WindowsRoot = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + @"\";
        internal static int Foreground() {
            int pid;
            GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            return pid;
        }
        static bool OwnedBy(SafeProcessHandle proc, SecurityIdentifier user) {
            SafeAccessTokenHandle token;
            if (!OpenProcessToken(proc,8,out token)) return false;
            using (token)
            using (var id = new WindowsIdentity(token.DangerousGetHandle())) return user.Equals(id.User);
        }
        internal static bool TryOne(int pid, Protection rules, SecurityIdentifier user, bool preview, Result result) {
            using (var handle = OpenProcess(Query | SetQuota, false, pid)) {
                if (handle.IsInvalid) return false;
                int size = 1024;
                var path = new StringBuilder(size);
                if (!QueryFullProcessImageName(handle, 0, path, ref size)) return false;
                string file = path.ToString();
                if (file.StartsWith(WindowsRoot,StringComparison.OrdinalIgnoreCase)
                    || rules.Skip(Path.GetFileNameWithoutExtension(file))
                    || !OwnedBy(handle,user) || pid == Foreground()) return false;
                result.Eligible++;
                if (preview) { result.Names.Add(Path.GetFileName(file)); return true; }
                if (EmptyWorkingSet(handle)) result.Done++;
                else result.Failed++;
                return true;
            }
        }
        // Only one batch can run at a time. Avoid repeatedly evicting a reloaded application.
        static readonly Dictionary<int,long> recent = new Dictionary<int,long>();
        static readonly Stopwatch clock=Stopwatch.StartNew();
        internal static bool StopBatch(int count,bool automatic,double usage,int threshold) {
            if (automatic) return count>=4 || usage<=threshold-3;
            return count>=8;
        }
        internal static bool Quiet(double elapsedMs,double cpuMs) {
            return elapsedMs>=300 && cpuMs>=0 && cpuMs<elapsedMs*0.04;
        }
        sealed class Candidate {
            public Process App;
            public long Working;
            public double Cpu;
        }
        public static Result Background(Protection rules,bool preview,bool automatic=false,int threshold=85,int previousWindow=0) {
            var result = new Result();
            var candidates = new List<Candidate>();
            using (var current=Process.GetCurrentProcess())
            using (var owner=WindowsIdentity.GetCurrent()) {
                int session = current.SessionId, own = current.Id, foreground=Foreground();
                long now=clock.ElapsedMilliseconds;
                foreach(int id in recent.Where(pair=>now-pair.Value>=300000).Select(pair=>pair.Key).ToList())
                    recent.Remove(id);
                var apps=Process.GetProcesses();
                try {
                    foreach (var p in apps) {
                        try {
                            if (p.Id==own || p.Id==foreground || p.Id==previousWindow || p.SessionId!=session
                                || recent.ContainsKey(p.Id) || p.WorkingSet64<48L*1024*1024 || rules.Skip(p.ProcessName)) continue;
                            candidates.Add(new Candidate{App=p,Working=p.WorkingSet64,Cpu=p.TotalProcessorTime.TotalMilliseconds});
                        } catch (Win32Exception) { }
                          catch (InvalidOperationException) { }
                          catch (System.Security.SecurityException) { }
                          catch (UnauthorizedAccessException) { }
                    }
                    if (candidates.Count==0) return result;
                    long start=clock.ElapsedMilliseconds;
                    Thread.Sleep(400);
                    foreach (var item in candidates.OrderByDescending(c=>c.Working)) {
                        if (!preview && StopBatch(result.Done,automatic,automatic ? Memory.Read().UsedPercent : 0,threshold)) break;
                        var p=item.App;
                        try {
                            if (p.HasExited || !Quiet(clock.ElapsedMilliseconds-start,p.TotalProcessorTime.TotalMilliseconds-item.Cpu)) continue;
                            int done=result.Done;
                            TryOne(p.Id,rules,owner.User,preview,result);
                            if (result.Done>done) {
                                recent[p.Id]=clock.ElapsedMilliseconds;
                                Thread.Sleep(350);
                            }
                        } catch (Win32Exception) { }
                          catch (InvalidOperationException) { }
                          catch (ArgumentException) { }
                          catch (System.Security.SecurityException) { }
                          catch (UnauthorizedAccessException) { }
                    }
                } finally { foreach(var app in apps) app.Dispose(); }
            }
            return result;
        }
    }

    // Only fixed system memory operations, no process targets.
    internal static class GlobalTrim {
        [StructLayout(LayoutKind.Sequential)]
        struct Privilege { public uint Count, Low; public int High; public uint Attributes; }
        [StructLayout(LayoutKind.Sequential)]
        struct Luid { public uint Low; public int High; }
        [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool LookupPrivilegeValue(string system,string privilege,out Luid id);
        [DllImport("advapi32.dll",SetLastError=true)]
        static extern bool AdjustTokenPrivileges(IntPtr token,bool disable,ref Privilege state,int size,IntPtr previous,IntPtr returned);
        [DllImport("advapi32.dll",SetLastError=true)]
        static extern bool OpenProcessToken(IntPtr process,uint access,out SafeAccessTokenHandle token);
        [DllImport("ntdll.dll")]
        static extern int NtSetSystemInformation(int kind,ref int command,int length);

        internal static int Sequence(Func<int,int> apply) {
            foreach (int command in new[]{2,3,4}) {
                int code=apply(command);
                if(code!=0) return code;
            }
            return 0;
        }
        static int Apply(int command) {
            const int SystemMemoryListInformation=80;
            return NtSetSystemInformation(SystemMemoryListInformation,ref command,sizeof(int));
        }

        // Keep Run() as the single-step entry used by the original trace comparison.
        public static int Run() { return Execute(false); }
        public static int Strong() { return Execute(true); }
        static int Execute(bool strong) {
            using (var process=Process.GetCurrentProcess()) {
                SafeAccessTokenHandle token;
                Luid id;
                if (!LookupPrivilegeValue(null,"SeProfileSingleProcessPrivilege",out id)
                    || !OpenProcessToken(process.Handle,0x28,out token)) return Marshal.GetLastWin32Error();
                using (token) {
                    var priv = new Privilege { Count=1, Low=id.Low, High=id.High, Attributes=2 };
                    bool set = AdjustTokenPrivileges(token.DangerousGetHandle(),false,ref priv,0,IntPtr.Zero,IntPtr.Zero);
                    int error = Marshal.GetLastWin32Error();
                    if (!set || error != 0) return error == 0 ? 1314 : error;
                    return strong ? Sequence(Apply) : Apply(2);
                }
            }
        }
    }
}
