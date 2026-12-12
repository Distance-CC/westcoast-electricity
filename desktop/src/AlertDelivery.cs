using System;
using System.Collections.Generic;

namespace Haiyuan {
    internal sealed class AlertDeliveryResult {
        public readonly string[] Status=new string[2];
        public bool Displayed;
        public string Error;
    }
    internal static class AlertDelivery {
        // Only fresh successful readings enter this path. Keep due decisions pure:
        // a failed presenter must leave the next query eligible to retry.
        public static AlertDeliveryResult Process(SavedState state,Reading[] fresh,DateTime now,Func<string,bool> present) {
            var result=new AlertDeliveryResult();var pending=new List<int>();var messages=new List<string>();
            for(int i=0;i<2;i++) {
                if(!state.Dorm.Has(i)){result.Status[i]="未选择此电表";continue;}
                var reading=fresh[i];var meter=state.Meters[i];decimal threshold=state.ThresholdFor(i);
                if(reading==null){result.Status[i]="查询失败，本次未判断提醒";continue;}
                if(reading.Total>threshold) {
                    meter.LastAlertUtc=DateTime.MinValue;result.Status[i]="电量高于阈值，无需提醒";continue;
                }
                var elapsed=now-meter.LastAlertUtc;
                TimeSpan interval=ReminderSchedule.Duration(state.RepeatReminderMinutes);
                if(meter.LastAlertUtc!=DateTime.MinValue&&elapsed>=TimeSpan.Zero&&elapsed<interval) {
                    int minutes=(int)Math.Ceiling((interval-elapsed).TotalMinutes);
                    result.Status[i]="低电量，重复提醒还需约 "+minutes+" 分钟（上次 "+Protocol.Time(meter.LastAlertUtc)+"）";continue;
                }
                pending.Add(i);messages.Add(Protocol.Names[i]+"剩余 "+Protocol.Format(reading.Total)+" 度");
            }
            if(pending.Count==0)return result;
            try {
                result.Displayed=present(string.Join("\n",messages.ToArray()));
                if(!result.Displayed)result.Error="弹窗未确认显示";
            }catch(Exception ex){result.Error=ex.GetType().Name+": "+ex.Message;}
            foreach(int i in pending) {
                if(result.Displayed) {
                    state.Meters[i].LastAlertUtc=now;
                    result.Status[i]="低电量，已显示提醒（"+Protocol.Time(now)+"）";
                }else result.Status[i]="低电量，但弹窗显示失败；下次查询重试";
            }
            return result;
        }
    }
}
