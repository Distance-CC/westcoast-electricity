using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace Haiyuan {
    static class IntervalTests {
        static readonly List<string> results=new List<string>();
        static void Check(bool ok,string text){if(!ok)throw new Exception(text);results.Add("PASS: "+text);}
        static IEnumerable<Control> Walk(Control c){yield return c;foreach(Control child in c.Controls)foreach(Control item in Walk(child))yield return item;}
        public static void Run(string output) {
            string directory=Path.GetDirectoryName(output);Directory.CreateDirectory(directory);
            string file=Path.Combine(directory,"interval-state-test.json");
            var store=new StateStore(file);
            File.WriteAllText(file,"{\"Meters\":[{},{}]}");
            Check(store.Load().QueryIntervalMinutes==5,"old state migrates to previous default");
            var state=store.Load();state.QueryIntervalMinutes=37;state.Meters[0].LastAlertUtc=new DateTime(2026,11,27,12,0,0,DateTimeKind.Utc);
            Check(store.Save(state),"interval persisted to disk");
            var restored=new StateStore(file).Load();
            Check(restored.QueryIntervalMinutes==37,"custom interval survives reload");
            Check(restored.Meters[0].LastAlertUtc==state.Meters[0].LastAlertUtc,"saving interval preserves alert cooldown");
            state.QueryIntervalMinutes=int.MaxValue;store.Save(state);
            Check(store.Load().QueryIntervalMinutes==5,"corrupt interval falls back safely");
            Check(QuerySchedule.Milliseconds(10080)==604800000,"one week converts without overflow");
            using(var form=new MainForm(true)) {
                form.Opacity=0;form.ShowInTaskbar=false;form.Show();Application.DoEvents();
                NumericUpDown input=null;Button save=null;CheckBox monitor=null;
                foreach(Control item in Walk(form)) {
                    if(item is NumericUpDown&&item.AccessibleName=="自动查询间隔（分钟）")input=(NumericUpDown)item;
                    if(item is Button&&item.Text=="保存间隔")save=(Button)item;
                    if(item is CheckBox&&item.Text=="自动监测")monitor=(CheckBox)item;
                }
                var timer=(Timer)typeof(MainForm).GetField("timer",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
                Check(input.Minimum==1&&input.Maximum==10080,"input bounds exposed to user");
                input.Value=37;save.PerformClick();Check(timer.Interval==2220000,"Save button applies entered interval");
                monitor.Checked=false;input.Value=1;save.PerformClick();
                Check(timer.Interval==60000&&!timer.Enabled,"changing interval keeps monitoring paused");
                monitor.Checked=true;Check(timer.Enabled&&timer.Interval==60000,"resume uses newly saved interval");
                input.Value=10080;save.PerformClick();Check(timer.Enabled&&timer.Interval==604800000,"changing active interval restarts timer with new value");
                form.Close();
            }
            File.Delete(file);results.Add("Total: "+results.Count+" passed");File.WriteAllLines(output,results,Encoding.UTF8);
        }
    }
}
