using System;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace Haiyuan {
    sealed class StartupRegistration {
        internal const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        internal const string ValueName="HaiyuanElectricity504";
        readonly string keyPath;
        public StartupRegistration():this(RunKey){}
        internal StartupRegistration(string path){keyPath=path;}
        internal static string CommandFor(string executable) {
            if(string.IsNullOrWhiteSpace(executable)||executable.IndexOf('"')>=0||!Path.IsPathRooted(executable))
                throw new ArgumentException("请先将程序保存到固定文件夹再开启自启动。");
            string command="\""+executable+"\" --autostart";
            if(command.Length>260)throw new InvalidOperationException("程序所在路径过长，请移到较短的路径后重新开启自启动。");
            return command;
        }
        internal static string ExecutablePath {get{return Assembly.GetExecutingAssembly().Location;}}
        public bool IsEnabled {
            get {using(var key=Registry.CurrentUser.OpenSubKey(keyPath,false))
                return key!=null&&string.Equals(key.GetValue(ValueName) as string,CommandFor(ExecutablePath),StringComparison.OrdinalIgnoreCase);}
        }
        public void SetEnabled(bool enabled) {
            if(enabled) {
                string command=CommandFor(ExecutablePath);
                using(var key=Registry.CurrentUser.CreateSubKey(keyPath)) {
                    if(key==null)throw new IOException("无法访问当前用户的自启动设置。");
                    key.SetValue(ValueName,command,RegistryValueKind.String);
                }
            } else using(var key=Registry.CurrentUser.OpenSubKey(keyPath,true)) {
                if(key!=null)key.DeleteValue(ValueName,false);
            }
            if(IsEnabled!=enabled)throw new IOException("自启动设置未能保存，请检查 Windows 启动应用设置。");
        }
    }
}
