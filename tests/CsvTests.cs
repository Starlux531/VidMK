using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;

namespace VidMK {
    partial class Tests {
        static void CheckCsv() {
            var folder=Path.Combine("build","CsvTests",Guid.NewGuid().ToString("N"));
            string file;
            var m=new Memory {Total=32,Available=12,Limit=48,Committed=30};
            var gpu=new GpuSample {Card=new VideoCard {Name="Example",Total=16},Dedicated=9,Shared=.5,Load=67};
            var p=new GpuApp {Name="secret",Pid=1234,Dedicated=6500,Shared=300,WorkingSetMiB=7096,PrivateBytesMiB=8048};
            using(var log=new SessionLog(folder,m,gpu.Card)) {
                file=log.FileName;
                log.Write(m,gpu,p,0,0,false,85,"关闭","open",null,null);
                m.Available=1.25;m.Committed=47;gpu.Dedicated=15.75;
                log.Write(m,gpu,p,23,142,true,85,"温和","sample",null,null);
                log.Write(m,gpu,p,23,142,true,85,"温和","sample",null,null);
                log.Write(m,gpu,p,23,142,true,85,"温和","gentle_start",15.8,"自动温和优化开始");
                m.Available=11;m.Committed=35;gpu.Dedicated=12;
                log.Write(m,gpu,p,17,20,true,85,"温和","sample",null,null);
                log.Write(m,gpu,p,17,20,true,85,"温和","gentle_end",12,"自动温和优化完成");
                log.Write(m,null,null,0,0,false,85,"温和","sample",null,null);
                p.Pid=5678;
                log.Write(m,gpu,p,0,0,false,85,"温和","sample",null,null);
                log.Write(m,gpu,p,0,0,false,85,"温和","strong_start",null,"手动强力优化开始");
                log.Write(m,gpu,p,0,0,false,85,"温和","strong_cancel",null,"取消，示例 \"A\",B\n换行");
                using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
                using(var reader=new StreamReader(stream))
                    Check(reader.ReadToEnd().Contains(",strong_cancel,"),"live data not flushed");
                var summary=log.Finish();
                Check(summary.Contains("1.25 GiB") && summary.Contains("1 GiB") && summary.Contains("15.8 GiB") &&
                    summary.Contains("142 ms") && summary.Contains("复测 1 次") && summary.Contains("出错 1 次"),summary);
            }
            var csv=File.ReadAllLines(file);
            Check(csv[1].Contains(",ai_prompt,") && csv[1].Contains("process_id") && csv[1].Contains("证据不足"),"AI prompt first");
            Check(csv[2].Contains(",system,") && csv[2].Contains("CPU ") && csv[2].Contains("系统可见物理内存 32 GiB")
                && csv[2].Contains("GPU Example，专用显存 16 GiB"),"system context");
            Check(!csv[2].Contains(folder) && !csv[2].Contains("secret"),"private context");
            var lines=csv.Where(line=>!line.Contains(",ai_prompt,") && !line.Contains(",system,")).ToArray();
            Check(Directory.GetFiles(Path.GetDirectoryName(file)).Length==1 && lines.Length==12,"one CSV per session");
            Check(lines[0]==SessionLog.Header && lines[0].Split(',').Length==22,"schema");
            Check(lines[2].Contains("物理内存使用率达到") && lines[2].Contains("系统提交率达到") &&
                lines[2].Contains("专用显存使用率达到") && lines[2].Contains("长帧"),"pressure signals");
            Check(lines[2].Contains(",7096,8048,142,") && lines[3].EndsWith(","),"no duplicate notices");
            Check(lines[5].Contains("回落") && lines[7].Contains("GPU 读数中断") &&
                lines[8].Contains("GPU 读数恢复") && lines[8].Contains("5678"),"recovery");
            Check(lines[7].Split(',')[6]=="" && lines[9].Split(',')[6]=="","missing counters");
            Check(lines[10].Contains("\"\"A\"\",B 换行") && lines[11].Contains(",summary,"),"escaping/summary");
            Check(!File.ReadAllText(file).Contains("secret"),"process name disclosed");
            using(var log=new SessionLog(folder,m,null)) {
                gpu.Card.Name="Model, \"X\"\nsecond line";
                log.Write(m,null,null,0,0,false,85,"关闭","open",null,null);
                log.Write(m,gpu,p,0,0,false,85,"关闭","sample",null,null);
                log.Write(m,gpu,p,0,0,false,85,"关闭","sample",null,null);
                log.Write(m,gpu,p,0,0,false,85,"温和","gentle_start",12,"自动温和优化开始");
                Check(log.Finish().Contains("尚未复测"),"unfinished operation");
            }
            Check(Directory.GetFiles(Path.GetDirectoryName(file)).Length==2,"session isolation");
            var late=File.ReadAllLines(Directory.GetFiles(Path.GetDirectoryName(file)).Single(f=>f!=file));
            Check(late[2].Contains("GPU 未读取") && late.Single(l=>l.Contains(",system_update,")).Contains("Model, \"\"X\"\" second line"),"GPU recovery");
            Console.WriteLine("CSV pressure, peaks, recovery, escaping and isolation PASS");
        }

