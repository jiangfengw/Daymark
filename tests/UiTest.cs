using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Daymark
{
    internal sealed partial class Desk
    {
        void Render(string filename)
        {
            var size=new Size(view.Width,view.Height);
            view.Measure(size);
            view.Arrange(new Rect(size));
            view.UpdateLayout();
            var output=new RenderTargetBitmap((int)size.Width*2,(int)size.Height*2,192,192,PixelFormats.Pbgra32);
            output.Render(view);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(output));
            using(var stream=File.Create(filename+".png")) encoder.Save(stream);
        }
        static void Check(bool ok, string name)
        {
            if(!ok) throw new Exception(name);
            Console.WriteLine("PASS "+name);
        }
        void Add(string from,string to,string note,bool isDone=false,int offset=0)
        {
            data.Items.Add(new Entry {Day=Day(now.AddDays(offset)), Text=note, Start=from, End=to, Done=isDone});
        }
        internal void Test()
        {
            Render("empty");
            Check(Get<Grid>("Empty").IsVisible || Get<Grid>("Empty").Visibility==Visibility.Visible, "empty planner");
            SwitchTab(true);
            Edit(null);
            Draft.Text="整理阅读笔记\r\n补上第三章的例子";
            SaveEdit();
            Check(store.Load().Items.Count==1 && data.Items[0].Day=="", "create a memo");
            Edit(data.Items[0]); SetType(false);
            Begin.Text="15:45"; End.Text="15:30";
            Check(!UpdateHint(), "block reversed time");
            Begin.Text="25:00";
            Check(!UpdateHint(), "block invalid clock");
            Begin.Text="9:00"; End.Text="0930";
            SaveEdit();
            Check(!memo && store.Load().Items[0].Start=="09:00" && data.Items.Count==1,"memo to plan");
            ToggleDone(data.Items[0]);
            Check(store.Load().Items[0].Done,"complete");
            Add("09:30","10:30","写项目方案");
            Add("11:00","11:30","小组例会");
            Add("14:00","15:30","修改论文插图");
            Add("18:30","19:15","去公园跑步");
            Add("09:00","10:00","预约取件",false,1);
            Add("10:00","11:00","书店取书",false,3);
            data.Items.Add(new Entry { Text="下班路上买咖啡豆"});
            data.Items.Add(new Entry { Text="周末徒步路线\r\n查一下沿途的补给点和返程车次"});
            data.PendingResetUtcTicks=now.ToUniversalTime().AddSeconds(2).Ticks;
            DrawQuotas();
            Check(resetLabel.Text=="00:00:02 后重置","cached deadline");
            now=now.AddSeconds(1);
            TickQuota();
            Check(resetLabel.Text=="00:00:01 后重置","live countdown");
            now=now.AddSeconds(-1);
            data.PendingResetUtcTicks=0;
            checkedAt=now;
            quotas=new List<QuotaWindow> {
                new QuotaWindow { Minutes=300,Remaining=72,Reset=now.Date.AddHours(13).AddMinutes(30) },
                new QuotaWindow { Minutes=10080,Remaining=41,Reset=now.Date.AddDays(4).AddHours(9) }
            };
            DrawQuotas();
            RefreshList(true);
            Render("preview");
            ExtendedTests();
            Check(Get<StackPanel>("Week").Children.Count==9 && Get<StackPanel>("Entries").Children.Count==5,"week and day filter");
            Edit(data.Items[1]); End.Text="11:10";
            Check(UpdateHint() && Get<TextBlock>("Hint").Text.Contains("重叠"),"overlap warning");
            End.Text="10:30";
            Render("editor");
            Check(Get<Grid>("Shade").ActualHeight>600 && Draft.ActualHeight>100,"editor visible");
            SaveEdit();
            SwitchTab(true);
            Render("memos");
            Check(Get<StackPanel>("Entries").Children.Count==2,"memos filtered");
            Check(Get<StackPanel>("Entries").ActualHeight>=2*RowHeight,"memo rows visible");
            Edit(null);
            Draft.Text=new string('长',12000);
            SaveEdit();
            Check(store.Load().Items[0].Text.Length==12000,"long memo round trip");
            Edit(data.Items[0]);
            Draft.Text="采购清单";
            SaveEdit();
            Check(store.Load().Items[0].Text=="采购清单","replace memo text");
            SwitchTab(false);
            SelectDay(now.Date.AddDays(1));
            Check(Get<StackPanel>("Entries").Children.Count==1,"selected date");
            SelectDay(now.Date);
            ToggleFold(); Render("clock");
            Check(view.Height==204,"compact clock");
            ToggleFold();
            Tick(now.Date.AddDays(1));
            Check(selected==now.Date && Get<StackPanel>("Entries").Children.Count==1,"midnight");
            Tick(now.Date.AddHours(23).AddMinutes(50));
            Edit(null);
            Check(Picker.SelectedDate==now.Date.AddDays(1) && Begin.Text=="00:00" && End.Text=="00:30","schedule late at night");
            HideEditor();
            var note=data.Items.First(x=>x.Day=="");
            note.Done=true;
            SwitchTab(true); Edit(note); SetType(false); SaveEdit();
            Check(!store.Load().Items.First(x=>x.Id==note.Id).Done,"reactivate completed memo when scheduling");
            var layout=new Viewbox {Child=view};
            layout.Measure(new Size(324,540));
            layout.Arrange(new Rect(0,0,324,540));
            layout.UpdateLayout();
            Check(view.ActualHeight==720 && layout.ActualWidth<=324 && layout.ActualHeight<=540,
                "window scales down to a small work area");
        }
        void ExtendedTests()
        {
            var day=now.Date;
            ToggleOptions(); PreviewPalette(1,false);
            draftInterval=5; draftWarning=30; draftOpacity=87; draftLogin=1; DrawOptions();
            Render("settings");
            SaveOptions();
            var loaded=store.Load();
            Check(loaded.Theme==1 && loaded.Opacity==87 && loaded.QuotaMinutes==5 && loaded.LowThreshold==30,
                "appearance and quota settings persist");
            Check(login.Read()==1,"startup preference saved in isolated test directory");
            ToggleOptions(); PreviewPalette(2,true);
            Render("night-settings");
            Check(updateControl.ActualWidth>0 && updateControl.IsEnabled && updatePill.Visibility==Visibility.Collapsed,"manual update check available");
            available=new UpdateRelease(new Version(2,3,4),new string('a',64),100);
            PaintUpdate();
            Render("update-ready");
            Check(updatePill.IsVisible || updatePill.Visibility==Visibility.Visible,"update available in header");
            Check(((TextBlock)updateControl.Content).Text.Contains("2.3.4"),"settings show new version");
            downloading=true;PaintUpdate();
            Check(!updateControl.IsEnabled && !updatePill.IsEnabled,"block duplicate update");
            downloading=false; available=null; PaintUpdate();
            draftLogin=2;
            CancelOptions();
            Check(login.Read()==1,"cancel leaves login shortcut unchanged");
            ToggleOptions(); draftLogin=0; SaveOptions();
            Check(login.Read()==0,"disable sign-in launch");
            Check(!isDark && themeIndex==1,"cancel theme change");
            var minutes=new[]{90,65,105,25,75,50,50};
            for(int i=0;i<7;i++) data.Focus.Days.Add(new FocusDay {Date=Day(day.AddDays(i-6)),
                Ticks=TimeSpan.FromMinutes(minutes[i]).Ticks,Count=minutes[i]/25});
            OpenFocus();ControlFocus(null);
            for(int i=0;i<80;i++) Tick(now.AddSeconds(1));
            Render("focus");
            Check(FocusSummary().Contains("23:40") && Get<Grid>("FocusPage").ActualHeight>=310,"focus timer running");
            ToggleFold(); Render("mini-focus"); ToggleFold();
            ControlFocus(null);
            Check(FocusSummary()=="暂停  23:40","paused timer stays accessible");
            Check(store.Load().Focus.ElapsedTicks==TimeSpan.FromSeconds(80).Ticks,"pause saves focus");
            ToggleOptions(); PreviewPalette(2,true); SaveOptions();
            quotas[0].Remaining=13;
            DrawQuotas(); Render("focus-night");
            SwitchTab(false); Render("city");
            Edit(null); Render("dark-editor"); HideEditor();
            ToggleOptions(); PreviewPalette(0,true); SaveOptions();
            OpenPlan();
            tasks.Text="完成论文第三章，拆出能独立完成的小任务。\r\n下午留出半小时整理参考文献。";
            Render("plan");
            PickNotes(); PlanInput();
            Check(tasks.Text.Contains("第三章"),"plan input round trip");
            int oldCount=data.Items.Count;
            var sample=new List<Entry> {
                new Entry{Day=Day(day),Start="10:30",End="11:00",Text="列出第三章的小节和论点"},
                new Entry{Day=Day(day),Start="11:30",End="12:15",Text="起草研究方法与实验设计"},
                new Entry{Day=Day(day),Start="12:15",End="13:00",Text="整理实验数据并补写图表说明"},
                new Entry{Day=Day(day),Start="15:30",End="16:00",Text="核对正文引文与参考文献"},
                new Entry{Text="通读并修订初稿  40分钟"}};
            PreviewPlan(sample,true);Render("plan-preview");
            Check(data.Items.Count==oldCount,"preview is read-only");
            included.Remove(sample[2]);
            CommitPlan();
            Check(!planning && data.Items.Count==oldCount+4 && !data.Items.Contains(sample[2]),"commit chosen tasks and leftover memo");
            data.Items.RemoveAll(sample.Contains);
            ToggleOptions(); PreviewPalette(0,false); draftWarning=20;draftInterval=15;draftOpacity=100;SaveOptions();
            quotas[0].Remaining=72;
            DrawQuotas(); SwitchTab(false);
        }
    }
    internal static class UiTest
    {
        [STAThread]
        static int Main()
        {
            try {
                var app=new Application();
                var store=new Store(Path.Combine(Path.GetDirectoryName(typeof(UiTest).Assembly.Location),"sample"));
                string exe=typeof(UiTest).Assembly.Location;
                var desk=new Desk(store,store.Load(),new DateTime(2026,12,23,9,42,16),new StartupLink(Path.GetDirectoryName(exe),exe));
                desk.Test();
                app.Shutdown();
                return 0;
            } catch(Exception ex) { Console.WriteLine(ex.ToString()); return 1; }
        }
    }
}
