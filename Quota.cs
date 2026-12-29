using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using JsonObject = System.Collections.Generic.Dictionary<string, object>;

namespace Daymark
{
    internal sealed class QuotaWindow
    {
        public string Slot;
        public int? Minutes;
        public int Remaining;
        public DateTime? Reset;
    }

    internal static class Quota
    {
        // Only this exception's messages are safe to show in the widget.
        private sealed class QuotaError : InvalidOperationException
        {
            internal QuotaError(string message) : base(message) { }
        }

        public static List<QuotaWindow> Read()
        {
            return Read(CancellationToken.None);
        }

        internal static List<QuotaWindow> Read(CancellationToken stop)
        {
            try
            {
                stop.ThrowIfCancellationRequested();
                string exe = FindCodex();
                if (exe == null) throw new QuotaError("未找到 Codex，请先安装 Codex CLI");
                const string args = "app-server --stdio --disable apps --disable plugins " +
                    "-c mcp_servers={} -c analytics.enabled=false -c features.daemon_auto_start=false";
                return Run(exe, args, 15000, stop);
            }
            catch (OperationCanceledException) { throw; }
            catch (QuotaError) { throw; }
            catch (Exception) { throw new QuotaError("暂时无法读取 Codex 额度，请稍后重试"); }
        }

        // Never search PATH or the working directory for an executable.
        internal static string FindCodex()
        {
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (Path.IsPathRooted(roaming))
            {
                string npm = Path.Combine(roaming, @"npm\node_modules\@openai\codex");
                foreach (string arch in new[] { "x64", "arm64" })
                {
                    string target = (arch == "x64" ? "x86_64" : "aarch64") + "-pc-windows-msvc";
                    string package = Path.Combine(npm, @"node_modules\@openai\codex-win32-" + arch);
                    foreach (string root in new[] { package, npm })
                    foreach (string folder in new[] { "bin", "codex" })
                    {
                        string file = Path.Combine(root, "vendor", target, folder, "codex.exe");
                        if (File.Exists(file)) return file;
                    }
                }
            }

            string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!Path.IsPathRooted(programs)) return null;
            try
            {
                string[] packages = Directory.GetDirectories(Path.Combine(programs, "WindowsApps"),
                    "OpenAI.Codex_*__2p2nqsd0c76g0");
                Array.Sort(packages, StringComparer.OrdinalIgnoreCase);
                for (int i = packages.Length - 1; i >= 0; i--)
                {
                    string file = Path.Combine(packages[i], @"app\resources\codex.exe");
                    if (File.Exists(file)) return file;
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
            return null;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string name);
        [DllImport("kernel32.dll")]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll")]
        private static extern bool TerminateJobObject(IntPtr job, uint exitCode);
        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        // Tests substitute a local JSONL fixture process here. No shell or network listener.
        internal static List<QuotaWindow> Run(string exe, string args, int timeoutMs,
            CancellationToken stop = default(CancellationToken))
        {
            var start = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false, CreateNoWindow = true,
                WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System),
                RedirectStandardInput = true, RedirectStandardOutput = true,
                RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8
            };
            stop.ThrowIfCancellationRequested();
            using (var process = Process.Start(start))
            {
                IntPtr job = CreateJobObject(IntPtr.Zero, null);
                try
                {
                    if (job != IntPtr.Zero) AssignProcessToJobObject(job, process.Handle);
                    using (stop.Register(delegate {
                        if (job != IntPtr.Zero) TerminateJobObject(job, 1);
                        try { if (!process.HasExited) process.Kill(); }
                        catch (InvalidOperationException) { }
                        catch (System.ComponentModel.Win32Exception) { }
                    }))
                    {
                        stop.ThrowIfCancellationRequested();
                        process.BeginErrorReadLine(); // Discard diagnostics, including account info.
                        var timer = Stopwatch.StartNew();
                        Stream input = process.StandardInput.BaseStream;
                        Send(input, @"{""id"":1,""method"":""initialize"",""params"":{""clientInfo"":{""name"":""daymark"",""title"":""Daymark"",""version"":""1.0""},""capabilities"":null}}");
                        Receive(process.StandardOutput, 1, timer, timeoutMs);
                        Send(input, @"{""method"":""initialized""}");
                        Send(input, @"{""id"":2,""method"":""account/rateLimits/read""}");
                        return Parse(Receive(process.StandardOutput, 2, timer, timeoutMs));
                    }
                }
                catch (Exception)
                {
                    stop.ThrowIfCancellationRequested();
                    throw;
                }
                finally
                {
                    // EOF lets app-server shut down normally. Terminate only our private job.
                    try { process.StandardInput.Close(); } catch (IOException) { }
                    try
                    {
                        if (!process.WaitForExit(500)) process.Kill();
                    }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                    finally
                    {
                        if (job != IntPtr.Zero)
                        {
                            TerminateJobObject(job, 1);
                            CloseHandle(job);
                        }
                    }
                }
            }
        }

