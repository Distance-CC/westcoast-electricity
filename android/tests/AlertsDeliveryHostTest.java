import android.content.Context;
import android.app.Notification;
import android.app.NotificationManager;
import cn.local.ouc.electricity504.*;

public final class AlertsDeliveryHostTest {
    static int passed;
    static void check(boolean value,String name){if(!value)throw new AssertionError(name);passed++;System.out.println("PASS: "+name);}
    static Context context(){Context c=new Context();Alerts.prefs(c).edit().putString("dormitory",DormHostTest.sample().json()).putBoolean("enabled",true).apply();return c;}
    static MeterReading low() throws Exception{return MeterReading.parse("{\"ajaxResult\":\"newIntelligenceEquipment\",\"equipmentList\":{\"roomSurplusBuyElecNum\":2,\"roomSurplusGiveElecNum\":0,\"line1CurrentState_state\":\"test\"}}");}
    static long sent(Context c,int i){return Alerts.prefs(c).getLong("lastSent"+i,0);}
    static String status(Context c,int i){return Alerts.prefs(c).getString("noticeStatus"+i,"");}
    public static void main(String[] args) throws Exception{
        long now=System.currentTimeMillis();Context c=context();
        // Reproduce the old permissive missing-channel check and notify-return rule.
        Notification missing=new Notification.Builder(c,Alerts.CHANNEL).build();c.nm.notify(500,missing);
        check(c.nm.posts==1&&c.nm.getActiveNotifications().length==0,"notify can return normally while no notification is posted");
        Alerts.fresh(c,0,low(),now);
        check(c.nm.getNotificationChannel(Alerts.CHANNEL)!=null&&sent(c,0)>0,"production fresh creates channel then confirms before cooldown");
        check(status(c,0).contains("已确认进入通知栏"),"production status distinguishes confirmed notification");
        int posts=c.nm.posts;Alerts.fresh(c,0,low(),System.currentTimeMillis());
        check(c.nm.posts==posts&&status(c,0).contains("还需约"),"confirmed cooldown suppresses duplicate with explanation");
        c=context();c.nm.mode="DROP";Alerts.fresh(c,0,low(),now);
        check(sent(c,0)==0&&status(c,0).contains("尚未确认"),"silently dropped notification does not consume interval");
        c.nm.mode="OK";Alerts.fresh(c,0,low(),now+1000);
        check(sent(c,0)>0,"next query retries after silent drop");
        c=context();Alerts.channels(c);c.nm.mode="OK";c.nm.notify(500,new Notification.Builder(c,Alerts.CHANNEL).build());c.nm.mode="DROP";
        Alerts.fresh(c,0,low(),now);
        check(sent(c,0)==0,"old active notification with same ID cannot confirm a new dropped attempt");
        c=context();c.nm.delayChecks=3;Alerts.fresh(c,0,low(),now);
        check(sent(c,0)>0&&c.nm.posts==1,"delayed platform registration confirms without duplicate posts");
        c=context();c.permission=-1;Alerts.fresh(c,0,low(),now);
        check(c.nm.posts==0&&sent(c,0)==0&&status(c,0).contains("权限"),"denied runtime permission preserves eligibility");
        c=context();Alerts.channels(c);c.nm.getNotificationChannel(Alerts.CHANNEL).importance=NotificationManager.IMPORTANCE_NONE;
        Alerts.fresh(c,0,low(),now);
        check(c.nm.posts==0&&sent(c,0)==0&&c.nm.getNotificationChannel(Alerts.CHANNEL).importance==0,"disabled channel is respected and not reset by creation");
        c=context();c.nm.mode="REVOKE";Alerts.fresh(c,0,low(),now);
        check(sent(c,0)==0&&status(c,0).contains("权限被关闭"),"permission race after notify does not count as delivery");
        c=context();c.nm.mode="THROW";Alerts.fresh(c,0,low(),now);
        check(sent(c,0)==0&&status(c,0).contains("发送失败"),"notification exception is not reported as a query error");
        c=context();Alerts.prefs(c).edit().putLong("lastSent0",now).putString("threshold0","3").putString("threshold1","10").putInt("queryIntervalMinutes",22).putInt("repeatReminderMinutes",37).apply();
        Alerts.fresh(c,0,low(),now);
        check(sent(c,0)>0&&c.nm.posts==1&&Alerts.thresholdText(c,1).equals("10")&&Alerts.intervalMinutes(c)==22&&Alerts.repeatMinutes(c)==37,"upgrade resets unconfirmed timestamps while retaining preferences");
        c=context();Alerts.prefs(c).edit().putInt("deliverySchema",1).putLong("lastSent0",now).apply();Alerts.fresh(c,0,low(),now);
        check(c.nm.posts==0&&sent(c,0)==now,"confirmed-version timestamp survives restart logic");
        final Context changed=context();changed.nm.onPost=()->Alerts.setThreshold(changed,0,"1");Alerts.fresh(changed,0,low(),now);
        check(sent(changed,0)==0&&changed.nm.getActiveNotifications().length==0&&Alerts.thresholdText(changed,0).equals("1"),"threshold edit during send cancels old attempt without marking delivered");
        final Context stopped=context();stopped.nm.onPost=()->Alerts.disable(stopped);Alerts.fresh(stopped,0,low(),now);
        check(sent(stopped,0)==0&&stopped.nm.getActiveNotifications().length==0,"disabling reminders during send cancels pending notice");
        final Context longer=context();longer.nm.onPost=()->Alerts.setRepeatMinutes(longer,720);Alerts.fresh(longer,0,low(),now);
        check(sent(longer,0)==0&&longer.nm.getActiveNotifications().length==0&&Alerts.repeatMinutes(longer)==720,"changing repeat interval cancels only pending unconfirmed send");
        c=context();Alerts.fresh(c,0,low(),now,()->false);check(c.nm.posts==0&&sent(c,0)==0,"cancelled job cannot post or mark reminder");
        c=context();Alerts.prefs(c).edit().putInt("deliverySchema",1).putLong("lastSent1",now).apply();c.nm.mode="DROP";Alerts.fresh(c,0,low(),now);
        check(sent(c,0)==0&&sent(c,1)==now,"failed lighting delivery preserves aircon reminder timestamp");
        c=context();c.nm.paused=true;Alerts.fresh(c,0,low(),now);check(sent(c,0)==0&&c.nm.posts==0,"temporarily paused system notifications do not count as delivery");
        System.out.println("Total: "+passed+" passed");
    }
}
