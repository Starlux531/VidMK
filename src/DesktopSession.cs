using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;

namespace VidMK {
    // Keep helpers outside this lifecycle. A recovery never repeats helper operations.
    internal static class DesktopSession {
        const string Instance=@"Local\VidMKMemory_25f88091";
        internal const string Recovery="--recover", TrayRecovery="--recover-tray";

        internal static void Log(string folder,string action,Exception ex=null) {
            try {
                Directory.CreateDirectory(folder);
                string path=Path.Combine(folder,"runtime.log");
                if(File.Exists(path) && new FileInfo(path).Length>=65536)
                    File.WriteAllText(path,"");
                if(ex!=null) {
                    ex=ex.GetBaseException();
                    action+=" "+ex.GetType().Name+" 0x"+ex.HResult.ToString("X8");
                    var frames=new StackTrace(ex,false).GetFrames();
                    if(frames!=null)for(int i=0;i<Math.Min(8,frames.Length);i++) {
                        var method=frames[i].GetMethod();
                        if(method!=null && method.DeclaringType!=null)
                            action+=" "+method.DeclaringType.Name+"."+method.Name;
                    }
                }
                File.AppendAllText(path,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" "+action+Environment.NewLine);
            } catch(Exception) { /* A read-only profile must not prevent startup. */ }
        }

        internal static int Open(string[] args) {
            string arg=args.Length==1 ? args[0] : "";
            bool startup=arg==LoginStartup.Argument;
            bool recovered=arg==Recovery || arg==TrayRecovery;
            bool hidden=startup || arg==TrayRecovery;
            string name=Instance;
            string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VidMK");
#if PROBE
            name+="_probe_"+Tests.LifetimeId;
            folder=Tests.LifetimeFolder;
#endif
            bool first;
            using(var mutex=new Mutex(true,name,out first)) {
                if(!first) {
                    if(!startup && !recovered) {
                        try {
                            using(var request=EventWaitHandle.OpenExisting(name+"_show"))request.Set();
                        } catch(WaitHandleCannotBeOpenedException) {
                            L.Load(folder);
                            MessageBox.Show(L.T("VidMK 已在运行，可双击托盘图标打开。"),"VidMK");
                        }
                    }
                    return 0;
                }
                using(var request=new EventWaitHandle(false,EventResetMode.AutoReset,name+"_show")) {
                    var app=new Application();
                    var panel=new Panel(folder);
                    app.SessionEnding+=(s,e)=>panel.EndingSession=true;
                    AppDomain.CurrentDomain.UnhandledException+=(s,e)=>Log(folder,"fatal",e.ExceptionObject as Exception);
                    panel.Start(request);
                    Log(folder,recovered?"recovered":hidden?"login":"start");
                    if(recovered)panel.ReportRecovery(hidden);
#if PROBE
                    Tests.PrepareLifetime(app,panel,recovered);
#endif
                    try {
                        int result=Program.Run(app,panel.Window,hidden);
                        Log(folder,"exit "+result);
                        return result;
                    } catch(Exception ex) {
                        Log(folder,"dispatcher",ex);
                        // Never retry a failed retry, a user exit or a Windows sign-out.
                        if(recovered || panel.EndingSession || panel.ClosingDown || !panel.Started)throw;
                        hidden=panel.InTray;
                    }
                }
            }
            // Both named handles must be released before a replacement can acquire them.
            string restart=hidden ? TrayRecovery : Recovery;
            Log(folder,"recover "+restart);
            using(var replacement=Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,restart) {
                UseShellExecute=false,CreateNoWindow=true
            })) { }
            return 1;
        }
    }
}
