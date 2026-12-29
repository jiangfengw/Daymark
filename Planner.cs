using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading.Tasks;

namespace Daymark
{
    internal sealed partial class Desk
    {
        const int RowHeight=53;
        void SwitchTab(bool toNotes)
        {
            focusPage=false;
            memo=toNotes;
            RefreshList(true);
        }
        void SelectDay(DateTime date)
        {
            selected=date.Date;
            RefreshList(true);
        }
        void ChangeWeek(int delta)
        {
            if((delta<0 && selected<new DateTime(1900,1,8)) ||
               (delta>0 && selected>new DateTime(9998,12,24))) return;
            SelectDay(selected.AddDays(delta*7));
        }
        Button Tab(string name,bool active,string shortcut,Action click)
        {
            var p=new StackPanel();
            p.Children.Add(Label(name,16,active?jade:muted,active));
            p.Children.Add(new Border { Height=3, Width=19, Margin=new Thickness(0,5,0,0), CornerRadius=new CornerRadius(2),
                Background=active ? jade : Brushes.Transparent });
            var b=ActionButton(p,name+"  "+shortcut, click,46,41);
            b.Margin=new Thickness(0,6,8,0);
            return b;
        }
        void DrawWeek()
        {
            var week=Get<StackPanel>("Week");
            Get<RowDefinition>("WeekRow").Height=new GridLength(memo?0:62);
            week.Visibility=Show(!memo);
            week.Children.Clear();
            if(memo) return;
            week.Children.Add(ActionButton(Symbol("M15,5 L8,12 15,19",16,muted),"上一周",delegate {ChangeWeek(-1);},24,44));
            var begin=selected.AddDays(-(((int)selected.DayOfWeek+6)%7));
            var marked=new HashSet<string>(data.Items.Where(x=>!x.Done).Select(x=>x.Day));
            for(int i=0;i<7;i++)
            {
                if(begin>DateTime.MaxValue.AddDays(-i)) break;
                var date=begin.AddDays(i);
                bool active=date==selected, today=date==now.Date;
                var face=new StackPanel();
                var dow=Label(today?"今":"一二三四五六日"[i].ToString(),11,active?onJade:(today?jade:muted));
                var num=Label(date.Day.ToString(),16,active?onJade:(today?jade:ink),true);
                dow.HorizontalAlignment=num.HorizontalAlignment=HorizontalAlignment.Center;
                num.Margin=new Thickness(0,1,0,0);
                face.Children.Add(dow); face.Children.Add(num);
                face.Children.Add(new Border {Width=4,Height=4,CornerRadius=new CornerRadius(2),Margin=new Thickness(0,3,0,0),
                    Background=marked.Contains(Day(date))?(active?(isDark?onJade:Ink("FFD69D")):orange):Brushes.Transparent});
                var b=ActionButton(face,date.ToString("yyyy 年 M 月 d 日  dddd",zh),delegate { SelectDay(date); },42,57);
                b.Margin=new Thickness(3,0,3,0);
                b.Background=active?jade:today?pale:Brushes.Transparent;
                week.Children.Add(b);
            }
            week.Children.Add(ActionButton(Symbol("M9,5 L16,12 9,19",16,muted),"下一周",delegate {ChangeWeek(1);},24,44));
        }

