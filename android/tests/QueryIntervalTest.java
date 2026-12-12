import cn.local.ouc.electricity504.QueryInterval;

public final class QueryIntervalTest {
    static int passed;
    static void check(boolean value,String name){if(!value)throw new AssertionError(name);passed++;System.out.println("PASS: "+name);}
    static void reject(String text){try{QueryInterval.parse(text);}catch(IllegalArgumentException e){check(true,"reject invalid input: "+text);return;}throw new AssertionError(text);}
    public static void main(String[] args){
        check(QueryInterval.parse(" 37 ")==37,"custom integer with whitespace");
        check(QueryInterval.millis(QueryInterval.parse("15"))==900000L,"minimum period");
        check(QueryInterval.millis(QueryInterval.parse("10080"))==604800000L,"one-week period");
        check(QueryInterval.normalize(37)==37,"persisted custom interval retained");
        check(QueryInterval.normalize(0)==15,"legacy or invalid setting defaults safely");
        for(String input:new String[]{"","0","14","10081","-15","1.5","abc","99999999999999999999"})reject(input);
        System.out.println("Total: "+passed+" passed");
    }
}
