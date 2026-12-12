"""Exercise production Alerts against controllable notification/prefs test doubles.
This is a host integration test, not an Android emulator or physical-device test.
"""
from pathlib import Path
import subprocess
import os

ROOT = Path(__file__).resolve().parent.parent
os.chdir(ROOT)
OUT = ROOT / 'build' / 'delivery-host'
SRC = OUT / 'src'
CLASSES = OUT / 'classes'
JDK = Path(os.environ.get('OUC_JDK') or os.environ['JAVA_HOME']) / 'bin'
STUBS = {
'android/Manifest.java': '''package android; public class Manifest {public static class permission {public static final String POST_NOTIFICATIONS="post";}}''',
'android/os/Build.java': '''package android.os; public class Build {public static class VERSION {public static int SDK_INT=35;}}''',
'android/os/Bundle.java': '''package android.os; public class Bundle extends java.util.HashMap<String,String> {public void putString(String k,String v){put(k,v);} public String getString(String k){return get(k);}}''',
'android/content/pm/PackageManager.java': '''package android.content.pm; public class PackageManager {public static final int PERMISSION_GRANTED=0;}''',
'android/content/SharedPreferences.java': '''package android.content;
public class SharedPreferences {
 final java.util.Map<String,Object> data=new java.util.HashMap<>(); public boolean failCommit;
 public boolean getBoolean(String k,boolean d){return data.containsKey(k)?(Boolean)data.get(k):d;}
 public long getLong(String k,long d){return data.containsKey(k)?(Long)data.get(k):d;}
 public int getInt(String k,int d){return data.containsKey(k)?(Integer)data.get(k):d;}
 public String getString(String k,String d){return data.containsKey(k)?(String)data.get(k):d;}
 public Editor edit(){return new Editor();}
 public class Editor {
  final java.util.Map<String,Object> pending=new java.util.HashMap<>();
  public Editor putBoolean(String k,boolean v){pending.put(k,v);return this;}
  public Editor putInt(String k,int v){pending.put(k,v);return this;}
  public Editor putLong(String k,long v){pending.put(k,v);return this;}
  public Editor putString(String k,String v){pending.put(k,v);return this;}
  public Editor remove(String k){pending.put(k,null);return this;}
  public void apply(){for(String k:pending.keySet()){Object v=pending.get(k);if(v==null)data.remove(k);else data.put(k,v);}}
  public boolean commit(){apply();return !failCommit;}
 }
}''',
'android/content/Context.java': '''package android.content;
public class Context {
 public static final int MODE_PRIVATE=0;public int permission;
 public final android.app.NotificationManager nm=new android.app.NotificationManager();
 public final android.app.job.JobScheduler jobs=new android.app.job.JobScheduler();
 private final java.util.Map<String,SharedPreferences> prefs=new java.util.HashMap<>();
 public SharedPreferences getSharedPreferences(String name,int mode){return prefs.computeIfAbsent(name,k->new SharedPreferences());}
 public <T>T getSystemService(Class<T> type){return type.cast(type==android.app.NotificationManager.class?nm:jobs);}
 public int checkSelfPermission(String name){return permission;}
}''',
'android/content/Intent.java': '''package android.content; public class Intent {public static final int FLAG_ACTIVITY_CLEAR_TOP=1,FLAG_ACTIVITY_SINGLE_TOP=2;public Intent(Context c,Class<?> type){} public Intent addFlags(int n){return this;}}''',
'android/content/ComponentName.java': '''package android.content; public class ComponentName {public ComponentName(Context c,Class<?> type){}}''',
'android/app/PendingIntent.java': '''package android.app; public class PendingIntent {public static final int FLAG_UPDATE_CURRENT=1,FLAG_IMMUTABLE=2;public static PendingIntent getActivity(android.content.Context c,int n,android.content.Intent i,int f){return new PendingIntent();}}''',
'android/app/NotificationChannel.java': '''package android.app; public class NotificationChannel {public final String id;public int importance;public NotificationChannel(String id,String name,int importance){this.id=id;this.importance=importance;}public int getImportance(){return importance;}public void setDescription(String s){}public void enableVibration(boolean b){}public void setShowBadge(boolean b){}}''',
'android/app/Notification.java': '''package android.app;
public class Notification {
 public static final String CATEGORY_REMINDER="reminder";public static final int VISIBILITY_PRIVATE=0;
 public android.os.Bundle extras=new android.os.Bundle();public String channel,content;
 public static class BigTextStyle {public BigTextStyle bigText(String s){return this;}}
 public static class Builder {
  final Notification n=new Notification();public Builder(android.content.Context c,String channel){n.channel=channel;}
  public Builder setSmallIcon(int x){return this;}public Builder setContentTitle(String s){return this;}public Builder setContentText(String s){n.content=s;return this;}
  public Builder setStyle(BigTextStyle s){return this;}public Builder setContentIntent(PendingIntent p){return this;}
  public Builder setAutoCancel(boolean b){return this;}public Builder setCategory(String s){return this;}public Builder setVisibility(int x){return this;}public Builder setColor(int x){return this;}
  public Builder addExtras(android.os.Bundle b){n.extras.putAll(b);return this;}public Notification build(){return n;}
 }
}''',
'android/service/notification/StatusBarNotification.java': '''package android.service.notification;public class StatusBarNotification {final int id;final android.app.Notification n;public StatusBarNotification(int id,android.app.Notification n){this.id=id;this.n=n;}public int getId(){return id;}public android.app.Notification getNotification(){return n;}}''',
'android/app/NotificationManager.java': '''package android.app;
public class NotificationManager {
 public static final int IMPORTANCE_HIGH=4,IMPORTANCE_NONE=0;
 public boolean enabled=true,paused;public int posts,creates,delayChecks,checks;public String mode="OK";public Runnable onPost;
 final java.util.Map<String,NotificationChannel> channels=new java.util.HashMap<>();
 final java.util.Map<Integer,Notification> visible=new java.util.HashMap<>();
 Notification pending;int pendingId;
 public void createNotificationChannel(NotificationChannel ch){creates++;if(!channels.containsKey(ch.id))channels.put(ch.id,ch);}
 public NotificationChannel getNotificationChannel(String id){return channels.get(id);}
 public boolean areNotificationsEnabled(){return enabled;}public boolean areNotificationsPaused(){return paused;}
 public void notify(int id,Notification n){posts++;if(mode.equals("THROW"))throw new SecurityException();
  if(mode.equals("REVOKE")){enabled=false;return;}
  if(enabled&&channels.containsKey(n.channel)&&channels.get(n.channel).importance!=0&&!mode.equals("DROP")){
   if(delayChecks>0){pending=n;pendingId=id;checks=0;}else visible.put(id,n);
  }
  if(onPost!=null)onPost.run();
 }
 public android.service.notification.StatusBarNotification[] getActiveNotifications(){
  if(pending!=null&&++checks>=delayChecks){visible.put(pendingId,pending);pending=null;}
  java.util.List<android.service.notification.StatusBarNotification> items=new java.util.ArrayList<>();
  for(Integer id:visible.keySet())items.add(new android.service.notification.StatusBarNotification(id,visible.get(id)));
  return items.toArray(new android.service.notification.StatusBarNotification[0]);
 }
 public void cancel(int id){visible.remove(id);if(pendingId==id)pending=null;}
}''',
'android/app/job/JobInfo.java': '''package android.app.job;public class JobInfo {public static final int NETWORK_TYPE_ANY=1;long period;public boolean isPeriodic(){return true;}public long getIntervalMillis(){return period;}public static class Builder {final JobInfo j=new JobInfo();public Builder(int id,android.content.ComponentName c){}public Builder setRequiredNetworkType(int n){return this;}public Builder setPersisted(boolean b){return this;}public Builder setPeriodic(long p,long f){j.period=p;return this;}public JobInfo build(){return j;}}}''',
'android/app/job/JobScheduler.java': '''package android.app.job;public class JobScheduler {public static final int RESULT_SUCCESS=1;JobInfo job;public JobInfo getPendingJob(int id){return job;}public int schedule(JobInfo j){job=j;return 1;}public void cancel(int id){job=null;}}''',
'cn/local/ouc/electricity504/MainActivity.java': '''package cn.local.ouc.electricity504;public class MainActivity {}''',
'cn/local/ouc/electricity504/MeterJobService.java': '''package cn.local.ouc.electricity504;public class MeterJobService {}''',
'cn/local/ouc/electricity504/R.java': '''package cn.local.ouc.electricity504;public class R {public static class drawable {public static int ic_notification=1;}}'''
}
for relative,text in STUBS.items():
    path=SRC/relative;path.parent.mkdir(parents=True,exist_ok=True);path.write_text(text,encoding='utf-8')