        private static void Send(Stream input, string message)
        {
            byte[] data = Encoding.UTF8.GetBytes(message + "\n");
            input.Write(data, 0, data.Length);
            input.Flush();
        }

        private static JsonObject Receive(StreamReader output, int id, Stopwatch timer, int timeoutMs)
        {
            var json = new JavaScriptSerializer();
            while (timer.ElapsedMilliseconds < timeoutMs)
            {
                var line = output.ReadLineAsync();
                if (!line.Wait(Math.Max(0, timeoutMs - (int)timer.ElapsedMilliseconds))) break;
                if (line.Result == null) throw new QuotaError("Codex 已断开，请检查登录状态");
                var response = json.DeserializeObject(line.Result) as JsonObject;
                if (response == null || response.ContainsKey("method") ||
                    !Object.Equals(Get(response, "id"), id)) continue;
                var result = Get(response, "result") as JsonObject;
                if (result == null) throw new QuotaError("无法读取额度，请检查 Codex 登录和网络");
                return result;
            }
            throw new QuotaError("读取 Codex 额度超时，请重试");
        }

        private static object Get(JsonObject obj, string name)
        {
            object value;
            return obj != null && obj.TryGetValue(name, out value) ? value : null;
        }

        private static List<QuotaWindow> Parse(JsonObject result)
        {
            var buckets = Get(result, "rateLimitsByLimitId") as JsonObject;
            var snapshot = Get(buckets, "codex") as JsonObject ?? Get(result, "rateLimits") as JsonObject;
            var windows = new List<QuotaWindow>();
            string limitId = Get(snapshot, "limitId") as string;
            if (limitId == null || limitId == "codex")
            {
                foreach (string key in new[] { "primary", "secondary" })
                {
                    var window = Get(snapshot, key) as JsonObject;
                    object used = Get(window, "usedPercent");
                    if (!(used is int || used is long || used is decimal || used is double)) continue;
                    double percent = Convert.ToDouble(used);
                    if (percent < 0 || Double.IsNaN(percent) || Double.IsInfinity(percent)) continue;
                    int? minutes = Get(window, "windowDurationMins") as int?;
                    var item = new QuotaWindow
                    {
                        Slot = key,
                        Minutes = minutes > 0 ? minutes : null,
                        Remaining = (int)Math.Round(Math.Max(0, 100 - percent), MidpointRounding.AwayFromZero)
                    };
                    object reset = Get(window, "resetsAt");
                    if (reset is int || reset is long)
                    {
                        long seconds = Convert.ToInt64(reset);
                        if (seconds > 0 && seconds <= 253402300799L)
                            item.Reset = DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime;
                    }
                    windows.Add(item);
                }
            }
            if (windows.Count == 0) throw new QuotaError("当前账号未返回 Codex 额度");
            return windows;
        }
    }
}
