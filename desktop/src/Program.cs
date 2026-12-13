using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly:System.Reflection.AssemblyTitle("西海岸宿舍电量查询")]
[assembly:System.Reflection.AssemblyVersion("1.1.2.0")]
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
namespace Haiyuan {
    static class Program {
        internal static int Run(string[] args) {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            try {
                if(args.Length>0 && args[0]=="--dorm-test") { DormTests.Run(args[1],args[2]);return 0; }
                if(args.Length>0 && args[0]=="--test") { SelfTest.Run(args[1],args[2]);return 0; }
                if(args.Length>0 && args[0]=="--layout-test") { LayoutTests.Run(args[1]);return 0; }
                if(args.Length>0 && args[0]=="--startup-test") { StartupTests.Run(args[1]);return 0; }
                if(args.Length>0 && args[0]=="--interval-test") { IntervalTests.Run(args[1]);return 0; }
                if(args.Length>0 && args[0]=="--threshold-test") { ThresholdTests.Run(args[1]);return 0; }
                if(args.Length>0 && args[0]=="--repeat-test") { RepeatTests.Run(args[1]);return 0; }
                if(args.Length>0 && args[0]=="--delivery-test") { DeliveryTests.Run(args[1]);return 0; }
                if(args.Length>0 && args[0]=="--preview") {
                    Directory.CreateDirectory(args[1]);
                    using(var form=new MainForm(true)) { Render(form,Path.Combine(args[1],"desktop-preview.png")); }
                    using(var popup=new AlertPopup("空调剩余 4.744 度\n照明与插座剩余 3.8 度",true,null)) { Render(popup,Path.Combine(args[1],"popup-preview.png")); }
                    return 0;
                }
                bool background=Array.IndexOf(args,"--autostart")>=0;
                bool created;using(var single=new Mutex(true,"Local\\HaiyuanElectricity504",out created)) {
                    if(!created){if(!background)MessageBox.Show("西海岸宿舍电量查询已在运行，请双击右下角托盘图标打开。","西海岸宿舍电量查询");return 0;}
                    using(var form=new MainForm(false)) {
                        if(background)using(var context=new BackgroundContext(form))Application.Run(context);
                        else Application.Run(form);
                    }
                }
                return 0;
            } catch(Exception ex) {
                if(args.Length>1){File.WriteAllText(args[1]+".error.txt",ex.ToString(),Encoding.UTF8);}else MessageBox.Show("程序无法启动："+ex.Message,"西海岸宿舍电量查询");
                return 1;
            }
        }
        static void Render(Form form,string path) {
            // Create real native child handles in a fully transparent window for rendering.
            form.Opacity=0;form.ShowInTaskbar=false;form.Show();Application.DoEvents();form.PerformLayout();
            File.WriteAllText(path+".json",new JavaScriptSerializer().Serialize(LayoutTests.RuntimeInfo(form)),Encoding.UTF8);
            using(var image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(0,0,form.Width,form.Height));image.Save(path,ImageFormat.Png);}
            form.Close();
        }
    }
    static class SelfTest {
        static readonly List<string> Results=new List<string>();
        static void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Results.Add("PASS: "+name);}
        static string Data(object bought,object gifted) {return new JavaScriptSerializer().Serialize(new {ajaxResult="newIntelligenceEquipment",equipmentList=new {roomSurplusBuyElecNum=bought,roomSurplusGiveElecNum=gifted,line1CurrentState_state="正常通电"}});}
        static void Reject(string json,string name) {try{Protocol.Parse(json);}catch{Check(true,name);return;}throw new Exception("Should reject: "+name);}
        public static void Run(string output,string fixture) {
            var now=new DateTime(2026,11,27,12,0,0,DateTimeKind.Utc);var state=new MeterState();
            Check(!Rules.ShouldAlert(state,5.001m,now),"above threshold does not notify");
            Check(Rules.ShouldAlert(state,5m,now),"exactly 5 notifies");
            Check(!Rules.ShouldAlert(state,4m,now.AddMinutes(5)),"duplicate low reading suppressed");
            Check(!Rules.ShouldAlert(state,4m,now.AddHours(6).AddSeconds(-1)),"six-hour cooldown boundary");
            Check(Rules.ShouldAlert(state,4m,now.AddHours(6)),"six-hour reminder");
            Check(!Rules.ShouldAlert(state,6m,now.AddHours(7)),"recovery rearms");
            Check(Rules.ShouldAlert(state,4.999m,now.AddHours(8)),"new drop after recovery notifies");
            var persisted=new JavaScriptSerializer().Deserialize<MeterState>(new JavaScriptSerializer().Serialize(state));
            Check(!Rules.ShouldAlert(persisted,3m,now.AddHours(8).AddMinutes(5)),"cooldown survives serialization/restart");
            var other=new MeterState();Check(Rules.ShouldAlert(other,0m,now),"independent meter and zero reading");
            Check(Protocol.Parse(Data("0.1","0.2")).Total==0.3m,"exact decimal sum");
            Check(Protocol.Parse(Data("-0.1",0)).Total==-0.1m,"negative balance retained");
            Reject(Data(null,0),"null reading rejected");Reject(Data("NaN",0),"NaN rejected");Reject(Data(true,0),"boolean rejected");
            Reject(Data("1e100000",0),"extreme number rejected");Reject("<html>login</html>","login page rejected");
            Reject("{\"ajaxResult\":\"error\"}","server failure rejected");
            Reject("{\"ajaxResult\":\"newIntelligenceLoopsEquipment\",\"equipmentList\":{}}","different meter schema rejected");
            var serializer=new JavaScriptSerializer();var fixtures=serializer.Deserialize<List<Dictionary<string,object>>>(File.ReadAllText(fixture,Encoding.UTF8));
            Check(Protocol.Parse(serializer.Serialize(fixtures[0]["response"])).Total==18.25m,"sample socket API fixture");
            Check(Protocol.Parse(serializer.Serialize(fixtures[1]["response"])).Total==6.5m,"sample aircon API fixture");
            Results.Add("Total: "+Results.Count+" passed");File.WriteAllLines(output,Results.ToArray(),Encoding.UTF8);
        }
    }
}
