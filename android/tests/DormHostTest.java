import cn.local.ouc.electricity504.*;
import android.content.Context;
import java.nio.file.*;
import java.nio.charset.StandardCharsets;
import java.util.*;
import java.io.*;
import java.net.*;

public final class DormHostTest {
    static int passed;
    static void check(boolean ok,String name){if(!ok)throw new AssertionError(name);passed++;System.out.println("PASS: "+name);}
    static String read(Path p)throws Exception{return new String(Files.readAllBytes(p),StandardCharsets.UTF_8).replace("\uFEFF","");}
    static DormDirectory.Room room(List<DormDirectory.Room> rooms,String name){return rooms.stream().filter(x->x.name.equals(name)).findFirst().get();}
    static Dormitory sample(){return new Dormitory("sample-building","示例宿舍楼","301",new String[]{"sample#001","sample#002"},"sample-revision");}
    static Dormitory next(){return new Dormitory("test-building","测试楼","607",new String[]{"test#001",""},UUID.randomUUID().toString());}
    static String lowRaw(){return "{\"ajaxResult\":\"newIntelligenceEquipment\",\"equipmentList\":{\"roomSurplusBuyElecNum\":2,\"roomSurplusGiveElecNum\":0}}";}
    static final class Connection extends HttpURLConnection {
        final ByteArrayOutputStream payload=new ByteArrayOutputStream();boolean disconnected;
        Connection(URL u){super(u);}public void connect(){}public boolean usingProxy(){return false;}public void disconnect(){disconnected=true;}
        public OutputStream getOutputStream(){return payload;}public int getResponseCode(){return 200;}public InputStream getInputStream(){return new ByteArrayInputStream(lowRaw().getBytes(StandardCharsets.UTF_8));}
    }
    public static void main(String[] args)throws Exception{
        Path fixtures=Paths.get(args[0]);
        check(DormDirectory.leaves(read(fixtures.resolve("buildings.json"))).size()==2,"sample building directory parsed");
        try(DirectoryStream<Path> files=Files.newDirectoryStream(fixtures,"rooms-*.json")){for(Path f:files)check(!DormDirectory.rooms(read(f)).isEmpty(),"sample room tree "+f.getFileName());}
        List<DormDirectory.Room> rooms=DormDirectory.rooms(read(fixtures.resolve("rooms-a.json")));
        check(room(rooms,"301").entries.size()==2&&room(rooms,"301").entries.get(0).id.equals("sample-301-light"),"301 paired by sample room IDs");
        check(room(rooms,"122").entries.size()==4,"three aircon terminals retained for explicit choice");
        check(room(rooms,"121").entries.size()==3,"accessible bedroom retained and paired");
        check(room(DormDirectory.rooms(read(fixtures.resolve("rooms-b.json"))),"103").entries.size()>=2,"plain aircon suffix paired");
        check(DormDirectory.rooms(read(fixtures.resolve("empty-rooms.json"))).isEmpty(),"empty fallback does not invent rooms");
        check(DormDirectory.rooms("{\"roomTreeList\":[[\"a\",\"501\"],[\"b\",\"501(空调)\"]]}").get(0).entries.size()==2,"autocomplete fallback parsing");
        check(DormDirectory.meterId("10.1.2.3#002#12#").equals("10.1.2.3#002")&&DormDirectory.meterId("10.1.2.3#002#5#").equals("10.1.2.3A002"),"meter wire format conversion");
        boolean rejected=false;try{DormDirectory.meterId("bad");}catch(IllegalArgumentException e){rejected=true;}check(rejected,"invalid meter rejected");
        rejected=false;try{new Dormitory("b","b","1",new String[]{"x","x"},"r");}catch(IllegalArgumentException e){rejected=true;}check(rejected,"duplicate meter cannot fill both slots");
        Dormitory selected=next();check(selected.same(Dormitory.parse(selected.json())),"selection serialization round trip");
        final Connection[] capture={null};try(CampusApi api=new CampusApi(url->capture[0]=new Connection(url))){
            api.request(selected,0);check(capture[0].payload.toString("UTF-8").equals("equipmentInfoId=test%23001"),"production HTTP request uses selected meter");
            check(capture[0].disconnected,"query connection released");
            rejected=false;try{api.request(selected,1);}catch(IOException e){rejected=true;}check(rejected,"unselected meter cannot issue request");
        }
        Context c=new Context();Dormitory old=DormSettings.load(c);long now=System.currentTimeMillis();
        c.getSharedPreferences("readings",0).edit().putString("raw0",lowRaw()).putLong("time0",now).apply();
        check(!old.configured()&&DormSettings.cached(c,old,0)==null,"new install never displays legacy room cache");
        Alerts.changeDorm(c,sample());old=DormSettings.load(c);
        DormSettings.cache(c,old,0,lowRaw(),now);
        Alerts.prefs(c).edit().putString("threshold0","7").putString("threshold1","9").putInt("queryIntervalMinutes",23).putInt("repeatReminderMinutes",41).putLong("lastSent0",now).putBoolean("enabled",true).apply();
        Alerts.changeDorm(c,selected);
        check(DormSettings.load(c).same(selected)&&DormSettings.load(c).revision.equals(selected.revision),"saved room and revision loaded");
        check(DormSettings.cached(c,selected,0)==null&&Alerts.prefs(c).getLong("lastSent0",0)==0,"old room cache and cooldown cannot leak");
        check(Alerts.thresholdText(c,0).equals("7")&&Alerts.thresholdText(c,1).equals("9")&&Alerts.intervalMinutes(c)==23&&Alerts.repeatMinutes(c)==41&&Alerts.enabled(c),"custom settings and monitoring preserved");
        check(!DormSettings.cache(c,old,0,lowRaw(),now),"late old-room HTTP result discarded");
        int posts=c.nm.posts;final Context current=c;final Dormitory oldSnapshot=old;Alerts.fresh(c,0,MeterReading.parse(lowRaw()),now,()->DormSettings.current(current,oldSnapshot));
        check(c.nm.posts==posts,"old running job cannot notify after room change");
        DormSettings.cache(c,selected,0,lowRaw(),now);check(DormSettings.cached(c,selected,0)!=null,"new-room cache has matching ownership");
        Alerts.fresh(c,0,MeterReading.parse(lowRaw()),now,()->DormSettings.current(current,selected));
        check(Alerts.prefs(c).getLong("lastSent0",0)>0&&c.nm.getActiveNotifications()[0].getNotification().content.contains("607"),"new-room low alert contains actual room and confirms delivery");
        posts=c.nm.posts;Alerts.fresh(c,1,MeterReading.parse(lowRaw()),now);check(c.nm.posts==posts,"unselected meter cannot alert");
        long sent=Alerts.prefs(c).getLong("lastSent0",0);Alerts.changeDorm(c,new Dormitory(selected.buildingId,selected.building,selected.room,selected.ids,"new-revision"));
        check(Alerts.prefs(c).getLong("lastSent0",0)==sent&&DormSettings.current(c,selected),"saving same room preserves cooldown and ownership");
        final Context race=new Context();Alerts.prefs(race).edit().putBoolean("enabled",true).apply();Alerts.changeDorm(race,sample());final Dormitory before=DormSettings.load(race);
        race.nm.onPost=()->Alerts.changeDorm(race,next());Alerts.fresh(race,0,MeterReading.parse(lowRaw()),now,()->DormSettings.current(race,before));
        check(race.nm.getActiveNotifications().length==0&&Alerts.prefs(race).getLong("lastSent0",0)==0,"switch during notification removes stale notice and leaves new cooldown clear");
        c=new Context();old=DormSettings.load(c);Alerts.prefs(c).edit().putLong("lastSent0",now).putString("noticeStatus0","previous").apply();Alerts.prefs(c).failCommit=true;
        rejected=false;try{Alerts.changeDorm(c,next());}catch(IllegalStateException e){rejected=true;}
        check(rejected&&DormSettings.load(c).same(old)&&Alerts.prefs(c).getLong("lastSent0",0)==now&&Alerts.prefs(c).getString("noticeStatus0","").equals("previous"),"failed save rolls back room and reminder state");
        System.out.println("Total: "+passed+" passed");
    }
}
