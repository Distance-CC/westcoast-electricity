import cn.local.ouc.electricity504.AlertPolicy;
import cn.local.ouc.electricity504.RepeatInterval;
import java.math.BigDecimal;
public final class RepeatIntervalTest {
    static int passed;
    static void check(boolean ok,String name){if(!ok)throw new AssertionError(name);passed++;System.out.println("PASS: "+name);}
    static boolean due(long last,long now,int minutes){return AlertPolicy.due(new BigDecimal("3"),last,now,new BigDecimal("5"),minutes);}
    public static void main(String[] args){
        long now=1700000000000L;
        check(RepeatInterval.parse(" 37 ")==37,"custom minute input");
        check(RepeatInterval.millis(1)==60000L,"minimum one minute");
        check(RepeatInterval.millis(10080)==604800000L,"maximum one week without overflow");
        check(RepeatInterval.normalize(0)==360&&RepeatInterval.normalize(37)==37,"migration default and persisted custom value");
        check(due(0,now,37),"first low reading immediate");
        check(!due(now,now+37*60000-1,37),"before custom boundary quiet");
        check(due(now,now+37*60000,37),"exact custom boundary alerts");
        check(!due(now,now+40*60000,120),"longer setting waits from last alert");
        check(due(now,now+40*60000,15),"shorter setting uses previous last alert");
        check(due(now,now-1,37),"clock rollback does not suppress forever");
        check(!AlertPolicy.due(new BigDecimal("6"),now,now+999999999L,new BigDecimal("5"),1),"above threshold never repeats");
        for(String text:new String[]{"","0","-1","1.5","10081","abc","999999999999999"}) {
            boolean rejected=false;try{RepeatInterval.parse(text);}catch(IllegalArgumentException e){rejected=true;}
            check(rejected,"invalid input rejected: "+text);
        }
        System.out.println("Total: "+passed+" passed");
    }
}
