using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Threading;

namespace VidMK {
    // Each session accepts only a fixed operation. No paths, code or process targets are sent.
    internal sealed class StrongSession : IDisposable {
        readonly string key;
        readonly EventWaitHandle request,ready,stop;
        Process worker;
        public bool Alive { get { return worker!=null && !worker.HasExited; } }
        static string Key(Guid nonce) { return @"Local\VidMKStrong_"+nonce.ToString("N"); }
        static EventWaitHandle Create(string name) {
            bool fresh;
            var ev=new EventWaitHandle(false,EventResetMode.AutoReset,name,out fresh);
            if (!fresh) { ev.Dispose(); throw new InvalidOperationException(L.T("优化会话已存在。")); }
            return ev;
        }
        internal StrongSession() {
            key=Key(Guid.NewGuid());
            request=Create(key+"_run");
            ready=Create(key+"_ready");
            stop=Create(key+"_stop");
        }
        public static StrongSession Start() {
            var session=new StrongSession();
            try { session.Connect(true); return session; }
            catch { session.Dispose(); throw; }
        }
        internal void Connect(bool elevate) {
            using(var current=Process.GetCurrentProcess()) {
                string args="--strong-session "+current.Id.ToString(CultureInfo.InvariantCulture)+" "+key.Substring(key.Length-32);
                var info=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,args) {
                    UseShellExecute=elevate,WindowStyle=ProcessWindowStyle.Hidden,CreateNoWindow=true
                };
                if (elevate) info.Verb="runas";
                worker=Process.Start(info);
            }
            WaitReady(true);
        }
        void WaitReady(bool starting) {
            var clock=Stopwatch.StartNew();
            while(!ready.WaitOne(150)) {
                if(!Alive) throw Failure(worker.ExitCode);
                if(starting && clock.Elapsed.TotalSeconds>15) throw new TimeoutException(L.T("强力优化未能启动。"));
            }
        }
        internal sealed class FailureException : InvalidOperationException {
            public readonly string Diagnostic;
            public FailureException(int code) : base(L.F("强力优化中止，返回码 0x{0:X8}。部分步骤可能已完成。",code)) {
                Diagnostic="强力优化中止，返回码 0x"+code.ToString("X8")+"。部分步骤可能已完成。";
            }
        }
        static Exception Failure(int code) {return new FailureException(code);}
        public void Run() {
            if(!Alive) throw new InvalidOperationException(L.T("强力优化会话已结束。"));
            request.Set();
            WaitReady(false);
        }
        public static void Once() {
            var info=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--strong-once") {
                UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden
            };
            using(var helper=Process.Start(info)) {
                helper.WaitForExit();
                if(helper.ExitCode!=0) throw Failure(helper.ExitCode);
            }
        }
        public void Dispose() {
            stop.Set();
            if (worker!=null) worker.Dispose();
            request.Dispose(); ready.Dispose(); stop.Dispose();
        }
        internal static int Serve(string[] args,Func<int> run) {
            try {
                int id; Guid nonce;
                if(args.Length!=3 || args[0]!="--strong-session" || !int.TryParse(args[1],out id)
                    || !Guid.TryParseExact(args[2],"N",out nonce)) return 87;
                string name=Key(nonce);
                using(var parent=Process.GetProcessById(id))
                using(var finish=EventWaitHandle.OpenExisting(name+"_stop"))
                using(var action=EventWaitHandle.OpenExisting(name+"_run"))
                using(var ready=EventWaitHandle.OpenExisting(name+"_ready")) {
                    if(parent.HasExited || !String.Equals(parent.MainModule.FileName,Assembly.GetExecutingAssembly().Location,StringComparison.OrdinalIgnoreCase)) return 87;
                    var signals=new WaitHandle[]{finish,action};
                    ready.Set();
                    while(!parent.HasExited) {
                        int signal=WaitHandle.WaitAny(signals,1500);
                        if(signal==0 || parent.HasExited) break;
                        if(signal!=1) continue;
                        int result=run();
                        if(result!=0) return result;
                        ready.Set();
                    }
                    return 0;
                }
            } catch { return 1; }
        }
    }
}
