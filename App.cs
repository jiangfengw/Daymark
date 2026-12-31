using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Icon = System.Drawing.Icon;

namespace Daymark
{
    internal sealed partial class Desk
    {
        readonly Store store;
        readonly State data;
        readonly StartupLink login;
        readonly Grid view;
        readonly DispatcherTimer clock = new DispatcherTimer();
        readonly Button pin, fold, settings, minimize, exit;
        readonly CultureInfo zh = CultureInfo.GetCultureInfo("zh-CN");
        DateTime now, selected, tickMinute;
        bool compact, memo, focusPage, closing;
        Window window;
        Forms.NotifyIcon tray;
        double scale;

        static Stream Asset(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
        T Get<T>(string name) where T : class { return (T)view.FindName(name); }
        static Brush Ink(string hex)
        {
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString("#"+hex);
            brush.Freeze();
            return brush;
        }
        static string Day(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        static string Time(DateTime d) { return d.ToString("HH:mm", CultureInfo.InvariantCulture); }
        static string MinuteKey(DateTime d) { return Day(d) + Time(d); }
        static Visibility Show(bool value) { return value ? Visibility.Visible : Visibility.Collapsed; }
        static string Plain(string s)
        {
            return s.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        }

        static TextBlock Label(string value, double size, Brush color, bool bold = false)
        {
            return new TextBlock {
                Text=value, FontSize=size, Foreground=color,
                VerticalAlignment=VerticalAlignment.Center,
                FontWeight=bold ? FontWeights.SemiBold : FontWeights.Normal,
                TextTrimming=TextTrimming.CharacterEllipsis
            };
        }
        static FrameworkElement Symbol(string path, double size, Brush color)
        {
            var p = new System.Windows.Shapes.Path {
                Data=Geometry.Parse(path), Stroke=color, StrokeThickness=1.8,
                StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round,
                StrokeLineJoin=PenLineJoin.Round
            };
            var canvas = new Canvas { Width=24, Height=24 };
            canvas.Children.Add(p);
            return new Viewbox { Width=size, Height=size, Child=canvas };
        }
        static Button ActionButton(object content, string hint, Action click, double w=32, double h=30)
        {
            var b = new Button { Content=content, Width=w, Height=h, ToolTip=hint };
            System.Windows.Automation.AutomationProperties.SetName(b, hint);
            b.Click += delegate { click(); };
            return b;
        }
        const string PinPath = "M8,3 H16 M9,3 V10 L5,15 H19 L15,10 V3 M12,15 V21";
        const string ClosePath = "M6,6 L18,18 M18,6 L6,18";
        const string CheckPath = "M5,12 L10,17 20,7";
        const string RefreshPath = "M20,9 A8.4,8.4 0 1 0 19.7,16 M20,4 V9 H15";
        const string PlusPath = "M5,12 H19 M12,5 V19";

        public Desk(Store storage, State state, DateTime date, StartupLink startup=null)
        {
            login=startup;
            store=storage; data=state; now=date; selected=date.Date;
            using (var stream = Asset("View.xaml")) view=(Grid)XamlReader.Load(stream);
            using (var icon = Asset("Daymark.ico")) {
                var frames = new IconBitmapDecoder(icon, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames;
                Get<Image>("Logo").Source=frames.First(f => f.PixelWidth == 64);
            }
            UsePalette(data.Theme,data.Dark);
            var tools=Get<StackPanel>("Tools");
            pin=ActionButton(null,"置顶", TogglePin);
            fold=ActionButton(null,"收起", ToggleFold);
            settings=ActionButton(null,"外观、额度和启动设置  Ctrl+,",ToggleOptions);
            minimize=ActionButton(null,"最小化",Minimize);
            exit=ActionButton(null,"退出日序",delegate {window.Close();});
            tools.Children.Add(settings);
            tools.Children.Add(pin); tools.Children.Add(fold);
            tools.Children.Add(minimize); tools.Children.Add(exit);
            var hero=Get<Grid>("Hero");
            hero.MouseLeftButtonDown += (s,e) => {
                if(e.ClickCount == 2) ToggleFold();
                else if(e.LeftButton == MouseButtonState.Pressed) window.DragMove();
            };
            Get<Button>("New").Click += delegate { NewItem(); };
            Get<Button>("Assist").Click += delegate { OpenPlan(); };
            Get<Button>("FocusPill").Click += delegate { OpenFocus(); };
            Get<Button>("Today").Click += delegate { SelectDay(now.Date); };
            ConfigureEditor();
            ConfigureFocus();
            ConfigureQuota();
            ConfigureUpdates();
            PaintChrome();
            UpdateFrame();
            Tick(now);
        }

        void UpdateFrame()
        {
            var width=408; var height=compact ? 180 : 696;
            view.Height=height+24;
            Get<Grid>("Panel").Clip=new RectangleGeometry(new Rect(0,0,width,height),21,21);
            Get<Grid>("Body").Visibility=Show(!compact);
            pin.Content=Symbol(PinPath,17,data.Pinned ? onJade : ink);
            pin.Background=data.Pinned ? jade : Brushes.Transparent;
            pin.ToolTip=data.Pinned ? "取消置顶" : "窗口置顶";
            fold.Content=Symbol(compact ? "M5,9 L12,16 19,9" : "M5,15 L12,8 19,15",18,ink);
            fold.ToolTip=compact ? "展开日程" : "仅显示时钟";
            if(window==null) return;
            window.Topmost=data.Pinned;
            window.Height=view.Height*scale;
            var area=SystemParameters.WorkArea;
            if(window.Top>=area.Top && window.Top<area.Bottom && window.Left>=area.Left && window.Left<area.Right)
                window.Top=Math.Min(window.Top,area.Bottom-window.Height);
        }

        void TogglePin()
        {
            data.Pinned=!data.Pinned;
            if(!Persist()) data.Pinned=!data.Pinned;
            UpdateFrame();
        }
        void ToggleFold() {
            if(optionsOpen) CancelOptions();
            compact=!compact; UpdateFrame();
        }
        void NewItem() {
            if(focusPage) SwitchTab(false);
            Edit(null);
        }
        void OpenFocus() {
            if(optionsOpen) CancelOptions();
            if(compact) ToggleFold();
            focusPage=true; memo=false;
            RefreshList(false);
        }
        void Notify(string title,string message) {
            if(tray==null || closing || String.IsNullOrWhiteSpace(message)) return;
            try { tray.ShowBalloonTip(10000,title,message,Forms.ToolTipIcon.None); }
            catch(InvalidOperationException) { }
            catch(System.ComponentModel.Win32Exception) { }
        }
        void Minimize()
        {
            if(tray!=null && tray.Visible) window.Hide();
            else window.WindowState=WindowState.Minimized;
        }
        void Restore()
        {
            window.Show();
            window.WindowState=WindowState.Normal;
            window.Activate();
        }
        void StartTray()
        {
            try
            {
                using (var stream=Asset("Daymark.ico"))
                using (var icon=new Icon(stream,32,32))
                    tray=new Forms.NotifyIcon { Icon=(Icon)icon.Clone(), Text="日序 · 单击打开" };
                tray.MouseClick += (s,e) => { if(e.Button==Forms.MouseButtons.Left) Restore(); };
                tray.BalloonTipClicked += delegate {
                    Restore();
                    if(!Editing && !planning && !optionsOpen) { if(compact) ToggleFold(); if(!focusPage) { memo=false; SelectDay(now.Date); } }
                };
                var menu = new Forms.ContextMenuStrip();
                menu.Items.Add("打开日序",null,delegate { Restore(); });
                trayUpdate=menu.Items.Add("检查更新",null,delegate { Restore(); UpdateAction(); });
                menu.Items.Add("退出",null,delegate { window.Close(); });
                tray.ContextMenuStrip=menu;
                tray.Visible=true;
                minimize.ToolTip="最小化到托盘";
            }
            catch (Exception)
            {
                if(tray!=null) tray.Dispose();
                tray=null;
            }
        }

        void Tick(DateTime local)
        {
            var previous=now;
            now=local;
            TickFocus(); UpdateFocusPill(); TickQuota();
            Get<TextBlock>("Seconds").Text=now.ToString("ss",CultureInfo.InvariantCulture);
            if(MinuteKey(now)==MinuteKey(tickMinute)) return;
            if(selected==previous.Date && !Editing) selected=now.Date;
            Get<TextBlock>("Hours").Text=Time(now);
            Get<TextBlock>("Date").Text=now.ToString("M 月 d 日   dddd",zh);
            var minute=now.Date.AddHours(now.Hour).AddMinutes(now.Minute);
            if(tray!=null && tickMinute!=DateTime.MinValue && minute>tickMinute)
            {
                var after = tickMinute < minute.AddMinutes(-5) ? minute.AddMinutes(-5) : tickMinute;
                var due=data.Items.Where(x => !x.Done && x.Day==Day(now) && x.Start!="" &&
                    String.CompareOrdinal(x.Day+x.Start,MinuteKey(after))>0 && String.CompareOrdinal(x.Start,Time(now))<=0)
                    .OrderBy(x=>x.Start).ToList();
                if(due.Count>0)
                {
                    string text=String.Join("  ·  ",due.Select(x=>x.Start+"  "+Plain(x.Text)));
                    if(text.Length>140) text=text.Substring(0,139)+"…";
                    Notify("日序 · 日程提醒",text);
                }
            }
            tickMinute=minute;
            RefreshList(false);
            if(quotas!=null) DrawQuotas();
        }

        bool Persist()
        {
            try { store.Save(data); return true; }
            catch(Exception ex)
            {
                MessageBox.Show(window,"保存失败，本次更改未写入磁盘。\n"+ex.Message,"日序",MessageBoxButton.OK,MessageBoxImage.Warning);
                return false;
            }
        }

        void Keys(object sender, KeyEventArgs e)
        {
            bool ctrl=(Keyboard.Modifiers & ModifierKeys.Control)!=0;
            if(planning) {
                if(e.Key!=Key.Escape) return;
                ClosePlan();
            }
            else if(optionsOpen) {
                if(e.Key==Key.Escape) CancelOptions();
                else if(e.Key==Key.Enter && ctrl) SaveOptions();
                else return;
            }
            else if(Editing) {
                if(e.Key==Key.Escape && !Get<DatePicker>("Picker").IsDropDownOpen) CloseEdit();
                else if(ctrl && e.Key==Key.Enter) SaveEdit();
                else return;
            }
            else if(ctrl && (e.Key==Key.N || e.Key==Key.D1 || e.Key==Key.D2 || e.Key==Key.D3 || e.Key==Key.P || e.Key==Key.OemComma)) {
                if(compact) ToggleFold();
                if(e.Key==Key.N) NewItem();
                else if(e.Key==Key.P) OpenPlan();
                else if(e.Key==Key.OemComma) ToggleOptions();
                else if(e.Key==Key.D3) OpenFocus();
                else SwitchTab(e.Key==Key.D2);
            } else return;
            e.Handled=true;
        }

        public void Run(Application app,bool startInTray=false,bool checkUpdates=false,string restartId=null)
        {
            var area=SystemParameters.WorkArea;
            scale=Math.Min(1,Math.Min(area.Height/view.Height, area.Width/view.Width));
            window=new Window {
                Title="日序 · Daymark", Width=view.Width*scale, Height=view.Height*scale,
                AllowsTransparency=true, WindowStyle=WindowStyle.None, ResizeMode=ResizeMode.NoResize,
                Background=Brushes.Transparent, Topmost=data.Pinned, ShowInTaskbar=false, Opacity=OpacityValue(data.Opacity)/100.0,
                Content=new Viewbox { Child=view }, WindowStartupLocation=WindowStartupLocation.Manual
            };
            double x=data.Left ?? (area.Right-window.Width-12), y=data.Top ?? (area.Top+22);
            window.Left=Math.Max(area.Left,Math.Min(area.Right-window.Width,x));
            window.Top=Math.Max(area.Top,Math.Min(area.Bottom-window.Height,y));
            window.PreviewKeyDown+=Keys;
            app.Startup+=delegate {
                StartQuota();
                if(checkUpdates) window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate {
                    if(closing) return;
                    if(restartId!=null) UpdateInstall.Confirm(restartId);
                    CheckUpdates();
                }));
            };
            window.Closing+=(s,e)=>{
                if(updateHandoff) {e.Cancel=true;return;}
                if(Editing && DraftChanged() && MessageBox.Show(window,"放弃未保存的内容并退出？","日序",
                   MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)
                { e.Cancel=true; window.Dispatcher.BeginInvoke(new Action(Restore)); return; }
                if(planning && !CanExitPlan()) {e.Cancel=true;window.Dispatcher.BeginInvoke(new Action(Restore));return;}
                closing=true;
                updateStop.Cancel();
                clock.Stop();
                CancelGeneration(); StopQuota(); StopFocus();
                if(window.WindowState==WindowState.Normal && (data.Left!=window.Left || data.Top!=window.Top)) {
                    data.Left=window.Left; data.Top=window.Top;
                    Persist();
                }
                if(tray!=null) { tray.Visible=false; tray.Dispose(); }
            };
            clock.Interval=TimeSpan.FromSeconds(1);
            clock.Tick+=delegate { Tick(DateTime.Now); };
            StartTray();
            // Decide before the first Show, so the taskbar never flashes on login.
            // Keep a way to restore the window if the notification icon failed.
            bool trayReady=tray!=null && tray.Visible;
            if(!trayReady) window.ShowInTaskbar=true;
            clock.Start();
            if(startInTray && trayReady)
            {
                app.MainWindow=window;
                app.ShutdownMode=ShutdownMode.OnMainWindowClose;
                app.Run();
            }
            else app.Run(window);
        }
    }

    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if(args.Length>0 && args[0]==UpdateInstall.InstallFlag) {
                Environment.ExitCode=UpdateInstall.Apply(args);
                return;
            }
            string restartId=args.Length==2 && args[0]==UpdateInstall.ReadyFlag?args[1]:null;
            bool first;
            bool startup=args.Contains("--startup");
            using(var mutex=new Mutex(true,@"Local\Daymark.Desktop.7C0C9309",out first))
            {
                if(!first) { if(!startup && restartId==null) MessageBox.Show("日序已在运行，单击系统托盘里的日序图标即可打开。","日序"); return; }
                try
                {
                    var app=new Application();
                    var store=new Store(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Daymark"));
                    new Desk(store,store.Load(),DateTime.Now,StartupLink.Current()).Run(app,startup && args.Contains("--tray"),true,restartId);
                }
                catch(Exception ex) {
                    if(restartId==null) MessageBox.Show("日序无法继续运行。\n"+ex.GetBaseException().Message,"日序",MessageBoxButton.OK,MessageBoxImage.Error);
                    Environment.ExitCode=1;
                }
                finally { mutex.ReleaseMutex(); }
            }
        }
    }
}
