using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;

namespace Daymark
{
    // A verified copy of the new program runs beside the old EXE. The target
    // comes only from our own filename and must match the running parent.
    internal static class UpdateInstall
    {
        internal static readonly string Executable=Assembly.GetExecutingAssembly().Location;
        internal static readonly Version Current=Assembly.GetExecutingAssembly().GetName().Version;
        internal const string InstallFlag="--daymark-install";
        internal const string ReadyFlag="--daymark-restarted";

        static string EventName(string id,string phase) {return @"Local\Daymark.Update."+id+"."+phase;}
        static string Suffix(string id) {return "."+id+".update.exe";}
        internal static string Candidate(string id) {return Executable+Suffix(id);}
        static bool ValidId(string id)
        {
            Guid parsed;
            return Guid.TryParseExact(id,"N",out parsed);
        }
        static bool PlainFile(string path)
        {
            return File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
        }
        internal static void Discard(string path)
        {
            try { if(PlainFile(path)) File.Delete(path); }
            catch(IOException) { }
            catch(UnauthorizedAccessException) { }
        }
        static Process Launch(string file,string args)
        {
            var process=Process.Start(new ProcessStartInfo(file,args) {
                UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(file)
            });
            if(process==null) throw new IOException("未能启动日序。");
            return process;
        }

        internal static void Start(string id,UpdateRelease release)
        {
            if(!ValidId(id) || release.Version<=new Version(Current.ToString(3)) ||
               !PlainFile(Executable) || !PlainFile(Candidate(id)))
                throw new InvalidDataException();
            using(var prepared=new EventWaitHandle(false,EventResetMode.ManualReset,EventName(id,"prepared")))
            using(var guard=new FileStream(Candidate(id),FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                UpdateFeed.Verify(Candidate(id),release.Version,release.Digest);
                string arguments=InstallFlag+" "+Process.GetCurrentProcess().Id+" "+id+" "+release.Digest;
                using(var child=Launch(Candidate(id),arguments))
                {
                    for(int n=0;n<100;n++) {
                        if(prepared.WaitOne(100)) return;
                        if(child.HasExited) break;
                    }
                    throw new IOException("安装程序未能启动。");
                }
            }
        }

        // The app calls this only once the new window and data are ready.
        internal static void Confirm(string id)
        {
            if(!ValidId(id)) return;
            EventWaitHandle ready;
            if(!EventWaitHandle.TryOpenExisting(EventName(id,"running"),out ready)) return;
            using(ready) { ready.Set(); }
            ThreadPool.QueueUserWorkItem(delegate {
                for(int n=0;n<60 && File.Exists(Candidate(id));n++) {
                    Thread.Sleep(250);
                    Discard(Candidate(id));
                }
            });
        }

        static bool Restart(string target,string id)
        {
            using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,EventName(id,"running")))
            using(var child=Launch(target,ReadyFlag+" "+id))
            {
                for(int n=0;n<150;n++) {
                    if(ready.WaitOne(100)) return true;
                    if(child.HasExited) return ready.WaitOne(0);
                }
                // A slow start or modal dialog must never be forcibly closed.
                if(!child.HasExited) throw new TimeoutException();
                return ready.WaitOne(0);
            }
        }

        internal static void ReplaceAndRestart(string source,string target,string backup,Func<bool> restart)
        {
            for(int attempt=0;;attempt++) {
                try {File.Replace(source,target,backup);break;}
                catch(IOException) {
                    if(attempt>=20 || !File.Exists(source) || File.Exists(backup)) throw;
                    Thread.Sleep(150);
                }
            }
            try {
                if(!restart()) throw new IOException("新版没有正常启动。");
            }
            catch(TimeoutException) {throw;}
            catch {
                File.Replace(backup,target,null);
                throw;
            }
            Discard(backup);
        }

        // Run before taking the single-instance mutex or touching user data.
        internal static int Apply(string[] args)
        {
            int pid;
            if(args.Length!=4 || args[0]!=InstallFlag || !Int32.TryParse(args[1],out pid) ||
               !ValidId(args[2]) || !Executable.EndsWith(Suffix(args[2]),StringComparison.Ordinal)) return 1;
            string id=args[2], digest=args[3];
            string target=Executable.Substring(0,Executable.Length-Suffix(id).Length);
            string source=Executable+".tmp", backup=Executable+".bak";
            bool prepared=false;
            try {
                using(var parent=Process.GetProcessById(pid))
                using(var signal=EventWaitHandle.OpenExisting(EventName(id,"prepared"))) {
                    if(!String.Equals(parent.MainModule.FileName,target,StringComparison.OrdinalIgnoreCase) ||
                       !target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) ||
                       !PlainFile(target) || !PlainFile(Executable) || File.Exists(backup)) return 1;
                    var previous=FileVersionInfo.GetVersionInfo(target);
                    if(previous.ProductName!="Daymark" ||
                       new Version(previous.FileMajorPart,previous.FileMinorPart,previous.FileBuildPart)>=new Version(Current.ToString(3)))
                        return 1;
                    File.Copy(Executable,source,false);
                    UpdateFeed.Verify(source,Current,digest);
                    signal.Set();
                    if(!parent.WaitForExit(30000)) return 1;
                    prepared=true;
                }
                UpdateFeed.Verify(source,Current,digest);
                ReplaceAndRestart(source,target,backup,delegate {return Restart(target,id);});
                return 0;
            }
            catch(Exception) {
                if(prepared) {
                    try {
                        if(!File.Exists(backup) && PlainFile(target)) {
                            using(Launch(target,"--startup")) { }
                        }
                    } catch(Exception) { }
                    System.Windows.MessageBox.Show(File.Exists(backup)?
                        "未能确认新版已启动。旧版备份位于\n"+backup:
                        "更新未完成，原来的日序及数据已保留。请稍后重试。",
                        "日序更新",System.Windows.MessageBoxButton.OK,System.Windows.MessageBoxImage.Warning);
                }
                return 1;
            }
            finally { Discard(source); }
        }
    }
}
