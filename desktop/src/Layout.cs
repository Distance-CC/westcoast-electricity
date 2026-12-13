using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Haiyuan {
    public static class Style {
        public static readonly Color Ink=Color.FromArgb(29,29,48), Muted=Color.FromArgb(86,85,112),
            Accent=Color.FromArgb(78,57,185), Amber=Color.FromArgb(137,73,16),
            Background=Color.FromArgb(245,244,251), Line=Color.FromArgb(224,220,239),
            Tint=Color.FromArgb(238,233,255), HeroText=Color.FromArgb(232,224,255);
        public static Label Text(string text,float size,Color color,bool bold) {
            return new Label { Text=text,AutoSize=true,Dock=DockStyle.Fill,Margin=Padding.Empty,
                Font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular),
                ForeColor=color,BackColor=Color.Transparent,UseMnemonic=false };
        }
        public static Button Button(string text,EventHandler click,bool primary) {
            var b=new SurfaceButton(primary) { Text=text,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
                MinimumSize=new Size(100,40),Padding=new Padding(13,6,13,6),Margin=new Padding(0,0,10,5),
                FlatStyle=FlatStyle.Flat,Font=new Font("Microsoft YaHei UI",10.5f),
                Cursor=Cursors.Hand,UseVisualStyleBackColor=false,UseMnemonic=false };
            b.Click+=click;
            return b;
        }
        internal static GraphicsPath Round(RectangleF area,int radius) {
            float d=Math.Min(radius*2,Math.Min(area.Width,area.Height));
            var path=new GraphicsPath();
            if(d<=0)return path;
            path.AddArc(area.Left,area.Top,d,d,180,90);
            path.AddArc(area.Right-d,area.Top,d,d,270,90);
            path.AddArc(area.Right-d,area.Bottom-d,d,d,0,90);
            path.AddArc(area.Left,area.Bottom-d,d,d,90,90);
            path.CloseFigure();
            return path;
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
                WrapContents=true,FlowDirection=FlowDirection.LeftToRight,Margin=Padding.Empty,
                Padding=Padding.Empty,BackColor=Color.Transparent };
        }
        public static int Pixels(Control control,int logical){return (int)Math.Round(logical*control.DeviceDpi/96.0);}
    }

    internal sealed class SurfaceButton : Button {
        readonly bool primary;
        bool hovering,pressed;
        public SurfaceButton(bool primary) {
            this.primary=primary;
            SetStyle(ControlStyles.SupportsTransparentBackColor|ControlStyles.AllPaintingInWmPaint|
                ControlStyles.OptimizedDoubleBuffer,true);
            BackColor=SystemInformation.HighContrast?SystemColors.ButtonFace:Color.Transparent;
            ForeColor=SystemInformation.HighContrast?SystemColors.ControlText:primary?Color.White:Style.Accent;
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hovering=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovering=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left){pressed=true;Invalidate();}}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Invalidate();}
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);pressed=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e) {
            if(SystemInformation.HighContrast){base.OnPaint(e);return;}
            base.OnPaintBackground(e);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Color fill=primary?Style.Accent:Color.White;
            if(Enabled&&hovering)fill=primary?Color.FromArgb(90,68,202):Style.Tint;
            if(Enabled&&pressed&&hovering)fill=primary?Color.FromArgb(60,42,153):Color.FromArgb(225,215,252);
            if(!Enabled)fill=Color.FromArgb(234,230,244);
            var rect=new RectangleF(0.5f,0.5f,Width-1,Height-1);
            using(var path=Style.Round(rect,Style.Pixels(this,10)))
            using(var brush=new SolidBrush(fill))
            using(var pen=new Pen(Focused&&ShowFocusCues?Style.Accent:Style.Line)) {
                e.Graphics.FillPath(brush,path);
                if(!primary||!Enabled||Focused&&ShowFocusCues)e.Graphics.DrawPath(pen,path);
            }
            Rectangle textArea=Rectangle.Inflate(ClientRectangle,-Style.Pixels(this,5),0);
            TextRenderer.DrawText(e.Graphics,Text,Font,textArea,Enabled?ForeColor:Style.Muted,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-4,-4),
                primary?Color.White:Style.Accent,fill);
        }
    }

    public class Surface : TableLayoutPanel {
        readonly Color fill,border;
        readonly bool hero;
        internal Surface(bool hero=false) {
            this.hero=hero;
            fill=hero?Color.FromArgb(42,30,91):Color.White;
            border=hero?Color.FromArgb(71,47,155):Style.Line;
            SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
            BackColor=Style.Background;
            AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;Dock=DockStyle.Fill;
            Padding=new Padding(20,16,20,16);
        }
        protected override void OnPaintBackground(PaintEventArgs e) {
            base.OnPaintBackground(e);
            if(Width<=1||Height<=1)return;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Style.Round(new RectangleF(0.5f,0.5f,Width-1,Height-1),Style.Pixels(this,16)))
            using(Brush brush=hero?(Brush)new LinearGradientBrush(ClientRectangle,fill,
                Color.FromArgb(73,51,151),LinearGradientMode.ForwardDiagonal):new SolidBrush(fill))
            using(var pen=new Pen(border)) {
                e.Graphics.FillPath(brush,path);
                e.Graphics.DrawPath(pen,path);
            }
        }
    }

    internal sealed class MeterGrid : TableLayoutPanel {
        readonly MeterCard first,second;
        bool stacked,layingOut;
        public MeterGrid(MeterCard first,MeterCard second) {
            this.first=first;this.second=second;
            ColumnCount=2;RowCount=1;AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;Dock=DockStyle.Fill;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            RowStyles.Add(new RowStyle(SizeType.AutoSize));
            first.Margin=new Padding(0,0,5,0);second.Margin=new Padding(5,0,0,0);
            Controls.Add(first,0,0);Controls.Add(second,1,0);
        }
        protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);Reflow();}
        public void Reflow() {
            if(layingOut||first==null||second==null||Width<2)return;
            int minimum=Math.Max(Style.Pixels(this,220),TextRenderer.MeasureText("00000.000 度",first.Value.Font).Width+first.Padding.Horizontal);
            bool stack=Width/2<minimum;
            if(stack==stacked)return;
            layingOut=true;SuspendLayout();stacked=stack;
            if(stack) {
                RowCount=2;
                SetColumnSpan(first,2);
                SetCellPosition(second,new TableLayoutPanelCellPosition(0,1));
                SetColumnSpan(second,2);
            } else {
                SetColumnSpan(first,1);SetColumnSpan(second,1);
                SetCellPosition(second,new TableLayoutPanelCellPosition(1,0));RowCount=1;
            }
            first.Margin=stack?Padding.Empty:new Padding(0,0,Style.Pixels(this,6),0);
            second.Margin=stack?new Padding(0,Style.Pixels(this,10),0,0):new Padding(Style.Pixels(this,6),0,0,0);
            ResumeLayout(true);layingOut=false;
        }
    }

    public sealed class MeterCard : Surface {
        public readonly Label Heading,Value,Description,Stamp;
        public MeterCard(string name) {
            SuspendLayout();AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;Dock=DockStyle.Fill;
            Padding=new Padding(18,15,18,15);Margin=Padding.Empty;
            ColumnCount=1;ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            Heading=Style.Text(name,13,Style.Ink,true);Heading.TextAlign=ContentAlignment.MiddleLeft;
            Value=Style.Text("— 度",28,Style.Accent,true);
            Description=Style.Text("等待查询",10,Style.Muted,false);
            Stamp=Style.Text("暂无成功查询记录",9,Style.Muted,false);
            Style.Add(this,Heading,0);Style.Add(this,Value,4);
            Style.Add(this,Description,5);Style.Add(this,Stamp,5);
            ResumeLayout(true);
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
            body=new Surface {Dock=DockStyle.Top,ColumnCount=1,Padding=new Padding(22,18,22,18)};
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Controls.Add(body);
            Style.Add(body,Style.Text(test?"测试提醒":"宿舍电量不足",14,Style.Ink,true),0);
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
