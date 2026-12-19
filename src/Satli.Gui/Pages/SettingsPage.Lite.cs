using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli_Gui.Services;
using Satli_Gui.Localization;

namespace Satli_Gui.Pages;

public sealed partial class SettingsPage
{
    private int _liteInspection;

    private async void LegacyBinSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        UpdateToggleStateText(LegacyBinSwitch, LegacyBinStateText);
        if (!_isInitializing) await ApplySettingsAsync();
    }

    private async Task RefreshLiteDescriptionAsync(bool observeConnection = true)
    {
        var inspection = ++_liteInspection;
        var settings = ViewModel.Settings;
        try
        {
            var status = await Task.Run(async () => await LiteWorkflowService.Client(settings).InspectSetupAsync());
            if (inspection != _liteInspection || settings != ViewModel.Settings) return;
            LiteStatusSummary.Text = LiteSetupStatusDisplay.SummaryFor(status);
            CheckLiteUpdatesButton.Visibility = status.PluginInstalled ? Visibility.Visible : Visibility.Collapsed;
            if (!status.PluginInstalled) ViewModel.LiteUpdates.Clear();
            else if (observeConnection) ViewModel.LiteUpdates.ObserveConnection(settings, status.Connection);
        }
        catch (Exception exception)
        {
            if (inspection == _liteInspection && settings == ViewModel.Settings)
            {
                LiteStatusSummary.Text = UiText.Get("LiteStatusUnconfirmedHelp");
                CheckLiteUpdatesButton.Visibility = Visibility.Collapsed;
                ViewModel.LiteUpdates.Clear();
            }
            await App.Logs.WriteAsync("警告", "SATLI-lite 安装", "设置页安装检测未完成；可检查 Steam 目录后重试。");
            await App.Logs.WriteExceptionDetailsAsync("SATLI-lite 安装", exception);
        }
    }

    private async void CheckLiteUpdates_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.LiteUpdates.CheckAsync(ViewModel.Settings);
        await RefreshLiteDescriptionAsync(observeConnection: false);
    }

    private async void ManageLite_Click(object sender, RoutedEventArgs e)
    {
        if (!ViewModel.Operation.TryBegin()) return;
        ManageLiteButton.IsEnabled = false;
        try
        {
            ViewModel.Operation.SetStatus(UiText.Get("CheckingLiteInstallation"));
            await App.Logs.WriteAsync("信息", "SATLI-lite 安装", "打开独立安装与管理入口。");
            await new LiteSetupService().ManageAsync(XamlRoot, ViewModel.Settings);
        }
        catch (OperationCanceledException)
        {
            await App.Logs.WriteAsync("信息", "SATLI-lite 安装", "用户取消安装或迁移；已有文件保留。");
            ViewModel.ShowInfo(UiText.Get("LiteSetupCancelled"), InfoBarSeverity.Warning);
        }
        catch (Exception exception)
        {
            await App.Logs.WriteAsync("错误", "SATLI-lite 安装", "安装或迁移未完成；已有安装、译文和备份保留。");
            await App.Logs.WriteExceptionDetailsAsync("SATLI-lite 安装", exception);
            ViewModel.ShowInfo(exception.Message, InfoBarSeverity.Error);
        }
        finally
        {
            ManageLiteButton.IsEnabled = true;
            ViewModel.Operation.Complete();
            await RefreshLiteDescriptionAsync();
        }
    }
}
