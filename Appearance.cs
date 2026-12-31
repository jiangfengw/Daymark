using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Daymark
{
    internal sealed partial class Desk
    {
        Brush jade, onJade, ink, muted, surface, pale, orange, trackBrush, dangerBrush, field;
        bool isDark, optionsOpen;
        int themeIndex, draftInterval, draftWarning, draftOpacity;
        int savedLogin, draftLogin;
        readonly string[] sceneNames={"松湖","海岸","暮城"};
        const string Spark="M9,3 Q10,10 17,11 Q10,12 9,20 Q8,12 1,11 Q8,10 9,3 Z M19,2 V8 M16,5 H22 M19,15 V21 M16,18 H22";
        const string Gear="M9.5,3 L10,1.7 H14 L14.5,3 15.7,4.6 18.3,4.3 20.7,7.4 19.6,9.7 20.1,12 22,13.7 20.4,17.2 17.8,17.5 16.2,19.1 15.4,21.5 11.4,22 9.8,20 7.6,19.2 5.1,19.7 2.7,16.5 3.7,14.1 3.3,12 1.6,10.2 3,6.7 5.7,6.4 7.5,4.7 Z M15.7,12 A3.7,3.7 0 1 1 8.3,12 A3.7,3.7 0 1 1 15.7,12";

        int OpacityValue(int? value) { return Math.Min(100,Math.Max(50,value??100)); }
        void UsePalette(int scene,bool dark)
        {
            themeIndex=(scene<0 || scene>=sceneNames.Length)?0:scene;
            isDark=dark;
            string[][] day={
                new[]{"175E55","203A35","5E776F","FFFEFB","EAF3ED","D1E3D9","F5F8F6"},
                new[]{"215F91","20384A","566F83","FBFDFF","E7F2FA","CBDFED","F1F8FC"},
                new[]{"82475B","442E40","806575","FFFBFA","F7EAF0","EBD1DC","FCF3F6"}};
            string[][] night={
                new[]{"84DEC5","E8F6F2","ABC5C0","142523","213B36","38564F","1D322F"},
                new[]{"8BCEFF","ECF5FF","ABBFD4","142232","20384F","38536F","1C3045"},
                new[]{"F9ABC0","FFF0F3","CCB5C4","2C202F","472F45","63465C","39283A"}};
            var colors=(dark?night:day)[themeIndex];
            jade=Ink(colors[0]); ink=Ink(colors[1]); muted=Ink(colors[2]); surface=Ink(colors[3]);
            pale=Ink(colors[4]); trackBrush=Ink(colors[5]); field=Ink(colors[6]);
            orange=Ink(dark?"FFB577":"AC4C25"); dangerBrush=Ink(dark?"FFAAA4":"AC3F3A");
            onJade=dark?surface:Brushes.White;
            view.Resources["Ink"]=ink; view.Resources["Muted"]=muted;
            view.Resources["Accent"]=jade; view.Resources["OnAccent"]=onJade;
            view.Resources["Soft"]=pale; view.Resources["Surface"]=surface; view.Resources["Line"]=trackBrush;
            view.Resources["Field"]=field; view.Resources["Danger"]=dangerBrush;
            view.Resources["Secondary"]=dark?ink:jade;
            Get<Image>("Landscape").Source=Scenes.Art(themeIndex,dark);
        }
        static StackPanel IconText(string path,string label,Brush color)
        {
            var panel=new StackPanel{Orientation=Orientation.Horizontal};
            panel.Children.Add(Symbol(path,17,color));
            panel.Children.Add(Label(" "+label,13,color,true));
            return panel;
        }
        void PaintChrome()
        {
            settings.Content=Symbol(Gear,18,optionsOpen?onJade:ink);
            settings.Background=optionsOpen?jade:Brushes.Transparent;
            minimize.Content=Symbol("M5,12 H19",18,ink);
            exit.Content=Symbol(ClosePath,18,ink);
            var assist=Get<Button>("Assist");
            assist.Background=pale;
            assist.Content=IconText(Spark,"AI 规划",jade);
            Get<Button>("New").Content=IconText(PlusPath,"新建",onJade);
            Get<Button>("Refresh").Content=Symbol(RefreshPath,17,jade);
            Get<Button>("Dismiss").Content=Symbol(ClosePath,18,ink);
            Get<Button>("FocusPill").Background=jade;
            Get<Button>("FocusPill").Foreground=onJade;
            Get<Button>("FocusPill").FontSize=12;
            Get<Border>("PlanCard").Background=surface;
            PaintUpdate();
            UpdateFrame();
        }

        void UpdateFocusPill()
        {
            var pill=Get<Button>("FocusPill");
            string text=FocusSummary();
            pill.Visibility=Show(!String.IsNullOrEmpty(text));
            pill.Content=text;
            UpdatePillVisibility();
        }
        void ToggleOptions()
        {
            if(optionsOpen) { CancelOptions(); return; }
            if(compact) ToggleFold();
            optionsOpen=true;
            draftInterval=data.QuotaMinutes??15;
            draftWarning=data.LowThreshold??20;
            draftOpacity=OpacityValue(data.Opacity);
            try {savedLogin=login==null?-1:login.Read();}
            catch(Exception) {savedLogin=-1;}
            draftLogin=savedLogin;
            Get<Grid>("Body").Visibility=Visibility.Collapsed;
            Get<Grid>("Options").Visibility=Visibility.Visible;
            PaintChrome(); DrawOptions();
        }
        void CloseOptions()
        {
            optionsOpen=false;
            Get<Grid>("Options").Visibility=Visibility.Collapsed;
            Get<Grid>("Options").Children.Clear();
            UsePalette(data.Theme,data.Dark);
            if(window!=null) window.Opacity=OpacityValue(data.Opacity)/100.0;
            PaintChrome(); RefreshList(false); DrawQuotas();
        }
        void CancelOptions() {CloseOptions();}
        void SaveOptions()
        {
            bool changeLogin=login!=null && draftLogin>=0 && draftLogin!=savedLogin;
            if(changeLogin)
            {
                try {login.Set(draftLogin);}
                catch(Exception ex) {
                    MessageBox.Show(window,"无法更改登录启动设置。\n"+ex.Message,"日序",MessageBoxButton.OK,MessageBoxImage.Warning);
                    return;
                }
            }
            var previousTheme=data.Theme; var previousDark=data.Dark;
            var previousOpacity=data.Opacity; var interval=data.QuotaMinutes; var threshold=data.LowThreshold;
            data.Theme=themeIndex; data.Dark=isDark;
            data.Opacity=draftOpacity; data.QuotaMinutes=draftInterval; data.LowThreshold=draftWarning;
            if(!Persist())
            {
                data.Theme=previousTheme; data.Dark=previousDark; data.Opacity=previousOpacity;
                data.QuotaMinutes=interval; data.LowThreshold=threshold;
                if(changeLogin) {
                    try {login.Set(savedLogin);}
                    catch(Exception) {MessageBox.Show(window,"请在启动文件夹中检查日序快捷方式。","日序");}
                }
                return;
            }
            CloseOptions();
            if(interval!=data.QuotaMinutes || threshold!=data.LowThreshold) QuotaSettingsChanged();
        }
        void PreviewPalette(int scene,bool dark)
        {
            UsePalette(scene,dark);
            PaintChrome(); DrawOptions();
        }
        Button Choice(string text,bool selected,Action choose,double w=Double.NaN,double h=33)
        {
            var b=ActionButton(Label(text,13,selected?onJade:ink,selected),text,choose,w,h);
            b.Background=selected?jade:field;
            b.Margin=new Thickness(2,0,2,0);
            return b;
        }
        Button MainAction(string text,Action click,double width)
        {
            var b=ActionButton(Label(text,14,onJade,true),text,click,width,37);
            b.Background=jade;
            return b;
        }
        TextBlock CaptionText(string text,double top=12,double bottom=7)
        {
            var t=Label(text,12.5,muted);
            t.Margin=new Thickness(0,top,0,bottom);
            return t;
        }
        UniformGrid OptionsRow(string[] names,int[] values,int current,Action<int> change)
        {
            var row=new UniformGrid { Rows=1, Margin=new Thickness(-2,0,-2,0) };
            for(int i=0;i<names.Length;i++) {
                int choice=values[i];
                row.Children.Add(Choice(names[i],choice==current,delegate{change(choice);DrawOptions();}));
            }
            return row;
        }
        void DrawOptions()
        {
            var host=Get<Grid>("Options");
            host.Background=surface; host.Children.Clear();
            var contents=new StackPanel {Margin=new Thickness(23,14,23,0)};
            host.Children.Add(contents);
            var header=new DockPanel();
            var modes=new StackPanel {Orientation=Orientation.Horizontal};
            modes.Children.Add(Choice("浅色",!isDark,delegate{PreviewPalette(themeIndex,false);},62,31));
            modes.Children.Add(Choice("深色",isDark,delegate{PreviewPalette(themeIndex,true);},62,31));
            DockPanel.SetDock(modes,Dock.Right); header.Children.Add(modes);
            header.Children.Add(Label("外观设置",17,ink,true));
            contents.Children.Add(header);
            contents.Children.Add(CaptionText("桌面主题",13,6));
            var gallery=new UniformGrid { Rows=1, Margin=new Thickness(-4,0,-4,0) };
            for(int i=0;i<sceneNames.Length;i++)
            {
                int scene=i;
                bool active=scene==themeIndex;
                var tile=new StackPanel();
                var thumb=new Image{ Source=Scenes.Art(scene,isDark), Width=104, Height=46, Stretch=Stretch.UniformToFill };
                thumb.Clip=new RectangleGeometry(new Rect(0,0,104,46),7,7);
                tile.Children.Add(thumb);
                var name=Label((active?"✓  ":"")+sceneNames[i],12.5,active?jade:muted,active);
                name.HorizontalAlignment=HorizontalAlignment.Center; name.Margin=new Thickness(0,3,0,0);
                tile.Children.Add(name);
                var tileButton=ActionButton(tile,sceneNames[i], delegate {PreviewPalette(scene,isDark);},114,79);
                tileButton.Background=active?pale:field;
                gallery.Children.Add(tileButton);
            }
            contents.Children.Add(gallery);
            var alpha=new DockPanel {Margin=new Thickness(0,15,0,14),Height=30};
            alpha.Children.Add(Label("窗口不透明度",13,ink));
            var pct=Label(draftOpacity+"%",13,jade,true); pct.TextAlignment=TextAlignment.Right;pct.Width=51;
            DockPanel.SetDock(pct,Dock.Right); alpha.Children.Add(pct);
            var slider=new Slider{Minimum=50,Maximum=100,Value=draftOpacity,TickFrequency=1,IsSnapToTickEnabled=true,
                Margin=new Thickness(13,0,0,0),VerticalAlignment=VerticalAlignment.Center,IsMoveToPointEnabled=true};
            slider.ValueChanged+=delegate {
                draftOpacity=(int)Math.Round(slider.Value);
                pct.Text=draftOpacity+"%";
                if(window!=null) window.Opacity=draftOpacity/100.0;
            };
            alpha.Children.Add(slider); contents.Children.Add(alpha);
            contents.Children.Add(new Border{Height=1,Background=trackBrush,Margin=new Thickness(0,0,0,13)});
            contents.Children.Add(Label("Codex 额度",16,ink,true));
            contents.Children.Add(CaptionText("自动刷新间隔",9));
            contents.Children.Add(OptionsRow(new[]{"手动","5 分钟","15 分钟","30 分钟","1 小时"},
                new[]{0,5,15,30,60},draftInterval,v=>draftInterval=v));
            contents.Children.Add(CaptionText("任一周期的剩余额度降至以下比例时提醒",11));
            contents.Children.Add(OptionsRow(new[]{"关闭","10%","20%","30%"},new[]{0,10,20,30},draftWarning,v=>draftWarning=v));
            var startupRow=new DockPanel {Margin=new Thickness(0,15,0,0)};
            var startupTitle=Label("登录时启动",13,ink,true);
            startupTitle.Width=101;
            startupRow.Children.Add(startupTitle);
            if(draftLogin<0)
                startupRow.Children.Add(Label("请检查 Windows 启动文件夹",12,muted));
            else
                startupRow.Children.Add(OptionsRow(new[]{"关闭","显示小窗","收进托盘"},new[]{0,1,2},draftLogin,v=>draftLogin=v));
            contents.Children.Add(startupRow);
            updateControl=ActionButton(null,"检查更新",UpdateAction,158,35);
            updateControl.HorizontalAlignment=HorizontalAlignment.Left;
            updateControl.VerticalAlignment=VerticalAlignment.Bottom;
            updateControl.Margin=new Thickness(18,0,0,20);
            host.Children.Add(updateControl);
            PaintUpdate();
            var buttons=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Bottom,
                HorizontalAlignment=HorizontalAlignment.Right, Margin=new Thickness(0,0,24,19)};
            buttons.Children.Add(ActionButton(Label("取消",14,muted),"取消调整  Esc",CancelOptions,72,36));
            buttons.Children.Add(MainAction("保存设置",SaveOptions,100));
            host.Children.Add(buttons);
        }
    }
}
