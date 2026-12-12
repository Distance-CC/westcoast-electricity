package cn.local.ouc.electricity504;

import android.app.*;
import android.widget.*;
import android.view.*;
import android.text.*;
import java.util.*;
import java.util.concurrent.*;
import java.util.function.Consumer;

/** A cancellable directory browser; it never changes the active room until Save. */
public final class DormPicker implements AutoCloseable {
    private final Activity activity;
    private final Dormitory previous;
    private final Consumer<Dormitory> accept;
    private final CampusApi api=new CampusApi();
    private final ExecutorService executor=Executors.newSingleThreadExecutor();
    private AlertDialog dialog;
    private volatile boolean closed;
    public DormPicker(Activity activity,Dormitory previous,Consumer<Dormitory> accept){this.activity=activity;this.previous=previous;this.accept=accept;}
    public void show(){showDialog(new AlertDialog.Builder(activity).setTitle("选择校区")
        .setItems(new String[]{"西海岸校区"},(d,w)->load("正在加载宿舍楼…",()->DormDirectory.buildings(api),this::buildings))
        .setNegativeButton("取消",(d,w)->close()).create());}
    private void showDialog(AlertDialog next){if(closed)return;if(dialog!=null)dialog.dismiss();dialog=next;dialog.setOnCancelListener(d->close());dialog.show();}
    private <T> void load(String title,Callable<T> task,Consumer<T> next){
        showDialog(new AlertDialog.Builder(activity).setTitle(title).setMessage("请保持校园网连接。")
            .setNegativeButton("取消",(d,w)->close()).create());
        executor.execute(()->{try{T result=task.call();activity.runOnUiThread(()->{if(!closed)next.accept(result);});}
            catch(Exception e){activity.runOnUiThread(()->{if(!closed)showDialog(new AlertDialog.Builder(activity).setTitle("目录加载失败")
                .setMessage("请检查校园网后重试。原宿舍设置尚未改变。\n"+e.getMessage())
                .setPositiveButton("重试",(d,w)->load(title,task,next)).setNegativeButton("取消",(d,w)->close()).create());});}});
    }
    private void buildings(List<DormDirectory.Item> items){
        if(items.isEmpty()){empty("学校未返回可选楼栋");return;}
        String[] names=new String[items.size()];for(int i=0;i<names.length;i++)names[i]=DormDirectory.buildingName(items.get(i).name);
        showDialog(new AlertDialog.Builder(activity).setTitle("西海岸校区 · 选择宿舍楼").setItems(names,(d,w)->{
            DormDirectory.Item b=items.get(w);load("正在加载房间…",()->DormDirectory.rooms(api,b),rooms->rooms(b,rooms));
        }).setNegativeButton("取消",(d,w)->close()).create());
    }
    private void rooms(DormDirectory.Item building,List<DormDirectory.Room> rooms){
        if(rooms.isEmpty()){empty("此楼栋未返回可选房间");return;}
        LinearLayout content=column();EditText filter=new EditText(activity);filter.setHint("输入房间号筛选");filter.setSingleLine(true);content.addView(filter);
        ListView list=new ListView(activity);ArrayAdapter<DormDirectory.Room> adapter=new ArrayAdapter<>(activity,android.R.layout.simple_list_item_1,new ArrayList<>(rooms));list.setAdapter(adapter);
        content.addView(list,new LinearLayout.LayoutParams(-1,Math.min(dp(360),activity.getResources().getDisplayMetrics().heightPixels/2)));
        filter.addTextChangedListener(new TextWatcher(){public void beforeTextChanged(CharSequence s,int start,int count,int after){}public void onTextChanged(CharSequence s,int start,int before,int count){adapter.getFilter().filter(s);}public void afterTextChanged(Editable e){}});
        list.setOnItemClickListener((parent,view,position,id)->{DormDirectory.Room room=adapter.getItem(position);if(room!=null)load("正在加载房间电表…",()->DormDirectory.meters(api,room),meters->meters(building,room,meters));});
        showDialog(new AlertDialog.Builder(activity).setTitle(DormDirectory.buildingName(building.name)+" · 选择房间").setView(content)
            .setNegativeButton("取消",(d,w)->close()).create());
    }
    private void meters(DormDirectory.Item b,DormDirectory.Room room,List<DormDirectory.Item> items){
        if(items.isEmpty()){empty("此房间未返回可用电表");return;}
        LinearLayout content=column();label(content,"请核对电表名称。有多个空调终端时，请选择自己所在隔间。没有的电表可选“不查询此项”。");
        List<DormDirectory.Item> choices=new ArrayList<>();choices.add(new DormDirectory.Item("","不查询此项",""));choices.addAll(items);
        Spinner[] pick={new Spinner(activity),new Spinner(activity)};
        for(int i=0;i<2;i++){
            label(content,CampusApi.NAMES[i]);final int index=i;
            ArrayAdapter<DormDirectory.Item> adapter=new ArrayAdapter<DormDirectory.Item>(activity,android.R.layout.simple_spinner_item,choices){
                private View row(int p){TextView t=new TextView(activity);ResponsiveViews.wrap(t);t.setText(getItem(p).name);t.setTextSize(16);t.setPadding(dp(10),dp(12),dp(10),dp(12));t.setMinHeight(dp(48));return t;}
                @Override public View getView(int p,View v,ViewGroup parent){return row(p);}
                @Override public View getDropDownView(int p,View v,ViewGroup parent){return row(p);}
            };
            pick[i].setAdapter(adapter);pick[i].setContentDescription(CampusApi.NAMES[i]+"电表");content.addView(pick[i],new LinearLayout.LayoutParams(-1,-2));
            int match=0,count=0;for(int j=1;j<choices.size();j++)if(DormDirectory.kind(choices.get(j))==index){match=j;count++;}
            if(count==1)pick[i].setSelection(match);
            if(b.id.equals(previous.buildingId)&&room.name.equals(previous.room))for(int j=1;j<choices.size();j++)if(choices.get(j).id.equals(previous.ids[i]))pick[i].setSelection(j);
        }
        ScrollView scroll=new ScrollView(activity);scroll.addView(content);
        AlertDialog next=new AlertDialog.Builder(activity).setTitle(DormDirectory.buildingName(b.name)+" · "+room.name).setView(scroll)
            .setPositiveButton("保存宿舍",null).setNegativeButton("取消",(d,w)->close()).create();
        showDialog(next);
        next.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v->{try{
            String[] ids={((DormDirectory.Item)pick[0].getSelectedItem()).id,((DormDirectory.Item)pick[1].getSelectedItem()).id};
            accept.accept(new Dormitory(b.id,DormDirectory.buildingName(b.name),room.name,ids,UUID.randomUUID().toString()));close();
        }catch(RuntimeException e){Toast.makeText(activity,e.getMessage(),Toast.LENGTH_LONG).show();}});
    }
    private void empty(String message){showDialog(new AlertDialog.Builder(activity).setTitle("暂不能选择").setMessage(message).setPositiveButton("重新选择",(d,w)->show()).setNegativeButton("取消",(d,w)->close()).create());}
    private LinearLayout column(){LinearLayout v=new LinearLayout(activity);v.setOrientation(LinearLayout.VERTICAL);v.setPadding(dp(20),dp(8),dp(20),dp(12));return v;}
    private void label(LinearLayout body,String value){TextView v=new TextView(activity);ResponsiveViews.wrap(v);v.setText(value);v.setTextSize(14);v.setPadding(0,dp(10),0,dp(6));body.addView(v);}
    private int dp(int n){return Math.round(n*activity.getResources().getDisplayMetrics().density);}
    @Override public void close(){closed=true;api.close();executor.shutdownNow();if(dialog!=null)dialog.dismiss();}
}
