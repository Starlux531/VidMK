using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using System.Threading.Tasks;

namespace VidMK {
    partial class Tests {
        static void CheckPositionMath() {
            var main=new Rect(0,40,1920,1000);
            var other=new Rect(-1600,-200,1600,900);
            var saved=new Rect(-1350,100,660,500);
            Check(WindowMemory.Fit(saved,new[]{main,other},500,390)==saved,"negative desktop coordinates");
            Check(WindowMemory.Fit(saved,new[]{main},500,390)==new Rect(630,290,660,500),"disconnected monitor");
            Check(WindowMemory.Fit(new Rect(980,950,2400,1400),new[]{main},500,390)==main,"smaller work area");
            Check(WindowMemory.Fit(new Rect(1910,100,100,20),new[]{main},500,390)==new Rect(1420,100,500,390),"minimum size");
            Rect r;bool full;
            foreach(string line in new[]{"","bad","NaN|0|640|470|0","1|2|3|-4|1","1|2|3|4|5","1|2|3|Infinity|0"})
                Check(!WindowMemory.Decode(line,out r,out full),"malformed bounds: "+line);
            Check(WindowMemory.Decode("-1023.25|125.5|620|400.75|1",out r,out full)
                && full && r.Left==-1023.25 && r.Height==400.75,"fractional coordinates");
            Console.WriteLine("Screen geometry and invalid settings PASS");
        }
        static void Near(Rect expected,Rect actual,string reason) {
            Check(Math.Abs(expected.X-actual.X)<1.1 && Math.Abs(expected.Y-actual.Y)<1.1 &&
                Math.Abs(expected.Width-actual.Width)<1.1 && Math.Abs(expected.Height-actual.Height)<1.1,
                reason+" expected "+expected+" got "+actual);
        }
        static Rect BoundsOf(Window w) {
            return new Rect(w.Left,w.Top,w.ActualWidth,w.ActualHeight);
        }
        static void CheckLoginSetting() {
            // An isolated, disposable key. No writes to the real Windows startup list.
            string keyPath=@"Software\VidMKTest-"+Guid.NewGuid().ToString("N");
            string exe=@"D:\中文 路径\VidMK.exe";
            string error=null;
            Action<string,string> report=(a,b)=>error=a+b;
            Action<CheckBox,bool> click=(box,value)=>{
                box.IsChecked=value;
                box.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            };
            try {
                using(var key=Registry.CurrentUser.CreateSubKey(keyPath)) {
                    key.SetValue("other","keep");
                    var first=new CheckBox();
                    var login=new LoginStartup(first,exe,report,keyPath);
                    Check(first.IsChecked==false && key.ValueCount==1,"login opt-in");
                    click(first,true);
                    Check(error==null && (string)key.GetValue("TechCore.SZX.VidMK")=="\""+exe+"\" --startup","quoted command "+error);
                    var again=new CheckBox();
                    new LoginStartup(again,exe,report,keyPath);
                    Check(again.IsChecked==true,"restore login option");
                    var moved=new CheckBox();
                    new LoginStartup(moved,@"E:\VidMK.exe",report,keyPath);
                    Check(moved.IsChecked==false && first.IsChecked==true,"new copy");
                    click(moved,true);
                    login.Refresh();
                    Check(first.IsChecked==false && moved.IsChecked==true && key.ValueCount==2,"switch copies");
                    click(moved,false);
                    Check(key.ValueCount==1 && (string)key.GetValue("other")=="keep","remove only VidMK");
                    var invalid=new CheckBox();
                    new LoginStartup(invalid,new string('x',260),report,keyPath);
                    click(invalid,true);
                    Check(error!=null && invalid.IsChecked==false && key.ValueCount==1,"rollback invalid path");
                }
            } finally { Registry.CurrentUser.DeleteSubKey(keyPath,false); }
        }

