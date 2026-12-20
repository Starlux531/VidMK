using System;
using System.Windows.Controls;
using Microsoft.Win32;

namespace VidMK {
    internal sealed class LoginStartup {
        internal const string Argument="--startup";
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName="TechCore.SZX.VidMK";
        readonly CheckBox option;
        readonly string command,keyPath;
        readonly Action<string,string> status;
        readonly object tip;

        public LoginStartup(CheckBox option,string executable,Action<string,string> status,string keyPath=RunKey) {
            this.option=option;
            this.status=status;
            this.keyPath=keyPath;
            command="\""+executable+"\" "+Argument;
            tip=option.ToolTip;
            Refresh();
            // Refreshes and skin changes must never change the user's Windows settings.
            option.Click+=(s,e)=>Apply(option.IsChecked==true);
        }

        public void Refresh() {
            try {
                using(var key=Registry.CurrentUser.OpenSubKey(keyPath)) {
                    var saved=key==null ? null : key.GetValue(ValueName);
                    bool current=String.Equals(saved as string,command,StringComparison.OrdinalIgnoreCase);
                    option.IsChecked=current;
                    option.IsEnabled=true;
                    option.ToolTip=saved!=null && !current ? "已有其他路径的 VidMK 启动项，勾选后将改用当前副本。" : tip;
                }
            } catch(Exception ex) {
                option.IsChecked=false;
                option.IsEnabled=false;
                option.ToolTip="无法读取 Windows 启动项："+ex.Message;
            }
        }

        void Apply(bool enable) {
            try {
                if(enable) {
                    if(command.Length>260)throw new InvalidOperationException("请将 VidMK 移到路径较短的文件夹后重试。");
                    using(var key=Registry.CurrentUser.CreateSubKey(keyPath))
                        key.SetValue(ValueName,command,RegistryValueKind.String);
                } else {
                    using(var key=Registry.CurrentUser.OpenSubKey(keyPath,true)) {
                        if(key!=null && String.Equals(key.GetValue(ValueName) as string,command,StringComparison.OrdinalIgnoreCase))
                            key.DeleteValue(ValueName,false);
                    }
                }
                Refresh();
                if(!option.IsEnabled || option.IsChecked!=enable)
                    throw new InvalidOperationException("请检查当前用户的 Windows 启动项权限。");
            } catch(Exception ex) {
                Refresh();
                status("开机自启动设置失败",ex.Message);
            }
        }
    }
}
