using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media.Effects;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace VidMK {
    internal partial class Panel {
        readonly Meter ramMeter=new Meter(false),videoMeter=new Meter(true);
        OptimizationArt feedback;
        MetricCard ramCard,videoCard;
        Rankings ranking;
        ComboBox skins;
        CheckBox motion;
        Skin currentSkin;
        bool Moving { get { return motion.IsChecked==true && Window.IsVisible && Window.WindowState!=WindowState.Minimized; } }
        string AppearanceFile { get { return Path.Combine(folder,"appearance.txt"); } }

        void SetupSkins() {
            skins=Get<ComboBox>("Skin");
            motion=Get<CheckBox>("Motion");
            ramCard=new MetricCard(Window,Get<Border>("RamPanel"),ramMeter,false);
            videoCard=new MetricCard(Window,Get<Border>("VideoPanel"),videoMeter,true);
            ranking=new Rankings(Get<StackPanel>("Ranks"),Get<Grid>("RankHead"));
            feedback=new OptimizationArt(ramMeter,videoMeter);
            Get<Canvas>("Page").Children.Add(feedback);
            Window.PreviewKeyDown+=(s,e)=>{
                if(currentSkin.Id!=Look.Phosphor || e.IsRepeat || Keyboard.Modifiers!=ModifierKeys.None ||
                   !(Window.IsActive && !busy) || skins.IsDropDownOpen || (target!=null && target.IsDropDownOpen) ||
                   Keyboard.FocusedElement is TextBox) return;
                if(e.Key!=Key.F1 && e.Key!=Key.F2) return;
                e.Handled=true;
                Get<Button>(e.Key==Key.F2?"Strong":"Gentle").Focus();
            };
            skins.ItemsSource=Skin.All;
            string[] prefs=new string[0];
            try { if(File.Exists(AppearanceFile)) prefs=File.ReadAllLines(AppearanceFile); }
            catch(Exception ex) { Status(L.T("无法读取外观设置"),ex.Message); }
            motion.IsChecked=prefs.Length>1 ? prefs[1]!="off" : SystemParameters.ClientAreaAnimation;
            skins.SelectedItem=Skin.All.FirstOrDefault(s=>s.Id.ToString()==prefs.FirstOrDefault()) ?? Skin.All[0];
            skins.SelectionChanged+=(s,e)=>{ if(skins.SelectedItem!=null) { ApplySkin(); SaveAppearance(); } };
            motion.Checked+=MotionChanged;
            motion.Unchecked+=MotionChanged;
            Window.IsVisibleChanged+=(s,e)=>SetMotion();
            Window.StateChanged+=(s,e)=>SetMotion();
            var shell=Get<Grid>("Shell");
            shell.SizeChanged+=(s,e)=>LayoutSkin();
            Get<Canvas>("Stage").SizeChanged+=(s,e)=>LayoutSkin();
            foreach(string name in new[]{"Gentle","Strong","Preview"}) {
                var button=Get<Button>(name);
                var shift=new TranslateTransform();
                button.RenderTransform=shift;
                button.MouseEnter+=(s,e)=>{ if(Moving && button.IsEnabled) shift.BeginAnimation(TranslateTransform.YProperty,Transition(shift.Y,-2,130)); };
                button.MouseLeave+=(s,e)=>{ if(Moving) shift.BeginAnimation(TranslateTransform.YProperty,Transition(shift.Y,0,160)); };
            }
            ApplySkin();
        }
        void MotionChanged(object sender,RoutedEventArgs e) { SetMotion(); SaveAppearance(); }
        void SaveAppearance() {
            try {
                Directory.CreateDirectory(folder);
                File.WriteAllLines(AppearanceFile,new[]{currentSkin.Id.ToString(),motion.IsChecked==true?"on":"off"});
            } catch(Exception ex) { Status(L.T("本次外观已切换，未能保存"),ex.Message); }
        }
        static DoubleAnimation Transition(double start,double end,int ms) {
            return new DoubleAnimation(start,end,TimeSpan.FromMilliseconds(ms)) {
                EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}
            };
        }
        void SetMotion() {
            bool play=Moving;
            ramMeter.Motion=videoMeter.Motion=feedback.Motion=play;
            var page=Get<Canvas>("Page");
            if(!play) {
                page.BeginAnimation(UIElement.OpacityProperty,null);
                page.RenderTransform=Transform.Identity;
                foreach(string name in new[]{"Gentle","Strong","Preview"})
                    Get<Button>(name).RenderTransform.BeginAnimation(TranslateTransform.YProperty,null);
            }
        }
        static DropShadowEffect Shadow(double blur,double depth,double direction,Color color,double alpha) {
            var shadow=new DropShadowEffect { Color=color,ShadowDepth=depth,Direction=direction,
                BlurRadius=blur,Opacity=alpha,RenderingBias=RenderingBias.Performance };
            shadow.Freeze();return shadow;
        }
        static Visibility Show(bool visible) {return visible ? Visibility.Visible:Visibility.Collapsed;}
        void ApplySkin() {
            Skin skin=currentSkin=(Skin)skins.SelectedItem;
            Look id=skin.Id;
            var r=Window.Resources;
            r["Ink"]=skin.Ink;r["Sub"]=skin.Sub;r["Well"]=skin.Well;r["Surface"]=skin.Surface;
            r["Hair"]=skin.Hair;r["Accent"]=skin.Accent;r["Contrast"]=skin.Contrast;r["Tone"]=skin.Tone;
            var warning=Skin.Paint((int)id<5?"FFBD86":"9B3419");
            r["AlertFill"]=Skin.Alpha(warning,(int)id<5?.16:.11);
            r["AlertInk"]=warning;
            r["Radius"]=new CornerRadius(skin.Radius);
            r["ModeRadius"]=new CornerRadius(skin.Radius*.75);
            r["ModesFill"]=id==Look.Forge?Skin.Paint("12100F"):id==Look.Orbit?Skin.Paint("381945"):skin.Well;
            r["HeaderFill"]=id==Look.Phosphor ? skin.Well:Skin.Alpha(skin.Well,.62);
            r["HeaderHair"]=skin.Hair;
            r["TrackFill"]=Skin.Paint((int)id<5?"3B3B3B":"EEEEEE");
            r["TrackLine"]=Skin.Paint((int)id<5?"858585":"B2B2B2");
            r["ComboFill"]=id==Look.Pine?Skin.Paint("A6FFFFFF"):id==Look.Press?skin.Back:id==Look.Plan?Skin.Paint("F8F8FF"):skin.Well;
            r["ComboLine"]=id==Look.Plan ? skin.Accent:skin.Hair;
            r["ComboRadius"]=new CornerRadius(id==Look.Plan || id==Look.Press ? 0:6);
            bool terminal=id==Look.Phosphor;
            Window.FontFamily=new FontFamily(skin.Font=="Consolas"?"Consolas, Microsoft YaHei UI":"Segoe UI, Microsoft YaHei UI");
            Get<Border>("Trim").Visibility=Show(id==Look.Rouge);
            var logo=Get<TextBlock>("Logo");
            logo.FontFamily=new FontFamily(skin.Font+", Microsoft YaHei UI");
            logo.FontStyle=id==Look.Rouge || id==Look.Forge || id==Look.Pine?FontStyles.Italic:FontStyles.Normal;
            logo.FontWeight=id==Look.Candy||id==Look.Press||id==Look.Forge?FontWeights.Black:
                id==Look.Orbit?FontWeights.Medium:id==Look.Pine?FontWeights.Normal:FontWeights.Bold;
            logo.LayoutTransform=new ScaleTransform(id==Look.Orbit?1.11:id==Look.Press?.9:id==Look.Rouge?.92:id==Look.Plan?1.055:1,1);
            logo.Foreground=id==Look.Pine||id==Look.Plan?skin.Accent:terminal?skin.Contrast:skin.Ink;
            var symbol=Get<Border>("Symbol");
            symbol.Background=skin.Glyph();
            symbol.Width=id==Look.Orbit?23:id==Look.Candy?23:id==Look.Pine?25:31;
            symbol.Visibility=Show(id==Look.Tide || id==Look.Orbit || id==Look.Aqua || id==Look.Plan || id==Look.Candy || id==Look.Pine);
            Get<Border>("Led").Background=terminal?skin.Contrast:skin.Accent;
            Get<Border>("Led").CornerRadius=new CornerRadius(terminal?0:4);
            Get<Border>("BannerFill").Background=terminal?skin.Accent:Brushes.Transparent;
            TextElement.SetForeground(Get<Canvas>("Banner"),terminal?skin.Contrast:skin.Ink);
            motion.Foreground=terminal?skin.Contrast:skin.Ink;
            skins.Foreground=Get<ComboBox>("Language").Foreground=skin.Ink;
            Get<Border>("Stripes").Background=Skin.Tile(15.6,17,g=>{
                g.DrawGeometry(skin.Accent,null,Geometry.Parse("M8 0H15.8L7.8 17H0Z M0 0H.2L0 .5Z M15.6 16.5L15.4 17H15.6Z"));
            });
            Get<Border>("TopRule").Background=id==Look.Rouge ? (Brush)skin.Flourish():skin.Tone;
            Get<Border>("TopJewel").Background=Get<Border>("Jewel").Background=skin.Jewel();
            Get<TextBlock>("Prompt").Visibility=Show(terminal);
            ranking.Use(skin);
            ApplyActions(skin);
            ramCard.Use(skin);videoCard.Use(skin);
            feedback.Use(skin);
            SetMotion();
            LayoutSkin();
            if(Moving) {
                var page=Get<Canvas>("Page");
                var shift=new TranslateTransform();
                page.RenderTransform=shift;
                shift.BeginAnimation(TranslateTransform.YProperty,Transition(6,0,260));
                page.BeginAnimation(UIElement.OpacityProperty,Transition(.6,1,220));
            }
        }
        void ApplyActions(Skin skin) {
            Look id=skin.Id;
            var r=Window.Resources;
            r["ActionRadius"]=new CornerRadius(id==Look.Pine || id==Look.Rouge || id==Look.Candy?32:skin.Radius);
            r["GentleFill"]=skin.Accent;r["GentleInk"]=skin.Contrast;r["GentleHair"]=Brushes.Transparent;
            r["StrongFill"]=skin.Well;r["StrongInk"]=skin.Ink;r["StrongHair"]=skin.Hair;
            r["GentleWidth"]=new Thickness(0);r["StrongWidth"]=new Thickness(1);
            DropShadowEffect effect=null;
            if(id==Look.Tide) r["GentleFill"]=Skin.Linear("86BCFF","69A5FF",25,4);
            if(id==Look.Forge) {
                r["GentleFill"]=Keycap(skin.Accent);r["StrongFill"]=Keycap(skin.Well);
                effect=Shadow(4,3,270,Colors.Black,.58);
            }
            if(id==Look.Phosphor) r["StrongInk"]=r["StrongHair"]=skin.Accent;
            if(id==Look.Rouge) { r["StrongFill"]=Brushes.Transparent; r["StrongHair"]=skin.Accent; }
            if(id==Look.Orbit) {
                r["GentleFill"]=Skin.Linear("F2D1FF","DF93FF",20,7);
                r["StrongFill"]=Skin.Paint("45205B");r["StrongHair"]=Skin.Paint("77DF93FF");
            }
            if(id==Look.Aqua) effect=Shadow(12,4,270,Skin.Paint("0C4F52").Color,.13);
            if(id==Look.Press || id==Look.Candy) {
                r["GentleWidth"]=r["StrongWidth"]=new Thickness(2);
                r["GentleHair"]=r["StrongHair"]=skin.Ink;
                if(id==Look.Press) {r["StrongFill"]=skin.Ink;r["StrongInk"]=skin.Back;}
                else effect=Shadow(0,3.6,304,skin.Ink.Color,1);
            }
            if(id==Look.Plan) {
                r["GentleWidth"]=new Thickness(1);
                r["GentleFill"]=skin.Back;r["GentleHair"]=r["GentleInk"]=skin.Accent;
                r["StrongFill"]=skin.Accent;r["StrongInk"]=skin.Contrast;r["StrongHair"]=Brushes.Transparent;
            }
            foreach(string name in new[]{"Gentle","Strong"}) {
                var b=Get<Button>(name);
                b.FontWeight=id==Look.Pine?FontWeights.Medium:FontWeights.DemiBold;
                b.Effect=effect;
                if(name=="Gentle")
                    b.ToolTip=(id==Look.Phosphor?L.T("F1 定位，按 Enter 执行。")+"\n":"")+L.T("分批整理空闲后台程序，跳过前台和受保护的进程。");
                else b.ToolTip=(id==Look.Phosphor?L.T("F2 定位，按 Enter 执行。")+"\n":"")+L.T("全局整理工作集并清空待机缓存，需管理员权限，可能造成卡顿。");
                Get<TextBlock>(name+"Key").Visibility=Show(id==Look.Phosphor);
                Get<Viewbox>(name+"Glyph").Visibility=Show(id!=Look.Phosphor);
            }
        }
        static Brush Keycap(SolidColorBrush fill) {
            var brush=new LinearGradientBrush(Colors.White,Colors.Black,90);
            var stops=brush.GradientStops;
            stops.Clear();
            Color c=fill.Color;
            var light=Color.FromRgb((byte)(c.R*.77+58),(byte)(c.G*.77+58),(byte)(c.B*.77+58));
            var dark=Color.FromRgb((byte)(c.R*.73),(byte)(c.G*.73),(byte)(c.B*.73));
            stops.Add(new GradientStop(light,0));stops.Add(new GradientStop(light,.032));
            stops.Add(new GradientStop(c,.033));stops.Add(new GradientStop(c,.925));
            stops.Add(new GradientStop(dark,.926));stops.Add(new GradientStop(dark,1));
            brush.Freeze();return brush;
        }
    }
}
