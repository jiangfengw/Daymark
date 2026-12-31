using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;

#if OLD_FIXTURE || NEW_FIXTURE
[assembly: AssemblyProduct("Daymark")]
#if OLD_FIXTURE
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyInformationalVersion("1.0.0")]
#else
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]
[assembly: AssemblyInformationalVersion("1.1.0")]
#endif

// Only the separately compiled fixtures replace the error dialog. Never block CI.
namespace System.Windows
{
    enum MessageBoxButton { OK }
    enum MessageBoxImage { Warning }
    static class MessageBox
    {
        public static void Show(string message,string title,MessageBoxButton buttons,MessageBoxImage image)
        {
            File.WriteAllText("warning",message);
        }
    }
}
#endif

namespace Daymark
{
    internal static class UpdateInstallTest
    {
        static string Hash(string file)
        {
            using(var input=File.OpenRead(file))
            using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
        }

#if OLD_FIXTURE || NEW_FIXTURE
        // Each role uses the production updater, without loading a real account or UI.
        static int Main(string[] args)
        {
            try {
                if(args[0]==UpdateInstall.InstallFlag) {
                    int result=UpdateInstall.Apply(args);
                    File.WriteAllText("installer",result.ToString());
                    return result;
                }
                if(args[0]==UpdateInstall.ReadyFlag) {
                    if(File.Exists("fail-start")) return 42;
                    UpdateInstall.Confirm(args[1]);
                    for(int i=0;i<100 && File.Exists(UpdateInstall.Candidate(args[1]));i++) Thread.Sleep(100);
                }
                else if(args[0]=="prepare") {
                    string file=UpdateInstall.Candidate(args[1]);
                    File.Copy("new.exe",file);
                    UpdateInstall.Start(args[1],new UpdateRelease(new Version(1,1,0),Hash(file),new FileInfo(file).Length));
                    return 0;
                }
                else if(args[0]!="--startup") return 43;
                File.WriteAllText("launched",UpdateInstall.Current.ToString(3));
                return 0;
            }
            catch(Exception ex) {
                File.WriteAllText("unexpected",ex.ToString());
                return 1;
            }
        }
#else
        static void Require(bool ok,string detail)
        {
            if(!ok) throw new Exception("Update installer: "+detail);
        }

        static void Run(string exe,string arguments,string workingDirectory)
        {
            using(var process=Process.Start(new ProcessStartInfo(exe,arguments) {
                WorkingDirectory=workingDirectory, UseShellExecute=false, CreateNoWindow=true
            })) Require(process.WaitForExit(30000) && process.ExitCode==0,"fixture failed: "+exe);
        }

        static void Compile(string path,string symbol)
        {
            string compiler=Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(),"csc.exe");
            Run(compiler,"/nologo /langversion:5 /codepage:65001 /target:winexe /r:System.Web.Extensions.dll"+
                " /define:"+symbol+" /out:\""+path+"\" UpdateFeed.cs UpdateInstall.cs tests\\UpdateInstallTest.cs",
                Directory.GetCurrentDirectory());
        }

        static void Exercise(string root,bool fail)
        {
            string dir=Directory.CreateDirectory(Path.Combine(root,fail?"失败":"成功")).FullName;
            string target=Path.Combine(dir,"日序 Daymark.exe"), next=Path.Combine(dir,"new.exe");
            File.Copy(Path.Combine(root,"old.exe"),target);
            File.Copy(Path.Combine(root,"new.exe"),next);
            string expected=Hash(fail?target:next);
            string data=Path.Combine(dir,"data.json"), previous=data+".bak";
            File.WriteAllText(data,"{\"Items\":[],\"Dark\":true}");
            File.WriteAllText(previous,"{\"Items\":[]}");
            string currentHash=Hash(data), backupHash=Hash(previous);
            if(fail) File.WriteAllText(Path.Combine(dir,"fail-start"),"");
            string id=Guid.NewGuid().ToString("N");
            Run(target,"prepare "+id,dir);
            string installer=Path.Combine(dir,"installer"), launched=Path.Combine(dir,"launched");
            for(int i=0;i<450 && (!File.Exists(installer) || !File.Exists(launched));i++) Thread.Sleep(100);
            Thread.Sleep(100);
            Require(File.ReadAllText(installer)==(fail?"1":"0"),"installer result");
            Require(File.ReadAllText(launched)==(fail?"1.0.0":"1.1.0"),"restarted expected version");
            Require(File.Exists(Path.Combine(dir,"warning"))==fail,"failure notification");
            Require(Hash(target)==expected && !File.Exists(Path.Combine(dir,"unexpected")),"program at original path");
            Require(Hash(data)==currentHash && Hash(previous)==backupHash,"data and backup unchanged");
            Require(Directory.GetFiles(dir,"*.tmp").Length==0 && Directory.GetFiles(dir,"*.bak").Length==1,
                "no pending replacement");
            if(!fail) Require(Directory.GetFiles(dir,"*.update.exe").Length==0,"helper cleanup");
        }

        static void Main()
        {
            Require(UpdateInstall.Apply(new string[0])!=0,"missing arguments");
            Require(UpdateInstall.Apply(new []{UpdateInstall.InstallFlag,"1","../bad","00"})!=0,"invalid id");
            Require(UpdateInstall.Apply(new []{UpdateInstall.InstallFlag,"1",Guid.NewGuid().ToString("N"),"00"})!=0,
                "helper must match its own filename");
            string root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"更新 "+Guid.NewGuid().ToString("N"))).FullName;
            try {
                string before=Path.Combine(root,"old.exe"), after=Path.Combine(root,"new.exe"), backup=before+".bak";
                File.WriteAllText(before,"old");
                File.WriteAllText(after,"new");
                try {
                    UpdateInstall.ReplaceAndRestart(after,before,backup,delegate {
                        Require(File.ReadAllText(backup)=="old" && File.ReadAllText(before)=="new","backup during restart");
                        throw new InvalidOperationException("simulated launch error");
                    });
                    throw new Exception("launch failure not reported");
                }
                catch(InvalidOperationException) { }
                Require(File.ReadAllText(before)=="old" && !File.Exists(backup),"restore on launch error");
                Compile(before,"OLD_FIXTURE");
                Compile(after,"NEW_FIXTURE");
                Exercise(root,false);
                Exercise(root,true);
            }
            finally {
                for(int retry=0;;retry++) {
                    try { Directory.Delete(root,true);break; }
                    catch(IOException) { if(retry==20) throw; Thread.Sleep(100); }
                }
            }
            Console.WriteLine("PASS update handoff, restart, cleanup, rollback, settings and data preservation");
        }
#endif
    }
}
