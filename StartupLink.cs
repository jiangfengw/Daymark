using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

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
        // Use the wide-character Shell API. WScript.Shell can convert a link
        // filename through the system code page and lose Chinese characters.
        [ComImport,Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink { }

        [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW
        {
            void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder value,int size,IntPtr data,uint flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder value,int size);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string value);
            void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder value,int size);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string value);
            void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder value,int size);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string value);
            void GetHotkey(out ushort hotkey);
            void SetHotkey(ushort hotkey);
            void GetShowCmd(out int command);
            void SetShowCmd(int command);
            void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder value,int size,out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string value,int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string value,uint reserved);
            void Resolve(IntPtr window,uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string value);
        }
        internal int Read()
        {
            if(!File.Exists(FilePath)) return 0;
            var link=(IShellLinkW)new ShellLink();
            try
            {
                if((File.GetAttributes(FilePath)&FileAttributes.ReparsePoint)==0)
                {
                    ((IPersistFile)link).Load(FilePath,0);
                    var path=new StringBuilder(32768);
                    var parameters=new StringBuilder(32768);
                    link.GetPath(path,path.Capacity,IntPtr.Zero,4);
                    link.GetArguments(parameters,parameters.Capacity);
                    string args=parameters.ToString();
                    if(String.Equals(path.ToString(),target,StringComparison.OrdinalIgnoreCase))
                    {
                        if(args=="--startup --tray") return 2;
                        if(args=="--startup" || args=="") return 1;
                    }
                }
                throw new InvalidOperationException("启动目录里已有其他同名快捷方式。");
            }
            catch(COMException ex) { throw new InvalidOperationException("无法读取启动快捷方式。",ex); }
            finally { Marshal.ReleaseComObject(link); }
        }
        internal void Set(int mode)
        {
            if(mode<0 || mode>2) throw new ArgumentOutOfRangeException("mode");
            int old=Read();
            if(mode==old) return;
            if(mode==0) { File.Delete(FilePath);return; }
            if(!File.Exists(target)) throw new FileNotFoundException("找不到日序的程序文件。");
            string temp=Path.Combine(Path.GetDirectoryName(FilePath),"Daymark-"+Guid.NewGuid().ToString("N")+".lnk");
            var link=(IShellLinkW)new ShellLink();
            try
            {
                link.SetPath(target);
                link.SetWorkingDirectory(Path.GetDirectoryName(target));
                link.SetArguments(mode==2?"--startup --tray":"--startup");
                link.SetDescription("日序 · Daymark");
                link.SetShowCmd(1);
                ((IPersistFile)link).Save(temp,true);
                if(old==0) File.Move(temp,FilePath);
                else File.Replace(temp,FilePath,null);
            }
            finally
            {
                Marshal.ReleaseComObject(link);
                if(File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
