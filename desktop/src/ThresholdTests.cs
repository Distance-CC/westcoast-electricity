using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
namespace Haiyuan {
    static class ThresholdTests {
        static readonly List<string> results=new List<string>();
        static void Check(bool ok,string name){if(!ok)throw new Exception(name);results.Add("PASS: "+name);}
        static IEnumerable<Control> Walk(Control c){yield return c;foreach(Control child in c.Controls)foreach(Control item in Walk(child))yield return item;}
        public static void Run(string output) {
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var now=new DateTime(2026,11,27,12,0,0,DateTimeKind.Utc);
            Check(Rules.ShouldAlert(new MeterState(),10m,now,10m),"custom threshold equality alerts");
            Check(!Rules.ShouldAlert(new MeterState(),10.001m,now,10m),"above custom threshold stays quiet");
            Check(Rules.ShouldAlert(new MeterState(),3.125m,now,3.125m),"decimal equality alerts exactly");
            Check(Rules.ShouldAlert(new MeterState(),0m,now,0m),"zero threshold supported");
            Check(!Rules.ShouldAlert(new MeterState(),0.001m,now,0m),"zero threshold does not alert positive readings");
            var meter=new MeterState();Rules.ShouldAlert(meter,9m,now,10m);
            Check(!Rules.ShouldAlert(meter,9m,now.AddMinutes(5),10m),"custom threshold retains cooldown");
            Check(!Rules.ShouldAlert(meter,9m,now.AddMinutes(6),3m)&&meter.LastAlertUtc==DateTime.MinValue,"recovery uses selected threshold");
            string file=Path.Combine(Path.GetDirectoryName(output),"threshold-state.json");var store=new StateStore(file);
            File.WriteAllText(file,"{\"Meters\":[{},{}]}");Check(store.Load().ThresholdFor(0)==5m&&store.Load().ThresholdFor(1)==5m,"oldest state defaults both to five");
            File.WriteAllText(file,"{\"Meters\":[{},{}],\"AlertThreshold\":3.125,\"QueryIntervalMinutes\":37,\"RepeatReminderMinutes\":45}");
            var state=store.Load();Check(state.ThresholdFor(0)==3.125m&&state.ThresholdFor(1)==3.125m,"legacy shared threshold migrates to both meters");
            Check(state.QueryIntervalMinutes==37&&state.RepeatReminderMinutes==45,"migration preserves timing settings");
            state.Meters[0].AlertThreshold=0m;state.Meters[1].AlertThreshold=10m;store.Save(state);
            Check(store.Load().ThresholdFor(0)==0m&&store.Load().ThresholdFor(1)==10m,"distinct zero and ten thresholds survive reload");
            Check(!Rules.ShouldAlert(state.Meters[0],4m,now,state.ThresholdFor(0))&&Rules.ShouldAlert(state.Meters[1],4m,now,state.ThresholdFor(1)),"same reading yields separate decisions by meter");
            state.Meters[0].AlertThreshold=-1;store.Save(state);Check(store.Load().ThresholdFor(0)==5&&store.Load().ThresholdFor(1)==10,"invalid threshold does not damage other meter");
            File.WriteAllText(file,"{\"Meters\":[{\"AlertThreshold\":0},{}],\"AlertThreshold\":7.5}");
            Check(store.Load().ThresholdFor(0)==0&&store.Load().ThresholdFor(1)==7.5m,"partial migration preserves zero and inherits missing meter");File.Delete(file);
            using(var form=new MainForm(true)) {
                form.Opacity=0;form.ShowInTaskbar=false;form.Show();Application.DoEvents();
                NumericUpDown input=null,airInput=null;Button save=null,airSave=null;
                foreach(Control c in Walk(form)) {
                    if(c is NumericUpDown&&c.AccessibleName=="照明与插座提醒阈值（度）")input=(NumericUpDown)c;
                    if(c is NumericUpDown&&c.AccessibleName=="空调提醒阈值（度）")airInput=(NumericUpDown)c;
                    if(c is Button&&c.Text=="保存照明阈值")save=(Button)c;
                    if(c is Button&&c.Text=="保存空调阈值")airSave=(Button)c;
                }
                var current=(SavedState)typeof(MainForm).GetField("state",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
                decimal actual=current.Meters[0].Cached.Total;
                current.Meters[0].LastAlertUtc=now;current.Meters[1].LastAlertUtc=now;
                input.Value=3.125m;save.PerformClick();
                Check(current.ThresholdFor(0)==3.125m&&current.ThresholdFor(1)==5m,"lighting save leaves aircon threshold unchanged");
                Check(current.Meters[0].LastAlertUtc==DateTime.MinValue&&current.Meters[1].LastAlertUtc==now,"lighting change preserves aircon cooldown");
                Check(current.Meters[0].Cached.Total==actual&&Application.OpenForms.Count==1,"saving does not edit readings or alert on cache");
                current.Meters[0].LastAlertUtc=now;save.PerformClick();
                Check(current.Meters[0].LastAlertUtc==now,"saving unchanged threshold preserves cooldown");
                airInput.Value=10;airSave.PerformClick();
                Check(current.ThresholdFor(1)==10&&current.ThresholdFor(0)==3.125m,"aircon save leaves lighting threshold unchanged");
                Check(current.Meters[1].LastAlertUtc==DateTime.MinValue&&current.Meters[0].LastAlertUtc==now,"aircon change preserves lighting cooldown");
                bool updated=false;foreach(Control c in Walk(form))if(c is Label&&c.Text.Contains("照明与插座 ≤ 3.125 度")&&c.Text.Contains("空调 ≤ 10 度"))updated=true;
                Check(updated,"banner reflects both saved thresholds");form.Close();
            }
            using(var popup=new AlertPopup("测试",true,null,null,3.125m,10m)){
                bool updated=false;foreach(Control c in Walk(popup))if(c is Label&&c.Text.Contains("照明与插座 ≤ 3.125 度")&&c.Text.Contains("空调 ≤ 10 度"))updated=true;
                Check(updated,"popup reflects both custom thresholds");popup.Close();
            }
            results.Add("Total: "+results.Count+" passed");File.WriteAllLines(output,results,Encoding.UTF8);
        }
    }
}
