using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Haiyuan {
    public sealed class MainForm : Form {
        readonly bool preview;
        IReadingSource api;
        readonly Label dormLabel;
        readonly Button chooseDorm;
        bool selectingDorm;
        readonly StateStore store;
        readonly Func<DateTime> utcNow;
        readonly Func<string,bool> presentAlert;
        readonly SavedState state;
        readonly Label[] values=new Label[2],description=new Label[2],stamps=new Label[2];
        readonly MeterCard[] cards=new MeterCard[2];
        readonly MeterGrid meterGrid;
        readonly ProgressBar queryProgress;
        readonly Label status;
        readonly Label reminderStatus;
        readonly Button refresh;
        readonly CheckBox monitor;
        readonly CheckBox startup;
        readonly NumericUpDown intervalInput;
        readonly NumericUpDown[] thresholdInputs=new NumericUpDown[2];
        readonly NumericUpDown repeatInput;
        readonly Label thresholdInfo;
        readonly StartupRegistration startupSettings;
        readonly Panel viewport;
        readonly TableLayoutPanel content;
        readonly Timer timer=new Timer();
        NotifyIcon tray;
        Icon appIcon,trayIcon;
        AlertPopup popup;
        bool busy,exiting,monitoringStarted,updatingStartup,startHidden;
        DateTime lastAttempt=DateTime.MinValue;
        protected override bool ShowWithoutActivation { get { return preview; } }
        public MainForm(bool renderPreview):this(renderPreview,new StartupRegistration()){}
        internal MainForm(bool renderPreview,StartupRegistration registration):this(renderPreview,registration,null,null,null,null){}
        internal MainForm(bool renderPreview,StartupRegistration registration,IReadingSource source,StateStore storage,Func<DateTime> clock,Func<string,bool> presenter) {
            store=storage??new StateStore();utcNow=clock??(()=>DateTime.UtcNow);
            presentAlert=presenter??(message=>ShowPopup(message,false));
            startupSettings=registration;
            SuspendLayout();preview=renderPreview;state=preview?new SavedState {Dorm=DormTests.Sample()}:store.Load();api=source??new Api(state.Dorm);
            Text="西海岸宿舍电量查询";ApplyIcons();
            Font=new Font("Microsoft YaHei UI",10);
            AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(680,750);MinimumSize=new Size(440,360);
            FormBorderStyle=FormBorderStyle.Sizable;MaximizeBox=true;
            StartPosition=FormStartPosition.CenterScreen;BackColor=Style.Background;
            viewport=new Panel { Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(28,22,28,22),Margin=Padding.Empty };
            content=Style.Column();viewport.Controls.Add(content);Controls.Add(viewport);
            var hero=new Surface(true) {ColumnCount=1};
            hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            Style.Add(hero,Style.Text("中国海洋大学  /  西海岸校区",10,Style.HeroText,true),0);
            Style.Add(hero,Style.Text("西海岸宿舍电量查询",23,Color.White,true),7);
            dormLabel=Style.Text(state.Dorm.Valid()?state.Dorm.Building+" · "+state.Dorm.Room: "尚未选择宿舍",11,Style.HeroText,false);
            Style.Add(hero,dormLabel,7);
            var dormRow=Style.Flow();
            chooseDorm=Style.Button("选择校区 / 宿舍楼 / 房间",async delegate {await ChooseDorm();},false);
            dormRow.Controls.Add(chooseDorm);Style.Add(hero,dormRow,12);Style.Add(content,hero,0);

            Style.Add(content,Style.Text("剩余电量",15,Style.Ink,true),18);
            for(int i=0;i<2;i++) {
                cards[i]=new MeterCard(Protocol.Names[i]);
                values[i]=cards[i].Value;description[i]=cards[i].Description;stamps[i]=cards[i].Stamp;
            }
            meterGrid=new MeterGrid(cards[0],cards[1]);Style.Add(content,meterGrid,9);

            var actionRow=Style.Flow();
            refresh=Style.Button("立即刷新",async delegate {await RefreshData();},true);actionRow.Controls.Add(refresh);
            monitor=new CheckBox { Text="自动监测",Checked=true,AutoSize=true,
                Margin=new Padding(8,9,12,8),Font=new Font("Microsoft YaHei UI",10.5f),ForeColor=Style.Ink,Padding=new Padding(0,2,0,2) };
            actionRow.Controls.Add(monitor);Style.Add(content,actionRow,13);
            queryProgress=new ProgressBar { Dock=DockStyle.Fill,Height=4,Visible=false,
                Style=ProgressBarStyle.Marquee,MarqueeAnimationSpeed=28,AccessibleName="电量查询中" };
            Style.Add(content,queryProgress,1);
            status=Style.Text("连接校园网后即可查询，无需账号密码。",10,Style.Muted,false);Style.Add(content,status,5);
            monitor.CheckedChanged+=async delegate {if(monitor.Checked){timer.Start();await RefreshData();}else{timer.Stop();status.Text="已暂停自动监测；手动刷新仍可查询并提醒。";}};

            var settings=new Surface {ColumnCount=1};
            settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            Style.Add(settings,Style.Text("监测与提醒",15,Style.Ink,true),0);
            thresholdInfo=Style.Text("",10,Style.Accent,true);UpdateThresholdText();
            Style.Add(settings,thresholdInfo,7);
            reminderStatus=Style.Text("提醒状态：等待成功查询。",9,Style.Muted,false);
            Style.Add(settings,reminderStatus,6);
            Style.Add(content,settings,16);
            var intervalRow=Style.Flow();
            intervalRow.Controls.Add(new Label {Text="查询间隔（分钟）",AutoSize=true,ForeColor=Style.Ink,Margin=new Padding(0,10,8,5)});
            intervalInput=new NumericUpDown {Minimum=QuerySchedule.Minimum,Maximum=QuerySchedule.Maximum,Value=state.QueryIntervalMinutes,Width=100,Margin=new Padding(0,7,12,5),AccessibleName="自动查询间隔（分钟）"};
            intervalRow.Controls.Add(intervalInput);
            intervalRow.Controls.Add(Style.Button("保存间隔",delegate {SaveInterval();},false));
            Style.Add(settings,intervalRow,8);
            Style.Add(settings,Style.Text("1～10080 分钟；保存后重新计时，重启后保留。",9,Style.Muted,false),0);
            for(int i=0;i<2;i++) {
                int index=i;var thresholdRow=Style.Flow();
                thresholdRow.Controls.Add(new Label {Text=Protocol.Names[i]+"阈值（度）",AutoSize=true,ForeColor=Style.Ink,Margin=new Padding(0,10,8,5)});
                thresholdInputs[i]=new NumericUpDown {Minimum=0,Maximum=Rules.MaximumThreshold,DecimalPlaces=3,Increment=0.5m,Value=state.ThresholdFor(i),Width=120,Margin=new Padding(0,7,12,5),AccessibleName=Protocol.Names[i]+"提醒阈值（度）"};
                thresholdRow.Controls.Add(thresholdInputs[i]);
                thresholdRow.Controls.Add(Style.Button(i==0?"保存照明阈值":"保存空调阈值",delegate {SaveThreshold(index);},false));Style.Add(settings,thresholdRow,8);
            }
            Style.Add(settings,Style.Text("两块电表分别判断：剩余电量 ≤ 各自阈值时提醒；支持0～10000度，最多3位小数。",9,Style.Muted,false),0);
            var repeatRow=Style.Flow();
            repeatRow.Controls.Add(new Label {Text="重复提醒（分钟）",AutoSize=true,ForeColor=Style.Ink,Margin=new Padding(0,10,8,5)});
            repeatInput=new NumericUpDown {Minimum=ReminderSchedule.Minimum,Maximum=ReminderSchedule.Maximum,Value=state.RepeatReminderMinutes,Width=100,Margin=new Padding(0,7,12,5),AccessibleName="低电量重复提醒间隔（分钟）"};
            repeatRow.Controls.Add(repeatInput);
            repeatRow.Controls.Add(Style.Button("保存提醒间隔",delegate {SaveRepeatInterval();},false));Style.Add(settings,repeatRow,8);
            Style.Add(settings,Style.Text("1～10080 分钟；从上次提醒起算，到期后成功查询仍低电量才再次提醒。",9,Style.Muted,false),0);
            var startupRow=Style.Flow();
            startup=new CheckBox { Text="开机自启动",AutoSize=true,ForeColor=Style.Ink,Margin=new Padding(0,5,10,5),Padding=new Padding(0,2,0,2) };
            try{startup.Checked=!preview&&startupSettings.IsEnabled;}
            catch(Exception){status.Text="无法读取自启动设置，可稍后重新尝试。";}
            startup.CheckedChanged+=delegate {ChangeStartup();};
            startupRow.Controls.Add(startup);Style.Add(settings,startupRow,10);
            Style.Add(settings,Style.Text("登录 Windows 后在托盘运行；移动程序后请重新勾选。",9,Style.Muted,false),0);
            var footer=Style.Flow();
            footer.Controls.Add(Style.Button("测试右下角提醒",delegate {ShowPopup("这是测试消息，不代表实际电量。",true);},false));
            footer.Controls.Add(Style.Button("使用说明",delegate {MessageBox.Show(this,"个人工具，非学校官方应用。\n\n点击“选择校区 / 宿舍楼 / 房间”，按顺序选择并确认电表，点击“保存宿舍”。目前支持西海岸校区；房间目录来自学校，有多个空调终端时请选择自己所在隔间。切换后清除旧读数和提醒时间，阈值及间隔保持不变。\n\n连接校园网后运行，按照你保存的查询间隔自动查询（1～10080分钟）。任一电表剩余电量不高于各自设置的阈值时，在本窗口所在屏幕右下角显示20秒提醒。持续不足时按保存的重复提醒间隔再次提醒；电量恢复到阈值以上后重新准备下一次提醒。\n\n单个EXE即可运行，图标和高DPI配置已内置。窗口支持缩放和滚动，适配不同显示器DPI。\n\n将EXE放在固定位置，再勾选“开机自启动”。下次登录Windows后直接在托盘监测；取消勾选即可关闭。移动或重命名EXE后需重新勾选，删除程序前请先取消。Windows启动应用设置也可影响自启动。\n\n关闭主窗口后继续驻留系统托盘，右键托盘图标可以退出。电脑休眠、关机或断网时无法实时查询。\n\n断网不会被当作0度。仅访问学校内网，无需账号密码，不含充值功能。","使用说明",MessageBoxButtons.OK,MessageBoxIcon.Information);},false));
            Style.Add(content,footer,16);
            Style.Add(content,Style.Text("关闭窗口后仍在托盘运行 · v1.1.2",9,Style.Muted,false),0);
            timer.Interval=QuerySchedule.Milliseconds(state.QueryIntervalMinutes);timer.Tick+=async delegate {await RefreshData();};
            DpiChanged+=delegate {BeginInvoke((Action)delegate {RefreshResponsiveLayout();FitInitialWindow();ApplyIcons();});};
            Shown+=delegate {FitInitialWindow();RefreshResponsiveLayout();ApplyIcons();};
            if(preview) {
                state.Meters[0].Cached=new Reading { Bought=18.25m,Gifted=0,PowerState="正常通电",QueriedUtc=DateTime.UtcNow };
                state.Meters[1].Cached=new Reading { Bought=4.744m,Gifted=0,PowerState="正常通电",QueriedUtc=DateTime.UtcNow };
                for(int i=0;i<2;i++)Render(i,false);
                status.Text="界面预览数据 · 不代表当前电量";
            } else {
                for(int i=0;i<2;i++)Render(i,true);
                SetUpTray();Shown+=delegate {StartMonitoring();};
            }
            ResumeLayout(true);
        }
        async Task ChooseDorm() {
            if(busy||selectingDorm)return;
            selectingDorm=true;
            try {using(var picker=new DormPicker(state.Dorm)) {
                if(picker.ShowDialog(this)!=DialogResult.OK||picker.Selected.Same(state.Dorm))return;
                ApplyDorm(picker.Selected);
            }}finally{selectingDorm=false;}
            await RefreshData();
        }
        internal bool ApplyDorm(Dormitory next) {
            if(busy||next==null||!next.Valid())return false;
            if(next.Same(state.Dorm))return true;
            var previous=state.Dorm;var old=state.Meters;
            state.Dorm=next;state.Meters=new[]{new MeterState {AlertThreshold=old[0].AlertThreshold},new MeterState {AlertThreshold=old[1].AlertThreshold}};
            if(!preview&&!store.Save(state)){state.Dorm=previous;state.Meters=old;status.Text="宿舍保存失败，继续查询原宿舍。";return false;}
            api.Dispose();api=new Api(next);lastAttempt=DateTime.MinValue;
            if(popup!=null&&!popup.IsDisposed)popup.Close();
            dormLabel.Text=next.Building+" · "+next.Room;for(int i=0;i<2;i++)Render(i,true);
            reminderStatus.Text="宿舍已切换，等待新宿舍成功查询。";status.Text="已保存："+next.Label;return true;
        }
        void SaveInterval() {
            int old=state.QueryIntervalMinutes;state.QueryIntervalMinutes=(int)intervalInput.Value;
            if(!preview&&!store.Save(state)) {
                state.QueryIntervalMinutes=old;
                status.Text="间隔保存失败，仍使用原来的 "+old+" 分钟；请检查本地文件权限。";return;
            }
            ApplyInterval();
            status.Text="已保存：每 "+state.QueryIntervalMinutes+" 分钟查询。"+(monitor.Checked?"已从现在重新计时。":"自动监测仍处于暂停状态。");
        }
        void SaveThreshold(int index) {
            decimal previous=state.ThresholdFor(index),next=thresholdInputs[index].Value;
            var meter=state.Meters[index];decimal? stored=meter.AlertThreshold;DateTime last=meter.LastAlertUtc;
            meter.AlertThreshold=next;
            if(next!=previous)meter.LastAlertUtc=DateTime.MinValue;
            if(!preview&&!store.Save(state)) {
                meter.AlertThreshold=stored;meter.LastAlertUtc=last;
                status.Text="阈值保存失败，仍使用 "+Protocol.Format(previous)+" 度。";return;
            }
            if(next!=previous&&popup!=null&&!popup.IsDisposed)popup.Close();
            UpdateThresholdText();
            Render(index,true);
            status.Text="已保存："+Protocol.Names[index]+"剩余电量 ≤ "+Protocol.Format(next)+" 度时提醒，将在下次成功查询时判断。";
        }
        void SaveRepeatInterval() {
            int previous=state.RepeatReminderMinutes;state.RepeatReminderMinutes=(int)repeatInput.Value;
            if(!preview&&!store.Save(state)) {
                state.RepeatReminderMinutes=previous;
                status.Text="提醒间隔保存失败，仍使用原来的 "+previous+" 分钟。";return;
            }
            status.Text="已保存：持续低电量每隔至少 "+state.RepeatReminderMinutes+" 分钟再提醒，从上次提醒时间计算。";
        }
        void UpdateThresholdText() {
            string lighting=Protocol.Format(state.ThresholdFor(0)),air=Protocol.Format(state.ThresholdFor(1));
            thresholdInfo.Text="提醒阈值：照明与插座 ≤ "+lighting+" 度 · 空调 ≤ "+air+" 度";
            if(tray!=null)tray.Text="西海岸宿舍电量查询 · 照明≤"+lighting+"度 / 空调≤"+air+"度";
        }
        internal void ApplyInterval() {
            bool active=timer.Enabled;timer.Stop();timer.Interval=QuerySchedule.Milliseconds(state.QueryIntervalMinutes);
            if(active)timer.Start();
        }
        void ChangeStartup() {
            if(updatingStartup)return;
            bool requested=startup.Checked;
            try {
                startupSettings.SetEnabled(requested);
                status.Text=requested?"已开启开机自启动：下次登录 Windows 后在托盘监测。":"已关闭开机自启动，当前监测不受影响。";
            } catch(Exception ex) {
                updatingStartup=true;startup.Checked=!requested;updatingStartup=false;
                status.Text="自启动设置失败："+ex.Message;
            }
        }
        async void StartMonitoring() {
            if(monitoringStarted||exiting)return;
            monitoringStarted=true;timer.Start();await RefreshData();
        }
        internal void PrepareBackgroundStart() {
            startHidden=true;
            if(tray==null)SetUpTray();
            // Creating a handle enables dispatch without showing or activating the form.
            var handle=Handle;BeginInvoke((Action)StartMonitoring);
        }
        internal bool BackgroundMonitoringActive {get{return monitoringStarted&&timer.Enabled&&tray!=null&&tray.Visible;}}
        internal void ExitApplication(){exiting=true;Close();}
        protected override void SetVisibleCore(bool value){base.SetVisibleCore(value&&!startHidden);}
        void FitInitialWindow() {
            if(WindowState!=FormWindowState.Normal)return;
            Rectangle area=Screen.FromControl(this).WorkingArea;
            int margin=Style.Pixels(this,16);
            Size=new Size(Math.Min(Width,area.Width-2*margin),Math.Min(Height,area.Height-2*margin));
            if(Right>area.Right)Left=Math.Max(area.Left,area.Right-Width);
            if(Bottom>area.Bottom)Top=Math.Max(area.Top,area.Bottom-Height);
        }
        public void RefreshResponsiveLayout(){
            foreach(var input in new[]{intervalInput,thresholdInputs[0],thresholdInputs[1],repeatInput})if(input!=null)
                input.Width=Math.Max(Style.Pixels(this,100),TextRenderer.MeasureText(input.Maximum.ToString("F"+input.DecimalPlaces),input.Font).Width+Style.Pixels(this,30));
            if(meterGrid!=null)meterGrid.Reflow();content.PerformLayout();viewport.PerformLayout();
        }
        public void SetPreviewFailure(){description[0].Text="查询失败 · 请检查校园网";description[1].Text="查询失败 · 保留上次读数";status.Text="无法连接：请检查校园网认证、代理或 VPN。 自动监测已暂停。 本次本地记录保存失败。";reminderStatus.Text="照明与插座：低电量，重复提醒还需约 10080 分钟（上次 11-27 12:00:00）\n空调：低电量，但弹窗显示失败；下次查询重试";refresh.Enabled=false;refresh.Text="正在查询…";}

        void SetUpTray() {
            tray=new NotifyIcon { Icon=trayIcon,Visible=true };UpdateThresholdText();
            var menu=new ContextMenuStrip();
            menu.Items.Add("打开电量窗口",null,delegate {OpenMain();});
            menu.Items.Add("立即刷新",null,async delegate {await RefreshData();});
            var pause=new ToolStripMenuItem("自动监测") { Checked=true,CheckOnClick=true };
            pause.CheckedChanged+=delegate {monitor.Checked=pause.Checked;};monitor.CheckedChanged+=delegate {pause.Checked=monitor.Checked;};menu.Items.Add(pause);
            menu.Items.Add("测试提醒",null,delegate {ShowPopup("这是测试消息，不代表实际电量。",true);});
            menu.Items.Add("退出",null,delegate {ExitApplication();});tray.ContextMenuStrip=menu;
            tray.DoubleClick+=delegate {OpenMain();};
        }
        internal void OpenMain(){startHidden=false;Show();WindowState=FormWindowState.Normal;Activate();}
        void ApplyIcons(){
            var oldApp=appIcon;var oldTray=trayIcon;
            appIcon=AppIcons.Load((int)Math.Round(32*DeviceDpi/96.0));
            trayIcon=AppIcons.Load((int)Math.Round(16*DeviceDpi/96.0));
            Icon=appIcon;if(tray!=null)tray.Icon=trayIcon;
            if(oldApp!=null)oldApp.Dispose();if(oldTray!=null)oldTray.Dispose();
        }
        bool ShowPopup(string message,bool test){
            if(popup!=null&&!popup.IsDisposed)popup.Close();
            popup=new AlertPopup(state.Dorm.Label+"\n"+message,test,OpenMain,Screen.FromControl(this),state.ThresholdFor(0),state.ThresholdFor(1));
            popup.Show();
            popup.Update();
            // WinForms can post Shown asynchronously. Check the actual window
            // visibility after Show rather than relying on that deferred event.
            return popup.Visible&&popup.IsHandleCreated&&!popup.IsDisposed;
        }
        void Render(int index,bool old) {
            var reading=state.Meters[index].Cached;if(reading==null){values[index].Text="— 度";values[index].ForeColor=Style.Muted;description[index].Text=state.Dorm.Has(index)?"等待查询":"未选择此电表";stamps[index].Text="暂无成功查询记录";return;}
            values[index].Text=Protocol.Format(reading.Total)+" 度";
            values[index].ForeColor=old?Style.Muted:(reading.Total<=state.ThresholdFor(index)?Style.Amber:Style.Accent);
            description[index].Text=old?"上次读数 · 等待刷新":reading.PowerState+(reading.Total<=state.ThresholdFor(index)?" · 电量不高于"+Protocol.Format(state.ThresholdFor(index))+"度":"");
            stamps[index].Text=(old?"上次成功：":"查询时间：")+Protocol.Time(reading.QueriedUtc)+"（北京时间）";
        }
        internal async Task RefreshData() {
            if(preview||busy||exiting||selectingDorm)return;
            if(!state.Dorm.Valid()){status.Text="请先选择宿舍，再查询电量。";return;}
            if(utcNow()-lastAttempt<TimeSpan.FromSeconds(10))return;
            busy=true;chooseDorm.Enabled=false;lastAttempt=utcNow();refresh.Enabled=false;refresh.Text="正在查询…";
            status.ForeColor=Style.Accent;status.Text="正在查询所选宿舍，请稍候…";
            queryProgress.Visible=SystemInformation.IsMenuAnimationEnabled;
            for(int i=0;i<2;i++){Render(i,true);if(state.Dorm.Has(i))description[i].Text=state.Meters[i].Cached==null?"正在查询…":"正在查询 · 显示上次读数";}
            int ok=0;var fresh=new Reading[2];
            try {
                for(int i=0;i<2&&!exiting;i++) {
                    int index=i;if(!state.Dorm.Has(i))continue;
                    try {
                        Reading result=await Task.Run(()=>api.Query(index));if(exiting)return;
                        state.Meters[i].Cached=result;Render(i,false);ok++;fresh[i]=result;
                    } catch(Exception) {
                        if(exiting)return;
                        if(state.Dorm.Has(i))description[i].Text=state.Meters[i].Cached==null?"查询失败 · 请检查校园网":"查询失败 · 保留上次读数";
                        values[i].ForeColor=Style.Muted;
                    }
                }
                // Apply the latest saved threshold after both awaits, so changing
                // settings during a query cannot deliver an alert for the old value.
                for(int i=0;i<2;i++)if(fresh[i]!=null)Render(i,false);
                var delivery=AlertDelivery.Process(state,fresh,utcNow(),presentAlert);
                reminderStatus.Text="照明与插座："+delivery.Status[0]+"\n空调："+delivery.Status[1];
                reminderStatus.ForeColor=delivery.Error==null?Style.Muted:Style.Amber;
                bool stored=store.Save(state);
                store.RecordCheck(state,fresh,delivery,utcNow(),!Visible);
                int expected=(state.Dorm.Has(0)?1:0)+(state.Dorm.Has(1)?1:0);
                status.ForeColor=ok==expected?Style.Muted:Style.Amber;
                status.Text=(ok==expected?"已更新所选宿舍电量。":ok==1?"部分更新：一块电表查询失败。":"无法连接：请检查校园网认证、代理或 VPN。")+(monitor.Checked?" 按每 "+state.QueryIntervalMinutes+" 分钟的间隔继续查询。":" 自动监测已暂停。")+(!stored?" 本次本地记录保存失败。":"");
            } finally {if(!exiting){busy=false;queryProgress.Visible=false;chooseDorm.Enabled=true;refresh.Enabled=true;refresh.Text="立即刷新";}}
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            if(!preview&&!exiting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();return;}
            exiting=true;timer.Stop();timer.Dispose();api.Dispose();
            if(popup!=null&&!popup.IsDisposed)popup.Close();if(tray!=null){tray.Visible=false;tray.Dispose();}
            base.OnFormClosing(e);
        }
        protected override void OnFormClosed(FormClosedEventArgs e){base.OnFormClosed(e);if(appIcon!=null)appIcon.Dispose();if(trayIcon!=null)trayIcon.Dispose();}
    }
}
