using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Daymark
{
    internal sealed partial class Desk
    {
        FocusTimer focusTimer;
        DateTime lastCheckpoint;
        bool checkpointFailed;
        TextBlock countdown, todayDuration, weekDuration;
        Path focusArc;
        readonly Border[] focusBars=new Border[7];
        readonly Grid[] focusColumns=new Grid[7];
        string customMinutes;

        void ConfigureFocus()
        {
            if(data.Focus==null) data.Focus=new FocusData();
            focusTimer=new FocusTimer(data.Focus);
            lastCheckpoint=now;
        }

        string FocusSummary()
        {
            if(focusTimer==null || !focusTimer.InProgress) return "";
            if(!focusTimer.Running) return "暂停  "+focusTimer.TimeLeft;
            return (data.Focus.Mode==FocusMode.Work?"专注  ":"休息  ")+focusTimer.TimeLeft;
        }

        void SaveFocus(bool manual)
        {
            lastCheckpoint=now;
            if(manual) checkpointFailed=!Persist();
            else if(!checkpointFailed)
            {
                try { store.Save(data); }
                catch(Exception)
                {
                    checkpointFailed=true;
                    Notify("专注记录暂未保存","请检查本地存储，暂停或结束计时可重试。");
                }
            }
        }

        void StopFocus()
        {
            if(focusTimer==null || (!focusTimer.Running && !checkpointFailed)) return;
            focusTimer.Pause(FocusNow());
            SaveFocus(true);
        }

        DateTime FocusNow() { return window==null ? now : DateTime.Now; }

        void FocusFinished(FocusEvent result)
        {
            SaveFocus(false);
            UpdateFocusPill();
            DrawFocus();
            if(result==FocusEvent.WorkFinished)
                Notify("专注完成","本轮已记录。休息 "+focusTimer.Minutes+" 分钟，放松一下吧。");
            else if(result==FocusEvent.BreakFinished)
                Notify("休息结束","准备好后，开始下一轮专注。");
            else Notify("计时已暂停","检测到时间跳变，已保留此前进度。");
        }

        void TickFocus()
        {
            if(focusTimer==null || !focusTimer.Running) return;
            var result=focusTimer.Advance(now);
            if(result!=FocusEvent.None) { FocusFinished(result); return; }
            if((now-lastCheckpoint).TotalSeconds>=60) SaveFocus(false);
            if(countdown!=null && Get<Grid>("FocusPage").Visibility==Visibility.Visible) UpdateFocusValues();
        }

        void ChangeFocus(Action action)
        {
            customMinutes=null;
            action();
            UpdateFocusPill();
            SaveFocus(true);
            DrawFocus();
        }

        // null toggles start/pause, true ends and false rewinds the current round.
        void ControlFocus(bool? end)
        {
            DateTime local=FocusNow();
            bool running=focusTimer.Running;
            var result=focusTimer.Pause(local);
            if(result!=FocusEvent.None) { FocusFinished(result); return; }
            ChangeFocus(delegate {
                if(end.HasValue) focusTimer.Reset(end.Value);
                else if(!running) focusTimer.Start(local);
            });
        }

        static string DurationText(long ticks, bool precise=false)
        {
            long minutes=ticks/TimeSpan.TicksPerMinute;
            long seconds=ticks/TimeSpan.TicksPerSecond%60;
            if(ticks==0) return "0 分钟";
            if(minutes==0) return seconds+" 秒";
            string text=minutes<60 ? minutes+" 分钟" : minutes/60+" 小时 "+minutes%60+" 分";
            return precise ? text+" "+seconds+" 秒" : text;
        }

        void UpdateFocusValues()
        {
            countdown.Text=focusTimer.TimeLeft;
            double f=focusTimer.FractionLeft;
            if(f>=1) focusArc.Data=new EllipseGeometry(new Point(66,66),60,60);
            else
            {
                double angle=2*Math.PI*f;
                var end=new Point(66+60*Math.Sin(angle),66-60*Math.Cos(angle));
                var path=new StreamGeometry();
                using(var context=path.Open())
                {
                    context.BeginFigure(new Point(66,6),false,false);
                    context.ArcTo(end,new Size(60,60),0,f>.5,SweepDirection.Clockwise,true,false);
                }
                path.Freeze();
                focusArc.Data=path;
            }

            var week=focusTimer.Week(now);
            todayDuration.Text=DurationText(week[6].Ticks);
            weekDuration.Text=DurationText(week.Sum(x=>x.Ticks));
            double peak=Math.Max(TimeSpan.TicksPerMinute,week.Max(x=>x.Ticks));
            for(int i=0;i<7;i++)
            {
                var day=week[i];
                focusBars[i].Height=day.Ticks==0 ? 0 : Math.Max(4,day.Ticks/peak*53);
                focusColumns[i].ToolTip=day.Date+"   "+DurationText(day.Ticks,true)+"   完成 "+day.Count+" 次";
            }
        }

        FrameworkElement FocusDial()
        {
            var dial=new Grid { Width=132, Height=132, HorizontalAlignment=HorizontalAlignment.Left };
            dial.Children.Add(new Ellipse { Width=128, Height=128, Stroke=trackBrush, StrokeThickness=8 });
            focusArc=new Path { Stroke=data.Focus.Mode==FocusMode.Work ? jade : orange, StrokeThickness=8,
                StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round };
            dial.Children.Add(focusArc);
            var stack=new StackPanel { VerticalAlignment=VerticalAlignment.Center, HorizontalAlignment=HorizontalAlignment.Center };
            countdown=Label("",focusTimer.Minutes>=100 ? 30 : 35,ink,true);
            countdown.HorizontalAlignment=HorizontalAlignment.Center;
            countdown.FontFamily=new FontFamily("Segoe UI");
            stack.Children.Add(countdown);
            string state=data.Focus.Mode==FocusMode.Work ? "第 "+(data.Focus.Cycle+1)+" / 4 轮" : "休息时间";
            if(!focusTimer.Running && focusTimer.InProgress) state="已暂停";
            var caption=Label(state,12,muted);
            caption.HorizontalAlignment=HorizontalAlignment.Center;
            stack.Children.Add(caption);
            dial.Children.Add(stack);
            dial.ToolTip="完成 4 轮专注后，可长休息 15 分钟。";
            return dial;
        }

        FrameworkElement FocusModes()
        {
            var modes=new UniformGrid {Rows=1,Columns=3};
            foreach(FocusMode mode in Enum.GetValues(typeof(FocusMode)))
            {
                bool active=data.Focus.Mode==mode;
                string text=mode==FocusMode.Work?"专注":mode==FocusMode.ShortBreak?"短休息":"长休息";
                var b=ActionButton(Label(text,12.5,active?jade:muted,active),text,delegate {
                    if(!active) ChangeFocus(delegate {focusTimer.SetMode(mode);});
                },Double.NaN,31);
                b.Background=active ? surface : Brushes.Transparent;
                b.IsEnabled=active || !focusTimer.InProgress;
                modes.Children.Add(b);
            }
            return new Border { Background=pale,CornerRadius=new CornerRadius(12),Padding=new Thickness(3),Child=modes };
        }

        FrameworkElement FocusLengths()
        {
            if(data.Focus.Mode!=FocusMode.Work)
            {
                var rest=Label(focusTimer.Minutes+" 分钟  ·  休息不计入专注",12.5,muted);
                rest.HorizontalAlignment=HorizontalAlignment.Center;
                return rest;
            }
            if(customMinutes!=null)
            {
                var custom=new StackPanel { Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center };
                var field=new TextBox { Width=52, Height=30, MaxLength=3, Padding=new Thickness(5,1,5,1),
                    Text=customMinutes, TextAlignment=TextAlignment.Center, ToolTip="自定义时长，1–120 分钟" };
                var limit=Label("  1–120 分钟  ",11.5,muted);
                Action apply=delegate {
                    int value;
                    if(Int32.TryParse(field.Text,NumberStyles.None,CultureInfo.InvariantCulture,out value) && value>=1 && value<=120)
                        ChangeFocus(delegate { focusTimer.SetMinutes(value); });
                    else { limit.Foreground=dangerBrush; field.Focus(); field.SelectAll(); }
                };
                Action cancel=delegate { customMinutes=null; DrawFocus(); };
                custom.Children.Add(field); custom.Children.Add(limit);
                var ok=ActionButton(Symbol(CheckPath,17,onJade),"应用时长",apply,34,29);
                ok.Background=jade;
                custom.Children.Add(ok);
                custom.Children.Add(ActionButton(Symbol(ClosePath,17,muted),"取消",cancel,31,29));
                field.TextChanged+=delegate { customMinutes=field.Text; };
                field.KeyDown+=(s,e)=>{
                    if(e.Key==Key.Enter) { e.Handled=true; apply(); }
                    if(e.Key==Key.Escape) { e.Handled=true; cancel(); }
                };
                field.Loaded+=delegate {
                    if(field.IsVisible && !optionsOpen && !Editing && Get<Grid>("PlanOverlay").Visibility!=Visibility.Visible)
                    {
                        field.Focus();
                        field.SelectAll();
                    }
                };
                return custom;
            }
            var row=new UniformGrid { Columns=4, Rows=1 };
            var presets=new[]{15,25,45};
            foreach(int minutes in new[]{15,25,45,0})
            {
                bool active=minutes==0 ? !presets.Contains(data.Focus.Minutes) : minutes==data.Focus.Minutes;
                string title=minutes==0 ? (active?data.Focus.Minutes+" 分":"自定") : minutes+" 分";
                var btn=ActionButton(Label(title,12,active?jade:muted,active),minutes==0?"自定义 1–120 分钟":title,delegate {
                    if(minutes==0) { customMinutes=data.Focus.Minutes.ToString(); DrawFocus(); }
                    else if(!active) ChangeFocus(delegate { focusTimer.SetMinutes(minutes); });
                },Double.NaN,29);
                btn.Background=active ? pale : Brushes.Transparent;
                btn.IsEnabled=!focusTimer.InProgress;
                row.Children.Add(btn);
            }
            return row;
        }

        FrameworkElement FocusActions()
        {
            bool work=data.Focus.Mode==FocusMode.Work, busy=focusTimer.InProgress;
            var row=new StackPanel { Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center };
            string title=focusTimer.Running?"暂停":busy?"继续":work?"开始专注":"开始休息";
            var content=new StackPanel { Orientation=Orientation.Horizontal };
            content.Children.Add(Symbol(focusTimer.Running?"M8,5 V19 M16,5 V19":"M6,4 L19,12 L6,20 Z",16,onJade));
            content.Children.Add(Label("  "+title,13,onJade,true));
            var start=ActionButton(content,title,delegate {ControlFocus(null);},116,36);
            start.Background=jade;
            start.IsEnabled=customMinutes==null;
            row.Children.Add(start);
            var finish=ActionButton(Label(work?"结束":"跳过",13,muted),work?"结束本轮，保留已专注时长":"提前结束休息",
                delegate { ControlFocus(true); },59,36);
            finish.IsEnabled=(busy || !work) && customMinutes==null;
            row.Children.Add(finish);
            var reset=ActionButton(Symbol("M4,11 A8,8 0 1 1 6,18 M4,4 V11 H11",18,muted),
                "重置倒计时，保留已专注时长",delegate { ControlFocus(false); },37,36);
            reset.Background=pale; reset.IsEnabled=busy;
            row.Children.Add(reset);
            return row;
        }

        FrameworkElement FocusStatistics()
        {
            var week=focusTimer.Week(now);
            var stats=new UniformGrid { Columns=2, Rows=1, Margin=new Thickness(4,12,0,0) };
            for(int i=0;i<2;i++)
            {
                var metric=new StackPanel { Margin=new Thickness(i*9,0,0,0) };
                int count=i==0?week[6].Count:week.Sum(x=>x.Count);
                metric.Children.Add(Label((i==0?"今日专注":"近 7 天")+"   ·   完成 "+count+" 次",12,muted));
                var duration=Label("",21,ink,true);
                if(i==0) todayDuration=duration; else weekDuration=duration;
                duration.Margin=new Thickness(0,2,0,0);
                metric.Children.Add(duration);
                metric.ToolTip="只累计实际专注时间。完整结束一轮才计入完成次数。";
                stats.Children.Add(metric);
            }
            return stats;
        }

        FrameworkElement FocusChart()
        {
            var chart=new UniformGrid { Columns=7,Rows=1,Margin=new Thickness(0,9,0,0) };
            for(int i=0;i<7;i++)
            {
                var col=new Grid { Height=77, Background=Brushes.Transparent };
                var bar=new Grid { Width=24,Height=53,VerticalAlignment=VerticalAlignment.Top };
                bar.Children.Add(new Border {Background=trackBrush,Opacity=.5,CornerRadius=new CornerRadius(5)});
                focusBars[i]=new Border {Background=jade,Opacity=i==6 ? 1 : .56,
                    CornerRadius=new CornerRadius(5),VerticalAlignment=VerticalAlignment.Bottom};
                bar.Children.Add(focusBars[i]);
                col.Children.Add(bar);
                var day=Label(i==6?"今天":now.Date.AddDays(i-6).ToString("ddd",zh),11.5,i==6?jade:muted,i==6);
                day.HorizontalAlignment=HorizontalAlignment.Center;
                day.VerticalAlignment=VerticalAlignment.Bottom;
                col.Children.Add(day);
                focusColumns[i]=col;
                chart.Children.Add(col);
            }
            return chart;
        }

        void DrawFocus()
        {
            if(focusTimer==null) return;
            UpdateFocusPill();
            var page=Get<Grid>("FocusPage");
            page.Children.Clear();
            var content=new StackPanel { Margin=new Thickness(20,1,20,0), VerticalAlignment=VerticalAlignment.Top };
            var top=new Grid { Height=140, Margin=new Thickness(4,0,2,0) };
            top.Children.Add(FocusDial());
            var controls=new StackPanel { VerticalAlignment=VerticalAlignment.Center, Width=212,HorizontalAlignment=HorizontalAlignment.Right };
            controls.Children.Add(FocusModes());
            controls.Children.Add(new Border { Height=49, Child=FocusLengths() });
            controls.Children.Add(FocusActions());
            top.Children.Add(controls);
            content.Children.Add(top);
            content.Children.Add(new Border { Height=1, Background=trackBrush,Margin=new Thickness(4,12,4,0) });
            content.Children.Add(FocusStatistics());
            content.Children.Add(FocusChart());
            page.Children.Add(content);
            UpdateFocusValues();
        }
    }
}
