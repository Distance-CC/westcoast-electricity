using System;
using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Haiyuan {
    public sealed class Dormitory {
        public string Campus {get;set;}
        public string BuildingId {get;set;}
        public string Building {get;set;}
        public string Room {get;set;}
        public string[] MeterIds {get;set;}
        public string Label {get{return Valid() ? Campus+" · "+Building+" · "+Room : Campus+" · 未选择宿舍";}}
        public static Dormitory Default {get{return new Dormitory {Campus="西海岸校区",BuildingId="",Building="",Room="",MeterIds=new[]{"",""}};}}
        public bool Has(int i){return MeterIds!=null&&MeterIds.Length==2&&!string.IsNullOrEmpty(MeterIds[i]);}
        public bool Valid(){return Campus=="西海岸校区"&&!string.IsNullOrWhiteSpace(BuildingId)&&!string.IsNullOrWhiteSpace(Building)&&!string.IsNullOrWhiteSpace(Room)&&MeterIds!=null&&MeterIds.Length==2&&(Has(0)||Has(1))&&(!Has(0)||!Has(1)||MeterIds[0]!=MeterIds[1]);}
        public bool Same(Dormitory other){return other!=null&&Label==other.Label&&BuildingId==other.BuildingId&&MeterIds.SequenceEqual(other.MeterIds);}
    }
    public sealed class DirectoryItem {
        public string Id,Name,Path;
        public override string ToString(){return Name;}
    }
    public sealed class DormRoom {
        public string Name;
        public readonly List<DirectoryItem> Entries=new List<DirectoryItem>();
        public override string ToString(){return Name;}
    }
    public static class DormDirectory {
        public static List<DirectoryItem> Leaves(string json) {
            var serializer=new JavaScriptSerializer {MaxJsonLength=2097152};
            var root=serializer.DeserializeObject(json) as object[];
            if(root==null)throw new InvalidDataException("学校未返回有效目录，请检查校园网");
            var result=new List<DirectoryItem>();Walk(root,"",result,0);return result;
        }
        static void Walk(object[] nodes,string path,List<DirectoryItem> result,int depth){
            if(depth>16)throw new InvalidDataException("目录层级过多");
            foreach(var raw in nodes){
                var n=raw as Dictionary<string,object>;object id,name,children;
                if(n==null||!n.TryGetValue("id",out id)||!n.TryGetValue("text",out name))throw new InvalidDataException("目录字段缺失");
                string text=Convert.ToString(name),key=Convert.ToString(id);
                if(text.Length>160||key.Length>256)throw new InvalidDataException("目录字段过长");
                object[] items=n.TryGetValue("children",out children)?children as object[]:null;
                if(items!=null&&items.Length>0)Walk(items,path+"/"+text,result,depth+1);
                else if(!string.IsNullOrWhiteSpace(key)&&!string.IsNullOrWhiteSpace(text))result.Add(new DirectoryItem {Id=key,Name=text,Path=path});
            }
        }
        public static string BuildingName(string name){
            var m=Regex.Match(name,@"^([听望])区(\d+)栋$");
            return m.Success?(m.Groups[1].Value=="听"?"听海苑":"望海苑")+m.Groups[2].Value+"号楼":name;
        }
        public static List<DormRoom> Rooms(string json){
            List<DirectoryItem> entries;
            if(json.TrimStart().StartsWith("{")){
                var root=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);object list;
                if(!root.TryGetValue("roomTreeList",out list)||!(list is ArrayList))throw new InvalidDataException("房间目录格式无效");
                entries=new List<DirectoryItem>();foreach(var raw in (ArrayList)list){var row=raw as ArrayList;if(row==null||row.Count<2)throw new InvalidDataException("房间目录字段缺失");entries.Add(new DirectoryItem {Id=Convert.ToString(row[0]),Name=Convert.ToString(row[1]),Path=""});}
            }else entries=Leaves(json);
            var groups=new Dictionary<string,DormRoom>();
            foreach(var item in entries){
                var match=Regex.Match(item.Name.Trim(),@"^(\d+[A-Za-z]?(?:[-－]\d+)?)(?:无障碍(?:宿舍|房间)?)?(?:中?[（(]空调[）)](?:[-－]\d+)?|空调(?:[-－]\d+)?)?$");
                if(!match.Success)continue;
                string name=match.Groups[1].Value;
                DormRoom room;if(!groups.TryGetValue(name,out room)){room=new DormRoom {Name=name};groups.Add(name,room);}
                if(!room.Entries.Any(x=>x.Id==item.Id))room.Entries.Add(item);
            }
            return groups.Values.OrderBy(x=>x.Name,StringComparer.Ordinal).ToList();
        }
        public static string MeterId(string raw){
            var parts=raw.Split('#');
            if(parts.Length<3||parts[0].Length==0||parts[1].Length==0||!Regex.IsMatch(parts[2],@"^\d+$"))throw new InvalidDataException("学校返回的电表编号无效");
            return parts[0]+(parts[2]=="5"?"A":"#")+parts[1];
        }
        public static List<DirectoryItem> Buildings(Api api){return Leaves(api.Post("/buildingmanager/findBulidingsTree.action","")).Where(x=>Regex.IsMatch(x.Name,@"^[听望]区\d+栋$")).ToList();}
        public static List<DormRoom> Rooms(Api api,DirectoryItem building){
            try{return Rooms(api.Post("/roommanager/findRoomNameBybuildingsIDTree.action?buildingId="+Uri.EscapeDataString(building.Id)+"&buildingName="+Uri.EscapeDataString(building.Name),""));}
            catch(System.Net.WebException){return Rooms(api.Post("/roommanager/roomNameBybuildingsID.action?conditionId="+Uri.EscapeDataString(building.Id),""));}
        }
        public static List<DirectoryItem> Meters(Api api,DormRoom room){
            var result=new List<DirectoryItem>();
            foreach(var entry in room.Entries)foreach(var meter in Leaves(api.Post("/energyRealtime/equipmentTree.action?choiceMeterType=2&roomId="+Uri.EscapeDataString(entry.Id),""))){
                string id=MeterId(meter.Id);if(!result.Any(x=>x.Id==id))result.Add(new DirectoryItem {Id=id,Name=entry.Name+" · "+meter.Name,Path=entry.Path});
            }
            return result;
        }
        public static int Kind(DirectoryItem item){if((item.Name+item.Path).Contains("空调"))return 1;if((item.Name+item.Path).Contains("插座")||item.Name.Contains("照明"))return 0;return -1;}
    }
}
