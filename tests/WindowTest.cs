using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Daymark
{
    // Opt-in smoke test for a Windows desktop with a notification area.
    internal sealed partial class Desk
    {
        [DllImport("user32.dll", EntryPoint="GetWindowLongW", ExactSpelling=true)]
        static extern int WindowTestStyle(IntPtr handle, int index);

        [DllImport("user32.dll", EntryPoint="GetWindow", ExactSpelling=true)]
        static extern IntPtr WindowTestRelated(IntPtr handle, uint command);

        void CheckTrayState(string stage, bool visible, bool beforeFirstShow=false)
        {
            if(window.ShowInTaskbar || window.IsVisible!=visible || !clock.IsEnabled || tray==null || !tray.Visible)
                throw new Exception(stage+": unexpected taskbar, visibility, timer or tray state");
            // Tray startup may have no HWND until the user first opens the widget.
            IntPtr handle=new WindowInteropHelper(window).Handle;
            if(handle==IntPtr.Zero)
            {
                if(!beforeFirstShow) throw new Exception(stage+": missing window handle");
            }
            else
            {
                const int GWL_EXSTYLE=-20, WS_EX_APPWINDOW=0x40000, WS_EX_TOOLWINDOW=0x80;
                const uint GW_OWNER=4;
                int style=WindowTestStyle(handle,GWL_EXSTYLE);
                if((style & WS_EX_APPWINDOW)!=0 ||
                    ((style & WS_EX_TOOLWINDOW)==0 && WindowTestRelated(handle,GW_OWNER)==IntPtr.Zero))
                    throw new Exception(stage+": native window is eligible for the taskbar");
            }
            Console.WriteLine("PASS "+stage+" without a taskbar button, timer and tray active");
        }

        internal void SmokeTest(Application app,bool trayStartup)
        {
            Exception error=null;
            app.Startup+=delegate {
                window.ShowActivated=false;
                window.Opacity=0;
                window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate {
                    try {
                        if(trayStartup) {
                            CheckTrayState("Tray startup",false,true);
                            window.Show();
                            window.UpdateLayout();
                        }
                        if(!window.IsLoaded) throw new Exception("Window did not initialize");
                        CheckTrayState(trayStartup?"First reveal":"Visible startup",true);
                        minimize.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        CheckTrayState("Minimize to tray",false);
                        window.Show();
                        window.UpdateLayout();
                        CheckTrayState("Restore from tray",true);
                        double height=window.Height;
                        fold.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        window.UpdateLayout();
                        if(window.Height>=height) throw new Exception("Collapse failed");
                        fold.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        window.UpdateLayout();
                        if(window.Height!=height) throw new Exception("Expand failed");
                        Get<Button>("New").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        window.UpdateLayout();
                        if(!Editing || !Draft.IsVisible) throw new Exception("Editor unavailable");
                        Get<Button>("Cancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        if(Editing) throw new Exception("Close editor failed");
                        Console.WriteLine("PASS Collapse, expand and edit via native controls");
                        settings.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        window.UpdateLayout();
                        if(!optionsOpen || !Get<Grid>("Options").IsVisible) throw new Exception("Settings unavailable");
                        PreviewPalette(1,true);
                        window.UpdateLayout();
                        if(!isDark || themeIndex!=1) throw new Exception("Theme did not change");
                        CancelOptions();
                        window.Opacity=0;
                        OpenFocus(); ControlFocus(null);
                        window.UpdateLayout();
                        if(!focusTimer.Running || !Get<Button>("FocusPill").IsVisible) throw new Exception("Clock unavailable");
                        ControlFocus(null);
                        Get<Button>("Assist").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        window.UpdateLayout();
                        if(!tasks.IsVisible || planDate.Template.FindName("PART_Button",planDate)==null) throw new Exception("Task input unavailable");
                        ClosePlan();
                        Console.WriteLine("PASS Theme selector, focus and AI entry point");
                    }
                    catch(Exception ex) {error=ex;}
                    finally {window.Close();}
                }));
            };
            Run(app,trayStartup);
            if(error!=null) throw error;
            if(clock.IsEnabled || !store.Load().Left.HasValue) throw new Exception("Shutdown failed");
            Console.WriteLine("PASS Close and persist placement");
        }
    }
    internal static class WindowTest
    {
        [STAThread]
        static int Main(string[] args)
        {
            try {
                var app=new Application();
                var root=Path.Combine(Path.GetTempPath(),"Daymark-window-"+Guid.NewGuid().ToString("N"));
                var store=new Store(root);
                new Desk(store,new State { QuotaMinutes=0 },DateTime.Now).SmokeTest(app,args.Length>0);
                return 0;
            }
            catch(Exception ex) {Console.WriteLine(ex.ToString());return 1;}
        }
    }
}
