using System;
using System.IO;

namespace Daymark
{
    internal static class StartupTest
    {
        static void Check(bool ok, string name)
        {
            if(!ok) throw new Exception(name);
            Console.WriteLine("PASS " + name);
        }

        static void CheckConflict(StartupLink link, int mode, string original)
        {
            bool rejected=false;
            try { link.Set(mode); }
            catch(InvalidOperationException) { rejected=true; }
            Check(rejected && File.Exists(link.FilePath) && File.ReadAllText(link.FilePath)==original,
                "foreign file protected on Set(" + mode + ")");
        }

        [STAThread]
        static int Main()
        {
            string dir=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"Daymark 自启测试 "+Guid.NewGuid().ToString("N")));
            string exe=typeof(StartupTest).Assembly.Location;
            string file=null;
            try
            {
                Directory.CreateDirectory(dir);
                var link=new StartupLink(dir,exe);
                string path=Path.GetFullPath(link.FilePath);
                Check(String.Equals(Path.GetDirectoryName(path),dir,StringComparison.OrdinalIgnoreCase) &&
                      String.Equals(Path.GetExtension(path),".lnk",StringComparison.OrdinalIgnoreCase),
                      "shortcut stays in the isolated temporary directory");
                file=path;
                Check(link.Read()==0 && !File.Exists(file),"initially off");
                foreach(int mode in new[]{0,1,1,2,2,1,0,0,2,0})
                {
                    link.Set(mode);
                    var reopened=new StartupLink(dir,exe);
                    Check(File.Exists(file)==(mode!=0) && reopened.Read()==mode,
                        "persisted startup mode " + mode);
                }

                const string original="Unrelated file. Do not overwrite or delete.";
                File.WriteAllText(file,original);
                try { Check(link.Read()==0,"foreign file is not enabled"); }
                catch(InvalidOperationException) { Console.WriteLine("PASS foreign file detected"); }
                Check(File.ReadAllText(file)==original,"reading preserves foreign file");
                CheckConflict(link,1,original);
                CheckConflict(link,0,original);
                return 0;
            }
            catch(Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
            finally
            {
                if(file!=null && File.Exists(file)) File.Delete(file);
                if(Directory.Exists(dir)) Directory.Delete(dir);
            }
        }
    }
}
