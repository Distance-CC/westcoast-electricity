using System;
using System.Linq;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Forms;

namespace Haiyuan {
    internal sealed class DormPicker : Form {
        readonly Api api=new Api();
        readonly Dormitory previous;
        readonly ComboBox campus=new ComboBox(),building=new ComboBox(),room=new ComboBox();
        readonly ComboBox[] meters={new ComboBox(),new ComboBox()};
        readonly Label status=Style.Text("连接校园网后加载目录。",10,Style.Muted,false);
        readonly Button reload,save;
        bool loading,closed;
        public Dormitory Selected {get;private set;}
        public DormPicker(Dormitory current,bool preview=false){
            previous=current;BackColor=Style.Background;Icon=AppIcons.Load(32);Text="选择查询宿舍";Font=new Font("Microsoft YaHei UI",10);
            AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(540,610);MinimumSize=new Size(360,360);StartPosition=FormStartPosition.CenterParent;
            var viewport=new Panel {Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(22)};Controls.Add(viewport);
            var body=Style.Column();viewport.Controls.Add(body);
            Style.Add(body,Style.Text("选择查询宿舍",19,Style.Ink,true),0);
            Style.Add(body,Style.Text("先选楼栋和房间，再确认照明与空调电表。保存后查询及提醒会跟随所选宿舍。",10,Style.Muted,false),10);
            Add(body,"校区",campus);campus.Items.Add("西海岸校区");campus.SelectedIndex=0;
            Add(body,"宿舍楼",building);building.FormattingEnabled=true;building.Format+=delegate(object sender,ListControlConvertEventArgs e){var item=e.ListItem as DirectoryItem;if(item!=null)e.Value=DormDirectory.BuildingName(item.Name);};Add(body,"房间号",room);room.AutoCompleteSource=AutoCompleteSource.ListItems;room.AutoCompleteMode=AutoCompleteMode.SuggestAppend;
            Add(body,"照明与插座电表",meters[0]);Add(body,"空调电表",meters[1]);
            Style.Add(body,status,12);
            var actions=Style.Flow();reload=Style.Button("重新加载目录",async delegate {await LoadBuildings();},false);
            save=Style.Button("保存宿舍",delegate {Accept();},true);actions.Controls.Add(reload);actions.Controls.Add(save);Style.Add(body,actions,12);
            building.SelectedIndexChanged+=async delegate {if(!loading)await LoadRooms();};
            room.SelectedIndexChanged+=async delegate {if(!loading)await LoadMeters();};
            if(!preview)Shown+=async delegate {await LoadBuildings();};FormClosed+=delegate {closed=true;api.Dispose();if(Icon!=null)Icon.Dispose();};
            SetBusy(false);
        }
        void Add(TableLayoutPanel body,string label,ComboBox box){
            Style.Add(body,Style.Text(label,10,Style.Ink,true),12);box.DropDownStyle=ComboBoxStyle.DropDownList;box.Dock=DockStyle.Top;box.IntegralHeight=false;box.MaxDropDownItems=12;box.AccessibleName=label;Style.Add(body,box,4);
        }
        void SetBusy(bool value){loading=value;building.Enabled=!value&&building.Items.Count>0;room.Enabled=!value&&room.Items.Count>0;foreach(var m in meters)m.Enabled=!value&&m.Items.Count>0;reload.Enabled=!value;save.Enabled=!value&&meters[0].Items.Count>1;}
        void ClearMeters(){foreach(var box in meters)box.Items.Clear();}
        async Task LoadBuildings(){
            SetBusy(true);building.Items.Clear();room.Items.Clear();ClearMeters();status.Text="正在加载西海岸校区楼栋…";
            try{var items=await Task.Run(()=>DormDirectory.Buildings(api));if(closed)return;
                foreach(var b in items)building.Items.Add(b);
                int selected=items.FindIndex(x=>x.Id==previous.BuildingId);building.SelectedIndex=selected>=0?selected:(items.Count>0?0:-1);
                status.Text=items.Count==0?"学校未返回可选楼栋，请重新加载。":"请选择宿舍楼。";
            }catch(Exception ex){if(!closed)status.Text="楼栋加载失败："+ex.Message;}finally{if(!closed)SetBusy(false);}
            if(!closed&&building.SelectedItem!=null)await LoadRooms();
        }
        async Task LoadRooms(){
            var b=building.SelectedItem as DirectoryItem;if(b==null)return;SetBusy(true);room.Items.Clear();ClearMeters();status.Text="正在加载房间…";
            try{var items=await Task.Run(()=>DormDirectory.Rooms(api,b));if(closed)return;foreach(var r in items)room.Items.Add(r);
                if(b.Id==previous.BuildingId)room.SelectedIndex=items.FindIndex(x=>x.Name==previous.Room);
                status.Text=items.Count==0?"此楼栋未返回可选房间。":"请选择房间号。";
            }catch(Exception ex){if(!closed)status.Text="房间加载失败："+ex.Message;}finally{if(!closed)SetBusy(false);}
            if(!closed&&room.SelectedItem!=null)await LoadMeters();
        }
        async Task LoadMeters(){
            var r=room.SelectedItem as DormRoom;if(r==null)return;SetBusy(true);ClearMeters();status.Text="正在读取所选房间的电表…";
            try{var items=await Task.Run(()=>DormDirectory.Meters(api,r));if(closed)return;
                foreach(var box in meters){box.Items.Add(new DirectoryItem {Id="",Name="不查询此项"});foreach(var item in items)box.Items.Add(item);box.SelectedIndex=0;}
                for(int i=0;i<2;i++){int index=i;var matches=items.Where(x=>DormDirectory.Kind(x)==index).ToList();if(matches.Count==1)meters[i].SelectedItem=matches[0];
                    if(((DirectoryItem)building.SelectedItem).Id==previous.BuildingId&&r.Name==previous.Room){var old=items.Find(x=>x.Id==previous.MeterIds[i]);if(old!=null)meters[i].SelectedItem=old;}}
                status.Text=items.Count==0?"此房间未返回电表，暂不能保存。":"请核对电表名称。若有多个空调终端，请选择自己所在隔间的电表。";
            }catch(Exception ex){if(!closed)status.Text="电表加载失败："+ex.Message;}finally{if(!closed)SetBusy(false);}
        }
        void Accept(){
            var b=building.SelectedItem as DirectoryItem;var r=room.SelectedItem as DormRoom;
            if(b==null||r==null)return;
            var ids=meters.Select(x=>x.SelectedItem as DirectoryItem).Select(x=>x==null?"":x.Id).ToArray();
            var result=new Dormitory {Campus="西海岸校区",BuildingId=b.Id,Building=DormDirectory.BuildingName(b.Name),Room=r.Name,MeterIds=ids};
            if(!result.Valid()){status.Text="请至少选择一块电表，照明和空调不能选择同一块。";return;}
            Selected=result;DialogResult=DialogResult.OK;Close();
        }
    }
}
