package cn.local.ouc.electricity504;

import org.json.JSONObject;
import java.math.BigDecimal;

/** Decode only the meter type verified for this room; never treat an error as zero. */
public final class MeterReading {
    public final BigDecimal bought, gifted, total;
    public final String state;
    public MeterReading(BigDecimal bought, BigDecimal gifted, String state) {
        this.bought = bought;
        this.gifted = gifted;
        this.total = bought.add(gifted);
        this.state = state;
    }
    public static MeterReading parse(String json) throws Exception {
        JSONObject root = new JSONObject(json);
        if (!"newIntelligenceEquipment".equals(root.optString("ajaxResult"))) {
            throw new IllegalArgumentException("电表暂未返回有效读数，请稍后重试");
        }
        JSONObject data = root.getJSONObject("equipmentList");
        BigDecimal bought = number(data, "roomSurplusBuyElecNum");
        BigDecimal gifted = number(data, "roomSurplusGiveElecNum");
        String state = data.optString("line1CurrentState_state", "状态未提供");
        if (state.length() > 40) state = "状态未提供";
        return new MeterReading(bought, gifted, state);
    }
    private static BigDecimal number(JSONObject obj, String key) throws Exception {
        Object value = obj.get(key);
        if (value == JSONObject.NULL) throw new IllegalArgumentException("电表读数缺失");
        String raw = value.toString();
        if (raw.length() > 40) throw new IllegalArgumentException("电表读数异常");
        BigDecimal n = new BigDecimal(raw);
        if (n.abs().compareTo(new BigDecimal("100000000")) > 0 || Math.abs(n.scale()) > 12)
            throw new IllegalArgumentException("电表读数超出范围");
        return n;
    }
    public static String display(BigDecimal value) {
        return value.setScale(3, java.math.RoundingMode.HALF_UP).stripTrailingZeros().toPlainString();
    }
}
