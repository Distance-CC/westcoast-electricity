using System;
using System.Drawing;

namespace Haiyuan {
    public static class AppIcons {
        public static Icon Load(int size) {
            using(var stream=typeof(AppIcons).Assembly.GetManifestResourceStream("Haiyuan.lightning.ico")) {
                if(stream==null)throw new InvalidOperationException("缺少应用图标资源");
                using(var icon=new Icon(stream,new Size(size,size)))return (Icon)icon.Clone();
            }
        }
    }
}
