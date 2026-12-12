import cn.local.ouc.electricity504.AlertPolicy;
import java.math.BigDecimal;
import java.util.HashMap;
import java.util.Map;
public final class SeparateThresholdTest {
    static int passed;
    static void check(boolean ok,String name){if(!ok)throw new AssertionError(name);passed++;System.out.println("PASS: "+name);}
    static BigDecimal resolve(Map<String,String> settings,int index){return AlertPolicy.resolveThreshold(settings.get(AlertPolicy.thresholdKey(index)),settings.get("threshold"));}
    public static void main(String[] args){
        Map<String,String> settings=new HashMap<>();
        check(resolve(settings,0).intValueExact()==5&&resolve(settings,1).intValueExact()==5,"fresh install defaults both meters to five");
        settings.put("threshold","3.125");
        check(resolve(settings,0).toPlainString().equals("3.125")&&resolve(settings,1).toPlainString().equals("3.125"),"legacy custom value inherited by both meters");
        check(!AlertPolicy.thresholdKey(0).equals(AlertPolicy.thresholdKey(1)),"separate storage keys for lighting and aircon");
        settings.put(AlertPolicy.thresholdKey(0),"0");
        check(resolve(settings,0).signum()==0&&resolve(settings,1).toPlainString().equals("3.125"),"saving lighting zero leaves aircon legacy value");
        settings.put(AlertPolicy.thresholdKey(1),"10");
        check(resolve(settings,0).signum()==0&&resolve(settings,1).intValueExact()==10,"saving aircon preserves lighting zero");
        BigDecimal reading=new BigDecimal("4");long now=1700000000000L;
        check(!AlertPolicy.due(reading,0,now,resolve(settings,0),37),"lighting reading above own threshold stays quiet");
        check(AlertPolicy.due(reading,0,now,resolve(settings,1),37),"same aircon reading under own threshold alerts");
        check(!AlertPolicy.due(new BigDecimal("10.001"),0,now,resolve(settings,1),37),"aircon threshold upper boundary");
        check(AlertPolicy.due(new BigDecimal("10"),0,now,resolve(settings,1),37),"aircon equality alerts");
        settings.put(AlertPolicy.thresholdKey(0),"invalid");
        check(resolve(settings,0).intValueExact()==5&&resolve(settings,1).intValueExact()==10,"invalid lighting setting does not affect aircon");
        settings.put("threshold","0");settings.remove(AlertPolicy.thresholdKey(0));
        check(resolve(settings,0).signum()==0,"legacy zero preserved");
        for(int index:new int[]{-1,2}){boolean rejected=false;try{AlertPolicy.thresholdKey(index);}catch(IllegalArgumentException e){rejected=true;}check(rejected,"invalid meter rejected: "+index);}
        System.out.println("Total: "+passed+" passed");
    }
}
