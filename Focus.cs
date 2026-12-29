using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;

namespace Daymark
{
    [DataContract]
    internal sealed class FocusDay
    {
        [DataMember] public string Date { get; set; }
        [DataMember] public long Ticks { get; set; }
        [DataMember] public int Count { get; set; }
    }

    internal enum FocusMode { Work, ShortBreak, LongBreak }
    internal enum FocusEvent { None, WorkFinished, BreakFinished, Interrupted }

    // Only elapsed time is durable. Starting the app never starts a timer.
    [DataContract]
    internal sealed class FocusData
    {
        [DataMember] public int Minutes { get; set; }
        [DataMember] public FocusMode Mode { get; set; }
        [DataMember] public long ElapsedTicks { get; set; }
        [DataMember] public int Cycle { get; set; }
        [DataMember] public List<FocusDay> Days { get; set; }
    }

    internal sealed class FocusTimer
    {
        readonly FocusData state;
        DateTime last;
        public bool Running { get; private set; }
        public bool InProgress { get { return Running || state.ElapsedTicks > 0; } }
        public int Minutes { get { return state.Mode==FocusMode.Work ? state.Minutes : state.Mode==FocusMode.ShortBreak ? 5 : 15; } }
        public long Duration { get { return Minutes * TimeSpan.TicksPerMinute; } }
        public double FractionLeft { get { return 1 - state.ElapsedTicks / (double)Duration; } }
        public string TimeLeft
        {
            get
            {
                long seconds = (Duration - state.ElapsedTicks + TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond;
                return String.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", seconds/60, seconds%60);
            }
        }

        public FocusTimer(FocusData data)
        {
            state=data;
            if(state.Minutes<1 || state.Minutes>120) state.Minutes=25;
            if(!Enum.IsDefined(typeof(FocusMode),state.Mode)) state.Mode=FocusMode.Work;
            if(state.ElapsedTicks<0 || state.ElapsedTicks>=Duration) state.ElapsedTicks=0;
            if(state.Cycle<0 || state.Cycle>3) state.Cycle=0;
            if(state.Days==null) state.Days=new List<FocusDay>();
            state.Days.RemoveAll(x => x==null || String.IsNullOrEmpty(x.Date) || x.Ticks<0 || x.Count<0);
        }

        public bool SetMinutes(int minutes)
        {
            if(InProgress || minutes<1 || minutes>120) return false;
            state.Minutes=minutes;
            return true;
        }

        public void SetMode(FocusMode mode)
        {
            if(!InProgress) state.Mode=mode;
        }

        public void Start(DateTime local)
        {
            if(Running) return;
            last=local;
            Running=true;
        }

        public FocusEvent Pause(DateTime local)
        {
            var result=Advance(local);
            Running=false;
            return result;
        }

        // Reset restarts the current duration. End moves on, without awarding a
        // completed round. Neither removes time that was already spent working.
        public void Reset(bool end)
        {
            Running=false;
            state.ElapsedTicks=0;
            if(end) state.Mode=state.Mode==FocusMode.Work ? FocusMode.ShortBreak : FocusMode.Work;
        }

        FocusDay Find(DateTime date, bool create)
        {
            string key=date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            var day=state.Days.FindLast(x=>x.Date==key);
            if(day!=null) return day;
            day=new FocusDay { Date=key };
            if(create) state.Days.Add(day);
            return day;
        }

        public FocusDay[] Week(DateTime today)
        {
            var days=new FocusDay[7];
            for(int i=0;i<days.Length;i++) days[i]=Find(today.Date.AddDays(i-6),false);
            return days;
        }

        public FocusEvent Advance(DateTime local)
        {
            if(!Running) return FocusEvent.None;
            long gap=(local-last).Ticks;
            if(gap==0) return FocusEvent.None;
            // A sleeping PC or a clock correction should not earn focus time.
            if(gap<0 || gap>15*TimeSpan.TicksPerSecond)
            {
                Running=false;
                return FocusEvent.Interrupted;
            }
            long earned=Math.Min(gap,Duration-state.ElapsedTicks);
            if(state.Mode==FocusMode.Work)
            {
                long beforeMidnight=Math.Min(earned, TimeSpan.TicksPerDay-last.TimeOfDay.Ticks);
                Find(last,true).Ticks+=beforeMidnight;
                if(earned>beforeMidnight) Find(local,true).Ticks+=earned-beforeMidnight;
            }
            DateTime finish=last.AddTicks(earned);
            last=local;
            state.ElapsedTicks+=earned;
            if(state.ElapsedTicks<Duration) return FocusEvent.None;

            Running=false;
            state.ElapsedTicks=0;
            if(state.Mode!=FocusMode.Work)
            {
                state.Mode=FocusMode.Work;
                return FocusEvent.BreakFinished;
            }
            Find(finish.AddTicks(-1),true).Count++;
            state.Cycle=(state.Cycle+1)%4;
            state.Mode=state.Cycle==0 ? FocusMode.LongBreak : FocusMode.ShortBreak;
            return FocusEvent.WorkFinished;
        }
    }
}
