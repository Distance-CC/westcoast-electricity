import cn.local.ouc.electricity504.AlertPolicy;
import cn.local.ouc.electricity504.CampusApi;
import cn.local.ouc.electricity504.Dormitory;
import java.math.BigDecimal;
import java.net.*;
import java.io.*;
import java.nio.charset.StandardCharsets;

public final class NotificationTest {
    static int passed;
    static void check(boolean value,String name){if(!value)throw new AssertionError(name);passed++;System.out.println("PASS: "+name);}
    static boolean due(String value,long last,long now){return AlertPolicy.due(new BigDecimal(value),last,now);}
    static final class FakeConnection extends HttpURLConnection {
        final ByteArrayOutputStream request=new ByteArrayOutputStream();
        final byte[] body;final int status;boolean disconnected;
        FakeConnection(URL u,int status,byte[] body){super(u);this.status=status;this.body=body;}
        public void disconnect(){disconnected=true;}
        public boolean usingProxy(){return false;}
        public void connect(){}
        public OutputStream getOutputStream(){return request;}
        public int getResponseCode(){return status;}
        public InputStream getInputStream(){return new ByteArrayInputStream(body);}
    }
    public static void main(String[] args)throws Exception{
        long now=1700000000000L;
        Dormitory sample=new Dormitory("sample-building","示例楼","301",new String[]{"sample#001","sample#002"},"sample-revision");
        check(due("5",0,now),"exactly five triggers notification");
        check(!due("5.001",0,now),"above five does not trigger");
        check(due("4.999",0,now),"below five triggers");
        check(due("0",0,now),"zero triggers");
        check(due("-1",0,now),"negative balance triggers");
        check(!due("4",now,now+300000),"duplicate within five minutes suppressed");
        check(!due("4",now,now+AlertPolicy.REPEAT_MS-1),"six-hour boundary respected");
        check(due("4",now,now+AlertPolicy.REPEAT_MS),"six-hour reminder enabled");
        check(due("4",0,now+AlertPolicy.REPEAT_MS),"cleared state after recovery rearms");
        check(due("4",now+10000,now),"clock rollback does not suppress forever");
        check(!due("6",now,now+AlertPolicy.REPEAT_MS),"recovered value never alerts");
        check(due("4",0,now)&&!due("4",now,now),"separate meter cooldowns");
        final FakeConnection[] capture=new FakeConnection[1];
        try(CampusApi api=new CampusApi(url -> capture[0]=new FakeConnection(url,200,"{\"ok\":true}".getBytes(StandardCharsets.UTF_8)))){
            check(api.request(sample,1).equals("{\"ok\":true}"),"HTTP body returned intact");
            FakeConnection c=capture[0];
            check(c.getURL().getHost().equals("10.128.13.25"),"fixed campus endpoint");
            check(c.getRequestMethod().equals("POST"),"read-only query protocol POST");
            check(c.request.toString("UTF-8").equals("equipmentInfoId=sample%23002"),"correct URL-encoded aircon meter ID");
            check(!c.getInstanceFollowRedirects(),"login redirects are not followed");
            check(c.disconnected,"connection released after success");
        }
        try(CampusApi api=new CampusApi(url -> new FakeConnection(url,403,new byte[0]))){
            boolean rejected=false;try{api.request(sample,0);}catch(IOException e){rejected=true;}check(rejected,"HTTP failure rejected");
        }
        try(CampusApi api=new CampusApi(url -> new FakeConnection(url,200,new byte[262145]))){
            boolean rejected=false;try{api.request(sample,0);}catch(IOException e){rejected=true;}check(rejected,"oversized response rejected");
        }
        CampusApi cancelled=new CampusApi(url -> {throw new AssertionError("network must not start");});cancelled.close();
        boolean stopped=false;try{cancelled.request(sample,0);}catch(IOException e){stopped=true;}check(stopped,"cancelled job cannot start network");
        System.out.println("Total: "+passed+" passed");
    }
}
