using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace Haiyuan {
    // Load the embedded configuration before any WinForms initialization. The user
    // distributes only the EXE; no adjacent .config, DLL or icon file is required.
    static class Bootstrap {
        [STAThread] static int Main(string[] args) {
            string folder=null;AppDomain domain=null;
            try {
                folder=Path.Combine(Path.GetTempPath(),"HaiyuanElectricity-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                string configuration=Path.Combine(folder,"application.config");
                var assembly=Assembly.GetExecutingAssembly();
                using(var input=assembly.GetManifestResourceStream("Haiyuan.app.config"))
                using(var output=new FileStream(configuration,FileMode.CreateNew,FileAccess.Write,FileShare.Read)) {
                    if(input==null)throw new InvalidOperationException("内置配置缺失。");
                    input.CopyTo(output);
                }
                var setup=new AppDomainSetup {
                    ApplicationBase=Path.GetDirectoryName(assembly.Location),
                    ConfigurationFile=configuration,TargetFrameworkName=".NETFramework,Version=v4.8"
                };
                domain=AppDomain.CreateDomain("Haiyuan.UI",null,setup);
                var host=(RuntimeHost)domain.CreateInstanceFromAndUnwrap(assembly.Location,typeof(RuntimeHost).FullName);
                return host.Run(args);
            } catch(Exception ex) {
                if(args.Length>1)File.WriteAllText(args[1]+".error.txt",ex.ToString(),Encoding.UTF8);
                else MessageBox.Show("程序无法启动："+ex.Message,"西海岸宿舍电量查询");
                return 1;
            } finally {
                if(domain!=null)AppDomain.Unload(domain);
                if(folder!=null)try{File.Delete(Path.Combine(folder,"application.config"));Directory.Delete(folder);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
    }
    public sealed class RuntimeHost : MarshalByRefObject {
        public int Run(string[] args){return Program.Run(args);}
        public override object InitializeLifetimeService(){return null;}
    }
    sealed class BackgroundContext : ApplicationContext {
        public BackgroundContext(MainForm form){MainForm=form;form.PrepareBackgroundStart();}
    }
}
