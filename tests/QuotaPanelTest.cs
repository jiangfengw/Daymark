using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Daymark
{
    internal static class QuotaPanelTest
    {
        static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        static void Resets()
        {
            var t=new DateTime(2026,1,1,12,0,0,DateTimeKind.Utc);
            var s=new State();
            var q=new QuotaWindow { Minutes=300,Reset=t.ToLocalTime() };
            var windows=new List<QuotaWindow>{new QuotaWindow { Minutes=10080,Reset=t.ToLocalTime() }};
            Check(!FiveHourReset.Observe(s,windows,t.AddHours(-1)),"weekly ignored");
            windows.Add(q);
            Check(!FiveHourReset.Observe(s,windows,t),"expired snapshot");
            Check(FiveHourReset.Observe(s,windows,t.AddHours(-1)),"arm");
            Check(!FiveHourReset.Consume(s,t.AddTicks(-1)),"never early");
            Check(FiveHourReset.Countdown(TimeSpan.FromTicks(1))=="00:00:01 后重置","round up");
            Check(FiveHourReset.Consume(s,t) && !FiveHourReset.Consume(s,t),"once");
            Check(!FiveHourReset.Observe(s,windows,t.AddMinutes(-1)),"clock rollback");
            q.Reset=t.AddHours(1).ToLocalTime();
            FiveHourReset.Observe(s,windows,t);
            q.Reset=t.AddHours(5).ToLocalTime();
            FiveHourReset.Observe(s,windows,t);
            Check(!FiveHourReset.Consume(s,t.AddHours(1)),"replacement");
            Check(!FiveHourReset.Consume(s,t.AddHours(5).AddSeconds(61)) && s.PendingResetUtcTicks==0,"stale wake");
            q.Reset=null;
            Check(!FiveHourReset.Observe(s,windows,t),"missing reset");
        }

        static void Polls()
        {
            var t=new DateTime(2026,1,1,12,0,0,DateTimeKind.Utc);
            var cycle=new QuotaCycle();
            cycle.Settings(null,null);
            Check(cycle.Interval==15 && cycle.Threshold==20,"defaults");
            Check(!cycle.Begin(t,false),"constructor must not poll");
            cycle.Start();
            Check(cycle.Begin(t,false),"initial refresh");
            Check(!cycle.Begin(t,true) && !cycle.Begin(t,false),"single flight");
            cycle.Finish(t,true);
            Check(!cycle.Begin(t.AddMinutes(14),false),"interval");
            t=t.AddMinutes(15);
            Check(cycle.Begin(t,false),"scheduled refresh");
            cycle.Finish(t,false);
            Check(cycle.Failed && cycle.Due==t.AddMinutes(5),"failed poll retry");
            t=t.AddMinutes(5);
            Check(cycle.Begin(t,false),"retry");
            cycle.Finish(t,true);
            Check(!cycle.Failed && cycle.Due==t.AddMinutes(15),"normal schedule restored");
            foreach(int m in new[]{5,15,30,60})
            {
                cycle.Settings(m,20);
                Check(cycle.Due==t.AddMinutes(m),"reschedule "+m);
            }
            cycle.Settings(0,10);
            Check(!cycle.Begin(t.AddDays(1),false) && cycle.Begin(t,true),"manual only");
            cycle.Finish(t,false);
            Check(cycle.Due==null,"no automatic retry when manual");
            cycle.Stop();
            Check(!cycle.Begin(t,true),"shutdown");
        }

        static void Warnings()
        {
            var t=new DateTime(2026,1,1,12,0,0);
            var cycle=new QuotaCycle();
            cycle.Settings(null,null);
            var primary=new QuotaWindow{Slot="primary",Minutes=300,Remaining=21,Reset=t.AddHours(2)};
            var secondary=new QuotaWindow{Slot="secondary",Minutes=10080,Remaining=15,Reset=t.AddDays(3)};
            var both=new List<QuotaWindow>{primary,secondary};
            var initial=cycle.NewAlerts(both,t);
            Check(initial.Count==1 && initial[0]==secondary,"first low reading");
            Check(cycle.NewAlerts(both,t).Count==0,"no duplicate");
            primary.Remaining=20;
            Check(cycle.NewAlerts(both,t).Count==1,"threshold crossing");
            primary.Remaining=5;
            primary.Reset=t.AddHours(2).AddSeconds(1);
            Check(cycle.NewAlerts(both,t).Count==0,"no alert on clock drift");
            primary.Reset=t.AddHours(2).AddMinutes(15);
            Check(cycle.NewAlerts(both,t.AddMinutes(15)).Count==0,"no duplicate in rolling window");
            primary.Reset=null;
            Check(cycle.NewAlerts(both,t).Count==0,"sparse reset");
            primary.Reset=t.AddHours(7);
            Check(cycle.NewAlerts(both,t.AddHours(3)).Count==1,"new window");
            secondary.Remaining=95;
            Check(cycle.NewAlerts(both,t).Count==0,"recovered");
            secondary.Remaining=1;
            Check(cycle.NewAlerts(both,t).Count==1,"low again");
            cycle.Settings(0,0);
            Check(cycle.NewAlerts(both,t).Count==0 && !cycle.IsLow(primary,t),"disabled");
            cycle.Settings(15,10);
            Check(cycle.NewAlerts(both,t).Count==2,"group two warnings");
            cycle.Settings(15,0);
            cycle.Settings(15,30);
            Check(cycle.NewAlerts(both,t.AddDays(4)).Count==0,"expired data");
            cycle.Finish(DateTime.UtcNow,false);
            Check(cycle.NewAlerts(both,t).Count==0,"stale data");
        }

        // Exercise shutdown against a sleeping copy of this test. No actual account is used.
        static void Cancel()
        {
            string name=@"Local\DaymarkQuotaTest-"+Guid.NewGuid().ToString("N");
            using (var ready=new EventWaitHandle(false,EventResetMode.ManualReset,name))
            using (var stop=new CancellationTokenSource())
            {
                var task=Task.Run(delegate {
                    try { Quota.Run(typeof(QuotaPanelTest).Assembly.Location,name,15000,stop.Token); }
                    catch(OperationCanceledException) { return true; }
                    return false;
                });
                bool started=ready.WaitOne(5000);
                stop.Cancel();
                Check(started && task.Wait(3000) && task.Result,"interrupt blocked process");
            }
        }
        static void Main(string[] args)
        {
            if (args.Length>0)
            {
                Console.ReadLine();
                using (var ready=EventWaitHandle.OpenExisting(args[0])) ready.Set();
                Thread.Sleep(30000);
                return;
            }
            Resets();
            Polls();
            Warnings();
            Cancel();
            Console.WriteLine("PASS Quota intervals, retry, threshold transitions, deduplication and cancellation");
        }
    }
}
