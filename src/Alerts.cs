using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace VidMK {
    internal partial class Panel {
        const string Ready="就绪 · 每 250 毫秒采样", Hint="悬停查看建议";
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
                } catch(Exception ex) { Status("系统提醒设置仅本次生效",ex.Message); }
            };
            Get<Grid>("AlertSlot").SizeChanged+=(s,e)=>LayoutAlerts();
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
                string info=video ? "专用显存已用 "+percent+"%。请检查显存占用较高的进程。" :
                    "系统提交量已达上限的 "+percent+"%。请先保存工作，再关闭暂时不用的程序。";
                badge.ToolTip=info;
                AutomationProperties.SetName(badge,info);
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
            bool compact=width<count*92;
            if(lastVideo.HasValue)Set("VideoAlertText",compact?"显存 !":"显存 "+lastVideo+"%");
            if(lastCommit.HasValue)Set("CommitAlertText",compact?"提交 !":"提交 "+lastCommit+"%");
            var status=Get<TextBlock>("Status");
            if(status.Text==Ready || status.Text==Hint)status.Text=count==0?Ready:Hint;
            var normal=Get<DockPanel>("StatusLineContent");
            normal.Visibility=Show(count==0 || width-count*(compact?52:92)>130);
        }
    }
}
