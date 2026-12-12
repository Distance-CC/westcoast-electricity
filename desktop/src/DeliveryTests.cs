using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Haiyuan {
    internal static class DeliveryTests {
        static readonly List<string> results=new List<string>();
        static void Check(bool ok,string name){if(!ok)throw new Exception(name);results.Add("PASS: "+name);}
        static Reading Reading(decimal value){return new Reading {Bought=value,PowerState="测试数据",QueriedUtc=DateTime.UtcNow};}
        sealed class Source : IReadingSource {
            public bool Fail;public int Calls;
            public Reading Query(int index){System.Threading.Interlocked.Increment(ref Calls);if(Fail)throw new IOException("模拟断网");return Reading(index==0?2m:20m);}
            public void Dispose(){}
        }
        static T Field<T>(MainForm form,string name){return (T)typeof(MainForm).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);}
        static void Pump(Func<bool> done) {
            var deadline=DateTime.UtcNow.AddSeconds(15);
            while(!done()){if(DateTime.UtcNow>deadline)throw new Exception("Timed out waiting for query/UI continuation");Application.DoEvents();System.Threading.Thread.Sleep(2);}
            Application.DoEvents();
        }
        static void Query(MainForm form){Task task=form.RefreshData();Pump(()=>task.IsCompleted);task.GetAwaiter().GetResult();}
        static MainForm Form(Source source,StateStore store,Func<DateTime> clock,Func<string,bool> present) {
            var testState=store.Load();
            if(!testState.Dorm.Valid()){testState.Dorm=DormTests.Sample();store.Save(testState);}
            var form=new MainForm(false,new StartupRegistration(),source,store,clock,present);
            form.Opacity=0;form.ShowInTaskbar=false;var handle=form.Handle;return form;
        }
        public static void Run(string directory) {
            Directory.CreateDirectory(directory);var now=new DateTime(2026,11,27,12,0,0,DateTimeKind.Utc);
            var state=new SavedState {Dorm=DormTests.Sample()};state.Meters[0].AlertThreshold=3;state.Meters[1].AlertThreshold=10;state.RepeatReminderMinutes=37;
            var readings=new[]{Reading(2),Reading(20)};
            var failed=AlertDelivery.Process(state,readings,now,message=>false);
            Check(!failed.Displayed&&state.Meters[0].LastAlertUtc==DateTime.MinValue,"failed popup does not consume cooldown");
            var thrown=AlertDelivery.Process(state,readings,now.AddMinutes(1),message=>{throw new InvalidOperationException("模拟弹窗失败");});
            Check(thrown.Error.Contains("模拟弹窗失败")&&state.Meters[0].LastAlertUtc==DateTime.MinValue,"popup exception remains retryable with diagnostic");
            string delivered=null;var success=AlertDelivery.Process(state,readings,now.AddMinutes(2),message=>{delivered=message;return true;});
            Check(success.Displayed&&state.Meters[0].LastAlertUtc==now.AddMinutes(2),"cooldown starts only after successful presenter");
            Check(delivered.Contains("照明与插座")&&!delivered.Contains("空调")&&state.Meters[1].LastAlertUtc==DateTime.MinValue,"only due meter is included and recorded");
            int count=0;var waiting=AlertDelivery.Process(state,readings,now.AddMinutes(3),message=>{count++;return true;});
            Check(count==0&&waiting.Status[0].Contains("36 分钟"),"suppressed reminder explains remaining interval");
            var missing=AlertDelivery.Process(state,new Reading[2],now.AddHours(2),message=>{count++;return true;});
            Check(count==0&&missing.Status[0].Contains("查询失败"),"failed query never alerts from stored cache");
            AlertDelivery.Process(state,new[]{Reading(4),Reading(20)},now.AddHours(2),message=>true);
            Check(state.Meters[0].LastAlertUtc==DateTime.MinValue,"recovery rearms only from fresh reading");
            string legacyFile=Path.Combine(directory,"legacy.json");
            File.WriteAllText(legacyFile,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new {
                Meters=new[]{new MeterState {LastAlertUtc=now,AlertThreshold=3.125m},new MeterState {AlertThreshold=10m}},
                QueryIntervalMinutes=22,RepeatReminderMinutes=37}));
            var legacyStore=new StateStore(legacyFile);var migrated=legacyStore.Load();
            Check(migrated.Meters[0].LastAlertUtc==DateTime.MinValue&&migrated.ThresholdFor(0)==3.125m&&migrated.ThresholdFor(1)==10&&migrated.QueryIntervalMinutes==22&&migrated.RepeatReminderMinutes==37,"legacy unconfirmed cooldown cleared without changing preferences");
            migrated.Dorm=DormTests.Sample();migrated.Meters[0].LastAlertUtc=now;legacyStore.Save(migrated);
            Check(legacyStore.Load().Meters[0].LastAlertUtc==now,"new confirmed cooldown retained across restart");

            string failureFile=Path.Combine(directory,"failure.json");var failureStore=new StateStore(failureFile);int attempts=0;
            using(var form=Form(new Source(),failureStore,()=>now,message=>{attempts++;return attempts>1;})) {
                Query(form);Check(attempts==1&&failureStore.Load().Meters[0].LastAlertUtc==DateTime.MinValue,"complete query pipeline persists no cooldown on popup failure");
                Check(Field<Label>(form,"reminderStatus").Text.Contains("弹窗显示失败"),"UI exposes failed delivery reason");
                now=now.AddSeconds(11);Query(form);
                Check(attempts==2&&failureStore.Load().Meters[0].LastAlertUtc==now,"next successful query retries delivery and persists confirmation");
                now=now.AddSeconds(11);Query(form);
                Check(attempts==2&&Field<Label>(form,"reminderStatus").Text.Contains("重复提醒还需"),"complete pipeline suppresses duplicate with visible explanation");
                form.ExitApplication();
            }
            var outage=new Source {Fail=true};
            using(var form=Form(outage,failureStore,()=>now.AddDays(1),message=>{throw new Exception("cache must not notify");})) {
                Query(form);Check(Field<Label>(form,"reminderStatus").Text.Contains("查询失败"),"restart with cached low reading and network failure does not notify");form.ExitApplication();
            }
            string backgroundFile=Path.Combine(directory,"background.json");var backgroundStore=new StateStore(backgroundFile);int backgroundAlerts=0;
            using(var form=Form(new Source(),backgroundStore,()=>now,message=>{backgroundAlerts++;return true;})) {
                form.PrepareBackgroundStart();Pump(()=>backgroundAlerts==1&&!Field<bool>(form,"busy"));
                Check(!form.Visible&&form.BackgroundMonitoringActive,"autostart hidden form completes automatic alert pipeline");
                now=now.AddMinutes(360);Field<Timer>(form,"timer").Interval=50;
                Pump(()=>backgroundAlerts==2&&!Field<bool>(form,"busy"));
                Check(backgroundStore.Load().Meters[0].LastAlertUtc==now,"real WinForms timer tick queries and repeats when due");form.ExitApplication();
            }
            string nativeFile=Path.Combine(directory,"native.json");var nativeStore=new StateStore(nativeFile);
            using(var form=Form(new Source(),nativeStore,()=>now,null)) {
                form.PrepareBackgroundStart();Pump(()=>File.Exists(nativeFile)&&!Field<bool>(form,"busy"));
                var popup=Field<AlertPopup>(form,"popup");
                Check(!form.Visible&&popup!=null&&popup.Visible&&popup.IsHandleCreated,"production hidden-start query shows real native popup");
                Check(nativeStore.Load().Meters[0].LastAlertUtc==now,"native popup confirmation recorded after Show");
                using(var bmp=new Bitmap(popup.Width,popup.Height)){popup.DrawToBitmap(bmp,new Rectangle(Point.Empty,popup.Size));bmp.Save(Path.Combine(directory,"native-alert.png"),ImageFormat.Png);}
                form.ExitApplication();
            }
            Check(File.ReadAllText(Path.Combine(directory,"alerts.log")).Contains("popupDisplayed"),"bounded diagnostic log records decisions and display result");
            results.Add("Total: "+results.Count+" passed");File.WriteAllLines(Path.Combine(directory,"delivery-tests.txt"),results,Encoding.UTF8);
        }
    }
}
