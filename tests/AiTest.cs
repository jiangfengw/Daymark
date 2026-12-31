using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Daymark
{
    internal static class AiTest
    {
        private static readonly DateTime Tomorrow = DateTime.Today.AddDays(1);
        private static readonly string Day = Tomorrow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        private static readonly Entry[] Calendar = {
            new Entry { Day = Day, Start = "09:05", End = "09:20", Text = "DoNotSend" },
            new Entry { Day = Day, Start = "09:15", End = "09:30", Text = "DoNotSend", Done = true },
            new Entry { Day = Day, Start = "10:00", End = "10:15", Text = "DoNotSend" },
            new Entry { Day = "1999-09-01", Start = "09:30", End = "10:00", Text = "DoNotSend" },
            new Entry { Text = "DoNotSend" }
        };

        private static void Check(bool condition, string what)
        {
            if (!condition) throw new Exception(what);
        }

        // This process stands in for the CLI. It never runs a model, shell or network request.
        private static int Simulate(string[] args)
        {
            var utf8 = new UTF8Encoding(false);
            Console.SetIn(new StreamReader(Console.OpenStandardInput(), utf8, true));
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush=true });
            Console.SetError(new StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush=true });
            string flags = String.Join(" ", args);
            string[] required = {
                "exec --ephemeral", "--ignore-user-config", "--sandbox read-only", "--disable shell_tool",
                "--disable hooks", "--disable apps", "--disable plugins", "--disable computer_use",
                "-c web_search=disabled", "-c mcp_servers={}", "--output-schema steps.json"
            };
            if (required.Any(x => !flags.Contains(x)) || !flags.EndsWith(" -") || flags.Contains("Private")) return 1;
            if (!Path.GetFileName(Environment.CurrentDirectory).StartsWith("DaymarkPlan-") ||
                !File.Exists("steps.json") || Directory.GetFiles(".").Length != 1) return 2;
            var json = new JavaScriptSerializer();
            var schema = json.DeserializeObject(File.ReadAllText("steps.json")) as Dictionary<string, object>;
            if (schema == null || !schema.ContainsKey("properties")) return 3;
            string input = Console.In.ReadToEnd();
            if (input.Contains("DoNotSend") || input.Contains("09:15") || input.Contains("10:00")) return 4;
            var request = json.DeserializeObject(input.Split('\n').Last()) as Dictionary<string, object>;
            if (request == null || request.Count != 2 || (int)request["availableMinutes"] != 60) return 5;
            string text = (string)request["tasks"];
            Console.Error.WriteLine("Private diagnostic" + new string('s', 100000));
            switch (text)
            {
                case "Private 中文\n\"--flag\" & > file":
                    Console.WriteLine(@"{""steps"":[{""text"":""确定提纲"",""minutes"":25},{""text"":""起草段落"",""minutes"":25},{""text"":""检查标点"",""minutes"":5}]}");
                    break;
                case "Private-no-output": break;
                case "Private-failure": return 10;
                case "Private-timeout": Thread.Sleep(15000); break;
                case "Private-invalid": Console.Write("Private malformed content"); break;
                case "Private-huge": Console.Write(new string('a', 67000)); break;
                case "Private-types": Console.Write(@"{""steps"":[{""text"":""Private"",""minutes"":""25""}]}"); break;
                case "Private-range": Console.Write(@"{""steps"":[{""text"":""Private"",""minutes"":-5}]}"); break;
                case "Private-injection": Console.Write(@"{""steps"":[{""text"":""Private"",""minutes"":15,""command"":""Private""}]}"); break;
                default: return 7;
            }
            return 0;
        }

        private static List<Entry> Mock(string text, int timeout = 5000, CancellationToken token = default(CancellationToken))
        {
            return AiPlanner.Build(text, Tomorrow, "09:00", "10:40", Calendar, true, token,
                typeof(AiTest).Assembly.Location, timeout);
        }

        private static void Reject(Action run, string fragment)
        {
            try { run(); }
            catch (InvalidOperationException ex)
            {
                Check(!ex.Message.Contains("Private") && ex.Message.Contains(fragment), "unsafe error or missing " + fragment);
                return;
            }
            throw new Exception("Expected rejection " + fragment);
        }

        private static int Main(string[] args)
        {
            if (args.Length > 0) return Simulate(args);
            var steps = AiPlanner.Plan("甲 5分钟\r\n乙\n\n丙 30 分钟\n丁 5分钟\n戊", Tomorrow, "09:00", "10:40",
                Calendar, false, CancellationToken.None);
            Check(steps.Count == 5 && steps[0].Text == "甲" && steps[0].Start == "09:00" &&
                steps[0].End == "09:05" && steps[1].Start == "09:30" && steps[1].End == "09:55", "local and overlap");
            Check(steps[2].Day == "" && steps[2].Start == "" && steps[2].Text.Contains("30分钟") &&
                steps[3].Start == "09:55" && steps[3].End == "10:00" && steps[4].Start == "10:15" &&
                steps[4].End == "10:40", "overflow, lunch, exact end");
            Check(steps.Select(x => x.Id).Distinct().Count() == steps.Count && !steps.Any(x => x.Done), "new entries");
            Reject(() => AiPlanner.Plan("a", Tomorrow, "09:05", "09:30", Calendar, false, CancellationToken.None), "排满");
            Reject(() => AiPlanner.Plan("a", Tomorrow, "10:05", "09:30", Calendar, false, CancellationToken.None), "结束");
            Reject(() => AiPlanner.Plan("a", Tomorrow, "24:60", "09:30", Calendar, false, CancellationToken.None), "24");
            Reject(() => AiPlanner.Plan("a 0分钟", Tomorrow, "08:00", "09:30", Calendar, false, CancellationToken.None), "1439");
            Reject(() => AiPlanner.Plan("a", Tomorrow.AddDays(-2), "08:00", "09:30", Calendar, false, CancellationToken.None), "日期");

            steps = Mock("Private 中文\n\"--flag\" & > file");
            Check(steps.Count == 3 && steps[0].Text == "确定提纲" && steps[0].Start == "09:30" &&
                steps[1].Start == "10:15" && steps[1].End == "10:40" &&
                steps[2].Day == "" && steps[2].Text.Contains("检查标点"), "AI and overflow");
            foreach (var error in new[] { "no-output", "invalid", "types", "range", "injection" })
                Reject(() => Mock("Private-" + error), "步骤");
            Reject(() => Mock("Private-failure"), "登录");
            Reject(() => Mock("Private-huge"), "太长");
            var watch = Stopwatch.StartNew();
            Reject(() => Mock("Private-timeout", 600), "超时");
            using (var stop = new CancellationTokenSource(600))
            {
                try { Mock("Private-timeout", 10000, stop.Token); throw new Exception("not cancelled"); }
                catch (OperationCanceledException) { }
            }
            Check(watch.ElapsedMilliseconds < 6000, "interrupt promptly");
            Console.WriteLine("AI planner: local scheduling, privacy, validation, timeout and cancellation passed with mock CLI.");
            return 0;
        }
    }
}
