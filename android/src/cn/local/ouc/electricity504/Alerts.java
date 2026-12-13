package cn.local.ouc.electricity504;

import android.Manifest;
import android.app.*;
import android.app.job.*;
import android.content.*;
import android.content.pm.PackageManager;
import android.os.Build;
import java.math.BigDecimal;
import java.util.UUID;
import java.util.function.BooleanSupplier;
import android.os.Bundle;
import android.service.notification.StatusBarNotification;

public final class Alerts {
    public static final String CHANNEL="low_electricity_v1";
    public static final int JOB=50415;
    private static final int TEST=599;
    private static final String RECEIPT="ouc_delivery_attempt";
    private static final String[] inFlight=new String[2];
    public static SharedPreferences prefs(Context c){return c.getSharedPreferences("alerts",Context.MODE_PRIVATE);}
    public static NotificationManager manager(Context c){return c.getSystemService(NotificationManager.class);}
    public static void channels(Context c){
        NotificationChannel channel=new NotificationChannel(CHANNEL,"低电量提醒",NotificationManager.IMPORTANCE_HIGH);
        channel.setDescription("所选宿舍电量不高于你设置的阈值时提醒");
        channel.enableVibration(true);channel.setShowBadge(true);
        manager(c).createNotificationChannel(channel);
    }
    public static boolean allowed(Context c){
        if(Build.VERSION.SDK_INT>=33 && c.checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS)!=PackageManager.PERMISSION_GRANTED)return false;
        NotificationManager nm=manager(c);
        NotificationChannel ch=nm.getNotificationChannel(CHANNEL);
        return nm.areNotificationsEnabled() && ch!=null && ch.getImportance()!=NotificationManager.IMPORTANCE_NONE
            && (Build.VERSION.SDK_INT<29||!nm.areNotificationsPaused());
    }
    public static boolean enabled(Context c){return prefs(c).getBoolean("enabled",false);}
    public static synchronized void enable(Context c){
        channels(c);if(!allowed(c))throw new IllegalStateException("请先允许低电量通知");
        prefs(c).edit().putBoolean("enabled",true).apply();
        try { ensureScheduled(c); } catch(RuntimeException e){prefs(c).edit().putBoolean("enabled",false).apply();throw e;}
    }
    public static synchronized void disable(Context c){
        inFlight[0]=null;inFlight[1]=null;
        prefs(c).edit().putBoolean("enabled",false).apply();
        c.getSystemService(JobScheduler.class).cancel(JOB);
        manager(c).cancel(500);manager(c).cancel(501);
        status(c,0,"后台提醒已关闭",System.currentTimeMillis());status(c,1,"后台提醒已关闭",System.currentTimeMillis());
    }
    public static synchronized void changeDorm(Context c,Dormitory next){
        Dormitory previous=DormSettings.load(c);if(next.same(previous))return;
        SharedPreferences p=prefs(c);
        SharedPreferences.Editor edit=p.edit().putString("dormitory",next.json()).remove("lastSent0").remove("lastSent1")
            .remove("noticeStatus0").remove("noticeStatus1").remove("noticeTime0").remove("noticeTime1").remove("lastCheck").remove("lastSuccessCount");
        // A failed commit also changes in-memory preferences: restore the entire transaction.
        String old=p.getString("dormitory",null);long last0=p.getLong("lastSent0",0),last1=p.getLong("lastSent1",0);
        String status0=p.getString("noticeStatus0",null),status1=p.getString("noticeStatus1",null);
        long time0=p.getLong("noticeTime0",0),time1=p.getLong("noticeTime1",0),check=p.getLong("lastCheck",0);int count=p.getInt("lastSuccessCount",0);
        if(!edit.commit()){
            p.edit().putString("dormitory",old).putLong("lastSent0",last0).putLong("lastSent1",last1)
                .putString("noticeStatus0",status0).putString("noticeStatus1",status1).putLong("noticeTime0",time0).putLong("noticeTime1",time1)
                .putLong("lastCheck",check).putInt("lastSuccessCount",count).commit();
            throw new IllegalStateException("宿舍未能保存，继续使用原宿舍");
        }
        inFlight[0]=null;inFlight[1]=null;manager(c).cancel(500);manager(c).cancel(501);
    }
    public static int intervalMinutes(Context c){return QueryInterval.normalize(prefs(c).getInt("queryIntervalMinutes",QueryInterval.DEFAULT));}
    public static int repeatMinutes(Context c){return RepeatInterval.normalize(prefs(c).getInt("repeatReminderMinutes",RepeatInterval.DEFAULT));}
    public static synchronized void setRepeatMinutes(Context c,int minutes){
        RepeatInterval.millis(minutes);int previous=repeatMinutes(c);
        if(previous==minutes)return;
        if(!prefs(c).edit().putInt("repeatReminderMinutes",minutes).commit()){
            prefs(c).edit().putInt("repeatReminderMinutes",previous).commit();
            throw new IllegalStateException("提醒间隔未能保存，请检查手机存储空间");
        }
        // Keep confirmed timestamps and query schedule. Only invalidate a send
        // still in progress so an extended interval takes effect immediately.
        for(int i=0;i<2;i++)if(inFlight[i]!=null){
            inFlight[i]=null;manager(c).cancel(500+i);
            status(c,i,"重复提醒间隔已更新，等待下一次成功查询",System.currentTimeMillis());
        }
    }
    public static BigDecimal threshold(Context c,int index){
        String key=AlertPolicy.thresholdKey(index);
        try{return AlertPolicy.resolveThreshold(prefs(c).getString(key,null),prefs(c).getString("threshold",null));}
        catch(RuntimeException e){return AlertPolicy.THRESHOLD;}
    }
    public static String thresholdText(Context c,int index){return threshold(c,index).toPlainString();}
    public static synchronized void setThreshold(Context c,int index,String input){
        String setting=AlertPolicy.thresholdKey(index),lastSent="lastSent"+index;
        BigDecimal amount=AlertPolicy.parseThreshold(input),previous=threshold(c,index);
        if(amount.compareTo(previous)==0)return;
        SharedPreferences p=prefs(c);long last=p.getLong(lastSent,0);
        if(!p.edit().putString(setting,amount.toPlainString()).remove(lastSent).commit()) {
            p.edit().putString(setting,previous.toPlainString()).putLong(lastSent,last).commit();
            throw new IllegalStateException("阈值未能保存，请检查手机存储空间");
        }
        inFlight[index]=null;
        manager(c).cancel(500+index);
        status(c,index,"阈值已更新，等待下一次成功查询",System.currentTimeMillis());
    }
    public static synchronized void setIntervalMinutes(Context c,int minutes){
        QueryInterval.millis(minutes);
        int previous=intervalMinutes(c);
        if(previous==minutes){ensureScheduled(c);return;}
        if(!prefs(c).edit().putInt("queryIntervalMinutes",minutes).commit()){
            prefs(c).edit().putInt("queryIntervalMinutes",previous).commit();
            throw new IllegalStateException("间隔未能保存，请检查手机存储空间");
        }
        try{ensureScheduled(c);}catch(RuntimeException e){
            prefs(c).edit().putInt("queryIntervalMinutes",previous).commit();
            try{ensureScheduled(c);}catch(RuntimeException ignored){}
            throw e;
        }
    }
    public static synchronized void ensureScheduled(Context c){
        if(!enabled(c))return;
        JobScheduler jobs=c.getSystemService(JobScheduler.class);
        long interval=QueryInterval.millis(intervalMinutes(c));
        JobInfo existing=jobs.getPendingJob(JOB);
        if(existing!=null&&existing.isPeriodic()&&existing.getIntervalMillis()==interval)return;
        JobInfo job=new JobInfo.Builder(JOB,new ComponentName(c,MeterJobService.class))
            .setRequiredNetworkType(JobInfo.NETWORK_TYPE_ANY).setPersisted(true)
            .setPeriodic(interval,Math.max(5L*60*1000,interval/20)).build();
        if(jobs.schedule(job)!=JobScheduler.RESULT_SUCCESS)throw new IllegalStateException("系统未能安排后台检查，请重新开启提醒");
    }
    private static Notification.Builder notification(Context c,String title,String content){
        Intent open=new Intent(c,MainActivity.class).addFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP|Intent.FLAG_ACTIVITY_SINGLE_TOP);
        PendingIntent pending=PendingIntent.getActivity(c,0,open,PendingIntent.FLAG_UPDATE_CURRENT|PendingIntent.FLAG_IMMUTABLE);
        return new Notification.Builder(c,CHANNEL).setSmallIcon(R.drawable.ic_notification)
            .setContentTitle(title).setContentText(content).setStyle(new Notification.BigTextStyle().bigText(content))
            .setContentIntent(pending).setAutoCancel(true).setCategory(Notification.CATEGORY_REMINDER)
            .setVisibility(Notification.VISIBILITY_PRIVATE).setColor(0xff4e39b9);
    }
    private static boolean active(Context c,int id,String attempt){
        for(StatusBarNotification item:manager(c).getActiveNotifications())
            if(item.getId()==id&&attempt.equals(item.getNotification().extras.getString(RECEIPT)))return true;
        return false;
    }
    private static synchronized boolean current(Context c,int index,String attempt){return index<0||enabled(c)&&attempt.equals(inFlight[index]);}
    private static NotificationReceipt.Result send(Context c,int index,int id,String attempt,String title,String text,BooleanSupplier alive){
        return NotificationReceipt.deliver(new NotificationReceipt.Probe(){
            public void prepare(){channels(c);}
            public boolean current(){return alive.getAsBoolean()&&Alerts.current(c,index,attempt);}
            public boolean allowed(){return Alerts.allowed(c);}
            public void post(){synchronized(Alerts.class){if(!current())return;Bundle extras=new Bundle();extras.putString(RECEIPT,attempt);manager(c).notify(id,notification(c,title,text).addExtras(extras).build());}}
            public boolean active(){return Alerts.active(c,id,attempt);}
            public void pause(long millis)throws InterruptedException{Thread.sleep(millis);}
        });
    }
    /** Worker-thread only: confirmation may take up to one second. */
    public static NotificationReceipt.Result test(Context c){
        return send(c,-1,TEST,UUID.randomUUID().toString(),"西海岸宿舍电量查询 · 测试通知",
            "这是测试通知，不代表实际电量。提醒阈值：照明与插座 ≤"+thresholdText(c,0)+"度，空调 ≤"+thresholdText(c,1)+"度。",()->!Thread.currentThread().isInterrupted());
    }
    private static void status(Context c,int index,String text,long now){prefs(c).edit().putString("noticeStatus"+index,text).putLong("noticeTime"+index,now).apply();}
    public static synchronized void queryFailed(Context c,int index){status(c,index,"查询失败，本次未判断低电量提醒",System.currentTimeMillis());}
    private static void migrateDelivery(Context c){
        SharedPreferences p=prefs(c);if(p.getInt("deliverySchema",0)==1)return;
        // Earlier versions counted notify() returning as delivery. Discard only
        // these unconfirmed timestamps once; keep thresholds and intervals.
        if(!p.edit().remove("lastSent0").remove("lastSent1").putInt("deliverySchema",1).commit())
            throw new IllegalStateException("提醒状态无法保存");
    }
    /** Called by query workers only, after a fresh validated response. */
    public static void fresh(Context c,int index,MeterReading reading,long now){
        fresh(c,index,reading,now,()->!Thread.currentThread().isInterrupted());
    }
    public static void fresh(Context c,int index,MeterReading reading,long now,BooleanSupplier alive){
        String attempt=null;
        try {
            final String key="lastSent"+index;final BigDecimal selected;
            synchronized(Alerts.class){
                if(!alive.getAsBoolean())return;
                if(!DormSettings.load(c).has(index)){status(c,index,"未选择此电表",now);return;}
                if(!enabled(c)){status(c,index,"后台提醒未开启",now);return;}
                migrateDelivery(c);selected=threshold(c,index);
                if(!AlertPolicy.low(reading.total,selected)){
                    inFlight[index]=null;prefs(c).edit().remove(key).apply();manager(c).cancel(500+index);
                    status(c,index,"电量高于本电表阈值，无需提醒",now);return;
                }
                long last=prefs(c).getLong(key,0);
                if(!AlertPolicy.due(reading.total,last,now,selected,repeatMinutes(c))){
                    long wait=RepeatInterval.millis(repeatMinutes(c))-(now-last);
                    status(c,index,"低电量，重复提醒还需约"+((wait+59999)/60000)+"分钟",now);return;
                }
                if(inFlight[index]!=null)return;
                attempt=UUID.randomUUID().toString();inFlight[index]=attempt;status(c,index,"低电量，正在确认通知投递",now);
            }
            String text=DormSettings.load(c).label()+" · "+CampusApi.NAMES[index]+"剩余 "+MeterReading.display(reading.total)+" 度（阈值"+selected.toPlainString()+"度），请及时留意。";
            NotificationReceipt.Result result=send(c,index,500+index,attempt,CampusApi.NAMES[index]+"电量不足",text,alive);
            synchronized(Alerts.class){
                if(!attempt.equals(inFlight[index])){
                    // Do not remove a newer notification when cancelling this attempt.
                    if(inFlight[index]==null||active(c,500+index,attempt))manager(c).cancel(500+index);
                    return;
                }
                inFlight[index]=null;
                if(!alive.getAsBoolean()){manager(c).cancel(500+index);return;}
                if(result.outcome==NotificationReceipt.Outcome.CANCELLED)manager(c).cancel(500+index);
                if(result.confirmed()){
                    boolean saved=prefs(c).edit().putLong(key,System.currentTimeMillis()).commit();
                    status(c,index,result.message+(saved?"":"；提醒记录保存失败，重启可能重复"),System.currentTimeMillis());
                }else status(c,index,result.message,System.currentTimeMillis());
            }
        }catch(RuntimeException e){
            synchronized(Alerts.class){
                if(!alive.getAsBoolean()||attempt!=null&&!attempt.equals(inFlight[index]))return;
                inFlight[index]=null;status(c,index,"提醒处理失败（"+e.getClass().getSimpleName()+"），后续查询重试",System.currentTimeMillis());
            }
        }
    }
}
