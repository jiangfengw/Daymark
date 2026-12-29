using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace Daymark
{
    internal sealed partial class Desk
    {
        bool planning;
        CancellationTokenSource generation;
        TextBox tasks,fromTime,toTime;
        DatePicker planDate;
        TextBlock planStatus;
        List<Entry> proposed;
        readonly HashSet<Entry> included=new HashSet<Entry>();
        StackPanel PlanContent { get {return Get<StackPanel>("PlanContent");} }

        void PlanHeader(string title)
        {
            var panel=PlanContent;
            panel.Children.Clear();
            var head=new DockPanel {Margin=new Thickness(0,0,0,9)};
            var close=ActionButton(Symbol(ClosePath,17,ink),"关闭规划  Esc",ClosePlan,28,28);
            DockPanel.SetDock(close,Dock.Right);
            head.Children.Add(close); head.Children.Add(Symbol(Spark,20,jade));
            head.Children.Add(Label("  "+title,17,ink,true));
            panel.Children.Add(head);
        }
        TextBlock Explanation(string message,double top=5)
        {
            var t=CaptionText(message,top,4);
            t.TextWrapping=TextWrapping.Wrap;
            t.TextTrimming=TextTrimming.None;
            t.LineHeight=19;
            return t;
        }
        void OpenPlan()
        {
            planning=true;
            Get<Grid>("Hero").IsEnabled=Get<Grid>("Body").IsEnabled=false;
            Get<Grid>("PlanOverlay").Visibility=Visibility.Visible;
            var day=selected<now.Date?now.Date:selected;
            if(day==now.Date && now.Hour>=21) day=day.AddDays(1);
            int start=day==now.Date?Math.Max(540,(now.Hour*60+now.Minute+15)/15*15):540;
            planDate=new DatePicker { SelectedDate=day,DisplayDateStart=now.Date,DisplayDateEnd=new DateTime(9998,12,31),
                Height=35,Width=148,Language=XmlLanguage.GetLanguage("zh-CN"),VerticalContentAlignment=VerticalAlignment.Center,
                Background=field,BorderBrush=trackBrush };
            planDate.DateValidationError+=(s,e)=>{e.ThrowException=false;planDate.SelectedDate=null;};
            fromTime=new TextBox{Text=Time(day.AddMinutes(start)),Width=74,Height=35,MaxLength=5};
            toTime=new TextBox{Text=start>900?"22:30":"18:00",Width=74,Height=35,MaxLength=5};
            tasks=new TextBox {Height=146,VerticalContentAlignment=VerticalAlignment.Top,MaxLength=8000,AcceptsReturn=true,
                TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            PlanInput();
        }
        void PlanInput(string error=null)
        {
            proposed=null;
            included.Clear();
            PlanHeader("规划一天");
            var column=PlanContent;
            column.Children.Add(Explanation("写下目标、优先级或预计时长，自动避开已有日程。"));
            var taskHeader=new DockPanel {Margin=new Thickness(0,12,0,7)};
            var load=Choice("从备忘选取",false,PickNotes,99,28);
            load.IsEnabled=data.Items.Any(x=>x.Day=="" && !x.Done);
            DockPanel.SetDock(load,Dock.Right); taskHeader.Children.Add(load);
            taskHeader.Children.Add(Label("想完成的事",14,ink,true));
            column.Children.Add(taskHeader);
            var box=new Grid();
            // Reuse the text, not the visual parent, when returning from a preview.
            if(tasks.Parent is Grid) ((Grid)tasks.Parent).Children.Remove(tasks);
            box.Children.Add(tasks);
            var placeholder=Explanation("例如，完成论文第三章初稿，预留半小时整理参考文献。");
            placeholder.IsHitTestVisible=false;
            placeholder.Margin=new Thickness(12,10,14,0);
            placeholder.VerticalAlignment=VerticalAlignment.Top;
            placeholder.SetBinding(UIElement.VisibilityProperty,new System.Windows.Data.Binding("Text.Length")
                {Source=tasks,Converter=new EmptyHint()});
            box.Children.Add(placeholder); column.Children.Add(box);
            column.Children.Add(CaptionText("计划日期与可用时段",15,7));
            var times=new StackPanel{Orientation=Orientation.Horizontal};
            foreach(FrameworkElement input in new FrameworkElement[]{planDate,fromTime,toTime})
            {
                if(input.Parent is StackPanel) ((StackPanel)input.Parent).Children.Remove(input);
                if(input==fromTime) input.Margin=new Thickness(10,0,0,0);
                if(input==toTime) times.Children.Add(Label(" – ",14,muted));
                times.Children.Add(input);
            }
            column.Children.Add(times);
            var info=new StackPanel();
            info.Children.Add(Explanation("AI 会把框内任务和可用总时长发送给 Codex，消耗账号额度。你确认后才会写入日程。",0));
            info.Children.Add(Explanation("本地排程按行安排，每行默认 25 分钟。也可在行末写「 40分钟」。",3));
            column.Children.Add(new Border{CornerRadius=new CornerRadius(10),Background=pale,Child=info,
                Margin=new Thickness(0,16,0,0),Padding=new Thickness(12,9,10,6)});
            planStatus=Explanation(error??"",8);
            planStatus.Foreground=dangerBrush;
            planStatus.MinHeight=18;
            column.Children.Add(planStatus);
            var actions=new DockPanel{Margin=new Thickness(0,7,0,0),LastChildFill=false};
            var ai=MainAction("AI 拆解并排程",delegate{Generate(true);},164);
            DockPanel.SetDock(ai,Dock.Right);
            actions.Children.Add(ai);
            actions.Children.Add(Choice("本地排程",false,delegate{Generate(false);},146,37));
            column.Children.Add(actions);
            tasks.Focus();
        }
        sealed class EmptyHint : System.Windows.Data.IValueConverter
        {
            public object Convert(object value,Type targetType,object parameter,CultureInfo culture)
            {return Show(Object.Equals(value,0));}
            public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)
            {throw new NotSupportedException();}
        }
        void PickNotes()
        {
            PlanHeader("从备忘选取");
            PlanContent.Children.Add(Explanation("点一条未完成的备忘，复制到任务框。原备忘会保留。"));
            var list=new StackPanel();
            var message=Explanation("");
            message.Foreground=dangerBrush;
            foreach(var note in data.Items.Where(x=>x.Day==""&&!x.Done))
            {
                var text=Label(Plain(note.Text),14,ink);
                text.Width=281;
                var choose=ActionButton(text,"添加到任务框",delegate {
                    string next=(tasks.Text.Trim()+"\r\n"+note.Text).Trim();
                    if(next.Length>8000) {message.Text="任务内容超过 8000 字，请选一条较短的备忘。";return;}
                    tasks.Text=next; tasks.CaretIndex=tasks.Text.Length; PlanInput();
                },306,43);
                choose.Background=field;choose.Margin=new Thickness(0,2,0,2);list.Children.Add(choose);
            }
            PlanContent.Children.Add(new ScrollViewer{Content=list,MaxHeight=345,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            PlanContent.Children.Add(message);
            PlanContent.Children.Add(MainAction("返回",delegate{PlanInput();},105));
        }
        async void Generate(bool ai)
        {
            if(generation!=null) return;
            if(planDate.IsKeyboardFocusWithin) tasks.Focus();
            string text=tasks.Text.Trim(),start=Normalize(fromTime.Text),end=Normalize(toTime.Text);
            if(text=="") {planStatus.Text="请先写下要做的事。"; tasks.Focus(); return;}
            if(!planDate.SelectedDate.HasValue) {planStatus.Text="请选择日期。";return;}
            if(start==null || end==null || String.CompareOrdinal(start,end)>=0) {
                planStatus.Text="请填写有效时段，例如 09:00 到 18:00。";return;
            }
            var day=planDate.SelectedDate.Value.Date;
            var busy=data.Items.Where(x=>x.Day==Day(day)).Select(x=>new Entry{Day=x.Day,Start=x.Start,End=x.End}).ToList();
            var source=generation=new CancellationTokenSource();
            var token=source.Token;
            PlanHeader(ai?"正在拆解任务":"正在安排时间");
            PlanContent.Children.Add(Explanation(ai?"Codex 正在估算每一步的用时。等待期间可以取消，已发出的请求仍可能消耗额度。":"正在查找可用时段…"));
            PlanContent.Children.Add(new ProgressBar {Height=5,Margin=new Thickness(0,12,0,19),IsIndeterminate=true,Foreground=jade,Background=trackBrush,BorderThickness=new Thickness(0)});
            PlanContent.Children.Add(Choice("取消生成",false,delegate {CancelGeneration(); PlanInput();},112));
            try {
                var steps=await Task.Run(()=>AiPlanner.Plan(text,day,start,end,busy,ai,token),token);
                if(!token.IsCancellationRequested && planning) PreviewPlan(steps,ai);
            }
            catch(OperationCanceledException) {}
            catch(Exception ex) {
                if(!token.IsCancellationRequested && planning)
                    PlanInput(ex is InvalidOperationException?ex.Message:"暂时无法规划，请重试。");
            }
            finally { if(generation==source) generation=null;source.Dispose(); }
        }
        void PreviewPlan(List<Entry> steps,bool ai)
        {
            proposed=steps;
            included.Clear();
            foreach(var step in steps) included.Add(step);
            PlanHeader(ai?"AI 计划预览":"本地计划预览");
            int unscheduled=steps.Count(x=>x.Day=="");
            var panel=PlanContent;
            string details=planDate.SelectedDate.Value.ToString("M 月 d 日  dddd",zh)+"   ·   "+(steps.Count-unscheduled)+" 条日程";
            panel.Children.Add(Label(details,14,jade,true));
            panel.Children.Add(Explanation(unscheduled>0?
                "有 "+unscheduled+" 步在所选时段放不下，保留勾选会存为备忘。":"已避开已有日程。点击任一步骤，可以取消或重新选中。",9));
            var list=new StackPanel();
            var commit=MainAction("加入计划",CommitPlan,184);
            Action refresh=delegate {
                commit.IsEnabled=included.Count>0;
                commit.Content=Label("确认加入 "+included.Count+" 项",14,onJade,true);
            };
            foreach(var step in steps)
            {
                var row=new DockPanel {Width=286,Margin=new Thickness(0,5,0,5)};
                var circle=new Border {Width=18,Height=18,CornerRadius=new CornerRadius(9),
                    Background=jade,BorderBrush=jade,BorderThickness=new Thickness(1),Child=Symbol(CheckPath,14,onJade)};
                DockPanel.SetDock(circle,Dock.Right); row.Children.Add(circle);
                var description=new StackPanel{Width=254,HorizontalAlignment=HorizontalAlignment.Left};
                bool scheduled=step.Day!="";
                description.Children.Add(Label(scheduled?step.Start+" – "+step.End:"转为备忘",12,scheduled?jade:orange,true));
                var title=Label(step.Text,14,ink);
                title.TextTrimming=TextTrimming.None; title.TextWrapping=TextWrapping.Wrap;
                description.Children.Add(title);row.Children.Add(description);
                var b=ActionButton(row,"选择或跳过此步骤",delegate{
                    bool active=!included.Remove(step);
                    if(active) included.Add(step);
                    circle.Background=active?jade:Brushes.Transparent;
                    circle.Child.Visibility=Show(active);
                    description.Opacity=active?1:.55;
                    refresh();
                },310,Double.NaN);
                b.MinHeight=57;b.Margin=new Thickness(0,2,0,2);b.Background=field;
                list.Children.Add(b);
            }
            panel.Children.Add(new ScrollViewer{Content=list,MaxHeight=375,Margin=new Thickness(0,8,0,3),
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            planStatus=Explanation("");planStatus.Foreground=dangerBrush;
            panel.Children.Add(planStatus);
            var actions=new DockPanel{LastChildFill=false};
            DockPanel.SetDock(commit,Dock.Right);actions.Children.Add(commit);
            actions.Children.Add(Choice("返回修改",false,delegate{PlanInput();},119,37));
            panel.Children.Add(actions);
            refresh();
        }
        void CommitPlan()
        {
            if(proposed==null || included.Count==0) return;
            var entries=proposed.Where(x=>included.Contains(x)).ToList();
            var scheduled=entries.Where(x=>x.Day!="").ToList();
            foreach(var e in scheduled)
            {
                if(String.CompareOrdinal(e.Day+e.Start,MinuteKey(now))<=0 ||
                    data.Items.Any(x=>x.Day==e.Day && String.CompareOrdinal(x.Start,e.End)<0 && String.CompareOrdinal(e.Start,x.End)<0)) {
                    planStatus.Text="部分时段已过或被占用，请取消勾选或返回重新规划。";
                    return;
                }
            }
            data.Items.InsertRange(0,entries);
            if(!Persist()) { data.Items.RemoveRange(0,entries.Count);return; }
            var date=planDate.SelectedDate.Value;
            HidePlan();
            if(scheduled.Count>0) selected=date.Date;
            SwitchTab(scheduled.Count==0);
        }
        bool CanExitPlan()
        {
            return (String.IsNullOrWhiteSpace(tasks.Text) && generation==null && proposed==null) ||
                MessageBox.Show(window,generation!=null?"取消生成并放弃这份草稿？":"放弃本次规划草稿？",
                    "日序",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
        }
        void ClosePlan() { if(CanExitPlan()) HidePlan(); }
        void HidePlan()
        {
            CancelGeneration();
            planning=false;
            proposed=null; included.Clear();
            tasks=fromTime=toTime=null;
            planDate=null; planStatus=null;
            Get<Grid>("Hero").IsEnabled=Get<Grid>("Body").IsEnabled=true;
            Get<Grid>("PlanOverlay").Visibility=Visibility.Collapsed;
            PlanContent.Children.Clear();
            Get<Button>("Assist").Focus();
        }
        void CancelGeneration()
        {
            var c=generation;generation=null;
            if(c!=null) c.Cancel();
        }
    }
}
