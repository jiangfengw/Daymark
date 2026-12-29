using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Daymark
{
    // The current user's normal Startup shortcut is the only source of truth.
    internal sealed class StartupLink
    {
        internal string FilePath { get; private set; }
        readonly string target;

        internal StartupLink(string directory,string executable)
        {
            if(!Path.IsPathRooted(directory) || !Path.IsPathRooted(executable))
                throw new ArgumentException("无法确定启动目录。");
            FilePath=Path.Combine(Path.GetFullPath(directory),"日序.lnk");
            target=Path.GetFullPath(executable);
        }

        internal static StartupLink Current()
        {
            string dir=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            return String.IsNullOrEmpty(dir)?null:new StartupLink(dir,typeof(StartupLink).Assembly.Location);
        }
        static void Release(object obj)
        {
            if(obj!=null && Marshal.IsComObject(obj)) Marshal.ReleaseComObject(obj);
        }
        internal int Read()
        {
            if(!File.Exists(FilePath)) return 0;
            object shell=null, shortcut=null;
            try
            {
                if((File.GetAttributes(FilePath)&FileAttributes.ReparsePoint)==0)
                {
                    shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
                    shortcut=((dynamic)shell).CreateShortcut(FilePath);
                    string path=((dynamic)shortcut).TargetPath;
                    string args=((dynamic)shortcut).Arguments;
                    if(String.Equals(path,target,StringComparison.OrdinalIgnoreCase))
                    {
                        if(args=="--startup --tray") return 2;
                        if(args=="--startup" || args=="") return 1;
                    }
                }
                throw new InvalidOperationException("启动目录里已有其他同名快捷方式。");
            }
            catch(COMException ex) { throw new InvalidOperationException("无法读取启动快捷方式。",ex); }
            finally { Release(shortcut); Release(shell); }
        }
        internal void Set(int mode)
        {
            if(mode<0 || mode>2) throw new ArgumentOutOfRangeException("mode");
            int old=Read();
            if(mode==old) return;
            if(mode==0) { File.Delete(FilePath);return; }
            if(!File.Exists(target)) throw new FileNotFoundException("找不到日序的程序文件。");
            string temp=Path.Combine(Path.GetDirectoryName(FilePath),"Daymark-"+Guid.NewGuid().ToString("N")+".lnk");
            object shell=null, shortcut=null;
            try
            {
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
                shortcut=((dynamic)shell).CreateShortcut(temp);
                dynamic link=shortcut;
                link.TargetPath=target;
                link.WorkingDirectory=Path.GetDirectoryName(target);
                link.Arguments=mode==2?"--startup --tray":"--startup";
                link.Description="日序 · Daymark";
                link.WindowStyle=1;
                link.Save();
                if(old==0) File.Move(temp,FilePath);
                else File.Replace(temp,FilePath,null);
            }
            finally
            {
                Release(shortcut); Release(shell);
                if(File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
