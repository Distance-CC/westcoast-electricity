using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Haiyuan {
    public static class Style {
        public static readonly Color Ink=Color.FromArgb(21,47,59), Muted=Color.FromArgb(91,112,122), Green=Color.FromArgb(6,121,107), Amber=Color.FromArgb(155,91,16), Background=Color.FromArgb(243,246,248);
        public static Label Text(string text,float size,Color color,bool bold) {
            return new Label { Text=text,AutoSize=true,Dock=DockStyle.Fill,Margin=Padding.Empty,
                Font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular),
                ForeColor=color,BackColor=Color.Transparent,UseMnemonic=false };
        }
        public static Button Button(string text,EventHandler click,bool primary) {
            var b=new Button { Text=text,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
                MinimumSize=new Size(124,42),Padding=new Padding(16,8,16,8),Margin=new Padding(0,0,14,8),
                FlatStyle=FlatStyle.Flat,BackColor=primary?Green:Color.White,ForeColor=primary?Color.White:Green,
                Font=new Font("Microsoft YaHei UI",10.5f),Cursor=Cursors.Hand,UseVisualStyleBackColor=false };
            b.FlatAppearance.BorderSize=0;b.Click+=click;
            b.EnabledChanged+=delegate {b.BackColor=b.Enabled?(primary?Green:Color.White):Color.FromArgb(224,230,233);};
            return b;
        }
        public static TableLayoutPanel Column() {
            var panel=new TableLayoutPanel { ColumnCount=1,RowCount=0,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
                Dock=DockStyle.Top,Margin=Padding.Empty,Padding=Padding.Empty,GrowStyle=TableLayoutPanelGrowStyle.AddRows };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));return panel;
        }
        public static void Add(TableLayoutPanel column,Control child,int gap) {
            int row=column.RowCount++;column.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            child.Margin=new Padding(0,gap,0,0);column.Controls.Add(child,0,row);
        }
        public static FlowLayoutPanel Flow() {
            return new FlowLayoutPanel { AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Fill,
                WrapContents=true,FlowDirection=FlowDirection.LeftToRight,Margin=Padding.Empty,Padding=Padding.Empty };
        }
        public static int Pixels(Control control,int logical){return (int)Math.Round(logical*control.DeviceDpi/96.0);}
    }

    // A pair of columns when there is room; stack automatically for narrow windows or large text.
    public sealed class MeterCard : TableLayoutPanel {
        public readonly Label Heading,Value,Description,Stamp;
        bool stacked,arranging;
        public MeterCard(string name) {
            SuspendLayout();AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;Dock=DockStyle.Fill;
            BackColor=Color.White;Padding=new Padding(18);Margin=Padding.Empty;
            ColumnCount=2;RowCount=3;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            for(int i=0;i<4;i++)RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Heading=Style.Text(name,13,Style.Ink,true);Heading.TextAlign=ContentAlignment.MiddleLeft;
            Value=Style.Text("— 度",27,Style.Ink,true);Value.TextAlign=ContentAlignment.MiddleRight;
            Description=Style.Text("等待查询",10,Style.Muted,false);Description.Margin=new Padding(0,8,0,0);
            Stamp=Style.Text("暂无成功查询记录",9,Style.Muted,false);Stamp.Margin=new Padding(0,8,0,0);
            Controls.Add(Heading,0,0);Controls.Add(Value,1,0);Controls.Add(Description,0,1);Controls.Add(Stamp,0,2);
            SetColumnSpan(Description,2);SetColumnSpan(Stamp,2);
            Value.TextChanged+=delegate {Reflow();};ResumeLayout(true);
        }
        protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);Reflow();}
        public void Reflow() {
            if(arranging||Heading==null||Value==null||ClientSize.Width<1)return;
            int usable=ClientSize.Width-Padding.Horizontal;
            int widest=Math.Max(Heading.GetPreferredSize(Size.Empty).Width,Value.GetPreferredSize(Size.Empty).Width);
            bool stack=usable/2 < widest+8;
            if(stacked==stack)return;
            arranging=true;SuspendLayout();stacked=stack;
            SetColumnSpan(Heading,stack?2:1);SetColumnSpan(Value,stack?2:1);
            SetCellPosition(Value,new TableLayoutPanelCellPosition(stack?0:1,stack?1:0));
            SetCellPosition(Description,new TableLayoutPanelCellPosition(0,stack?2:1));
            SetCellPosition(Stamp,new TableLayoutPanelCellPosition(0,stack?3:2));
            Value.TextAlign=stack?ContentAlignment.MiddleLeft:ContentAlignment.MiddleRight;
            RowCount=stack?4:3;RowStyles.Clear();
            for(int i=0;i<RowCount;i++)RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ResumeLayout(true);arranging=false;
        }
    }

    public sealed class AlertPopup : Form {
        readonly Timer timer=new Timer();
        readonly TableLayoutPanel body;
        readonly string targetScreen;
        bool fitting;
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p=base.CreateParams;p.ExStyle|=0x08000000|0x00000080;return p; } }
        public AlertPopup(string message,bool test,Action open,Screen screen=null,decimal threshold=Rules.DefaultThreshold,decimal? airThreshold=null) {
            SuspendLayout();AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            Font=new Font("Microsoft YaHei UI",10);ClientSize=new Size(420,230);FormBorderStyle=FormBorderStyle.None;
            ShowInTaskbar=false;TopMost=true;BackColor=Color.White;StartPosition=FormStartPosition.Manual;
            targetScreen=(screen??Screen.PrimaryScreen).DeviceName;
            var initial=TargetArea();Location=new Point(initial.Right-Width-18,initial.Bottom-Height-18);
            body=Style.Column();body.Padding=new Padding(22,18,22,18);Controls.Add(body);
            Style.Add(body,Style.Text(test?"西海岸电量查询 · 测试":"西海岸电量查询",14,Style.Ink,true),0);
            Style.Add(body,Style.Text("照明与插座 ≤ "+Protocol.Format(threshold)+" 度 · 空调 ≤ "+Protocol.Format(airThreshold??threshold)+" 度",10,Style.Muted,false),8);
            Style.Add(body,Style.Text(message,12,Style.Amber,true),12);
            var actions=Style.Flow();
            actions.Controls.Add(Style.Button("查看电量",delegate {if(open!=null)open();Close();},true));
            actions.Controls.Add(Style.Button("知道了",delegate {Close();},false));Style.Add(body,actions,16);
            timer.Interval=20000;timer.Tick+=delegate {Close();};
            body.SizeChanged+=delegate {FitContent();};
            Shown+=delegate {FitContent();timer.Start();};
            DpiChanged+=delegate {BeginInvoke((Action)delegate {FitContent();});};
            FormClosed+=delegate {timer.Dispose();};ResumeLayout(true);
        }
        Rectangle TargetArea(){return (Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==targetScreen)??Screen.PrimaryScreen).WorkingArea;}
        void FitContent() {
            if(fitting||body==null||!IsHandleCreated)return;
            fitting=true;
            Rectangle area=TargetArea();int margin=Style.Pixels(this,16);
            int w=Math.Min(ClientSize.Width,Math.Max(200,area.Width-2*margin));
            int h=Math.Min(body.GetPreferredSize(new Size(w,0)).Height,Math.Max(100,area.Height-2*margin));
            ClientSize=new Size(w,h);AutoScroll=body.Height>h;
            if(Visible)Location=AnchorWithin(area,Size,margin);
            fitting=false;
        }
        public static Point AnchorWithin(Rectangle area,Size window,int margin) {
            return new Point(Math.Max(area.Left,area.Right-window.Width-margin),Math.Max(area.Top,area.Bottom-window.Height-margin));
        }
        public void RefreshLayoutForTest(){body.PerformLayout();FitContent();}
    }
}
