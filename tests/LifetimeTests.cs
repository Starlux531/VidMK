using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace VidMK {
    partial class Tests {
        internal static string LifetimeId { get { return Environment.GetEnvironmentVariable("VIDMK_PROBE_ID"); } }
        internal static string LifetimeFolder { get { return Path.GetFullPath(Path.Combine("build","LifetimeTests",LifetimeId)); } }
        static Process Child(string arg) {
            return Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,arg) {
                UseShellExecute=false,CreateNoWindow=true
            });
        }
        internal static void PrepareLifetime(Application app,Panel panel,bool recovered) {
            var w=panel.Window;
            w.Opacity=0;w.ShowInTaskbar=false;w.ShowActivated=false;
            app.Startup+=async (s,e)=>{
                try {
                    await Task.Delay(750);
                    Check(!w.IsVisible && panel.Started,"background sampling");
                    Check(panel.Get<RadioButton>("Off").IsChecked==true && panel.Get<CheckBox>("Record").IsChecked==false,"safe defaults");
                    if(recovered) {
                        Check(panel.Get<TextBlock>("Status").Text.Contains("已恢复"),"recovery banner");
                        File.WriteAllText(Path.Combine(LifetimeFolder,"ok"),"PASS");
                        panel.ExitFromTray();
                        return;
                    }
                    using(var duplicate=Child("--lifetime-show")) {
                        for(int i=0;i<50 && (!w.IsVisible || !duplicate.HasExited);i++)await Task.Delay(100);
                        Check(duplicate.HasExited && duplicate.ExitCode==0 && w.IsVisible,"duplicate must restore the running UI");
                    }
                    w.WindowState=WindowState.Minimized;
                    await Task.Delay(150);
                    Check(!w.IsVisible,"minimize to tray");
                    panel.SimulateRelease=async heavy=>{await Task.Delay(300);};
                    panel.Get<Button>("Gentle").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    panel.ExitFromTray();
                    await Task.Delay(2400);
                    Check(w.IsVisible && panel.Get<Button>("Gentle").IsEnabled && !panel.ClosingDown,"cancel busy exit and continue");
                    w.WindowState=WindowState.Minimized;
                    await Task.Delay(200);
                    Check(panel.InTray && !w.IsVisible,"return to tray");
                } catch(Exception ex) {
                    File.WriteAllText(Path.Combine(LifetimeFolder,"fail"),ex.ToString());
                    app.Shutdown(2);
                    return;
                }
                // Throw on the dispatcher after the await, as a failing UI callback would.
                throw new InvalidOperationException("Simulated dispatcher failure");
            };
        }
        static int LifetimeTests() {
            Environment.SetEnvironmentVariable("VIDMK_PROBE_ID",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(LifetimeFolder);
            Console.WriteLine(LifetimeFolder);
            using(var first=Child("--lifetime-start")) {
                Check(first.WaitForExit(18000),"first instance timeout");
                var log=Path.Combine(LifetimeFolder,"runtime.log");
                for(int i=0;i<80 && !File.ReadAllText(log).Contains("exit 0");i++) {
                    if(File.Exists(Path.Combine(LifetimeFolder,"fail")))break;
                    Thread.Sleep(100);
                }
                string text=File.ReadAllText(log);
                Console.WriteLine(text);
                if(File.Exists(Path.Combine(LifetimeFolder,"fail")))throw new Exception(File.ReadAllText(Path.Combine(LifetimeFolder,"fail")));
                Check(first.ExitCode==1 && text.Contains("dispatcher InvalidOperationException") &&
                    text.Contains("recovered") && text.Contains("tray-exit") && text.Contains("exit 0") &&
                    File.Exists(Path.Combine(LifetimeFolder,"ok")),"one recovery followed by normal exit");
            }
            Console.WriteLine("PASS second launch, busy tray exit, dispatcher recovery, clean exit");
            return 0;
        }
    }
}
