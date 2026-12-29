using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Daymark
{
    internal sealed partial class Desk
    {
        Entry original;
        bool asMemo, loadingEditor;
        string draftStart, draftEnd;
        DateTime? draftDay;
        bool Editing { get { return Get<Grid>("Shade").Visibility==Visibility.Visible; } }
        TextBox Draft { get { return Get<TextBox>("Draft"); } }
        DatePicker Picker { get { return Get<DatePicker>("Picker"); } }
        TextBox Begin { get { return Get<TextBox>("BeginTime"); } }
        TextBox End { get { return Get<TextBox>("EndTime"); } }

        void ConfigureEditor()
        {
            Get<Button>("Dismiss").Content=Symbol(ClosePath,18,ink);
            Get<Button>("Dismiss").Click+=delegate { CloseEdit(); };
            Get<Button>("Cancel").Click+=delegate { CloseEdit(); };
            Get<Button>("AsMemo").Click+=delegate { SetType(true); };
            Get<Button>("AsPlan").Click+=delegate { SetType(false); };
            Get<Button>("Save").Click+=delegate { SaveEdit(); };
            Get<Button>("Delete").Click+=delegate { DeleteItem(); };
            Picker.DisplayDateStart=new DateTime(1900,1,1);
            Picker.DisplayDateEnd=new DateTime(9998,12,31);
            Picker.SelectedDateChanged+=delegate { UpdateHint(); };
            Picker.DateValidationError+=(s,e)=>{ e.ThrowException=false; Picker.SelectedDate=null; };
            Begin.TextChanged+=delegate { UpdateHint(); };
            End.TextChanged+=delegate { UpdateHint(); };
            Draft.TextChanged+=delegate { UpdateHint(); };
        }

        void Edit(Entry entry)
        {
            original=entry;
            loadingEditor=true;
            Get<Grid>("Shade").Visibility=Visibility.Visible;
            Get<Grid>("Body").IsEnabled=false;
            Get<Grid>("Hero").IsEnabled=false;
            Get<Button>("Delete").Visibility=Show(entry!=null);
            Draft.Text=entry==null?"":entry.Text;
            bool plan=entry!=null && entry.Day!="";
            Picker.SelectedDate=plan?DateTime.ParseExact(entry.Day,"yyyy-MM-dd",CultureInfo.InvariantCulture):selected;
            int start=selected==now.Date? ((now.Hour*60+now.Minute)/15+1)*15 : 9*60;
            if(!plan && start+30>=24*60) { start=0; Picker.SelectedDate=selected.AddDays(1); }
            Begin.Text=plan?entry.Start:Time(selected.AddMinutes(start));
            End.Text=plan?entry.End:Time(selected.AddMinutes(start+30));
            draftStart=Begin.Text; draftEnd=End.Text; draftDay=Picker.SelectedDate;
            loadingEditor=false;
            SetType(entry==null?memo:!plan);
            Draft.CaretIndex=Draft.Text.Length;
            Draft.Focus();
        }
        void SetType(bool note)
        {
            asMemo=note;
            Get<TextBlock>("EditorTitle").Text=(original==null?"新建":"编辑")+(note?"备忘":"日程");
            Get<StackPanel>("When").Visibility=Show(!note);
            Get<Button>("AsMemo").Background=note?pale:Brushes.Transparent;
            Get<Button>("AsPlan").Background=note?Brushes.Transparent:pale;
            Get<Button>("AsMemo").FontWeight=note?FontWeights.Bold:FontWeights.Normal;
            Get<Button>("AsPlan").FontWeight=note?FontWeights.Normal:FontWeights.Bold;
            Draft.Height=note?216:126;
            UpdateHint();
        }
        bool DraftChanged()
        {
            return Draft.Text!=(original==null?"":original.Text) || asMemo!=(original==null?memo:original.Day=="")
                || (!asMemo && (draftStart!=Begin.Text || draftEnd!=End.Text || draftDay!=Picker.SelectedDate));
        }
        void CloseEdit()
        {
            if(DraftChanged() && MessageBox.Show(window,"放弃这次修改？","日序",MessageBoxButton.YesNo,
                MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            HideEditor();
        }
        void HideEditor()
        {
            Get<Grid>("Body").IsEnabled=true;
            Get<Grid>("Hero").IsEnabled=true;
            Get<Grid>("Shade").Visibility=Visibility.Collapsed;
            original=null;
            Get<Button>("New").Focus();
        }
        static string Normalize(string s)
        {
            DateTime d;
            return DateTime.TryParseExact(s.Trim().Replace('：',':'),new[]{"HH:mm","H:mm","HHmm","Hmm"},
                CultureInfo.InvariantCulture,DateTimeStyles.None,out d)?Time(d):null;
        }
        bool UpdateHint()
        {
            if(loadingEditor || !Editing) return false;
            bool valid=true, warn=false;
            string message="只保存在本机。切换到日程即可安排时间。";
            if(!asMemo)
            {
                string begin=Normalize(Begin.Text), end=Normalize(End.Text);
                if(!Picker.SelectedDate.HasValue) { valid=false; message="请选择日期"; }
                else if(begin==null || end==null) { valid=false; message="请用 24 小时制填写时间，例如 09:30"; }
                else if(String.CompareOrdinal(begin,end)>=0) { valid=false; message="结束须晚于开始，跨天请分成两条日程"; }
                else
                {
                    string day=Day(Picker.SelectedDate.Value);
                    var other=data.Items.FirstOrDefault(x=>x!=original && !x.Done && x.Day==day &&
                        String.CompareOrdinal(begin,x.End)<0 && String.CompareOrdinal(end,x.Start)>0);
                    warn=other!=null;
                    message=warn?"与 "+other.Start+"–"+other.End+" 的日程重叠，仍可保存。":
                        String.CompareOrdinal(day+begin,MinuteKey(now))<=0?"开始时间已到，保存后不会补发提醒。":
                        (original!=null && original.Done && original.Day!="")?"此日程已完成，取消勾选后才能接收提醒。":
                        "在日序运行时，系统托盘会在开始时间提醒你。";
                }
            }
            if(String.IsNullOrWhiteSpace(Draft.Text)) {
                if(valid) message=asMemo?"写下需要记住的内容":"输入日程内容，第一行将作为标题";
                valid=false;
            }
            var hint=Get<TextBlock>("Hint");
            hint.Text=message; hint.Foreground=warn || (!valid && Draft.Text.Length>0)?orange:muted;
            Get<Button>("Save").IsEnabled=valid;
            return valid;
        }
        void SaveEdit()
        {
            // Commit any typed date before validating the selected day.
            if(Picker.IsKeyboardFocusWithin) Draft.Focus();
            if(!UpdateHint()) return;
            var next=new Entry {
                Text=Draft.Text.Trim(), Day=asMemo?"":Day(Picker.SelectedDate.Value),
                Start=asMemo?"":Normalize(Begin.Text), End=asMemo?"":Normalize(End.Text),
                Done=original!=null && original.Done && (asMemo || original.Day!="")
            };
            int index=original==null?0:data.Items.IndexOf(original);
            if(original!=null) { next.Id=original.Id; data.Items[index]=next; }
            else data.Items.Insert(0,next);
            if(!Persist()) {
                if(original==null) data.Items.RemoveAt(0); else data.Items[index]=original;
                return;
            }
            memo=asMemo;
            if(!memo) selected=Picker.SelectedDate.Value.Date;
            HideEditor();
            RefreshList(true);
            if(!memo) {
                int row=data.Items.Count(x=>x.Day==next.Day && String.CompareOrdinal(x.Start,next.Start)<0);
                Get<ScrollViewer>("Scroll").ScrollToVerticalOffset(Math.Max(0,row-1)*RowHeight);
            }
        }
        void DeleteItem()
        {
            if(original==null || MessageBox.Show(window,original.Day==""?"删除这条备忘？":"删除这条日程？",
                "日序",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            int index=data.Items.IndexOf(original);
            data.Items.RemoveAt(index);
            if(!Persist()) { data.Items.Insert(index,original); return; }
            HideEditor();
            RefreshList(false);
        }
    }
}
