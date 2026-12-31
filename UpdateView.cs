using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace Daymark
{
    internal sealed partial class Desk
    {
        readonly CancellationTokenSource updateStop=new CancellationTokenSource();
        Forms.ToolStripItem trayUpdate;
        Button updateControl, updatePill;
        UpdateRelease available;
        bool checkingUpdate, downloading, updateHandoff;
        string updateStatus="检查更新";

        void ConfigureUpdates()
        {
            updatePill=ActionButton(null,"更新并重启",UpdateAction,110,29);
            updatePill.Margin=new Thickness(94,11,0,0);
            updatePill.VerticalAlignment=VerticalAlignment.Top;
            updatePill.HorizontalAlignment=HorizontalAlignment.Left;
            Get<Grid>("Hero").Children.Add(updatePill);
        }

        void UpdatePillVisibility()
        {
            if(updatePill!=null)
                updatePill.Visibility=Show(available!=null && Get<Button>("FocusPill").Visibility!=Visibility.Visible);
        }

        void PaintUpdate()
        {
            if(updatePill==null) return;
            string version="v"+UpdateInstall.Current.ToString(3);
            bool busy=checkingUpdate || downloading;
            string button=downloading?"正在更新…":checkingUpdate?"检查中…":available!=null?"更新并重启":updateStatus;
            string help=available==null?"当前版本 "+version+"，点击从 GitHub 检查更新":
                "更新至 v"+available.Version.ToString(3)+"，自动重启并保留本地数据";
            updatePill.ToolTip=help;
            updatePill.Background=jade;
            updatePill.Content=Label(downloading?button:"↑  更新并重启",12,onJade,true);
            updatePill.IsEnabled=!busy;
            UpdatePillVisibility();
            if(updateControl!=null) {
                updateControl.Content=Label((available==null?version:"v"+available.Version.ToString(3))+"  ·  "+button,12.5,jade,true);
                updateControl.ToolTip=help; updateControl.IsEnabled=!busy;
                System.Windows.Automation.AutomationProperties.SetName(updateControl,help);
            }
            if(trayUpdate!=null) {
                trayUpdate.Text=available==null?"检查更新  ·  "+version:button+"  v"+available.Version.ToString(3);
                trayUpdate.Enabled=!busy;
            }
        }

        async void CheckUpdates()
        {
            if(checkingUpdate || downloading || closing) return;
            var token=updateStop.Token;
            checkingUpdate=true; PaintUpdate();
            try {
                available=await Task.Run(()=>UpdateFeed.Check(UpdateInstall.Current,token),token);
                if(token.IsCancellationRequested) return;
                updateStatus="已是最新版";
                if(available!=null) Notify("日序 v"+available.Version.ToString(3)+" 可用","打开小窗或设置，点「更新并重启」即可升级。");
            }
            catch(Exception) {updateStatus="检查失败，重试";}
            finally {
                checkingUpdate=false;
                if(!closing) PaintUpdate();
            }
        }

        bool SafeToUpdate()
        {
            if(Editing || planning || customMinutes!=null) {
                MessageBox.Show(window,"请先保存或关闭正在编辑的内容，再更新日序。","日序更新");
                return false;
            }
            if(optionsOpen && (draftLogin!=savedLogin || draftOpacity!=OpacityValue(data.Opacity) ||
                themeIndex!=data.Theme || isDark!=data.Dark || draftInterval!=(data.QuotaMinutes??15) ||
                draftWarning!=(data.LowThreshold??20))) {
                MessageBox.Show(window,"请先保存或取消本次设置，再更新日序。","日序更新");
                return false;
            }
            if(focusTimer.Running) {
                MessageBox.Show(window,"请先暂停计时，日序会保留本轮进度。","日序更新");
                return false;
            }
            return true;
        }

        async void UpdateAction()
        {
            if(closing || checkingUpdate || downloading) return;
            if(available==null) {
                if(!Editing && !planning && !optionsOpen) ToggleOptions();
                CheckUpdates();
                return;
            }
            if(!SafeToUpdate()) return;
            string id=Guid.NewGuid().ToString("N");
            string candidate=UpdateInstall.Candidate(id);
            var release=available;
            var token=updateStop.Token;
            bool ready=false;
            downloading=true; PaintUpdate();
            try {
                await Task.Run(()=>UpdateFeed.Download(release,candidate,token),token);
                if(closing || !SafeToUpdate()) return;
                if(window.WindowState==WindowState.Normal) { data.Left=window.Left; data.Top=window.Top; }
                if(!Persist()) return;
                // From this point on no new edits can race with the handoff.
                updateHandoff=true; window.IsEnabled=false;
                await Task.Run(()=>UpdateInstall.Start(id,release));
                ready=true;
            }
            catch(Exception ex) {
                if(!closing) {
                    window.IsEnabled=true;
                    string reason=ex is UnauthorizedAccessException?"当前文件夹不可写，请将日序移到可写目录后重试。":
                        ex is InvalidDataException?"更新包未通过校验，请稍后重试。":
                        "未能下载或启动更新，请检查网络和文件夹权限后重试。";
                    MessageBox.Show(window,reason+"\n原版本仍可继续使用。","日序更新",MessageBoxButton.OK,MessageBoxImage.Warning);
                    available=null; updateStatus="重新检查";
                }
            }
            finally {
                updateHandoff=false;
                downloading=false;
                if(!ready) {
                    UpdateInstall.Discard(candidate);
                    if(!closing) {window.IsEnabled=true; PaintUpdate();}
                }
            }
            if(ready) window.Close();
        }
    }
}
