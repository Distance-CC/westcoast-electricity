using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Haiyuan {
    static class StartupTests {
        static readonly List<string> results=new List<string>();
        static void Check(bool value,string name){if(!value)throw new Exception("FAIL: "+name);results.Add("PASS: "+name);}
        static IEnumerable<Control> Walk(Control root){yield return root;foreach(Control child in root.Controls)foreach(Control item in Walk(child))yield return item;}
        public static void Run(string output) {
            // Exercise the real registry implementation on a disposable NON-startup
            // key. Never enable, disable or overwrite the user's actual Run entry.
            string keyPath=@"Software\HaiyuanElectricity-Test-"+Guid.NewGuid().ToString("N");
            var registration=new StartupRegistration(keyPath);
            try {
                Check(!registration.IsEnabled,"startup defaults off when no entry exists");
                Check(StartupRegistration.CommandFor(@"E:\测试 空格\听四504.exe")==@"""E:\测试 空格\听四504.exe"" --autostart","Chinese/spaces path quoted with background argument");
                bool rejected=false;try{StartupRegistration.CommandFor("E:\\"+new string('a',260)+".exe");}catch(InvalidOperationException){rejected=true;}
                Check(rejected,"overlong Run command rejected");
                using(var key=Registry.CurrentUser.CreateSubKey(keyPath))key.SetValue("UnrelatedApp","keep");
                registration.SetEnabled(true);Check(registration.IsEnabled,"enable writes and reads current executable");
                using(var key=Registry.CurrentUser.OpenSubKey(keyPath))Check((string)key.GetValue(StartupRegistration.ValueName)==StartupRegistration.CommandFor(StartupRegistration.ExecutablePath),"startup points to delivered EXE, not temporary config");
                using(var form=new MainForm(true,registration)) {
                    foreach(Control control in Walk(form))if(control is CheckBox&&control.Text=="开机自启动") {
                        var option=(CheckBox)control;option.Checked=true;
                        Check(registration.IsEnabled,"UI checkbox enables registration");
                        option.Checked=false;Check(!registration.IsEnabled,"UI checkbox disables registration");
                    }
                    Check(!form.Visible,"background form starts hidden");
                    using(var context=new BackgroundContext(form)) {
                        var tick=new Timer {Interval=80};int phase=0;Exception failure=null;
                        tick.Tick+=delegate {
                            try {
                                if(phase++==0) {
                                    Check(!form.Visible&&form.BackgroundMonitoringActive,"hidden startup activates polling and tray without showing window");
                                    form.Opacity=0;form.ShowInTaskbar=false;form.OpenMain();
                                    Check(form.Visible,"tray action opens hidden main window");
                                    form.ExitApplication();tick.Stop();
                                }
                            } catch(Exception ex) {failure=ex;tick.Stop();form.ExitApplication();}
                        };
                        tick.Start();Application.Run(context);tick.Dispose();
                        if(failure!=null)throw failure;
                        Check(form.IsDisposed,"tray Exit terminates background message loop");
                    }
                }
                registration.SetEnabled(false);Check(!registration.IsEnabled,"disable removes owned registration");
                using(var key=Registry.CurrentUser.OpenSubKey(keyPath))Check((string)key.GetValue("UnrelatedApp")=="keep","unrelated registry values preserved");
                registration.SetEnabled(false);Check(!registration.IsEnabled,"repeated disable is harmless");
                using(var form=new MainForm(true,new StartupRegistration(new string('x',256)))) {
                    foreach(Control control in Walk(form))if(control is CheckBox&&control.Text=="开机自启动") {
                        var option=(CheckBox)control;option.Checked=true;
                        Check(!option.Checked,"failed registration restores unchecked UI");
                    }
                    bool explained=false;foreach(Control control in Walk(form))if(control is Label&&control.Text.StartsWith("自启动设置失败："))explained=true;
                    Check(explained,"failed registration gives user a visible reason");form.Close();
                }
                results.Add("Total: "+results.Count+" passed");File.WriteAllLines(output,results.ToArray(),Encoding.UTF8);
            } finally {Registry.CurrentUser.DeleteSubKeyTree(keyPath,false);}
        }
    }
}
