using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Haiyuan {
    // Rendering harness: changes only these invisible test windows, never OS display settings.
    public static class LayoutTests {
        [DllImport("user32.dll")] static extern IntPtr GetThreadDpiAwarenessContext();
        [DllImport("user32.dll")] static extern bool AreDpiAwarenessContextsEqual(IntPtr a,IntPtr b);
        static readonly List<object> Results=new List<object>();
        static readonly List<string> Errors=new List<string>();
        public static object RuntimeInfo(Form form) {
            bool pmv2=false;
            try{pmv2=AreDpiAwarenessContextsEqual(GetThreadDpiAwarenessContext(),new IntPtr(-4));}catch(EntryPointNotFoundException){}
            using(var g=form.CreateGraphics())return new { deviceDpi=form.DeviceDpi, graphicsDpi=g.DpiX, perMonitorV2=pmv2,
                os=Environment.OSVersion.ToString(),framework=Environment.Version.ToString(),clientWidth=form.ClientSize.Width,clientHeight=form.ClientSize.Height };
        }
        static IEnumerable<Control> Walk(Control root){yield return root;foreach(Control c in root.Controls)foreach(Control child in Walk(c))yield return child;}
        static void Ready(Form form){form.Opacity=0;form.ShowInTaskbar=false;form.Show();Application.DoEvents();form.PerformLayout();Application.DoEvents();}
        static void ScaleTo(Form form,int dpi,float textScale,int logicalWidth,int logicalHeight) {
            int original=form.DeviceDpi;var points=new Dictionary<Control,float>();
            foreach(Control c in Walk(form))points[c]=c.Font.SizeInPoints;
            form.SuspendLayout();form.AutoScaleMode=AutoScaleMode.None;
            form.Scale(new SizeF((float)dpi/original,(float)dpi/original));
            // Explicit pixel fonts exercise the same text sizes without changing monitor DPI.
            foreach(var pair in points)pair.Key.Font=new Font(pair.Key.Font.FontFamily,pair.Value*dpi/72f*textScale,pair.Key.Font.Style,GraphicsUnit.Pixel);
            form.MinimumSize=Size.Empty;form.ActiveControl=null;
            form.ClientSize=new Size((int)Math.Round(logicalWidth*dpi/96f),(int)Math.Round(logicalHeight*dpi/96f));
            form.ResumeLayout(true);Application.DoEvents();
            var main=form as MainForm;if(main!=null)main.RefreshResponsiveLayout();
            var popup=form as AlertPopup;if(popup!=null)popup.RefreshLayoutForTest();
            Application.DoEvents();form.PerformLayout();Application.DoEvents();
        }
        static void Verify(Form form,string name) {
            int count=0;var local=new List<string>();
            foreach(Control c in Walk(form)) {
                var label=c as Label;
                if(label!=null && !string.IsNullOrEmpty(label.Text)) {
                    count++;Size wanted=label.GetPreferredSize(new Size(Math.Max(1,label.Width),0));
                    if(label.Height+2<wanted.Height)local.Add("clipped label: "+label.Text+" actual="+label.Size+" preferred="+wanted);
                }
                if(c is Button || c is CheckBox) {
                    count++;Size wanted=c.GetPreferredSize(Size.Empty);
                    if(c.Width+2<wanted.Width || c.Height+2<wanted.Height)local.Add("clipped control: "+c.Text+" actual="+c.Size+" preferred="+wanted);
                }
                if(c.Parent is TableLayoutPanel || c.Parent is FlowLayoutPanel) {
                    if(c.Right>c.Parent.ClientSize.Width-c.Parent.Padding.Right+2)local.Add("horizontal overflow: "+c.Text);
                    if(c.Bottom>c.Parent.ClientSize.Height-c.Parent.Padding.Bottom+2)local.Add("vertical overflow: "+c.Text);
                }
                if(c is TableLayoutPanel || c is FlowLayoutPanel) {
                    for(int i=0;i<c.Controls.Count;i++)for(int j=i+1;j<c.Controls.Count;j++) {
                        var a=c.Controls[i];var b=c.Controls[j];
                        if(a.Visible&&b.Visible&&Rectangle.Intersect(a.Bounds,b.Bounds).Width>1&&Rectangle.Intersect(a.Bounds,b.Bounds).Height>1)
                            local.Add("overlap: "+a.Text+" / "+b.Text);
                    }
                }
            }
            Results.Add(new {scenario=name,controlsChecked=count,errors=local.ToArray(),width=form.Width,height=form.Height});
            foreach(string error in local)Errors.Add(name+": "+error);
        }
        static void Save(Form form,string path){using(var bmp=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bmp,new Rectangle(Point.Empty,form.Size));bmp.Save(path,ImageFormat.Png);}}
        public static void Run(string output) {
            Directory.CreateDirectory(output);object runtime=null;
            foreach(int dpi in new[]{96,120,144,168,192}) {
                using(var form=new MainForm(true)){
                    Ready(form);if(runtime==null)runtime=RuntimeInfo(form);ScaleTo(form,dpi,1,680,710);
                    Verify(form,"main-"+dpi);Save(form,Path.Combine(output,"main-"+dpi+".png"));form.Close();
                }
                using(var form=new AlertPopup("空调剩余 4.744 度\n照明与插座剩余 3.8 度",true,null)){
                    Ready(form);ScaleTo(form,dpi,1,420,240);Verify(form,"popup-"+dpi);Save(form,Path.Combine(output,"popup-"+dpi+".png"));form.Close();
                }
            }
            foreach(float text in new[]{1.25f,1.5f})using(var form=new MainForm(true)){
                Ready(form);form.SetPreviewFailure();ScaleTo(form,144,text,460,440);
                string name="narrow-150dpi-text-"+text.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
                Verify(form,name);Save(form,Path.Combine(output,name+".png"));
                // Exercise live window resizing in both directions, not only initial construction.
                form.ClientSize=new Size(1200,1000);Application.DoEvents();form.RefreshResponsiveLayout();Verify(form,name+"-expanded");
                form.ClientSize=new Size(690,660);Application.DoEvents();form.RefreshResponsiveLayout();Verify(form,name+"-restored");form.Close();
            }
            using(var form=new MainForm(true)){
                Ready(form);form.ActiveControl=null;form.ClientSize=new Size(440,530);form.RefreshResponsiveLayout();Application.DoEvents();
                Verify(form,"native-narrow");Save(form,Path.Combine(output,"native-narrow.png"));
                foreach(Control c in Walk(form))if(c is Button&&c.Text=="使用说明"){
                    var panel=form.Controls[0] as Panel;panel.ScrollControlIntoView(c);Application.DoEvents();
                    if(!panel.RectangleToScreen(panel.ClientRectangle).Contains(c.RectangleToScreen(c.ClientRectangle)))Errors.Add("narrow viewport cannot scroll to action buttons");
                    Save(form,Path.Combine(output,"native-narrow-bottom.png"));break;
                }
                form.Close();
            }
            foreach(int dpi in new[]{96,144,192})using(var form=new DormPicker(Dormitory.Default,true)){
                Ready(form);ScaleTo(form,dpi,1.25f,400,520);Verify(form,"dorm-picker-"+dpi);Save(form,Path.Combine(output,"dorm-picker-"+dpi+".png"));form.Close();
            }
            Point anchored=AlertPopup.AnchorWithin(new Rectangle(-1920,0,1920,1040),new Size(630,360),24);
            if(anchored!=new Point(-654,656))Errors.Add("negative-coordinate monitor popup position");
            var report=new {runtime=runtime,simulation="font sizes and layout metrics scaled inside test windows; OS DPI not modified",scenarios=Results,errors=Errors.ToArray()};
            File.WriteAllText(Path.Combine(output,"layout-report.json"),new JavaScriptSerializer().Serialize(report),Encoding.UTF8);
            if(Errors.Count>0)throw new Exception(string.Join("\n",Errors.ToArray()));
        }
    }
}
