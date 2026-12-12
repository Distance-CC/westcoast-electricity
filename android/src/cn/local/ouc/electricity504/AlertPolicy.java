package cn.local.ouc.electricity504;

import java.math.BigDecimal;

/** Pure alert rules shared by foreground queries and the scheduled background job. */
public final class AlertPolicy {
    public static final BigDecimal THRESHOLD = new BigDecimal("5");
    public static String thresholdKey(int index){
        if(index<0||index>1)throw new IllegalArgumentException("无效电表");
        return "threshold"+index;
    }
    public static BigDecimal resolveThreshold(String individual,String legacy){
        try{return parseThreshold(individual!=null?individual:(legacy!=null?legacy:"5"));}
        catch(IllegalArgumentException e){return THRESHOLD;}
    }
    public static BigDecimal parseThreshold(String text) {
        try {
            String value=text.trim();
            if(value.length()>20||!value.matches("[0-9]+(\\.[0-9]{1,3})?"))throw new NumberFormatException();
            BigDecimal amount=new BigDecimal(value);
            if(amount.compareTo(new BigDecimal("10000"))>0)throw new NumberFormatException();
            return amount.stripTrailingZeros();
        }catch(RuntimeException e){throw new IllegalArgumentException("请输入0～10000度，最多3位小数");}
    }
    public static final long REPEAT_MS = RepeatInterval.DEFAULT * 60000L;
    public static boolean low(BigDecimal total) { return low(total,THRESHOLD); }
    public static boolean low(BigDecimal total,BigDecimal threshold) { return total.compareTo(threshold) <= 0; }
    public static boolean due(BigDecimal total, long lastSent, long now) {
        return due(total,lastSent,now,THRESHOLD);
    }
    public static boolean due(BigDecimal total,long lastSent,long now,BigDecimal threshold) {
        return due(total,lastSent,now,threshold,RepeatInterval.DEFAULT);
    }
    public static boolean due(BigDecimal total,long lastSent,long now,BigDecimal threshold,int repeatMinutes) {
        long repeat=RepeatInterval.millis(repeatMinutes);
        return low(total,threshold) && (lastSent == 0 || now < lastSent || now - lastSent >= repeat);
    }
}
