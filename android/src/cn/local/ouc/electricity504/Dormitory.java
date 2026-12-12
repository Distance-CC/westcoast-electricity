package cn.local.ouc.electricity504;

import org.json.*;
import java.util.*;

public final class Dormitory {
    public final String campus,buildingId,building,room,revision;
    public final String[] ids;
    public Dormitory(String buildingId,String building,String room,String[] ids,String revision){
        this(buildingId,building,room,ids,revision,false);
    }
    private Dormitory(String buildingId,String building,String room,String[] ids,String revision,boolean unselected){
        this.campus="西海岸校区";this.buildingId=buildingId;this.building=building;this.room=room;this.ids=ids.clone();this.revision=revision;
        if(!unselected && (buildingId.isEmpty()||building.isEmpty()||room.isEmpty()||ids.length!=2||(!has(0)&&!has(1))||(has(0)&&ids[0].equals(ids[1]))))throw new IllegalArgumentException("请至少选择一块电表，照明与空调不能选择同一块");
    }
    public static Dormitory defaults(){return new Dormitory("","","",new String[]{"",""},"unselected",true);}
    public boolean configured(){return has(0)||has(1);}
    public boolean has(int index){return ids[index]!=null&&!ids[index].isEmpty();}
    public String label(){return configured()?campus+" · "+building+" · "+room:campus+" · 未选择宿舍";}
    public boolean same(Dormitory other){return buildingId.equals(other.buildingId)&&room.equals(other.room)&&Arrays.equals(ids,other.ids);}
    public String json(){try{return new JSONObject().put("buildingId",buildingId).put("building",building).put("room",room).put("ids",new JSONArray(Arrays.asList(ids))).put("revision",revision).toString();}catch(JSONException e){throw new IllegalStateException(e);}}
    public static Dormitory parse(String raw){
        try{JSONObject o=new JSONObject(raw);JSONArray a=o.getJSONArray("ids");if(a.length()!=2)throw new IllegalArgumentException("电表配置无效");return new Dormitory(o.getString("buildingId"),o.getString("building"),o.getString("room"),new String[]{a.getString(0),a.getString(1)},o.getString("revision"));}
        catch(JSONException e){throw new IllegalArgumentException("宿舍配置无效，请重新选择",e);}
    }
}
