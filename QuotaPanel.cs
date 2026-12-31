using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Daymark
{
    // Scheduling uses UTC so a local daylight-saving transition cannot repeat a poll.
    // Window reset times and everything displayed to the user are local.
    internal sealed class QuotaCycle
    {
        internal int Interval { get; private set; }
        internal int Threshold { get; private set; }
        internal bool Busy { get; private set; }
        internal bool Failed { get; private set; }
        internal DateTime? Due { get; private set; }
        readonly Dictionary<string,DateTime?> alerted = new Dictionary<string,DateTime?>();
        bool started;
        DateTime? lastAttempt;

        internal void Settings(int? interval, int? threshold)
        {
            Interval = new[]{0,5,15,30,60}.Contains(interval ?? -1) ? interval.Value : 15;
            Threshold = new[]{0,10,20,30}.Contains(threshold ?? -1) ? threshold.Value : 20;
            if (Threshold == 0) alerted.Clear();
            Schedule();
        }
        internal void Start() { started=true; Schedule(); }
        internal void Stop() { started=false; Due=null; }
        void Schedule()
        {
            Due=null;
            if (!started || Busy || Interval<=0) return;
            int delay=Failed ? Math.Min(Interval,5) : Interval;
            Due=lastAttempt.HasValue ? lastAttempt.Value.AddMinutes(delay) : DateTime.MinValue;
        }
        internal bool Begin(DateTime utc, bool manual)
        {
            if (!started || Busy || (!manual && (!Due.HasValue || Due.Value>utc))) return false;
            Busy=true;
            Due=null;
            return true;
        }
        internal void Finish(DateTime utc, bool success)
        {
            Busy=false;
            Failed=!success;
            lastAttempt=utc;
            Schedule();
        }
        internal bool IsLow(QuotaWindow q, DateTime local)
        {
            return Threshold>0 && q.Remaining<=Threshold && !(q.Reset<=local);
        }
        internal List<QuotaWindow> NewAlerts(List<QuotaWindow> windows, DateTime local)
        {
            var notices=new List<QuotaWindow>();
            if (Failed || Threshold==0) return notices;
            foreach (var q in windows)
            {
                if (q.Reset<=local) continue;
                string key=q.Slot ?? q.Minutes.ToString();
                if (!IsLow(q,local)) { alerted.Remove(key); continue; }
                DateTime? previous;
                bool already=alerted.TryGetValue(key,out previous);
                // A rolling reset may shift on each poll. Only rearm when the prior
                // window has ended or a reading actually recovered above the threshold.
                bool renewed=previous<=local && q.Reset>local;
                if (!already || renewed) notices.Add(q);
                alerted[key]=q.Reset ?? previous;
            }
            return notices;
        }
    }

    internal static class FiveHourReset
    {
        internal static string Countdown(TimeSpan left)
        {
            if(left.Ticks<=0) return "已到期，请刷新";
            int seconds=(int)Math.Ceiling(left.TotalSeconds);
            return String.Format("{0:00}:{1:00}:{2:00} 后重置",seconds/3600,seconds/60%60,seconds%60);
        }

        // Only arm a future server timestamp. An expired snapshot never starts a timer.
        internal static bool Observe(State state,List<QuotaWindow> windows,DateTime utc)
        {
            var q=windows.FirstOrDefault(w=>w.Minutes==300 && w.Reset.HasValue);
            long next=q==null ? 0 : q.Reset.Value.ToUniversalTime().Ticks;
            if(next<=utc.Ticks || next<=state.HandledResetUtcTicks ||
                next-utc.Ticks>5*TimeSpan.TicksPerHour) next=0;
            if(state.PendingResetUtcTicks==next) return false;
            state.PendingResetUtcTicks=next;
            return true;
        }

        internal static bool Consume(State state,DateTime utc)
        {
            long due=state.PendingResetUtcTicks;
            if(due<=0 || due>utc.Ticks) return false;
            state.PendingResetUtcTicks=0;
            if(due<=state.HandledResetUtcTicks) return false;
            state.HandledResetUtcTicks=due;
            return utc.Ticks-due<=TimeSpan.TicksPerMinute;
        }
    }

    internal sealed partial class Desk
    {
        List<QuotaWindow> quotas;
        DateTime? checkedAt;
        readonly QuotaCycle quotaCycle=new QuotaCycle();
        readonly CancellationTokenSource quotaStop=new CancellationTokenSource();
        string quotaError;
        TextBlock resetLabel;
        DateTime resetUtc;
        bool monitoring;
        DateTime lastQuotaTick;

        void SaveReset()
        {
            try { store.Save(data); }
            catch(Exception) { Notify("额度提醒未保存","重启后可能丢失提醒，请检查本地存储。"); }
        }

        void ConfigureQuota()
        {
            Get<Button>("Refresh").Click+=delegate { ReloadQuota(true); };
            QuotaSettingsChanged();
        }
        void StartQuota()
        {
            monitoring=true;
            quotaCycle.Start();
            TickQuota();
        }
        void FinishReset(DateTime utc)
        {
            bool remind=FiveHourReset.Consume(data,utc);
            SaveReset();
            if(remind) Notify("日序 · Codex 五小时额度","已到预计重置时间。可按需使用 Codex 开启下一周期。");
        }
        void TickQuota()
        {
            var utc=now.ToUniversalTime();
            if(resetLabel!=null) resetLabel.Text=FiveHourReset.Countdown(resetUtc-utc);
            if(!monitoring) return;
            bool jumped=lastQuotaTick!=default(DateTime) && (utc<lastQuotaTick || (utc-lastQuotaTick).TotalSeconds>15);
            lastQuotaTick=utc;
            bool expired=data.PendingResetUtcTicks>0 && data.PendingResetUtcTicks<=utc.Ticks;
            // On wake or restart, first check whether the user already began a new cycle.
            if(expired && !quotaCycle.Busy && quotaCycle.Interval>0 && (jumped || checkedAt==null && !quotaCycle.Failed))
            {
                ReloadQuota(true);
                return;
            }
            if(expired && !quotaCycle.Busy)
            {
                FinishReset(utc);
                DrawQuotas();
            }
            if(quotaCycle.Due<=utc || ((expired || jumped) && quotaCycle.Interval>0))
                ReloadQuota(expired || jumped);
        }
        void QuotaSettingsChanged()
        {
            quotaCycle.Settings(data.QuotaMinutes,data.LowThreshold);
            DrawQuotas();
            TickQuota();
        }
        void StopQuota()
        {
            if (quotaStop.IsCancellationRequested) return;
            monitoring=false;
            quotaCycle.Stop();
            quotaStop.Cancel();
            quotaStop.Dispose();
        }
        async void ReloadQuota(bool manual)
        {
            if (!quotaCycle.Begin(DateTime.UtcNow,manual)) return;
            var token=quotaStop.Token;
            DrawQuotas();
            List<QuotaWindow> result=null;
            try { result=await Task.Run(()=>Quota.Read(token),token); }
            catch(OperationCanceledException) { return; }
            catch(Exception ex) { quotaError=ex.Message; }
            if (token.IsCancellationRequested) return;
            quotaCycle.Finish(DateTime.UtcNow,result!=null);
            if(result==null && data.PendingResetUtcTicks>0 && data.PendingResetUtcTicks<=DateTime.UtcNow.Ticks)
                FinishReset(DateTime.UtcNow);
            if (result!=null)
            {
                quotas=result;
                checkedAt=DateTime.Now;
                quotaError=null;
                var utc=checkedAt.Value.ToUniversalTime();
                // A request crossing the deadline can already contain the next window.
                if(data.PendingResetUtcTicks>0 && data.PendingResetUtcTicks<=utc.Ticks &&
                    !result.Any(q=>q.Minutes==300 && q.Reset>checkedAt.Value))
                    FinishReset(utc);
                if(FiveHourReset.Observe(data,result,utc)) SaveReset();
                var alerts=quotaCycle.NewAlerts(quotas,checkedAt.Value);
                if (alerts.Count>0) Notify("日序 · Codex 额度偏低",
                    String.Join("  ·  ",alerts.Select(q=>Period(q.Minutes)+"剩余 "+q.Remaining+"%")));
            }
            DrawQuotas();
        }
        static string Period(int? minutes)
        {
            if(!minutes.HasValue) return "周期";
            int m=minutes.Value;
            if(m==10080) return "每周";
            if(m%1440==0) return m/1440+" 天";
            if(m%60==0) return m/60+" 小时";
            return m+" 分钟";
        }
        void DrawQuotas()
        {
            var refresh=Get<Button>("Refresh");
            refresh.Content=Symbol(RefreshPath,17,quotaCycle.Busy?muted:jade);
            refresh.IsEnabled=!quotaCycle.Busy;
            string cadence=quotaCycle.Interval>0 ? "每 "+quotaCycle.Interval+" 分钟自动刷新" : "手动刷新";
            string reminder=quotaCycle.Threshold>0 ? "剩余 ≤ "+quotaCycle.Threshold+"% 时提醒" : "低额度提醒已关闭";
            string retry=quotaCycle.Due.HasValue && quotaCycle.Failed ?
                "，"+Time(quotaCycle.Due.Value.ToLocalTime())+" 重试" : "";
            refresh.ToolTip="立即查询本机 Codex 额度\n"+cadence+" · "+reminder;
            var title=Get<StackPanel>("QuotaTitle");
            title.Children.Clear();
            title.Children.Add(Symbol("M3,18 A10,10 0 1 1 21,18 Z M12,14 L17,9",17,jade));
            var label=Label("  Codex 额度",14,ink,true);
            title.ToolTip="数据来自本机已登录的 Codex 账号\n"+cadence+" · "+reminder+
                (quotaCycle.Failed ? "\n"+quotaError+retry : "");
            title.Children.Add(label);
            if(checkedAt.HasValue)
            {
                string stamp=(checkedAt.Value.Date==now.Date?"":checkedAt.Value.ToString("M/d "))+Time(checkedAt.Value);
                bool low=quotas!=null && quotas.Any(q=>quotaCycle.IsLow(q,now));
                string note=quotaCycle.Failed ? (quotaCycle.Busy?"旧数据 · 重试中":"刷新失败 · 旧数据") :
                    quotaCycle.Busy?"刷新中":low?"额度偏低":"";
                if(note.Length>0) title.Children.Add(Label("   "+note,11.5,quotaCycle.Failed||low?dangerBrush:muted,true));
                title.Children.Add(Label("   "+stamp+" 更新",11,muted));
            }
            var rows=Get<StackPanel>("QuotaRows");
            rows.Children.Clear();
            resetLabel=null;
            if(quotas==null) {
                string status=quotaCycle.Busy ? "正在通过本机 Codex 查询…" :
                    quotaCycle.Failed ? quotaError+retry : cadence+" · 点击右上角刷新";
                var detail=Label(status,12,quotaCycle.Failed ? orange : muted);
                detail.TextWrapping=TextWrapping.Wrap;
                detail.Margin=new Thickness(2,3,0,1);
                rows.Children.Add(detail);
                long ticks=data.PendingResetUtcTicks;
                if(ticks>now.ToUniversalTime().Ticks && ticks<=DateTime.MaxValue.Ticks)
                {
                    resetUtc=new DateTime(ticks,DateTimeKind.Utc);
                    var cached=new StackPanel { Orientation=Orientation.Horizontal };
                    cached.Children.Add(Label("5 小时 · 上次预计  ",12,muted));
                    resetLabel=Label(FiveHourReset.Countdown(resetUtc-now.ToUniversalTime()),12,muted);
                    cached.Children.Add(resetLabel);
                    rows.Children.Add(cached);
                }
                return;
            }
            foreach(var q in quotas)
            {
                var line=new DockPanel {Height=26, Margin=new Thickness(2,0,5,0)};
                var period=Label(Period(q.Minutes),12,ink);
                period.Width=54; line.Children.Add(period);
                var color=quotaCycle.Failed || q.Reset<=now ? muted : quotaCycle.IsLow(q,now)?dangerBrush:jade;
                var remaining=Label(q.Reset<=now?"已到期":"剩余 "+q.Remaining+"%",12,color,true);
                remaining.Width=71; line.Children.Add(remaining);
                string when="重置时间未知";
                if(q.Reset.HasValue) {
                    var reset=q.Reset.Value;
                    when=reset<=now?"已到期，请刷新":
                        (reset.Date==now.Date?"今天 ":reset.Date==now.Date.AddDays(1)?"明天 ":reset.ToString("M/d "))+Time(reset)+" 重置";
                }
                var txt=Label(when,11.5,muted);
                if(q.Minutes==300 && q.Reset.HasValue)
                {
                    resetUtc=q.Reset.Value.ToUniversalTime();
                    resetLabel=txt;
                    txt.ToolTip=q.Reset.Value.ToString("yyyy-MM-dd HH:mm:ss")+" 预计重置";
                    txt.Text=FiveHourReset.Countdown(resetUtc-now.ToUniversalTime());
                }
                txt.TextAlignment=TextAlignment.Right;
                txt.Width=120; DockPanel.SetDock(txt,Dock.Right); line.Children.Add(txt);
                var track=new Grid { Height=6 };
                track.Children.Add(new Border {Background=trackBrush,CornerRadius=new CornerRadius(3)});
                var fill=new Grid();
                fill.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(q.Remaining, GridUnitType.Star)});
                fill.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(100-q.Remaining, GridUnitType.Star)});
                fill.Children.Add(new Border {Background=color, CornerRadius=new CornerRadius(3)});
                track.Children.Add(fill); line.Children.Add(track);
                rows.Children.Add(line);
            }
        }
    }
}
