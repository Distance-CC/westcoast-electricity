package cn.local.ouc.electricity504;

import android.app.Activity;
import android.app.AlertDialog;
import android.Manifest;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.net.Uri;
import android.os.Build;
import android.provider.Settings;
import android.os.Bundle;
import android.content.SharedPreferences;
import android.graphics.Color;
import android.graphics.Typeface;
import android.content.res.ColorStateList;
import static cn.local.ouc.electricity504.DashboardStyle.*;
import android.view.Gravity;
import android.view.View;
import android.view.WindowInsets;
import android.view.WindowManager;
import android.util.TypedValue;
import android.widget.*;
import java.net.HttpURLConnection;
import java.net.URL;
import java.net.URLEncoder;
import java.net.Proxy;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.text.SimpleDateFormat;
import java.util.Date;
import java.util.Locale;
import java.util.TimeZone;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

public final class MainActivity extends Activity {
    private TextView dormLabel;
    private Button chooseDorm;
    private DormPicker dormPicker;
    private ProgressBar queryProgress;
    private final CampusApi api=new CampusApi();
    private final ExecutorService executor = Executors.newSingleThreadExecutor();
    private final TextView[] values = new TextView[2], details = new TextView[2], states = new TextView[2], times = new TextView[2];
    private SharedPreferences saved;
    private TextView banner;
    private Button refresh;
    private Button monitorButton;
    private Button intervalButton;
    private final Button[] thresholdButtons=new Button[2];
    private Button repeatButton;
    private TextView monitorStatus;
    private int pendingNotificationAction;
    private volatile boolean closed;
    private boolean busy;
    private boolean testNotificationBusy;
    private long lastAttempt;

    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        saved = getSharedPreferences("readings", MODE_PRIVATE);
        Alerts.channels(this);
        if(state!=null)pendingNotificationAction=state.getInt("pendingNotificationAction",0);
        if(Build.VERSION.SDK_INT>=30)getWindow().setDecorFitsSystemWindows(false);
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LAYOUT_STABLE|View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN|View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION|View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR|View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
        if(Build.VERSION.SDK_INT>=28){
            WindowManager.LayoutParams window=getWindow().getAttributes();
            window.layoutInDisplayCutoutMode=WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
            getWindow().setAttributes(window);
        }
        ScrollView scroll = new ScrollView(this);
        scroll.setId(R.id.main_scroll);
        scroll.setFillViewport(true);
        scroll.setBackgroundColor(BACKGROUND);
        scroll.setOnApplyWindowInsetsListener((v, insets) -> {
            if(Build.VERSION.SDK_INT>=30){
                android.graphics.Insets safe=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout());
                v.setPadding(safe.left,safe.top,safe.right,safe.bottom);
                return WindowInsets.CONSUMED;
            }
            int left=insets.getSystemWindowInsetLeft(),top=insets.getSystemWindowInsetTop(),right=insets.getSystemWindowInsetRight(),bottom=insets.getSystemWindowInsetBottom();
            if(Build.VERSION.SDK_INT>=28 && insets.getDisplayCutout()!=null){
                android.view.DisplayCutout cutout=insets.getDisplayCutout();
                left=Math.max(left,cutout.getSafeInsetLeft());top=Math.max(top,cutout.getSafeInsetTop());
                right=Math.max(right,cutout.getSafeInsetRight());bottom=Math.max(bottom,cutout.getSafeInsetBottom());
            }
            v.setPadding(left,top,right,bottom);
            WindowInsets consumed=insets.consumeSystemWindowInsets();
            return Build.VERSION.SDK_INT>=28?consumed.consumeDisplayCutout():consumed;
        });
        FrameLayout content=new FrameLayout(this);
        scroll.addView(content,new ScrollView.LayoutParams(-1,-2));
        LinearLayout body = new ResponsiveViews.BoundedColumn(this);
        int side=getResources().getConfiguration().screenWidthDp<360?16:24;
        body.setPadding(dp(side),dp(16),dp(side),dp(24));
        content.addView(body,new FrameLayout.LayoutParams(-1,-2,Gravity.TOP|Gravity.CENTER_HORIZONTAL));
        LinearLayout header=new LinearLayout(this);
        header.setOrientation(LinearLayout.VERTICAL);
        header.setBackground(DashboardStyle.hero(this));
        header.setPadding(dp(18),dp(16),dp(18),dp(14));
        body.addView(header,spaced(0));
        header.addView(text("中国海洋大学  /  西海岸校区",12,HERO_TEXT,true));
        header.addView(text("西海岸宿舍电量查询",25,Color.WHITE,true),spaced(6));
        dormLabel=text(dormTitle(DormSettings.load(this)),14,HERO_TEXT,false);
        header.addView(dormLabel,spaced(6));
        chooseDorm=DashboardStyle.action(this,"选择校区 / 宿舍楼 / 房间",false);
        chooseDorm.setOnClickListener(v->chooseDorm());header.addView(chooseDorm,spaced(12));

        body.addView(text("剩余电量",19,INK,true),spaced(20));
        // Keep the cards stacked on phones and when the user requests large text.
        android.content.res.Configuration config=getResources().getConfiguration();
        boolean metersAcross=config.screenWidthDp>=580&&config.fontScale<=1.3f;
        LinearLayout meters=new LinearLayout(this);
        meters.setOrientation(metersAcross?LinearLayout.HORIZONTAL:LinearLayout.VERTICAL);
        body.addView(meters,spaced(0));
        addMeter(meters,0,"照明与插座",metersAcross);
        addMeter(meters,1,"空调",metersAcross);
        refresh=DashboardStyle.action(this,"刷新电量",true);
        refresh.setOnClickListener(v->fetch());body.addView(refresh,spaced(12));
        queryProgress=new ProgressBar(this,null,android.R.attr.progressBarStyleHorizontal);
        queryProgress.setIndeterminate(true);
        queryProgress.setIndeterminateTintList(ColorStateList.valueOf(ACCENT));
        queryProgress.setVisibility(View.GONE);
        body.addView(queryProgress,new LinearLayout.LayoutParams(-1,dp(4)));
        banner=text("连接校园网，即可查询宿舍电量",13,MUTED,false);
        banner.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        banner.setPadding(dp(12),dp(8),dp(12),dp(8));
        body.addView(banner,spaced(6));

        LinearLayout settings=new LinearLayout(this);
        settings.setOrientation(LinearLayout.VERTICAL);
        settings.setBackground(DashboardStyle.surface(this,Color.WHITE,19,true));
        settings.setPadding(dp(16),dp(15),dp(16),dp(15));
        body.addView(settings,spaced(16));
        settings.addView(text("监测与提醒",19,INK,true));
        monitorStatus=text("尚未开启后台提醒",12,MUTED,false);
        monitorStatus.setLineSpacing(dp(3),1);settings.addView(monitorStatus,spaced(8));
        intervalButton=DashboardStyle.action(this,"",false);
        intervalButton.setOnClickListener(v -> editInterval());settings.addView(intervalButton,spaced(8));
        for(int i=0;i<2;i++){
            final int index=i;thresholdButtons[i]=DashboardStyle.action(this,"",false);
            thresholdButtons[i].setOnClickListener(v -> editThreshold(index));settings.addView(thresholdButtons[i],spaced(4));
        }
        repeatButton=DashboardStyle.action(this,"",false);
        repeatButton.setOnClickListener(v -> editRepeatInterval());settings.addView(repeatButton,spaced(4));
        settings.addView(text("手动设置15～10080分钟，保存后持续生效。Android后台检查可能受省电策略延迟。",12,MUTED,false),spaced(4));
        monitorButton=DashboardStyle.action(this,"",true);
        monitorButton.setOnClickListener(v -> {
            if(Alerts.enabled(this)){Alerts.disable(this);updateMonitorStatus();}
            else requestNotificationAction(1);
        });settings.addView(monitorButton,spaced(8));
        Button testNotice=DashboardStyle.action(this,"发送测试通知",false);
        testNotice.setOnClickListener(v -> requestNotificationAction(2));settings.addView(testNotice,spaced(4));
        Button notificationSettings=DashboardStyle.action(this,"通知声音与横幅设置",false);
        notificationSettings.setOnClickListener(v -> openNotificationSettings());settings.addView(notificationSettings,spaced(4));
        Button batterySettings=DashboardStyle.action(this,"电池与后台运行设置",false);
        batterySettings.setOnClickListener(v -> new AlertDialog.Builder(this).setTitle("允许后台检查")
            .setMessage("进入应用设置后，在电池或耗电管理中允许后台运行；如有自启动开关，也请允许。不同手机菜单名称可能不同。\n\n系统按你保存的间隔安排检查（至少15分钟），省电模式可能延迟。强行停止应用后，需要重新打开应用才能恢复。")
            .setPositiveButton("打开应用设置",(dialog,which) -> openAppSettings()).setNegativeButton("取消",null).show());settings.addView(batterySettings,spaced(4));
        TextView note = text("仅连接可访问学校内网的网络时可查询。\n电量单位为度（kWh），照明和空调分别选择、计量。",12,MUTED,false);
        note.setGravity(Gravity.CENTER); note.setLineSpacing(dp(3),1);
        body.addView(note,spaced(16));
        TextView about = text("使用说明与隐私",13,ACCENT,false);
        about.setGravity(Gravity.CENTER); about.setMinHeight(dp(48));
        about.setOnClickListener(v -> new AlertDialog.Builder(this).setTitle("西海岸宿舍电量查询 1.3.2")
            .setMessage("个人查询工具，非学校官方应用。\n\n可选择西海岸校区的宿舍楼、房间及电表。首次打开请先选择宿舍。保存新宿舍后查询与提醒跟随新宿舍，阈值及时间间隔保持不变。需连接可访问学校内网的校园网络，无需账号密码。\n\n开启后台提醒并允许通知后，系统按你保存的间隔检查（至少15分钟）；照明插座和空调分别按各自设置的阈值判断低电量通知。持续低电量按保存的重复提醒间隔再次提醒，恢复至阈值以上后重新准备下一次提醒。断网和旧数据不会触发低电量通知。\n\n应用退出界面后仍可由系统安排检查，重启后保留任务。省电模式、厂商后台限制或强行停止可能延迟或阻止检查；强行停止后请重新打开应用。\n\n查询记录和提醒时间仅保存在本机。无广告、统计、充值或电表控制功能。")
            .setPositiveButton("知道了",null).show());
        body.addView(about,spaced(8));
        setContentView(scroll);
        scroll.requestApplyInsets();
        updateMonitorStatus();
        for(int i=0;i<2;i++) loadCached(i);
        fetch();
    }
    private void chooseDorm(){
        if(busy)return;
        if(dormPicker!=null)dormPicker.close();
        dormPicker=new DormPicker(this,DormSettings.load(this),next->{
            if(next.same(DormSettings.load(this)))return;
            Alerts.changeDorm(this,next);lastAttempt=0;dormLabel.setText(dormTitle(next));
            for(int i=0;i<2;i++)loadCached(i);updateMonitorStatus();fetch();
        });dormPicker.show();
    }
    private String dormTitle(Dormitory dorm) {
        return dorm.configured()?dorm.building+" · "+dorm.room:"尚未选择宿舍";
    }

    private void addMeter(LinearLayout parent,int i,String title,boolean across) {
        LinearLayout card=new LinearLayout(this);
        card.setOrientation(LinearLayout.VERTICAL);
        card.setPadding(dp(16),dp(12),dp(16),dp(12));
        card.setBackground(DashboardStyle.surface(this,Color.WHITE,17,true));
        LinearLayout.LayoutParams cardSize=across?new LinearLayout.LayoutParams(0,-1,1):spaced(9);
        if(across){
            cardSize.topMargin=dp(9);
            cardSize.setMarginStart(i==0?0:dp(5));
            cardSize.setMarginEnd(i==0?dp(5):0);
        }
        parent.addView(card,cardSize);
        card.addView(text(title,16,INK,true));
        values[i]=text("—",37,ACCENT,true);
        values[i].setFontFeatureSettings("tnum");
        TextView unit=text("度",14,MUTED,false);
        LinearLayout row=new ResponsiveViews.MeterValueRow(this,values[i],unit);
        card.addView(row,spaced(0));
        details[i]=text("等待查询剩余电量",12,MUTED,false); card.addView(details[i],spaced(3));
        states[i]=text("尚未查询",13,MUTED,false);
        states[i].setPadding(dp(9),dp(3),dp(9),dp(3));
        LinearLayout.LayoutParams stateSize=new LinearLayout.LayoutParams(-2,-2);
        stateSize.topMargin=dp(5);card.addView(states[i],stateSize);
        styleMeterState(i,MUTED,BACKGROUND);
        times[i]=text("暂无查询记录",11,MUTED,false); card.addView(times[i],spaced(3));
    }
    private void loadCached(int i) {
        Dormitory dorm=DormSettings.load(this);
        String raw=DormSettings.cached(this,dorm,i);
        if(raw==null){values[i].setText("—");values[i].setTextColor(MUTED);styleMeterState(i,MUTED,BACKGROUND);details[i].setText(dorm.has(i)?"等待查询剩余电量":"未选择此电表");states[i].setText("尚未查询");times[i].setText("暂无查询记录");return;}
        if(raw!=null) try { render(i,MeterReading.parse(raw),saved.getLong("time"+i,0),true); } catch(Exception ignored) { }
    }
    private void render(int i,MeterReading reading,long stamp,boolean old) {
        values[i].setText(MeterReading.display(reading.total));
        boolean low=AlertPolicy.low(reading.total,Alerts.threshold(this,i));
        values[i].setTextColor(old?MUTED:(low?AMBER:ACCENT));
        details[i].setText("购电 "+MeterReading.display(reading.bought)+" 度  ·  赠电 "+MeterReading.display(reading.gifted)+" 度");
        states[i].setText(old ? "上次读数 · 等待刷新" : reading.state+(low?" · 余量不高于"+Alerts.thresholdText(this,i)+"度":""));
        styleMeterState(i,old?MUTED:(low?AMBER:ACCENT),old?BACKGROUND:(low?AMBER_TINT:TINT));
        times[i].setText((old?"上次成功：":"查询时间：")+time(stamp)+"（北京时间）");
    }
    private void styleMeterState(int index,int foreground,int background){
        states[index].setTextColor(foreground);
        states[index].setBackground(DashboardStyle.surface(this,background,8,false));
    }
    private void fetch() {
        if(busy||closed) return;
        long now=android.os.SystemClock.elapsedRealtime();
        if(lastAttempt!=0 && now-lastAttempt<10000){Toast.makeText(this,"请稍等几秒再刷新",Toast.LENGTH_SHORT).show();return;}
        final Dormitory dorm=DormSettings.load(this);
        if(!dorm.configured()){banner.setText("请先选择宿舍，再查询电量。");return;}
        lastAttempt=now; busy=true;chooseDorm.setEnabled(false); refresh.setEnabled(false); refresh.setText("正在查询…");
        queryProgress.setVisibility(android.animation.ValueAnimator.areAnimatorsEnabled()?View.VISIBLE:View.GONE);
        banner.setTextColor(ACCENT);
        banner.setText("正在读取所选宿舍，请稍候…");
        for(int i=0;i<2;i++) { loadCached(i); if(dorm.has(i))states[i].setText(DormSettings.cached(this,dorm,i)!=null?"正在查询 · 显示值为上次读数":"正在查询…"); }
        executor.execute(() -> {
            int successes=0;
            for(int k=0;k<2&&!closed;k++) {
                final int i=k;if(!dorm.has(i))continue;
                try {
                    String raw=api.request(dorm,i); MeterReading reading=MeterReading.parse(raw); long stamp=System.currentTimeMillis();
                    if(closed)break;
                    if(!DormSettings.cache(this,dorm,i,raw,stamp))break; successes++;
                    Alerts.fresh(this,i,reading,stamp,()->!closed&&DormSettings.current(this,dorm));
                    runOnUiThread(() -> {if(!closed&&DormSettings.current(this,dorm)) render(i,reading,stamp,false);});
                } catch(Exception ex) {
                    synchronized(Alerts.class){if(!closed&&DormSettings.current(this,dorm))Alerts.queryFailed(this,i);}
                    runOnUiThread(() -> {if(!closed&&DormSettings.current(this,dorm)){
                        boolean cached=DormSettings.cached(this,dorm,i)!=null; values[i].setTextColor(MUTED);
                        states[i].setText(cached?"本次查询失败 · 保留上次读数":"暂时无法查询");
                        styleMeterState(i,AMBER,AMBER_TINT);
                        if(!cached) details[i].setText("请检查校园网连接后重试");
                    }});
                }
            }
            final int count=successes;
            runOnUiThread(() -> {if(!closed){
                busy=false;chooseDorm.setEnabled(true);refresh.setEnabled(true);refresh.setText("刷新电量");queryProgress.setVisibility(View.GONE);
                int expected=(dorm.has(0)?1:0)+(dorm.has(1)?1:0);
                banner.setTextColor(count==expected?MUTED:AMBER);
                banner.setText(count==expected?"已更新 · 所选电表查询成功":count==1?"部分更新 · 一块电表暂未返回，请稍后重试":"连接失败 · 请检查校园网认证、代理或 VPN");
                updateMonitorStatus();
            }});
        });
    }
    private void requestNotificationAction(int action){
        pendingNotificationAction=action;
        if(Build.VERSION.SDK_INT>=33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS)!=PackageManager.PERMISSION_GRANTED){
            requestPermissions(new String[]{Manifest.permission.POST_NOTIFICATIONS},504);return;
        }
        if(!Alerts.allowed(this)){
            pendingNotificationAction=0;
            new AlertDialog.Builder(this).setTitle("请允许低电量通知").setMessage("系统通知或低电量通知类别已关闭，请在通知设置中开启。")
                .setPositiveButton("去设置",(d,w)->openNotificationSettings()).setNegativeButton("取消",null).show();return;
        }
        performNotificationAction();
    }
    private void performNotificationAction(){
        int action=pendingNotificationAction;pendingNotificationAction=0;
        try {
            if(action==1){Alerts.enable(this);fetch();}
            else if(action==2&&!testNotificationBusy){
                testNotificationBusy=true;
                executor.execute(() -> {
                    NotificationReceipt.Result result=Alerts.test(getApplicationContext());
                    runOnUiThread(() -> {testNotificationBusy=false;if(!closed){Toast.makeText(this,result.message,Toast.LENGTH_LONG).show();updateMonitorStatus();}});
                });
            }
        } catch(RuntimeException e){Toast.makeText(this,"无法开启提醒："+e.getMessage(),Toast.LENGTH_LONG).show();}
        updateMonitorStatus();
    }
    @Override public void onRequestPermissionsResult(int request,String[] permissions,int[] results){
        super.onRequestPermissionsResult(request,permissions,results);
        if(request==504){
            if(results.length>0 && results[0]==PackageManager.PERMISSION_GRANTED && Alerts.allowed(this))performNotificationAction();
            else {pendingNotificationAction=0;updateMonitorStatus();new AlertDialog.Builder(this).setTitle("尚未允许通知")
                .setMessage("查询功能仍可使用。若要收到低电量提醒，请在系统设置中允许本应用发送通知。")
                .setPositiveButton("去设置",(d,w)->openNotificationSettings()).setNegativeButton("暂不开启",null).show();}
        }
    }
    private void updateMonitorStatus(){
        if(monitorButton==null)return;
        boolean enabled=Alerts.enabled(this);monitorButton.setText(enabled?"关闭后台提醒":"开启后台提醒");
        for(int i=0;i<2;i++)thresholdButtons[i].setText(CampusApi.NAMES[i]+"阈值：≤"+Alerts.thresholdText(this,i)+" 度（修改）");
        repeatButton.setText("重复提醒："+Alerts.repeatMinutes(this)+" 分钟（修改）");
        int minutes=Alerts.intervalMinutes(this);
        intervalButton.setText("查询间隔："+minutes+" 分钟（修改）");
        String status=!enabled?"未开启 · 已保存每"+minutes+"分钟检查，开启后台提醒后生效":!Alerts.allowed(this)?"已安排每"+minutes+"分钟检查，但通知被系统关闭；请打开通知设置":"已开启 · 约每"+minutes+"分钟检查，持续低电量至少间隔"+Alerts.repeatMinutes(this)+"分钟再提醒";
        long last=Alerts.prefs(this).getLong("lastCheck",0);
        if(last>0)status+="\n上次后台检查："+time(last)+"，成功 "+Alerts.prefs(this).getInt("lastSuccessCount",0)+"/"+((DormSettings.load(this).has(0)?1:0)+(DormSettings.load(this).has(1)?1:0));
        for(int i=0;i<2;i++){
            String decision=DormSettings.load(this).has(i)?Alerts.prefs(this).getString("noticeStatus"+i,"等待成功查询"):"未选择此电表";
            long checked=Alerts.prefs(this).getLong("noticeTime"+i,0);
            status+="\n"+CampusApi.NAMES[i]+"："+decision+(checked>0?"（"+time(checked)+"）":"");
        }
        monitorStatus.setText(status);
    }
    private void editInterval(){
        EditText input=new EditText(this);
        input.setInputType(android.text.InputType.TYPE_CLASS_NUMBER);
        input.setSingleLine(true);input.setText(String.valueOf(Alerts.intervalMinutes(this)));input.selectAll();
        input.setContentDescription("自动查询间隔，单位分钟");
        LinearLayout container=new LinearLayout(this);container.setOrientation(LinearLayout.VERTICAL);
        container.setPadding(dp(24),dp(8),dp(24),0);
        container.addView(text("输入15～10080分钟。后台任务最短15分钟，实际执行时间可能延迟。",14,MUTED,false));
        container.addView(input,new LinearLayout.LayoutParams(-1,-2));
        ScrollView scroll=new ScrollView(this);scroll.addView(container);
        AlertDialog dialog=new AlertDialog.Builder(this).setTitle("自动查询间隔（分钟）").setView(scroll)
            .setPositiveButton("保存",null).setNegativeButton("取消",null).create();
        dialog.setOnShowListener(d -> dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v -> {
            try {
                Alerts.setIntervalMinutes(this,QueryInterval.parse(input.getText().toString()));
                updateMonitorStatus();dialog.dismiss();
                Toast.makeText(this,Alerts.enabled(this)?"间隔已保存，后台任务已按新间隔安排":"间隔已保存，开启后台提醒后生效",Toast.LENGTH_LONG).show();
            }catch(IllegalArgumentException e){input.setError(e.getMessage());}
            catch(RuntimeException e){Toast.makeText(this,"保存失败："+e.getMessage(),Toast.LENGTH_LONG).show();}
        }));
        dialog.show();
    }
    private void editRepeatInterval(){
        EditText input=new EditText(this);
        input.setInputType(android.text.InputType.TYPE_CLASS_NUMBER);
        input.setSingleLine(true);input.setText(String.valueOf(Alerts.repeatMinutes(this)));input.selectAll();
        input.setContentDescription("低电量重复提醒间隔，单位分钟");
        LinearLayout container=new LinearLayout(this);container.setOrientation(LinearLayout.VERTICAL);
        container.setPadding(dp(24),dp(8),dp(24),0);
        container.addView(text("输入1～10080分钟。从上次提醒起算，到期后在下次成功查询仍低电量时再次提醒。此项不会改变查询间隔。",14,MUTED,false));
        container.addView(input,new LinearLayout.LayoutParams(-1,-2));
        ScrollView scroll=new ScrollView(this);scroll.addView(container);
        AlertDialog dialog=new AlertDialog.Builder(this).setTitle("重复提醒间隔（分钟）").setView(scroll)
            .setPositiveButton("保存",null).setNegativeButton("取消",null).create();
        dialog.setOnShowListener(d -> dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v -> {
            try {
                Alerts.setRepeatMinutes(this,RepeatInterval.parse(input.getText().toString()));
                updateMonitorStatus();dialog.dismiss();
                Toast.makeText(this,"重复提醒间隔已保存，从上次提醒时间计算",Toast.LENGTH_LONG).show();
            }catch(IllegalArgumentException e){input.setError(e.getMessage());}
            catch(RuntimeException e){Toast.makeText(this,"保存失败："+e.getMessage(),Toast.LENGTH_LONG).show();}
        }));dialog.show();
    }
    private void editThreshold(final int index){
        EditText input=new EditText(this);
        input.setInputType(android.text.InputType.TYPE_CLASS_NUMBER|android.text.InputType.TYPE_NUMBER_FLAG_DECIMAL);
        input.setSingleLine(true);input.setText(Alerts.thresholdText(this,index));input.selectAll();
        input.setContentDescription(CampusApi.NAMES[index]+"提醒阈值，单位度");
        LinearLayout container=new LinearLayout(this);container.setOrientation(LinearLayout.VERTICAL);
        container.setPadding(dp(24),dp(8),dp(24),0);
        container.addView(text(CampusApi.NAMES[index]+"剩余电量不高于此数值时提醒，不改变另一块电表的设置。支持0～10000度，最多3位小数；保存后在下次成功查询时判断。",14,MUTED,false));
        container.addView(input,new LinearLayout.LayoutParams(-1,-2));
        ScrollView scroll=new ScrollView(this);scroll.addView(container);
        AlertDialog dialog=new AlertDialog.Builder(this).setTitle(CampusApi.NAMES[index]+"提醒阈值（度）").setView(scroll)
            .setPositiveButton("保存",null).setNegativeButton("取消",null).create();
        dialog.setOnShowListener(d -> dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v -> {
            try {
                Alerts.setThreshold(this,index,input.getText().toString());updateMonitorStatus();
                loadCached(index);
                dialog.dismiss();Toast.makeText(this,CampusApi.NAMES[index]+"阈值已保存，下次成功查询时按新阈值判断",Toast.LENGTH_LONG).show();
            }catch(IllegalArgumentException e){input.setError(e.getMessage());}
            catch(RuntimeException e){Toast.makeText(this,"保存失败："+e.getMessage(),Toast.LENGTH_LONG).show();}
        }));dialog.show();
    }
    private void openNotificationSettings(){
        try{startActivity(new Intent(Settings.ACTION_CHANNEL_NOTIFICATION_SETTINGS).putExtra(Settings.EXTRA_APP_PACKAGE,getPackageName()).putExtra(Settings.EXTRA_CHANNEL_ID,Alerts.CHANNEL));}
        catch(RuntimeException e){openAppSettings();}
    }
    private void openAppSettings(){
        try{startActivity(new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS,Uri.parse("package:"+getPackageName())));}
        catch(RuntimeException e){Toast.makeText(this,"请手动进入系统设置 → 应用 → 西海岸宿舍电量查询",Toast.LENGTH_LONG).show();}
    }
    @Override protected void onResume(){
        super.onResume();if(monitorButton==null)return;
        updateMonitorStatus();
        try{Alerts.ensureScheduled(this);}catch(RuntimeException e){monitorStatus.setText("后台任务安排失败，请关闭后重新开启提醒");}
        if(!busy)for(int i=0;i<2;i++)loadCached(i);
    }
    @Override protected void onSaveInstanceState(Bundle out){out.putInt("pendingNotificationAction",pendingNotificationAction);super.onSaveInstanceState(out);}
    @Override public void onDestroy(){closed=true;if(dormPicker!=null)dormPicker.close();api.close();executor.shutdownNow();super.onDestroy();}
    private String time(long stamp){SimpleDateFormat f=new SimpleDateFormat("MM-dd HH:mm:ss",Locale.CHINA);f.setTimeZone(TimeZone.getTimeZone("Asia/Shanghai"));return f.format(new Date(stamp));}
    private int dp(float n){return Math.round(n*getResources().getDisplayMetrics().density);}
    private TextView text(String value,int size,int color,boolean bold){TextView t=new TextView(this);ResponsiveViews.wrap(t);t.setText(value);t.setTextSize(TypedValue.COMPLEX_UNIT_SP,size);t.setTextColor(color);t.setFontFeatureSettings("kern");if(bold)t.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));return t;}
    private LinearLayout.LayoutParams spaced(int top){LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(-1,-2);p.topMargin=dp(top);return p;}
}
