import cn.local.ouc.electricity504.AlertPolicy;
import java.math.BigDecimal;
public final class ThresholdTest {
    static int passed;
    static void check(boolean value,String name){if(!value)throw new AssertionError(name);passed++;System.out.println("PASS: "+name);}
    static void reject(String text){try{AlertPolicy.parseThreshold(text);}catch(IllegalArgumentException e){check(true,"invalid input rejected: "+text);return;}throw new AssertionError(text);}
    public static void main(String[] args){
        BigDecimal ten=AlertPolicy.parseThreshold("10"),fraction=AlertPolicy.parseThreshold(" 3.125 "),zero=AlertPolicy.parseThreshold("0");long now=1700000000000L;
        check(AlertPolicy.due(new BigDecimal("10"),0,now,ten),"custom threshold equality alerts");
        check(!AlertPolicy.due(new BigDecimal("10.001"),0,now,ten),"above custom threshold quiet");
        check(AlertPolicy.due(new BigDecimal("3.125"),0,now,fraction),"decimal equality exact");
        check(!AlertPolicy.due(new BigDecimal("4"),0,now,fraction),"lower threshold ignores previously low reading");
        check(AlertPolicy.due(BigDecimal.ZERO,0,now,zero),"zero threshold equality alerts");
        check(!AlertPolicy.low(new BigDecimal("0.001"),zero),"positive reading above zero threshold");
        check(AlertPolicy.low(new BigDecimal("-0.001"),zero),"negative balance remains low");
        check(!AlertPolicy.due(fraction,now,now+60000,fraction),"custom threshold cooldown");
        check(AlertPolicy.due(fraction,now,now+AlertPolicy.REPEAT_MS,fraction),"six-hour reminder boundary");
        check(AlertPolicy.parseThreshold("10000").toPlainString().equals("10000"),"maximum displayed without exponent");
        check(AlertPolicy.parseThreshold("5.000").compareTo(AlertPolicy.THRESHOLD)==0,"equivalent decimal threshold compares equal");
        for(String text:new String[]{"","-1","10000.001","1.0001","NaN","Infinity","1e3","abc","999999999999999999999"})reject(text);
        System.out.println("Total: "+passed+" passed");
    }
}
