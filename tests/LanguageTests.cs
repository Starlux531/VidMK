using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace VidMK {
    internal partial class Panel {
        internal void SimulateNotice(bool longText) {
            Status(L.T("就绪 · 每 250 毫秒采样"),longText?String.Concat(Enumerable.Repeat(L.T("帧间隔")+" / Long process.exe\n",12)):"");
            Set("RecordPath",longText?new string('A',320):"");
            Alert(false,longText?(double?)99:null);
            Alert(true,longText?(double?)100:null);
        }
    }
    partial class Tests {
        static void Languages(bool export) {
            Check(L.Match("zh-HK")==1 && L.Match("zh-SG")==0 && L.Match("pt-PT")==8 &&
                  L.Match("de-AT")==5 && L.Match("en-US")==2 && L.Match("xx")==2,"locale fallback");
            foreach(var row in L.Catalog) {
                Func<string,string> args=s=>String.Join("|",Regex.Matches(s,@"\{\d+(?:[^{}]*)\}").Cast<Match>().Select(m=>m.Value).OrderBy(v=>v));
                foreach(var text in row)Check(args(text)==args(row[0]),"format mismatch "+row[0]+" vs "+text);
            }
            string path=Path.Combine("build","LanguageTest",Guid.NewGuid().ToString("N"));
            var p=new Panel(path);
            var view=(FrameworkElement)p.Window.Content;
            var lang=p.Get<ComboBox>("Language");
            var theme=p.Get<ComboBox>("Skin");
            var more=p.Get<Expander>("More");
            var button=p.Get<Button>("InfoButton");
            var sheet=p.Get<Border>("NoticeCard");
            var gpu=new GpuSample{Card=new VideoCard{Name="NVIDIA GeForce RTX 4080 SUPER",Total=16},Dedicated=12.83,Shared=1.43,Load=89};
            for(int i=0;i<10;i++)gpu.Apps.Add(new GpuApp{Pid=i+1,Name="App "+i,Dedicated=1403-i*99,Shared=352-i*10});
            var mem=new Memory{Total=32,Available=6.51,Limit=84,Committed=52.05};
            var sizes=new[]{new Size(484,351),new Size(646,490),new Size(736,710),new Size(960,775)};
            var fields=new[]{"RamPanel","VideoPanel","TargetPanel","RankPanel","Gentle","Strong","Modes","LimitField",
                "HeaderTools","Banner","Footer","SystemAlerts","LaunchAtLogin","Record","Exclusions","Stage","Target","Ranks","FrameValue","InfoButton","Threshold"};
            int cases=0;
            var issues=new List<string>();
            Check(lang.Items.Count==18,"language count");
            foreach(var locale in L.All) {
                lang.SelectedItem=locale;
                Check(L.Code==locale.Code && p.Get<TextBlock>("GentleLabel").Text==L.T("温和优化") &&
                    AutomationProperties.GetName(lang)==L.T("语言") && AutomationProperties.GetName(p.Get<CheckBox>("Record"))==L.T("记录 CSV"),"language selection "+locale.Code);
                p.Display(mem); p.DisplayGpu(gpu);
                p.Get<TextBlock>("FrameValue").Text="16.7 ms";
                p.Get<TextBlock>("FrameRate").Text="120 FPS";
                foreach(var style in Skin.All) {
                    theme.SelectedItem=style;
                    foreach(var size in export?sizes:new[]{sizes[0]}) {
                        string context=locale.Code+" "+style.Id+" "+size.Width+" ";
                        Action<bool,string> verify=(ok,hint)=>{if(!ok)issues.Add(context+hint);};
                        Action update=()=>{view.Measure(size);view.Arrange(new Rect(size));view.UpdateLayout();};
                        Func<string,Rect> box=key=>Bounds(p.Get<FrameworkElement>(key),view);
                        p.SimulateNotice(false);
                        more.IsExpanded=false;
                        update();
                        var baseline=fields.Select(box).ToArray();
                        p.Get<TextBlock>("CardName").Text=new string('W',140);
                        p.Get<TextBlock>("Status").Text=new string('W',180);
                        update();
                        verify(baseline.SequenceEqual(fields.Select(box)),"changed on long GPU name or status");
                        p.Get<TextBlock>("CardName").Text="RTX 4080 SUPER";
                        verify(box("HeaderTools").Left>Math.Max(box("Wordmark").Right,box("Brand").Right),"header overlap");
                        verify(box("AlertSlot").Width>=103,"narrow status "+box("AlertSlot").Width);
                        p.SimulateNotice(true);
                        p.Get<RadioButton>("AutoGentle").IsChecked=true;
                        update();
                        verify(baseline.SequenceEqual(fields.Select(box)),"changed on wrapping / dual alerts");
                        foreach(string name in new[]{"VideoWarning","Warning"})
                            verify(box(name).Right<=box("AlertSlot").Right+1 && box(name).Width>=23,"clipped "+name);
                        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));update();
                        verify(sheet.Visibility==Visibility.Visible && box("NoticeCard").Top>=-1 && box("NoticeCard").Bottom<=Math.Min(box("Gentle").Top,box("Modes").Top)+1,"sheet bounds");
                        verify(baseline.SequenceEqual(fields.Select(box)),"changed on details");
                        p.Get<Button>("CloseNotice").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        p.Get<ToggleButton>("Exclusions").IsChecked=true;update();
                        verify(sheet.Visibility==Visibility.Visible && baseline.SequenceEqual(fields.Select(box)),"changed on exclusion");
                        p.Get<ToggleButton>("Exclusions").IsChecked=false;
                        p.Get<RadioButton>("Off").IsChecked=true;
                        update();
                        verify(sheet.Visibility==Visibility.Collapsed && baseline.SequenceEqual(fields.Select(box)),"changed on close");
                        cases++;
                    }
                }
                if(export) {
                    p.SimulateNotice(false);
                    theme.SelectedIndex=(int)Look.Orbit;
                    Render(p,"lang-"+locale.Code,736,710,1);
                    theme.SelectedIndex=(int)Look.Candy;
                    Render(p,"lang-small-"+locale.Code,484,351,1.25);
                    more.IsExpanded=true;
                    Render(p,"lang-exclude-"+locale.Code,484,351,1.25);
                    more.IsExpanded=false;
                }
                Check(File.Exists(Path.Combine(path,"language.txt")) || locale==L.All[0],"language setting");
            }
            var saved=new Panel(path);
            Check(saved.Get<ComboBox>("Language").SelectedItem==L.All.Last(),"saved language");
            saved.Get<ComboBox>("Language").SelectedIndex=0;
            foreach(var issue in issues.Take(30))Console.WriteLine(issue);
            Check(issues.Count==0,"multilingual layout failures "+issues.Count);
            Console.WriteLine("PASS {0} fixed layout cases, {1} locales, {2} translation keys",cases,L.All.Length,L.Catalog.Count());
        }
    }
}
