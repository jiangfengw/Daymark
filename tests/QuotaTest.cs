using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Daymark
{
    // The test launches only its own executable as a stand-in for app-server.
    internal static class QuotaTest
    {
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static void Request(string method, int? id)
        {
            string line = Console.ReadLine();
            var obj = new JavaScriptSerializer().DeserializeObject(line) as Dictionary<string, object>;
            Check((string)obj["method"] == method, "method");
            if (id.HasValue) Check((int)obj["id"] == id, "id");
            else Check(!obj.ContainsKey("id"), "notification");
            if (method == "initialize") Check(line.Contains("clientInfo"), "missing client info");
            else Check(!obj.ContainsKey("params"), "unexpected params");
        }

        private static void Simulate(string test)
        {
            // Redirected child processes on a CI worker need no console code page.
            var utf8 = new UTF8Encoding(false);
            Console.SetIn(new StreamReader(Console.OpenStandardInput(), utf8, true));
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush=true });
            Console.SetError(new StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush=true });
            Request("initialize", 1);
            Console.Error.WriteLine(new string('x', 100000));
            Console.WriteLine(@"{""method"":""account/rateLimits/updated"",""params"":{}}");
            Console.WriteLine(@"{""id"":1,""result"":{}}");
            Request("initialized", null);
            Request("account/rateLimits/read", 2);
            switch (test)
            {
                case "multi":
                    Console.WriteLine(@"{""id"":2,""result"":{""rateLimits"":{""primary"":{""usedPercent"":99}},""rateLimitsByLimitId"":{""codex"":{""limitId"":""codex"",""primary"":{""usedPercent"":30,""windowDurationMins"":300,""resetsAt"":1730947200},""secondary"":{""usedPercent"":100,""windowDurationMins"":10080,""resetsAt"":2208988800}}}}}");
                    break;
                case "legacy":
                    Console.WriteLine(@"{""id"":2,""result"":{""rateLimits"":{""secondary"":{""usedPercent"":0,""resetsAt"":null}}}}");
                    break;
                case "error":
                    Console.WriteLine(@"{""id"":2,""error"":{""code"":-1,""message"":""private detail""}}");
                    break;
                case "empty":
                    Console.WriteLine(@"{""id"":2,""result"":{""rateLimits"":{""primary"":{""usedPercent"":null}}}}");
                    break;
                case "other":
                    Console.WriteLine(@"{""id"":2,""result"":{""rateLimits"":{""limitId"":""other"",""primary"":{""usedPercent"":1}}}}");
                    break;
                case "hang":
                    Thread.Sleep(30000);
                    break;
            }
        }

        private static List<QuotaWindow> Run(string scenario)
        {
            return Quota.Run(typeof(QuotaTest).Assembly.Location, scenario, scenario == "hang" ? 1000 : 5000);
        }

        private static void ExpectError(string scenario, string text)
        {
            try { Run(scenario); }
            catch (InvalidOperationException ex)
            {
                Check(ex.Message.Contains(text) && !ex.Message.Contains("private"), scenario);
                return;
            }
            throw new Exception("Missing error for " + scenario);
        }

        private static void Main(string[] args)
        {
            if (args.Length > 0) { Simulate(args[0]); return; }
            var list = Run("multi");
            Check(list.Count == 2 && list[0].Minutes == 300 && list[0].Remaining == 70, "primary");
            Check(list[1].Minutes == 10080 && list[1].Remaining == 0, "secondary");
            Check(list[0].Reset == DateTimeOffset.FromUnixTimeSeconds(1730947200).LocalDateTime, "reset");
            Check(list[1].Reset == DateTimeOffset.FromUnixTimeSeconds(2208988800).LocalDateTime, "long reset");
            list = Run("legacy");
            Check(list.Count == 1 && list[0].Minutes == null && list[0].Reset == null &&
                  list[0].Remaining == 100, "legacy");
            ExpectError("error", "登录");
            ExpectError("empty", "未返回");
            ExpectError("other", "未返回");
            ExpectError("disconnect", "断开");
            var watch = Stopwatch.StartNew();
            ExpectError("hang", "超时");
            Check(watch.ElapsedMilliseconds < 5000, "timeout");
            Console.WriteLine("Quota: 7 mock app-server scenarios passed.");
        }
    }
}
