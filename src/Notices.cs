using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace VidMK {
    internal partial class Panel {
        void Status(string title,string note) {
            Set("Status",title);
            Set("Detail",note??"");
            var status=Get<TextBlock>("Status");
            status.ToolTip=String.IsNullOrEmpty(note)?title:title+"\n"+note;
            AutomationProperties.SetHelpText(status,note??"");
        }

        void NoticeHeading() {
            Set("NoticeTitle",L.T(Get<Expander>("More").IsExpanded?"排除设置":"详情"));
        }
        void SetupNotices() {
            var more=Get<Expander>("More");
            var card=Get<Border>("NoticeCard");
            var info=Get<Button>("InfoButton");
            var line=Get<DockPanel>("StatusLineContent");
            var exclusions=Get<ToggleButton>("Exclusions");
            more.Expanded+=(s,e)=>ShowNotice(true);
            more.Collapsed+=(s,e)=>card.Visibility=Visibility.Collapsed;
            Get<Button>("CloseNotice").Click+=(s,e)=>HideNotice();
            info.Click+=(s,e)=>ToggleDetails();
            line.MouseLeftButtonUp+=(s,e)=>ToggleDetails();
            Window.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Escape && card.Visibility==Visibility.Visible && !skins.IsDropDownOpen &&
                    !target.IsDropDownOpen && !Get<ComboBox>("Language").IsDropDownOpen) {
                    HideNotice();e.Handled=true;
                }
            };
            Window.PreviewMouseDown+=(s,e)=>{
                if(card.Visibility==Visibility.Visible && !card.IsMouseOver && !info.IsMouseOver &&
                    !line.IsMouseOver && !exclusions.IsMouseOver) HideNotice();
            };
        }
        void HideNotice() {
            var more=Get<Expander>("More");
            var card=Get<Border>("NoticeCard");
            if(card.IsKeyboardFocusWithin) {
                if(more.IsExpanded)Get<ToggleButton>("Exclusions").Focus();
                else Get<Button>("InfoButton").Focus();
            }
            more.IsExpanded=false;
            card.Visibility=Visibility.Collapsed;
        }
        void ToggleDetails() {
            if(Get<Border>("NoticeCard").Visibility==Visibility.Visible && !Get<Expander>("More").IsExpanded) HideNotice();
            else ShowDetails();
        }
        void ShowDetails() {
            if(closed)return;
            Get<Expander>("More").IsExpanded=false;
            ShowNotice(false);
        }
        void ShowNotice(bool exclusions) {
            var card=Get<Border>("NoticeCard");
            Get<StackPanel>("Details").Visibility=Show(!exclusions);
            NoticeHeading();
            card.Visibility=Visibility.Visible;
            Get<ScrollViewer>("Notices").ScrollToTop();
            if(Moving) {
                var fade=Transition(0,1,155);
                fade.FillBehavior=FillBehavior.Stop;
                card.BeginAnimation(UIElement.OpacityProperty,fade);
            }
        }
        // Independently constrain the overlay to the space above both action rows.
        void PositionNotice(double width,double margin,double height,double controlsTop) {
            var card=Get<Border>("NoticeCard");
            Canvas.SetLeft(card,margin);
            Canvas.SetBottom(card,Math.Max(0,height-controlsTop)+6);
            card.Width=Math.Min(540,width-2*margin);
            Get<ScrollViewer>("Notices").MaxHeight=Math.Max(64,Math.Min(250,controlsTop-66));
        }
    }
}
