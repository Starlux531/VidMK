using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace VidMK {
    // Store WPF logical coordinates, not pixels, independently of the selected skin.
    internal sealed class WindowMemory {
        readonly Window window;
        readonly string path;
        readonly Action<string,string> report;
        readonly DispatcherTimer idle=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(450) };
        bool maximized,ready;
        string saved;

        public WindowMemory(Window owner,string folder,Action<string,string> onError) {
            window=owner;path=Path.Combine(folder,"window.txt");report=onError;
            Load();
            idle.Tick+=(s,e)=>Save();
            window.Loaded+=(s,e)=>{
                if(ready)return;
                // Establish the normal rectangle before maximizing on its monitor.
                if(maximized)window.WindowState=WindowState.Maximized;
                ready=true;
            };
            window.LocationChanged+=(s,e)=>Changed();
            window.SizeChanged+=(s,e)=>Changed();
            window.StateChanged+=(s,e)=>{
                if(!ready)return;
                if(window.WindowState!=WindowState.Minimized)
                    maximized=window.WindowState==WindowState.Maximized;
                Save();
            };
            window.Closing+=(s,e)=>{if(!e.Cancel)Save();};
            window.Closed+=(s,e)=>idle.Stop();
        }

        void Changed() {
            if(!ready || window.WindowState!=WindowState.Normal)return;
            idle.Stop();idle.Start();
        }

        internal static bool Decode(string line,out Rect bounds,out bool full) {
            bounds=Rect.Empty;full=false;
            var parts=line.Trim().Split('|');
            if(parts.Length!=5 || (parts[4]!="0" && parts[4]!="1"))return false;
            var values=new double[4];
            for(int i=0;i<4;i++) {
                if(!double.TryParse(parts[i],NumberStyles.Float,CultureInfo.InvariantCulture,out values[i])
                    || double.IsNaN(values[i]) || Math.Abs(values[i])>1000000)return false;
            }
            if(values[2]<=0 || values[3]<=0)return false;
            bounds=new Rect(values[0],values[1],values[2],values[3]);
            full=parts[4]=="1";
            return true;
        }

        static Rect[] WorkAreas() {
            // This WPF application is system-DPI aware. Convert virtual-desktop
            // coordinates with a common scale, including negative monitor origins.
            var primary=Forms.Screen.PrimaryScreen;
            if(primary==null)return new[]{SystemParameters.WorkArea};
            double scale=SystemParameters.PrimaryScreenWidth/primary.Bounds.Width;
            return Forms.Screen.AllScreens.OrderByDescending(s=>s.Primary).Select(s=>{
                var a=s.WorkingArea;
                return new Rect(a.Left*scale,a.Top*scale,a.Width*scale,a.Height*scale);
            }).ToArray();
        }

        internal static Rect Fit(Rect bounds,Rect[] areas,double minWidth,double minHeight) {
            Rect work=areas[0];
            double best=0;
            foreach(var area in areas) {
                Rect overlap=Rect.Intersect(area,bounds);
                if(overlap.IsEmpty || overlap.Width*overlap.Height<=best)continue;
                best=overlap.Width*overlap.Height;
                work=area;
            }
            double w=Math.Max(minWidth,Math.Min(work.Width,bounds.Width));
            double h=Math.Max(minHeight,Math.Min(work.Height,bounds.Height));
            double x=best==0?work.Left+(work.Width-w)/2:bounds.Left;
            double y=best==0?work.Top+(work.Height-h)/2:bounds.Top;
            return new Rect(Math.Max(work.Left,Math.Min(work.Right-w,x)),
                Math.Max(work.Top,Math.Min(work.Bottom-h,y)),w,h);
        }

        void Load() {
            try {
                if(!File.Exists(path))return;
                var line=File.ReadAllText(path);
                Rect bounds;
                if(!Decode(line,out bounds,out maximized))return;
                var r=Fit(bounds,WorkAreas(),window.MinWidth,window.MinHeight);
                window.WindowStartupLocation=WindowStartupLocation.Manual;
                window.Left=r.Left;window.Top=r.Top;window.Width=r.Width;window.Height=r.Height;
                saved=line;
            } catch(Exception ex) { report(L.T("无法读取窗口位置"),ex.Message); }
        }

        void Save() {
            idle.Stop();
            if(!ready)return;
            Rect r=window.WindowState==WindowState.Normal?
                new Rect(window.Left,window.Top,window.ActualWidth,window.ActualHeight):window.RestoreBounds;
            if(r.IsEmpty || r.Width<=0 || r.Height<=0 || double.IsNaN(r.X) || double.IsNaN(r.Y))return;
            string value=string.Format(CultureInfo.InvariantCulture,"{0:R}|{1:R}|{2:R}|{3:R}|{4}",
                r.X,r.Y,r.Width,r.Height,maximized?1:0);
            if(value==saved)return;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string tmp=path+".tmp";
                File.WriteAllText(tmp,value);
                if(File.Exists(path))File.Replace(tmp,path,null);
                else File.Move(tmp,path);
                saved=value;
            } catch(Exception ex) { report(L.T("窗口位置未保存"),ex.Message); }
        }

        public void Show() {
            window.Show();
            window.WindowState=maximized?WindowState.Maximized:WindowState.Normal;
        }
    }
}
