package cn.local.ouc.electricity504;

/** Shared validation for UI input, persisted settings and background scheduling. */
public final class QueryInterval {
    public static final int MIN=15,MAX=10080,DEFAULT=15;
    public static int normalize(int minutes){return minutes>=MIN&&minutes<=MAX?minutes:DEFAULT;}
    public static int parse(String text){
        try {
            String value=text.trim();
            if(!value.matches("[0-9]+"))throw new NumberFormatException();
            int minutes=Integer.parseInt(value);millis(minutes);return minutes;
        } catch(RuntimeException e){throw new IllegalArgumentException("请输入15～10080之间的整数分钟数");}
    }
    public static long millis(int minutes){
        if(minutes<MIN||minutes>MAX)throw new IllegalArgumentException("查询间隔应为15～10080分钟");
        return minutes*60000L;
    }
}
