import cn.local.ouc.electricity504.MeterReading;
import java.nio.file.Files;
import java.nio.file.Paths;
import java.nio.charset.StandardCharsets;
import org.json.JSONArray;
import org.json.JSONObject;

public final class ReadingTest {
    private static int passed;
    private static void check(boolean condition, String name) {
        if(!condition) throw new AssertionError(name);
        passed++;
        System.out.println("PASS: "+name);
    }
    private static String payload(Object bought, Object gift) {
        return new JSONObject().put("ajaxResult","newIntelligenceEquipment")
            .put("equipmentList",new JSONObject().put("roomSurplusBuyElecNum",bought)
            .put("roomSurplusGiveElecNum",gift).put("line1CurrentState_state","正常通电")).toString();
    }
    private static void reject(String json, String name) {
        try {MeterReading.parse(json);} catch(Exception expected) {check(true,name);return;}
        throw new AssertionError("Should reject: "+name);
    }
    public static void main(String[] args) throws Exception {
        JSONArray fixtures=new JSONArray(new String(Files.readAllBytes(Paths.get(args[0])),StandardCharsets.UTF_8));
        MeterReading sockets=MeterReading.parse(fixtures.getJSONObject(0).getJSONObject("response").toString());
        MeterReading ac=MeterReading.parse(fixtures.getJSONObject(1).getJSONObject("response").toString());
        check("18.25".equals(MeterReading.display(sockets.total)),"sample socket response: 18.25 kWh");
        check("6.5".equals(MeterReading.display(ac.total)),"sample aircon response: 6.5 kWh");
        check("正常通电".equals(ac.state),"sample power state");
        check("0.3".equals(MeterReading.display(MeterReading.parse(payload("0.1","0.2")).total)),"decimal addition without floating error");
        check("0".equals(MeterReading.display(MeterReading.parse(payload(0,0)).total)),"zero is a valid reading");
        check("-1.25".equals(MeterReading.display(MeterReading.parse(payload("-1.25",0)).total)),"negative balance retained");
        reject("<html>login</html>","captive/login HTML rejected");
        reject("{\"ajaxResult\":\"error\"}","server failure rejected");
        reject("{\"ajaxResult\":\"newIntelligenceEquipment\",\"equipmentList\":{}}","missing data rejected");
        reject(payload(JSONObject.NULL,0),"null reading rejected");
        reject(payload("NaN",0),"non-finite reading rejected");
        reject(payload("1e1000000",0),"extreme exponent rejected");
        reject(payload("invalid",0),"non-number rejected");
        JSONObject multi=new JSONObject(payload(1,2)).put("ajaxResult","newIntelligenceLoopsEquipment");
        reject(multi.toString(),"unverified multi-circuit data rejected instead of misreported");
        System.out.println("Total: "+passed+" passed");
    }
}
