using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;

namespace Daymark
{
    internal static class FocusTest
    {
        static void Check(bool ok, string test)
        {
            if(!ok) throw new Exception(test);
            Console.WriteLine("PASS "+test);
        }
        static FocusEvent Run(FocusTimer clock, ref DateTime now, int seconds)
        {
            var result=FocusEvent.None;
            while(seconds>0)
            {
                int step=Math.Min(10,seconds);
                now=now.AddSeconds(step);
                result=clock.Advance(now);
                seconds-=step;
            }
            return result;
        }
        public static void Main()
        {
            var now=new DateTime(2026,12,28,23,59,40);
            var data=new FocusData();
            var clock=new FocusTimer(data);
            Check(clock.TimeLeft=="25:00" && !clock.Running && data.Days.Count==0,"initial defaults");
            Check(!clock.SetMinutes(0) && !clock.SetMinutes(121) && clock.SetMinutes(120) &&
                clock.TimeLeft=="120:00" && clock.SetMinutes(1),"custom minutes");
            clock.Start(now);
            Run(clock,ref now,28);
            var days=clock.Week(now);
            Check(days[5].Ticks==TimeSpan.FromSeconds(20).Ticks && days[6].Ticks==TimeSpan.FromSeconds(8).Ticks,
                "midnight split");
            Check(!clock.SetMinutes(45) && clock.TimeLeft=="00:32","duration locked while running");
            clock.Pause(now);
            Run(clock,ref now,14);
            Check(clock.TimeLeft=="00:32" && !clock.Running,"pause");
            clock.Start(now);
            Run(clock,ref now,27);
            Check(Run(clock,ref now,10)==FocusEvent.WorkFinished && !clock.Running &&
                data.Mode==FocusMode.ShortBreak && days[6].Count==1 && days[6].Ticks==TimeSpan.FromSeconds(40).Ticks,
                "resume, cap overshoot and count completion once");
            clock.Start(now);
            Check(Run(clock,ref now,300)==FocusEvent.BreakFinished && days[6].Ticks==TimeSpan.FromSeconds(40).Ticks &&
                data.Mode==FocusMode.Work,"rest excluded");
            for(int i=0;i<3;i++)
            {
                clock.SetMode(FocusMode.Work);
                clock.Start(now);
                Run(clock,ref now,60);
            }
            Check(data.Mode==FocusMode.LongBreak && clock.TimeLeft=="15:00" && days[6].Count==4,
                "four rounds earn long break");
            clock.Reset(true);
            clock.Start(now);
            Run(clock,ref now,11);
            clock.Reset(false);
            Check(clock.TimeLeft=="01:00" && clock.Week(now).Sum(x=>x.Ticks)==TimeSpan.FromSeconds(251).Ticks &&
                days[6].Count==4,"reset retains actual time only");
            clock.Start(now);
            Run(clock,ref now,12);
            using(var stream=new MemoryStream())
            {
                var json=new DataContractJsonSerializer(typeof(FocusData));
                json.WriteObject(stream,data);
                stream.Position=0;
                data=(FocusData)json.ReadObject(stream);
            }
            clock=new FocusTimer(data);
            now=now.AddHours(5);
            clock.Advance(now);
            Check(!clock.Running && clock.TimeLeft=="00:48" &&
                clock.Week(now).Sum(x=>x.Ticks)==TimeSpan.FromSeconds(263).Ticks,"restart paused, no offline credit");
            clock.Start(now);
            now=now.AddHours(1);
            Check(clock.Advance(now)==FocusEvent.Interrupted && !clock.Running && clock.TimeLeft=="00:48",
                "sleep or large clock jump pauses");
            clock.Start(now);
            Check(clock.Advance(now.AddSeconds(-2))==FocusEvent.Interrupted && !clock.Running,"clock rolled back");
            clock.Reset(true);
            Check(data.Mode==FocusMode.ShortBreak && clock.Week(now).Sum(x=>x.Count)==4,
                "manual end does not award completed round");
            Check(clock.Week(now.AddDays(6)).Sum(x=>x.Ticks)==TimeSpan.FromSeconds(243).Ticks &&
                clock.Week(now.AddDays(7)).Sum(x=>x.Ticks)==0,"rolling seven days");
        }
    }
}