        static int CsvTest() {
            CheckCsv();
            var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async (s,e)=>{
                try {
                    var folder=Path.Combine("build","CsvLive",Guid.NewGuid().ToString("N"));
                    var p=new Panel(folder);
                    var record=p.Get<CheckBox>("Record");
                    p.StartSampling();
                    await Task.Delay(600);
                    record.IsChecked=true;
                    var language=p.Get<ComboBox>("Language");
                    language.SelectedIndex=2;
                    await Task.Delay(400);
                    Check(record.IsChecked==true && p.Get<TextBlock>("RecordPath").Text.Contains(L.T("正在记录")),"recording language");
                    language.SelectedIndex=0;
                    await Task.Delay(350);
                    foreach(int test in new[]{0,1,2}) {
                        p.SimulateRelease=_=>{
                            if(test==1)throw new System.ComponentModel.Win32Exception(1223);
                            if(test==2)throw new InvalidOperationException("simulated failure");
                            return Task.FromResult(true);
                        };
                        var button=p.Get<Button>(test==1?"Strong":"Gentle");
                        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        await Until(()=>button.IsEnabled,"simulated click");
                    }
                    record.IsChecked=false;
                    Check(p.Get<TextBlock>("RecordPath").Text.Contains("请将记录结果交由您的AI智能体诊断") &&
                        p.Get<Button>("LocateRecord").Visibility==Visibility.Visible,"save reminder");
                    var files=Directory.GetFiles(Path.Combine(folder,"Logs"));
                    Check(files.Length==1,"event split");
                    var lines=File.ReadAllLines(files[0]);
                    Check(lines[1].Contains(",ai_prompt,") && lines[2].Contains(",system,") && lines[3].Contains(",open,"),"context before data");
                    foreach(string name in new[]{"open","gentle_start","gentle_end","strong_start","strong_cancel","gentle_error","summary"})
                        Check(lines.Any(line=>line.Contains(","+name+",")),name);
                    int n=lines.Count(line=>line.Contains(",sample,"));
                    Check(n>=5 && lines.Last().Contains(",summary,"),"samples");
                    Check(p.Get<TextBlock>("RecordPath").ToolTip.ToString().Contains("专用显存最高"),"summary tooltip");
                    var receipt=p.Get<TextBlock>("RecordPath");
                    string summary=receipt.ToolTip.ToString();
                    language.SelectedIndex=2;
                    Check(receipt.ToolTip.ToString()!=summary && receipt.Text.Contains(Panel.DiagnosisReminder) &&
                        p.Get<Border>("NoticeCard").Visibility==Visibility.Visible,"localized receipt");
                    language.SelectedIndex=0;
                    Render(p,"csv-saved",736,492,1);
                    record.IsChecked=true;
                    Check(p.Get<Button>("LocateRecord").Visibility==Visibility.Collapsed &&
                        !p.Get<TextBlock>("RecordPath").Text.Contains(Panel.DiagnosisReminder),"old message hidden");
                    await Task.Delay(3300);
                    record.IsChecked=false;
                    string example=Directory.GetFiles(Path.Combine(folder,"Logs")).Single(f=>f!=files[0]);
                    var clean=File.ReadAllLines(example);
                    Check(clean.Length>8 && clean.Last().Contains(",summary,") && !clean.Any(row=>row.Contains("simulated")),"clean session");
                    Console.WriteLine("Read-only example "+example);
                    Console.WriteLine("CSV integration PASS, "+n+" samples, simulated success/cancellation/failure. "+files[0]);
                    app.Shutdown(0);
                } catch(Exception ex) {Console.WriteLine(ex);app.Shutdown(1);}
            };
            return app.Run();
        }
    }
}
