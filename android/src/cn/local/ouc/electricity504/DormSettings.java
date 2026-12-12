package cn.local.ouc.electricity504;

import android.content.*;

/** Uses the Alerts lock so selection, cache ownership and notification decisions agree. */
public final class DormSettings {
    public static Dormitory load(Context c){synchronized(Alerts.class){String raw=Alerts.prefs(c).getString("dormitory",null);return raw==null?Dormitory.defaults():Dormitory.parse(raw);}}
    public static boolean current(Context c,Dormitory dorm){synchronized(Alerts.class){return dorm.revision.equals(load(c).revision);}}
    public static boolean cache(Context c,Dormitory dorm,int index,String raw,long now){synchronized(Alerts.class){
        if(!dorm.has(index)||!current(c,dorm))return false;
        c.getSharedPreferences("readings",Context.MODE_PRIVATE).edit().putString("raw"+index,raw).putLong("time"+index,now).putString("roomRevision"+index,dorm.revision).apply();return true;
    }}
    public static String cached(Context c,Dormitory dorm,int index){synchronized(Alerts.class){
        SharedPreferences p=c.getSharedPreferences("readings",Context.MODE_PRIVATE);
        return current(c,dorm)&&dorm.has(index)&&dorm.revision.equals(p.getString("roomRevision"+index,""))?p.getString("raw"+index,null):null;
    }}
}