        void RefreshList(bool reset)
        {
            var tabs=Get<StackPanel>("Tabs");
            tabs.Children.Clear();
            tabs.Children.Add(Tab("日程",!memo && !focusPage,"Ctrl+1",delegate {SwitchTab(false);}));
            tabs.Children.Add(Tab("备忘",memo && !focusPage,"Ctrl+2",delegate {SwitchTab(true);}));
            tabs.Children.Add(Tab("专注",focusPage,"Ctrl+3",OpenFocus));
            Get<Grid>("ListTitle").Visibility=Get<ScrollViewer>("Scroll").Visibility=Show(!focusPage);
            Get<Grid>("FocusPage").Visibility=Show(focusPage);
            if(focusPage) {
                Get<StackPanel>("Week").Visibility=Get<Grid>("Empty").Visibility=Visibility.Collapsed;
                Get<RowDefinition>("WeekRow").Height=new GridLength(0);
                DrawFocus();
                return;
            }
            DrawWeek();
            var items=data.Items.Where(x=>x.Day==(memo?"":Day(selected)));
            items=memo ? items.OrderBy(x=>x.Done) : items.OrderBy(x=>x.Start,StringComparer.Ordinal).ThenBy(x=>x.End,StringComparer.Ordinal);
            var list=items.ToList();
            var done=list.Count(x=>x.Done);
            bool today=selected==now.Date;
            var title=memo?"全部备忘":(today?"今天  ·  ":"")+selected.ToString(selected.Year==now.Year?"M 月 d 日":"yyyy 年 M 月 d 日",zh);
            Get<TextBlock>("Caption").Text=title+"     "+(list.Count==0?"":done+" / "+list.Count+" 已完成");
            Get<Button>("Today").Visibility=Show(!memo && !today);
            var container=Get<StackPanel>("Entries");
            container.Children.Clear();
            var empty=Get<Grid>("Empty");
            empty.Visibility=Show(list.Count==0);
            empty.Children.Clear();
            if(list.Count==0)
            {
                var p=new StackPanel();
                var glyph=Symbol(memo?"M5,3 H19 V16 L14,21 H5 Z M14,21 V16 H19 M9,8 H15 M9,12 H12":
                    "M3,5 H21 V21 H3 Z M3,10 H21 M7,3 V7 M17,3 V7 M9,15 L11,17 15,13",24,jade);
                p.Children.Add(new Border { Background=pale, Width=48, Height=48, CornerRadius=new CornerRadius(24), Child=glyph, Margin=new Thickness(0,0,0,12) });
                var text=Label(memo?"记下第一条备忘":"安排第一件事",15,jade,true);
                text.HorizontalAlignment=HorizontalAlignment.Center;
                p.Children.Add(text);
                p.Children.Add(Label(memo?"定好时间后，备忘可以转为日程":"点击这里，或按 Ctrl + N 新建日程",12,muted));
                var b=ActionButton(p,"新建",delegate {Edit(null);},238,128);
                b.HorizontalAlignment=HorizontalAlignment.Center;
                b.VerticalAlignment=VerticalAlignment.Center;
                empty.Children.Add(b);
            }
            foreach(var item in list) container.Children.Add(ItemRow(item));
            var scroll=Get<ScrollViewer>("Scroll");
            if(reset)
            {
                scroll.ScrollToTop();
                if(!memo && today) {
                    int idx=list.FindIndex(x=>!x.Done && String.CompareOrdinal(x.End,Time(now))>0);
                    if(idx>0) scroll.ScrollToVerticalOffset(idx*RowHeight);
                }
            }
        }

        void ToggleDone(Entry item)
        {
            item.Done=!item.Done;
            if(!Persist()) item.Done=!item.Done;
            RefreshList(false);
        }
        FrameworkElement ItemRow(Entry item)
        {
            bool live=!memo && !item.Done && selected==now.Date &&
                String.CompareOrdinal(item.Start,Time(now))<=0 && String.CompareOrdinal(Time(now),item.End)<0;
            var row=new Grid { Height=RowHeight-3,Margin=new Thickness(0,0,0,3) };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(40) });
            row.Children.Add(new Border {Background=live?pale:Brushes.Transparent,CornerRadius=new CornerRadius(11)});
            Grid.SetColumnSpan(row.Children[0],2);
            var body=new DockPanel {Width=309};
            if(!memo)
            {
                var t=new StackPanel{Width=51,VerticalAlignment=VerticalAlignment.Center};
                t.Children.Add(Label(item.Start,14,item.Done?muted:jade,true));
                t.Children.Add(Label(item.End,12,muted));
                body.Children.Add(t);
                body.Children.Add(new Border {Width=3,Height=31,Margin=new Thickness(1,0,14,0),CornerRadius=new CornerRadius(2),
                    Background=item.Done?trackBrush:live?orange:jade,Opacity=live?1:.62});
            }
            var lines=new StackPanel {VerticalAlignment=VerticalAlignment.Center};
            var parts=item.Text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            var main=Label(parts.Length>0?parts[0]:"",14.5,item.Done?muted:ink,!item.Done);
            if(item.Done) main.TextDecorations=TextDecorations.Strikethrough;
            lines.Children.Add(main);
            if(live)
            {
                var end=DateTime.ParseExact(item.End,"HH:mm",CultureInfo.InvariantCulture).TimeOfDay;
                var remaining=Math.Ceiling((end-now.TimeOfDay).TotalMinutes);
                lines.Children.Add(Label("进行中  ·  还剩 "+remaining+" 分钟",12,jade));
            }
            else if(parts.Length>1) lines.Children.Add(Label(parts[1],12,muted));
            body.Children.Add(lines);
            var edit=ActionButton(body,item.Text.Length>240?item.Text.Substring(0,240)+"…":item.Text,delegate {Edit(item);},Double.NaN,row.Height);
            edit.HorizontalAlignment=HorizontalAlignment.Stretch;
            row.Children.Add(edit);
            var circle=new Border {CornerRadius=new CornerRadius(10),Width=19,Height=19,BorderThickness=new Thickness(1.4),
                Background=item.Done?jade:Brushes.Transparent, BorderBrush=item.Done?jade:muted};
            if(item.Done) circle.Child=Symbol(CheckPath,14,onJade);
            var button=ActionButton(circle,item.Done?"标为未完成":"完成",delegate {ToggleDone(item);},32,38);
            Grid.SetColumn(button,1);
            row.Children.Add(button);
            return row;
        }
    }
}
