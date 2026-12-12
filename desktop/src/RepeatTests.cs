using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
namespace Haiyuan {
    static class RepeatTests {
        static readonly List<string> results=new List<string>();
        static void Check(bool ok,string name){if(!ok)throw new Exception(name);results.Add("PASS: "+name);}
        static IEnumerable<Control> Walk(Control c){yield return c;foreach(Control child in c.Controls)foreach(Control item in Walk(child))yield return item;}
        public static void Run(string output) {
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var now=new DateTime(2026,11,27,12,0,0,DateTimeKind.Utc);var meter=new MeterState();
            Check(Rules.ShouldAlert(meter,3m,now,5m,37),"first low reading alerts immediately");
            Check(!Rules.ShouldAlert(meter,3m,now.AddMinutes(37).AddMilliseconds(-1),5m,37),"custom repeat interval not reached");
            Check(Rules.ShouldAlert(meter,3m,now.AddMinutes(37),5m,37),"exact custom repeat boundary alerts");
            meter.LastAlertUtc=now;
            Check(!Rules.ShouldAlert(meter,3m,now.AddMinutes(40),5m,120),"longer setting delays from previous alert");
            Check(Rules.ShouldAlert(meter,3m,now.AddMinutes(40),5m,15),"shorter setting applies to existing last alert");
            meter.LastAlertUtc=now;
            Check(!Rules.ShouldAlert(meter,6m,now.AddMinutes(1),5m,37)&&meter.LastAlertUtc==DateTime.MinValue,"recovery clears cooldown");
            Check(Rules.ShouldAlert(meter,4m,now.AddMinutes(2),5m,37),"drop after recovery alerts before interval");
            Check(Rules.ShouldAlert(new MeterState(),0m,now,0m,1),"minimum repeat and zero threshold accepted");
            Check(ReminderSchedule.Duration(10080).TotalDays==7,"maximum repeat is one week");
            foreach(int invalid in new[]{0,-1,10081,int.MaxValue}) {
                bool rejected=false;try{ReminderSchedule.Duration(invalid);}catch(ArgumentOutOfRangeException){rejected=true;}
                Check(rejected,"invalid repeat rejected: "+invalid);
            }
            string file=Path.Combine(Path.GetDirectoryName(output),"repeat-state.json");var store=new StateStore(file);
            File.WriteAllText(file,"{\"Meters\":[{},{}]}");
            Check(store.Load().RepeatReminderMinutes==360,"old state migrates with editable previous default");
            var state=store.Load();state.RepeatReminderMinutes=37;state.QueryIntervalMinutes=22;state.Meters[0].AlertThreshold=3.125m;state.Meters[1].AlertThreshold=10m;state.Meters[0].LastAlertUtc=now;
            Check(store.Save(state),"repeat setting saved");var read=store.Load();
            Check(read.RepeatReminderMinutes==37&&read.QueryIntervalMinutes==22&&read.ThresholdFor(0)==3.125m&&read.ThresholdFor(1)==10m&&read.Meters[0].LastAlertUtc==now,"restart retains all settings and last alert");
            state.RepeatReminderMinutes=0;store.Save(state);Check(store.Load().RepeatReminderMinutes==360,"invalid stored repeat safely normalized");File.Delete(file);
            using(var form=new MainForm(true)) {
                form.Opacity=0;form.ShowInTaskbar=false;form.Show();Application.DoEvents();
                NumericUpDown input=null;Button save=null;
                foreach(Control c in Walk(form)) {
                    if(c is NumericUpDown&&c.AccessibleName=="低电量重复提醒间隔（分钟）")input=(NumericUpDown)c;
                    if(c is Button&&c.Text=="保存提醒间隔")save=(Button)c;
                }
                var current=(SavedState)typeof(MainForm).GetField("state",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
                var timer=(Timer)typeof(MainForm).GetField("timer",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
                current.Meters[0].LastAlertUtc=now;current.Meters[1].LastAlertUtc=now;
                int queryInterval=timer.Interval;decimal lighting=current.ThresholdFor(0),air=current.ThresholdFor(1);
                input.Value=17;save.PerformClick();
                Check(current.RepeatReminderMinutes==17,"UI Save applies custom repeat value");
                Check(current.Meters[0].LastAlertUtc==now&&current.Meters[1].LastAlertUtc==now,"UI save preserves both meters last alert");
                Check(current.ThresholdFor(0)==lighting&&current.ThresholdFor(1)==air&&timer.Interval==queryInterval&&!timer.Enabled,"repeat setting does not change thresholds or paused polling");
                Check(Application.OpenForms.Count==1,"setting does not alert from cached readings");
                input.Value=10080;save.PerformClick();Check(current.RepeatReminderMinutes==10080,"UI accepts maximum repeat");form.Close();
            }
            results.Add("Total: "+results.Count+" passed");File.WriteAllLines(output,results,Encoding.UTF8);
        }
    }
}
