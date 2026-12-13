using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace Haiyuan {
    public sealed class Reading {
        public decimal Bought { get; set; }
        public decimal Gifted { get; set; }
        public decimal Total { get { return Bought + Gifted; } }
        public string PowerState { get; set; }
        public DateTime QueriedUtc { get; set; }
    }
    public sealed class MeterState {
        public Reading Cached { get; set; }
        public DateTime LastAlertUtc { get; set; }
        public decimal? AlertThreshold { get; set; }
    }
    public sealed class SavedState {
        public MeterState[] Meters { get; set; }
        public Dormitory Dorm {get;set;}
        public int QueryIntervalMinutes { get; set; }
        public decimal AlertThreshold { get; set; } // Legacy shared value, used only for migration.
        public decimal ThresholdFor(int index){return Rules.NormalizeThreshold(Meters[index].AlertThreshold??AlertThreshold);}
        public int RepeatReminderMinutes { get; set; }
        public int? AlertDeliverySchema { get; set; }
        public SavedState() { Dorm=Dormitory.Default; Meters = new [] { new MeterState(), new MeterState() };QueryIntervalMinutes=5;AlertThreshold=Rules.DefaultThreshold;RepeatReminderMinutes=ReminderSchedule.Default; }
    }
    public static class QuerySchedule {
        public const int Minimum=1,Maximum=10080,Default=5;
        public static int Normalize(int minutes){return minutes>=Minimum&&minutes<=Maximum?minutes:Default;}
        public static int Milliseconds(int minutes) {
            if(minutes<Minimum||minutes>Maximum)throw new ArgumentOutOfRangeException("minutes");
            return checked(minutes*60000);
        }
    }
    public static class ReminderSchedule {
        public const int Minimum=1,Maximum=10080,Default=360;
        public static int Normalize(int minutes){return minutes>=Minimum&&minutes<=Maximum?minutes:Default;}
        public static TimeSpan Duration(int minutes) {
            if(minutes<Minimum||minutes>Maximum)throw new ArgumentOutOfRangeException("minutes");
            return TimeSpan.FromMinutes(minutes);
        }
    }
    public static class Rules {
        public const decimal DefaultThreshold=5m, MaximumThreshold=10000m;
        public static decimal NormalizeThreshold(decimal value){return value>=0&&value<=MaximumThreshold&&decimal.Round(value,3)==value?value:DefaultThreshold;}
        // Only fresh successful reads reach this function. Cache and errors never trigger an alert.
        public static bool ShouldAlert(MeterState state, decimal total, DateTime now,decimal threshold=DefaultThreshold,int repeatMinutes=ReminderSchedule.Default) {
            TimeSpan repeat=ReminderSchedule.Duration(repeatMinutes);
            if(total > threshold) { state.LastAlertUtc = DateTime.MinValue; return false; }
            if(state.LastAlertUtc == DateTime.MinValue || now - state.LastAlertUtc >= repeat || now < state.LastAlertUtc) {
                state.LastAlertUtc = now; return true;
            }
            return false;
        }
    }
    public static class Protocol {
        public static readonly string[] Names = { "照明与插座", "空调" };
        public static Reading Parse(string json) {
            var root = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            object type;
            if(root == null || !root.TryGetValue("ajaxResult", out type) || Convert.ToString(type) != "newIntelligenceEquipment")
                throw new InvalidDataException("电表暂未返回有效读数");
            object raw;
            if(!root.TryGetValue("equipmentList", out raw)) throw new InvalidDataException("缺少电表数据");
            var fields = raw as Dictionary<string, object>;
            if(fields == null) throw new InvalidDataException("电表数据格式不符");
            object power;
            string status = fields.TryGetValue("line1CurrentState_state", out power) ? Convert.ToString(power) : "状态未提供";
            if(status == null || status.Length > 40) status = "状态未提供";
            return new Reading { Bought = Number(fields,"roomSurplusBuyElecNum"), Gifted = Number(fields,"roomSurplusGiveElecNum"), PowerState = status, QueriedUtc = DateTime.UtcNow };
        }
        static decimal Number(Dictionary<string,object> fields, string key) {
            object value; decimal number;
            if(!fields.TryGetValue(key,out value) || value == null || value is bool ||
                !decimal.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out number) || Math.Abs(number) > 100000000m)
                throw new InvalidDataException("电量字段无效");
            return number;
        }
        public static string Format(decimal n) { return n.ToString("0.###",CultureInfo.InvariantCulture); }
        public static string Time(DateTime utc) { return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc,DateTimeKind.Utc),TimeZoneInfo.FindSystemTimeZoneById("China Standard Time")).ToString("MM-dd HH:mm:ss"); }
    }
    internal interface IReadingSource : IDisposable { Reading Query(int index); }
    public sealed class Api : IReadingSource {
        readonly Dormitory dorm;
        public Api():this(Dormitory.Default){}
        public Api(Dormitory selection){dorm=selection;}
        volatile bool disposed;
        volatile HttpWebRequest current;
        public Reading Query(int index) {
            if(!dorm.Has(index))throw new InvalidDataException("未选择此电表");
            return Protocol.Parse(Post("/feemanager/findSurplusElectricByMeterSearchPower.action","equipmentInfoId="+Uri.EscapeDataString(dorm.MeterIds[index])));
        }
        public string Post(string path,string form) {
            if(disposed) throw new ObjectDisposedException("Api");
            var req = (HttpWebRequest)WebRequest.Create("http://10.128.13.25"+path);
            current = req;
            try {
                if(disposed) throw new ObjectDisposedException("Api");
                req.Method="POST";req.Proxy=null;req.AllowAutoRedirect=false;req.Timeout=20000;req.ReadWriteTimeout=20000;
                req.ContentType="application/x-www-form-urlencoded; charset=UTF-8";req.Accept="application/json";
                byte[] payload=Encoding.UTF8.GetBytes(form);
                req.ContentLength=payload.Length;
                using(var stream=req.GetRequestStream()) stream.Write(payload,0,payload.Length);
                using(var response=(HttpWebResponse)req.GetResponse()) {
                    if(response.StatusCode!=HttpStatusCode.OK) throw new InvalidDataException("服务暂不可用");
                    using(var input=response.GetResponseStream()) using(var output=new MemoryStream()) {
                        var buffer=new byte[4096];int count;
                        while((count=input.Read(buffer,0,buffer.Length))>0) {
                            if(output.Length+count>(path.StartsWith("/feemanager/")?262144:2097152)) throw new InvalidDataException("响应超出限制");
                            output.Write(buffer,0,count);
                        }
                        return Encoding.UTF8.GetString(output.ToArray());
                    }
                }
            } finally { req.Abort();current=null; }
        }
        public void Dispose() { disposed=true;var req=current;if(req!=null)req.Abort(); }
    }
    public sealed class StateStore {
        readonly string path;
        public StateStore() { path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HaiyuanElectricity","state.json"); }
        internal StateStore(string file) {path=file;}
        public SavedState Load() {
            try {
                var s=new JavaScriptSerializer().Deserialize<SavedState>(File.ReadAllText(path,Encoding.UTF8));
                if(s!=null && s.Meters!=null && s.Meters.Length==2 && s.Meters[0]!=null && s.Meters[1]!=null) {
                    if(s.Dorm==null||!s.Dorm.Valid()) {
                        s.Dorm=Dormitory.Default;
                        foreach(var meter in s.Meters){meter.Cached=null;meter.LastAlertUtc=DateTime.MinValue;}
                    }
                    s.QueryIntervalMinutes=QuerySchedule.Normalize(s.QueryIntervalMinutes);s.AlertThreshold=Rules.NormalizeThreshold(s.AlertThreshold);s.RepeatReminderMinutes=ReminderSchedule.Normalize(s.RepeatReminderMinutes);
                    for(int i=0;i<2;i++)s.Meters[i].AlertThreshold=s.ThresholdFor(i);
                    // Old versions persisted the cooldown before displaying a popup.
                    // Those timestamps cannot prove delivery; discard them once.
                    if(s.AlertDeliverySchema!=1)foreach(var meter in s.Meters)meter.LastAlertUtc=DateTime.MinValue;
                    s.AlertDeliverySchema=1;
                    return s;
                }
            } catch { }
            return new SavedState();
        }
        public bool Save(SavedState state) {
            try {
                state.AlertDeliverySchema=1;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path+".tmp",new JavaScriptSerializer().Serialize(state),Encoding.UTF8);
                if(File.Exists(path)) File.Replace(path+".tmp",path,null); else File.Move(path+".tmp",path);
                return true;
            } catch { return false; }
        }
        internal void RecordCheck(SavedState state,Reading[] fresh,AlertDeliveryResult result,DateTime now,bool hidden) {
            try {
                string folder=Path.GetDirectoryName(path);Directory.CreateDirectory(folder);
                string log=Path.Combine(folder,"alerts.log");
                if(File.Exists(log)&&new FileInfo(log).Length>262144) {
                    var lines=File.ReadAllLines(log,Encoding.UTF8);int start=Math.Max(0,lines.Length-100);
                    File.WriteAllLines(log,new List<string>(lines).GetRange(start,lines.Length-start),Encoding.UTF8);
                }
                var entries=new List<object>();
                for(int i=0;i<2;i++)entries.Add(new {meter=Protocol.Names[i],fresh=fresh[i]!=null,
                    remaining=fresh[i]==null?(decimal?)null:fresh[i].Total,threshold=state.ThresholdFor(i),
                    lastPopupUtc=state.Meters[i].LastAlertUtc,decision=result.Status[i]});
                string json=new JavaScriptSerializer().Serialize(new {version="1.1.2",dormitory=state.Dorm.Label,checkedUtc=now,windowHidden=hidden,
                    repeatMinutes=state.RepeatReminderMinutes,popupDisplayed=result.Displayed,error=result.Error,meters=entries});
                File.AppendAllText(log,json+Environment.NewLine,Encoding.UTF8);
            }catch { /* Diagnostic storage must never prevent an alert. */ }
        }
    }
}
