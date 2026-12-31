using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace VidMK {
    internal partial class Panel {
        string readyText="就绪 · 每 250 毫秒采样", hintText="悬停查看建议";
        CheckBox systemAlerts;
        Border commitAlert,videoAlert;
        double? lastCommit,lastVideo;
        void SetupAlerts() {
            systemAlerts=Get<CheckBox>("SystemAlerts");
            commitAlert=Get<Border>("Warning");
            videoAlert=Get<Border>("VideoWarning");
            string path=Path.Combine(folder,"notifications.txt");
            try {
                if(File.Exists(path))systemAlerts.IsChecked=File.ReadAllText(path).Trim()!="off";
            } catch(IOException) { systemAlerts.IsChecked=false; }
              catch(UnauthorizedAccessException) { systemAlerts.IsChecked=false; }
            systemAlerts.Click+=(s,e)=>{
                try {
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(path,systemAlerts.IsChecked==true?"on":"off");
                } catch(Exception ex) { Status(L.T("系统提醒设置仅本次生效"),ex.Message); }
            };
            Get<Grid>("AlertSlot").SizeChanged+=(s,e)=>LayoutAlerts();
            RefreshAlertLanguage();
        }
        void RefreshAlertLanguage() {
            var status=Get<TextBlock>("Status");
            bool idle=status.Text==readyText || status.Text==hintText;
            readyText=L.T("就绪 · 每 250 毫秒采样");
            hintText=L.T("悬停查看建议");
            if(idle) status.Text=readyText;
            if(lastVideo.HasValue) AlertTip(videoAlert,true,lastVideo.Value);
            if(lastCommit.HasValue) AlertTip(commitAlert,false,lastCommit.Value);
            LayoutAlerts();
        }
        static void AlertTip(Border badge,bool video,double percent) {
            string info=video ? L.F("专用显存已用 {0}%。请检查显存占用较高的进程。",percent) :
                L.F("系统提交量已达上限的 {0}%。请先保存工作，再关闭暂时不用的程序。",percent);
            badge.ToolTip=info;
            AutomationProperties.SetName(badge,info);
        }
        void Alert(bool video,double? usage) {
            var badge=video?videoAlert:commitAlert;
            double? percent=usage.HasValue?(double?)Math.Round(usage.Value):null;
            if(video) {
                if(percent==lastVideo)return;
                lastVideo=percent;
            } else {
                if(percent==lastCommit)return;
                lastCommit=percent;
            }
            var show=percent.HasValue;
            if(show) {
                AlertTip(badge,video,percent.Value);
                if(badge.Visibility!=Visibility.Visible && Moving) {
                    var fade=Transition(0,1,180);
                    fade.FillBehavior=FillBehavior.Stop;
                    badge.BeginAnimation(UIElement.OpacityProperty,fade);
                }
            }
            badge.Visibility=Show(show);
            LayoutAlerts();
        }
        void LayoutAlerts() {
            double width=Get<Grid>("AlertSlot").ActualWidth;
            int count=(lastVideo.HasValue?1:0)+(lastCommit.HasValue?1:0);
            bool chinese=L.Code=="zh-CN" || L.Code=="zh-TW";
            double space=count==0 ? 0 : width/count;
            bool compact=space<(chinese?92:134);
            bool tight=!chinese && compact && space<98;
            string video=L.T("显存");
            string commit=tight?"Commit":L.T("提交");
            // Even with two badges in a 112 DIP slot the names stay readable.
            if(tight)videoAlert.Padding=commitAlert.Padding=new Thickness(3,0,3,0);
            else {
                videoAlert.ClearValue(Border.PaddingProperty);
                commitAlert.ClearValue(Border.PaddingProperty);
            }
            string mark=tight?"":" !";
            if(lastVideo.HasValue)Set("VideoAlertText",video+(compact?mark:" "+lastVideo+"%"));
            if(lastCommit.HasValue)Set("CommitAlertText",commit+(compact?mark:" "+lastCommit+"%"));
            var status=Get<TextBlock>("Status");
            if(status.Text==readyText || status.Text==hintText)status.Text=count==0?readyText:hintText;
            var normal=Get<DockPanel>("StatusLineContent");
            normal.Visibility=Show(count==0 || width-count*(compact?62:chinese?92:134)>130);
        }
    }
}
