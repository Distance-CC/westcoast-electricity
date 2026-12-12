package cn.local.ouc.electricity504;

import java.util.*;
import java.util.regex.*;
import java.net.URLEncoder;
import org.json.*;

public final class DormDirectory {
    public static final class Item {
        public final String id,name,path;
        Item(String id,String name,String path){this.id=id;this.name=name;this.path=path;}
        @Override public String toString(){return name;}
    }
    public static final class Room {
        public final String name;public final List<Item> entries=new ArrayList<>();
        Room(String name){this.name=name;}
        @Override public String toString(){return name;}
    }
    public static List<Item> leaves(String raw)throws JSONException{
        List<Item> result=new ArrayList<>();walk(new JSONArray(raw),"",result,0);return result;
    }
    private static void walk(JSONArray nodes,String path,List<Item> result,int depth)throws JSONException{
        if(depth>16)throw new JSONException("目录层级过多");
        for(int i=0;i<nodes.length();i++){
            JSONObject n=nodes.getJSONObject(i);String id=n.getString("id"),name=n.getString("text");
            if(id.length()>256||name.length()>160)throw new JSONException("目录字段过长");
            JSONArray children=n.optJSONArray("children");
            if(children!=null&&children.length()>0)walk(children,path+"/"+name,result,depth+1);
            else if(!id.trim().isEmpty()&&!name.trim().isEmpty())result.add(new Item(id,name,path));
        }
    }
    public static String buildingName(String name){Matcher m=Pattern.compile("^([听望])区(\\d+)栋$").matcher(name);return m.matches()?(m.group(1).equals("听")?"听海苑":"望海苑")+m.group(2)+"号楼":name;}
    public static List<Room> rooms(String raw)throws JSONException{
        List<Item> entries;
        if(raw.trim().startsWith("{")){
            JSONArray rows=new JSONObject(raw).getJSONArray("roomTreeList");entries=new ArrayList<>();
            for(int i=0;i<rows.length();i++){JSONArray row=rows.getJSONArray(i);entries.add(new Item(row.getString(0),row.getString(1),""));}
        }else entries=leaves(raw);
        TreeMap<String,Room> rooms=new TreeMap<>();
        for(Item item:entries){
            Matcher match=Pattern.compile("^(\\d+[A-Za-z]?(?:[-－]\\d+)?)(?:无障碍(?:宿舍|房间)?)?(?:中?[（(]空调[）)](?:[-－]\\d+)?|空调(?:[-－]\\d+)?)?$").matcher(item.name.trim());
            if(!match.matches())continue;
            String name=match.group(1);
            Room room=rooms.get(name);if(room==null){room=new Room(name);rooms.put(name,room);}
            boolean duplicate=false;for(Item e:room.entries)if(e.id.equals(item.id))duplicate=true;if(!duplicate)room.entries.add(item);
        }
        return new ArrayList<>(rooms.values());
    }
    public static String meterId(String raw){String[] p=raw.split("#");if(p.length<3||p[0].isEmpty()||p[1].isEmpty()||!p[2].matches("\\d+"))throw new IllegalArgumentException("学校返回的电表编号无效");return p[0]+(p[2].equals("5")?"A":"#")+p[1];}
    public static List<Item> buildings(CampusApi api)throws Exception{
        List<Item> result=new ArrayList<>();for(Item i:leaves(api.post("/buildingmanager/findBulidingsTree.action","")))if(i.name.matches("^[听望]区\\d+栋$"))result.add(i);return result;
    }
    public static List<Room> rooms(CampusApi api,Item b)throws Exception{
        try{return rooms(api.post("/roommanager/findRoomNameBybuildingsIDTree.action?buildingId="+URLEncoder.encode(b.id,"UTF-8")+"&buildingName="+URLEncoder.encode(b.name,"UTF-8"),""));}
        catch(java.io.IOException e){return rooms(api.post("/roommanager/roomNameBybuildingsID.action?conditionId="+URLEncoder.encode(b.id,"UTF-8"),""));}
    }
    public static List<Item> meters(CampusApi api,Room room)throws Exception{
        LinkedHashMap<String,Item> meters=new LinkedHashMap<>();
        for(Item r:room.entries)for(Item m:leaves(api.post("/energyRealtime/equipmentTree.action?choiceMeterType=2&roomId="+URLEncoder.encode(r.id,"UTF-8"),""))){
            String id=meterId(m.id);if(!meters.containsKey(id))meters.put(id,new Item(id,r.name+" · "+m.name,r.path));
        }
        return new ArrayList<>(meters.values());
    }
    public static int kind(Item item){String text=item.name+item.path;return text.contains("空调")?1:text.contains("照明")||text.contains("插座")?0:-1;}
}