        static int WindowTests() {
            CheckPositionMath();
            var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            var cold=new Panel(Path.GetFullPath(Path.Combine("build","LoginTests",Guid.NewGuid().ToString("N"))));
            cold.Window.ShowInTaskbar=false;
            cold.Window.ShowActivated=false;
            cold.Window.Opacity=0;
            cold.Start();
            app.Startup+=async (s,e)=>{
                try {
                    await Task.Delay(400);
                    Check(!cold.Window.IsVisible && cold.Get<RadioButton>("Off").IsChecked==true &&
                        cold.Get<CheckBox>("FrameCheck").IsChecked==false && cold.Get<CheckBox>("Record").IsChecked==false,"tray-only startup");
                    cold.Restore();
                    await Task.Delay(120);
                    Check(cold.Window.IsVisible && cold.Window.WindowState==WindowState.Normal,"first open from tray");
                    cold.Window.Close();
                    CheckLoginSetting();
                    Console.WriteLine("PASS login option, tray-only startup and first open");
                    var folder=Path.GetFullPath(Path.Combine("build","WindowTests",Guid.NewGuid().ToString("N")));
                    Directory.CreateDirectory(folder);
                    string path=Path.Combine(folder,"window.txt");
                    string look=Path.Combine(folder,"appearance.txt");
                    File.WriteAllLines(look,new[]{"Candy","off"});
                    string issue=null;
                    Window w=null;WindowMemory state=null;
                    Action create=()=>{
                        var p=new Panel(folder);
                        w=p.Window;
                        w.ShowInTaskbar=false;w.ShowActivated=false;w.Opacity=0;
                        w.StateChanged+=(sender,args)=>{if(w.WindowState==WindowState.Minimized)w.Hide();};
                        state=new WindowMemory(w,folder,(a,b)=>issue=a+b);
                        Check(((Skin)p.Get<System.Windows.Controls.ComboBox>("Skin").SelectedItem).Id==Look.Candy,"skin lost");
                        w.Show();
                    };
                    create();
                    Check(w.WindowStartupLocation==WindowStartupLocation.CenterScreen,"first launch");
                    var area=SystemParameters.WorkArea;
                    w.Left=area.Left+36;w.Top=area.Top+42;
                    w.Width=Math.Min(671,area.Width-52);w.Height=Math.Min(535,area.Height-65);
                    await Task.Delay(650);
                    var normal=BoundsOf(w);
                    Rect stored;bool full;
                    Check(WindowMemory.Decode(File.ReadAllText(path),out stored,out full)&&!full,"save after drag");
                    Near(normal,stored,"debounce");
                    w.Left+=8;w.Height+=7;w.UpdateLayout();
                    normal=BoundsOf(w);
                    w.Close();
                    create();await Task.Delay(100);
                    Near(normal,BoundsOf(w),"immediate exit");
                    w.WindowState=WindowState.Minimized;
                    Check(!w.IsVisible,"minimized to tray");
                    state.Show();await Task.Delay(120);
                    Near(normal,BoundsOf(w),"restore from tray");
                    w.WindowState=WindowState.Minimized;w.Close();
                    create();await Task.Delay(100);
                    Check(w.WindowState==WindowState.Normal,"reopened minimized");
                    Near(normal,BoundsOf(w),"exit via tray");
                    w.WindowState=WindowState.Maximized;await Task.Delay(120);
                    w.WindowState=WindowState.Minimized;state.Show();await Task.Delay(120);
                    Check(w.WindowState==WindowState.Maximized,"maximized tray restore");
                    w.WindowState=WindowState.Minimized;w.Close();
                    create();await Task.Delay(150);
                    Check(w.WindowState==WindowState.Maximized,"reopen maximized");
                    w.WindowState=WindowState.Normal;await Task.Delay(150);
                    Near(normal,BoundsOf(w),"normal bounds after maximize");
                    w.Close();
                    File.WriteAllText(path,"invalid");
                    create();Check(w.WindowStartupLocation==WindowStartupLocation.CenterScreen,"bad file fallback");w.Close();
                    Check(issue==null,issue);
                    Check(File.ReadAllLines(look)[0]=="Candy" && !File.Exists(path+".tmp"),"independent settings");
                    Console.WriteLine("Move, resize, immediate exit, tray, maximized restore and damaged file PASS");
                    app.Shutdown(0);
                }catch(Exception ex){Console.WriteLine(ex);app.Shutdown(1);}
            };
            return Program.Run(app,cold.Window,true);
        }
    }
}
