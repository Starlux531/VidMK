using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class ReleaseSmoke {
    [STAThread]
    public static int Main(string[] args){
        try{return Run(args[0],args[1]);}catch(Exception ex){Console.WriteLine(ex.GetType().Name+" "+ex.Message);return 1;}
    }
    static int[] GaugePixels(FrameworkElement gauge,double? percent) {
        gauge.GetType().GetMethod("Sample").Invoke(gauge,new object[]{percent});
        gauge.UpdateLayout();
        int w=(int)Math.Ceiling(gauge.ActualWidth), h=(int)Math.Ceiling(gauge.ActualHeight);
        var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        bitmap.Render(gauge);
        var pixels=new int[w*h];
        bitmap.CopyPixels(pixels,w*4,0);
        return pixels;
    }
    static void CheckGauge(Window w,string name,int skin) {
        var gauge=(FrameworkElement)((Border)w.FindName(name)).Child;
        if(gauge.GetType().GetMethod("Seek",BindingFlags.NonPublic|BindingFlags.Instance)!=null)
            throw new Exception("Test clock in release");
        // These readings have identical rounded labels. Only the second activates the cue.
        var before=GaugePixels(gauge,89.999);
        var high=GaugePixels(gauge,90);
        int changes=0;
        for(int i=0;i<high.Length;i++) if(before[i]!=high[i]) changes++;
        if(changes<20) throw new Exception("Missing 90% cue on "+name+" skin "+skin);
        GaugePixels(gauge,null);
    }
    static int Run(string pathToApp,string version) {
        new Application();
        var a=Assembly.LoadFrom(Path.GetFullPath(pathToApp));
        var type=a.GetType("VidMK.Panel",true);
        var placement=a.GetType("VidMK.WindowMemory",true);
        if(type.GetField("placement",BindingFlags.Instance|BindingFlags.NonPublic).FieldType!=placement)throw new Exception("Missing window memory");
        if(type.GetField("SimulateRelease",BindingFlags.NonPublic|BindingFlags.Instance)!=null ||
            type.GetMethod("PreviewLabels",BindingFlags.NonPublic|BindingFlags.Instance)!=null)throw new Exception("Unexpected test hooks in release");
        var folder=Directory.CreateDirectory(Path.GetFullPath("build/ReleaseSmokeTest"));
        File.WriteAllText(Path.Combine(folder.FullName,"language.txt"),"zh-CN");
        var p=Activator.CreateInstance(type,new object[]{folder.FullName});
        var w=(Window)type.GetField("Window").GetValue(p);
        var picker=(ComboBox)w.FindName("Skin");
        var view=(FrameworkElement)w.Content;
        if(!w.Title.Contains(version) || a.GetName().Version.ToString(3)!=version || picker.Items.Count!=10)throw new Exception("Wrong version or skin count");
        ((CheckBox)w.FindName("Motion")).IsChecked=false;
        if(!((RadioButton)w.FindName("Off")).IsChecked.Value)throw new Exception("automatic mode enabled");
        type.GetMethod("DisplayGpu",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(p,new object[]{null});
        for(int i=0;i<10;i++){
            picker.SelectedIndex=i;
            if(((TextBlock)w.FindName("CompanyName")).Text!="TechCore.SZX" ||
                ((TextBlock)w.FindName("Credit")).Text!="by Jack Bluesonar")throw new Exception("Wrong credit "+i);
            foreach(var size in new[]{new Size(736,492),new Size(728,1015),new Size(484,351)}) {
                view.Measure(size);
                view.Arrange(new Rect(new Point(),size));
                view.UpdateLayout();
                var alerts=(CheckBox)w.FindName("SystemAlerts");
                if(alerts.ActualWidth<60 || !alerts.IsEnabled)throw new Exception("System alert toggle "+i+" "+size);
                var option=(CheckBox)w.FindName("LaunchAtLogin");
                var corner=option.TranslatePoint(new Point(option.ActualWidth,option.ActualHeight),view);
                if(option.IsChecked!=false || option.ActualWidth<75 || corner.X>size.Width || corner.Y>size.Height ||
                    option.TranslatePoint(new Point(option.ActualWidth,0),(CheckBox)w.FindName("Record")).X>0)
                    throw new Exception("Login option layout "+i+" "+size);
                var stage=(Canvas)w.FindName("Stage");
                foreach(var id in new[]{"Gentle","Strong"}) {
                    var btn=(Button)w.FindName(id);
                    var pt=btn.TranslatePoint(new Point(btn.ActualWidth/2,btn.ActualHeight/2),view);
                    var result=VisualTreeHelper.HitTest(view,pt);
                    var hit=result==null?null:result.VisualHit;
                    while(hit!=null && hit!=btn)hit=VisualTreeHelper.GetParent(hit);
                    if(hit==null || pt.Y>stage.ActualHeight+stage.TranslatePoint(new Point(),view).Y)
                        throw new Exception("Hit target "+i+" "+id+" "+size);
                }
            }
            view.Measure(new Size(736,710));
            view.Arrange(new Rect(0,0,736,710));
            view.UpdateLayout();
            var bitmap=new RenderTargetBitmap(736,710,96,96,PixelFormats.Pbgra32);
            bitmap.Render(view);
            var pixels=new byte[4*736*710];
            bitmap.CopyPixels(pixels,4*736,0);
            if(pixels[3]!=255 || pixels[pixels.Length-1]!=255 || w.FindName("Scroller")!=null)throw new Exception("Blank or clipped "+i);
            CheckGauge(w,"RamChart",i);
            CheckGauge(w,"VideoChart",i);
            foreach(string id in new[]{"Gentle","Strong"}) {
                var b=(Button)w.FindName(id);
                if(b.ActualHeight<48 || !b.IsEnabled) throw new Exception("Invalid button "+i+" "+id);
            }
        }
        var language=(ComboBox)w.FindName("Language");
        if(language.Items.Count!=18)throw new Exception("Embedded languages");
        language.SelectedIndex=2;
        if(((TextBlock)w.FindName("GentleLabel")).Text!="Gentle")throw new Exception("Release language");
        language.SelectedIndex=0;
        var record=(CheckBox)w.FindName("Record");
        record.IsChecked=true;
        var path=((TextBlock)w.FindName("RecordPath")).Text.Replace("正在记录 · ","");
        record.IsChecked=false;
        var rows=File.ReadAllLines(path);
        if(rows.Length!=5 || !rows[0].EndsWith("frame_max_ms,note") || !rows[1].Contains(",ai_prompt,") ||
            !rows[2].Contains(",system,") || !rows[3].Contains(",open,") || !rows[4].Contains(",summary,"))throw new Exception("Release CSV");
        if(!((TextBlock)w.FindName("RecordPath")).Text.Contains("请将记录结果交由您的AI智能体诊断") ||
            ((Button)w.FindName("LocateRecord")).Visibility!=Visibility.Visible)throw new Exception("Release reminder");
        Console.WriteLine("Native CSV start and stop PASS");
        Console.WriteLine("Release "+a.GetName().Version+" PASS: 10 native views, 20 pressure cues, missing GPU fallback, 60 hit targets, settings, no probe hooks");
        return 0;
    }
}
