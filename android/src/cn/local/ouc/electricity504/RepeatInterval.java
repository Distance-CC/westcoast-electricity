package cn.local.ouc.electricity504;

/** Minimum time between two low-balance notices, independent of query scheduling. */
public final class RepeatInterval {
    public static final int MIN=1,MAX=10080,DEFAULT=360;
    public static int normalize(int minutes){return minutes>=MIN&&minutes<=MAX?minutes:DEFAULT;}
    public static int parse(String text){
        try {
            String value=text.trim();
            if(value.length()>8||!value.matches("[0-9]+"))throw new NumberFormatException();
            int minutes=Integer.parseInt(value);millis(minutes);return minutes;
        }catch(RuntimeException e){throw new IllegalArgumentException("请输入1～10080之间的整数分钟数");}
    }
    public static long millis(int minutes){
        if(minutes<MIN||minutes>MAX)throw new IllegalArgumentException("重复提醒间隔应为1～10080分钟");
        return minutes*60000L;
    }
}
