package cn.local.ouc.electricity504;

import android.app.job.*;
import android.os.Handler;
import android.os.Looper;
import java.util.concurrent.*;

public final class MeterJobService extends JobService {
    private final Handler main=new Handler(Looper.getMainLooper());
    private final ExecutorService executor=Executors.newSingleThreadExecutor();
    private Run active;
    private static final class Run {
        final CampusApi api;
        Run(CampusApi api){this.api=api;}
        volatile boolean cancelled;
        void cancel(){cancelled=true;api.close();}
    }
    @Override public boolean onStartJob(JobParameters params){
        if(!Alerts.enabled(this))return false;
        final Dormitory dorm=DormSettings.load(this);
        if(!dorm.configured())return false;
        android.net.Network network=android.os.Build.VERSION.SDK_INT>=28?params.getNetwork():null;
        CampusApi api=network==null?new CampusApi():new CampusApi(url -> (java.net.HttpURLConnection)network.openConnection(url,java.net.Proxy.NO_PROXY));
        final Run task=new Run(api);active=task;
        executor.execute(() -> {
            int success=0;
            try {
                for(int i=0;i<2 && !task.cancelled && Alerts.enabled(this) && DormSettings.current(this,dorm);i++) {
                    if(!dorm.has(i))continue;
                    try {
                        String raw=task.api.request(dorm,i);MeterReading reading=MeterReading.parse(raw);long now=System.currentTimeMillis();
                        if(task.cancelled||!Alerts.enabled(this))break;
                        if(!DormSettings.cache(this,dorm,i,raw,now))break;
                        Alerts.fresh(this,i,reading,now,()->!task.cancelled&&DormSettings.current(this,dorm));success++;
                    } catch(Exception ignored) {synchronized(Alerts.class){if(!task.cancelled&&DormSettings.current(this,dorm))Alerts.queryFailed(this,i);}}
                }
                synchronized(Alerts.class){if(!task.cancelled && Alerts.enabled(this)&&DormSettings.current(this,dorm))Alerts.prefs(this).edit().putLong("lastCheck",System.currentTimeMillis()).putInt("lastSuccessCount",success).apply();}
            } finally {
                task.api.close();
                main.post(() -> {if(active==task){active=null;if(!task.cancelled)jobFinished(params,false);}});
            }
        });
        return true;
    }
    @Override public boolean onStopJob(JobParameters params){if(active!=null){active.cancel();active=null;}return Alerts.enabled(this);}
    @Override public void onDestroy(){if(active!=null)active.cancel();executor.shutdownNow();super.onDestroy();}
}