CLASSES.mkdir(parents=True,exist_ok=True)
(ROOT/'dist').mkdir(exist_ok=True)
names=['Alerts','AlertPolicy','NotificationReceipt','RepeatInterval','QueryInterval','MeterReading','CampusApi','Dormitory','DormSettings','DormDirectory']
sources=list(SRC.rglob('*.java'))+[ROOT/'src/cn/local/ouc/electricity504'/f'{name}.java' for name in names]+[ROOT/'tests/AlertsDeliveryHostTest.java',ROOT/'tests/DormHostTest.java']
subprocess.run([str(JDK/'javac.exe'),'--release','8','-encoding','UTF-8','-cp',str(ROOT/'tools/json-test.jar'),'-d',str(CLASSES),*[str(x) for x in sources]],check=True)
result=subprocess.run([str(JDK/'java.exe'),'-cp',str(CLASSES)+';'+str(ROOT/'tools/json-test.jar'),'AlertsDeliveryHostTest'],capture_output=True,text=True,encoding='utf-8',errors='replace')
(ROOT/'dist/alerts-delivery-host-v1.3.1.txt').write_text(result.stdout+'\n'+result.stderr,encoding='utf-8')
print(result.stdout);print(result.stderr);result.check_returncode()

result=subprocess.run([str(JDK/'java.exe'),'-cp',str(CLASSES)+';'+str(ROOT/'tools/json-test.jar'),'DormHostTest',str(ROOT.parent/'fixtures')],capture_output=True,text=True,encoding='utf-8',errors='replace')
(ROOT/'dist/dorm-host-v1.3.1.txt').write_text(result.stdout+'\n'+result.stderr,encoding='utf-8')
print(result.stdout);print(result.stderr);result.check_returncode()
