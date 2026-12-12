using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace Haiyuan {
    internal static class DormTests {
        static readonly List<string> results=new List<string>();
        static void Check(bool ok,string label){if(!ok)throw new Exception(label);results.Add("PASS: "+label);}
        static T Field<T>(object form,string name){return (T)form.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);}
        sealed class Source:IReadingSource {public Reading Query(int i){throw new Exception("test must not query network");}public void Dispose(){}}
        internal static Dormitory Sample(){
            return new Dormitory {Campus="西海岸校区",BuildingId="sample-building",Building="示例宿舍楼",Room="301",MeterIds=new[]{"sample#001","sample#002"}};
        }
        public static void Run(string output,string fixtures){
            Directory.CreateDirectory(output);
            Check(DormDirectory.Leaves(File.ReadAllText(Path.Combine(fixtures,"buildings.json"))).Count==2,"sample building entries parsed");
            foreach(string file in Directory.GetFiles(fixtures,"rooms-*.json"))Check(DormDirectory.Rooms(File.ReadAllText(file)).Count>0,"room directory "+Path.GetFileNameWithoutExtension(file));
            var rooms=DormDirectory.Rooms(File.ReadAllText(Path.Combine(fixtures,"rooms-a.json")));
            var target=rooms.Single(x=>x.Name=="301");
            Check(target.Entries.Count==2&&target.Entries[0].Id=="sample-301-light"&&target.Entries[1].Id=="sample-301-ac","301 lighting and aircon pair uses sample IDs");
            Check(rooms.Single(x=>x.Name=="122").Entries.Count==4,"multiple AC terminals retained under one room");
            Check(rooms.Single(x=>x.Name=="121").Entries.Count==3,"accessible room paired with both AC terminals");
            Check(!rooms.Any(x=>x.Name.Contains("备用")||x.Name.Contains("清扫")),"public-area circuits excluded");
            Check(DormDirectory.Rooms(File.ReadAllText(Path.Combine(fixtures,"rooms-b.json"))).Single(x=>x.Name=="103").Entries.Count>=2,"unparenthesized AC room suffix supported");
            Check(DormDirectory.Rooms(File.ReadAllText(Path.Combine(fixtures,"empty-rooms.json"))).Count==0,"empty school fallback does not fabricate rooms");
            Check(DormDirectory.Rooms("{\"roomTreeList\":[[\"a\",\"501\"],[\"b\",\"501(空调)\"]]}").Single().Entries.Count==2,"autocomplete fallback paired correctly");
            Check(DormDirectory.MeterId("10.1.2.3#002#12#")=="10.1.2.3#002"&&DormDirectory.MeterId("10.1.2.3#002#5#")=="10.1.2.3A002","school meter type conversion");
            bool failed=false;try{DormDirectory.MeterId("malformed");}catch(InvalidDataException){failed=true;}Check(failed,"malformed meter fails closed");
            Check(DormDirectory.Kind(new DirectoryItem {Name="301 · 电表 插座",Path="/空调"})==1,"aircon ancestry takes precedence over generic meter label");
            Check(!new Dormitory {Campus="西海岸校区",Building="示例楼",BuildingId="x",Room="501",MeterIds=new[]{"x","x"}}.Valid(),"same meter cannot occupy both slots");
            var selected=new Dormitory {Campus="西海岸校区",BuildingId="test-building",Building="测试楼",Room="607",MeterIds=new[]{"test#001",""}};
            var store=new StateStore(Path.Combine(output,"state.json"));var state=new SavedState();
            state.Meters[0].Cached=new Reading {Bought=2};state.Meters[0].LastAlertUtc=DateTime.UtcNow;state.Meters[0].AlertThreshold=7;state.Meters[1].AlertThreshold=9;state.QueryIntervalMinutes=23;state.RepeatReminderMinutes=41;store.Save(state);
            using(var form=new MainForm(false,new StartupRegistration(),new Source(),store,()=>DateTime.UtcNow,message=>false)){
                Check(form.ApplyDorm(selected),"new room can be saved");
                var loaded=store.Load();Check(loaded.Dorm.Same(selected),"room survives restart");
                Check(loaded.Meters.All(x=>x.Cached==null&&x.LastAlertUtc==DateTime.MinValue),"old readings and cooldowns cleared");
                Check(loaded.ThresholdFor(0)==7&&loaded.ThresholdFor(1)==9&&loaded.QueryIntervalMinutes==23&&loaded.RepeatReminderMinutes==41,"thresholds and schedules preserved");
                Check(Field<Api>(form,"api")!=null&&Field<Dormitory>(Field<Api>(form,"api"),"dorm").Same(selected),"production query source receives saved selection");
                Check(Field<Label>(form,"dormLabel").Text.Contains("607"),"main room label follows selection");
                Check(Field<Label[]>(form,"description")[1].Text=="未选择此电表","unselected aircon explicitly displayed");
                typeof(MainForm).GetField("busy",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(form,true);
                Check(!form.ApplyDorm(Dormitory.Default)&&store.Load().Dorm.Same(selected),"room switch blocked while an old request is running");
                form.ExitApplication();
            }
            var noAir=store.Load();bool delivered=false;var notice=AlertDelivery.Process(noAir,new[]{new Reading {Bought=20},new Reading {Bought=0}},DateTime.UtcNow,text=>{delivered=true;return true;});
            Check(!delivered&&notice.Status[1]=="未选择此电表","unselected meter cannot notify even if stale reading provided");
            var badStore=new StateStore(Path.Combine(output,"state.json","cannot-write.json"));
            using(var form=new MainForm(false,new StartupRegistration(),new Source(),badStore,()=>DateTime.UtcNow,message=>false)){
                Check(!form.ApplyDorm(selected)&&Field<SavedState>(form,"state").Dorm.Same(Dormitory.Default),"save failure restores original room");form.ExitApplication();
            }
            results.Add("Total: "+results.Count+" passed");File.WriteAllLines(Path.Combine(output,"dorm-tests.txt"),results,Encoding.UTF8);
        }
    }
}
