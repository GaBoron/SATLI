using System.Diagnostics;
using Microsoft.Windows.Storage.Pickers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli_Gui.Models;
using Satli_Gui.Services;
using Satli_Gui.ViewModels;

namespace Satli_Gui.Pages;

public sealed partial class SettingsPage : Page
{
    private readonly SemaphoreSlim _settingsGate = new(1, 1);
    private readonly SteamWebApiProbeService _steamWebApiProbe = new();
    private readonly ExternalUriLauncher _externalUriLauncher = new();
    private bool _isInitializing;
    private string _steamDirectory = string.Empty;
    private string _dataDirectory = string.Empty;

    public MainViewModel ViewModel => App.ViewModel;

    public SettingsPage()
    {
        InitializeComponent();
        Loaded += SettingsPage_Loaded;
    }

    private void AboutIcon_ImageOpened(object sender, RoutedEventArgs e)
    {
        _ = App.Logs.WriteAsync("详细", "界面资源", "关于图标已加载：AppIcon.preview.png。", detailed: true);
    }

    private void AboutIcon_ImageFailed(object sender, ExceptionRoutedEventArgs e)
    {
        _ = App.Logs.WriteAsync("警告", "界面资源", "关于图标加载失败：AppIcon.preview.png。");
        _ = App.Logs.WriteAsync("调试", "界面资源", e.ErrorMessage, debug: true);
    }

    private void SettingsPage_Loaded(object sender, RoutedEventArgs e)
    {
        _isInitializing = true;
        _steamDirectory = ViewModel.Settings.SteamDirectory;
        _dataDirectory = ViewModel.Settings.DataDirectory;
        OfflineSwitch.IsOn = ViewModel.Settings.Offline;
        LegacyBinSwitch.IsOn = ViewModel.Settings.UseLegacyBinInstallation;
        ThemeBox.SelectedIndex = ViewModel.Settings.Theme switch { "light" => 1, "dark" => 2, _ => 0 };
        MaterialBox.SelectedIndex = ViewModel.Settings.Material switch { "acrylic" => 1, "solid" => 2, _ => 0 };
        LoggingSwitch.IsOn = ViewModel.Settings.LoggingEnabled;
        LogLevelBox.SelectedIndex = ViewModel.Settings.LogLevel switch { "detailed" => 1, "debug" => 2, _ => 0 };
        LogRetentionBox.SelectedIndex = ViewModel.Settings.LogRetentionDays switch { 7 => 0, 90 => 2, _ => 1 };
        LogWordWrapSwitch.IsOn = ViewModel.Settings.LogWordWrap;
        UpdateCheckSwitch.IsOn = ViewModel.Settings.CheckForUpdatesOnStartup;
        RefreshLogLevelDescription();
        RefreshToggleStateLabels();
        NetworkSettingsEditor.LoadSettings(ViewModel.Settings.Network);
        AiSettingsEditor.LoadSettings(ViewModel.Settings.Ai);
        DownloadSourceSettingsEditor.LoadSettings(ViewModel.Settings.DownloadSources);
        SteamLibrarySettingsEditor.LoadSettings(
            ViewModel.Settings.SteamLibrary,
            ViewModel.Settings.Offline);
        UpdateStatusText.Text = $"当前版本 v{UpdateService.CurrentVersionText}。";
        AboutVersionText.Text = $"软件版本：v{UpdateService.CurrentVersionText}";
        AboutDistributionText.Text = $"分发来源：{ViewModel.DistributionChannelName}";
        AboutPlatformText.Text = ApplicationInformation.SupportedPlatformText;
        AboutCopyrightText.Text = ApplicationInformation.CopyrightText;
        StartupUpdateDescription.Text = ViewModel.UsesStoreManagedUpdates
            ? "启动后向 Microsoft Store 检查软件包更新；发现新版时显示发布说明和 Store 更新入口。"
            : "启动后检查 GitHub Releases；发现新版时显示发布说明和下载按钮。";
        OpenReleaseButton.Content = ViewModel.UsesStoreManagedUpdates
            ? "打开 Microsoft Store"
            : "打开发布页";
        OpenReleaseButton.Visibility = ViewModel.LatestReleasePage is null ? Visibility.Collapsed : Visibility.Visible;
        StoreUpdateNotice.Visibility = ViewModel.UsesStoreManagedUpdates
            ? Visibility.Visible
            : Visibility.Collapsed;
        RefreshDirectoryLabels();
        _isInitializing = false;
        _ = RefreshLiteDescriptionAsync();
    }

    private async Task ApplySettingsAsync(bool savingAi = false)
    {
        await _settingsGate.WaitAsync();
        try
        {
            var theme = (ThemeBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "system";
            var material = (MaterialBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "mica";
            var logLevel = (LogLevelBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "standard";
            var retention = int.TryParse((LogRetentionBox.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var days)
                ? days
                : 30;
            await ViewModel.UpdateSettingsAsync(new GuiSettings
            {
                SteamDirectory = _steamDirectory,
                DataDirectory = _dataDirectory,
                Offline = OfflineSwitch.IsOn,
                UseLegacyBinInstallation = LegacyBinSwitch.IsOn,
                Theme = theme,
                Material = material,
                LoggingEnabled = LoggingSwitch.IsOn,
                LogLevel = logLevel,
                LogRetentionDays = retention,
                LogWordWrap = LogWordWrapSwitch.IsOn,
                CheckForUpdatesOnStartup = UpdateCheckSwitch.IsOn,
                Network = NetworkSettingsEditor.ReadSettings(),
                DownloadSources = DownloadSourceSettingsEditor.ReadSettings(),
                SteamLibrary = SteamLibrarySettingsEditor.ReadSettings(),
                Ai = savingAi ? AiSettingsEditor.ReadSettings() : ViewModel.Settings.Ai,
            });
            SteamLibrarySettingsEditor.MarkSaved(ViewModel.Settings.SteamLibrary);
            if (savingAi) AiSettingsEditor.ReportSaved(true);
            RefreshDirectoryLabels();
            _ = RefreshLiteDescriptionAsync();
        }
        catch (Exception exception)
        {
            if (savingAi) AiSettingsEditor.ReportSaved(false);
            _ = App.Logs.WriteExceptionDetailsAsync("设置", exception);
            ViewModel.ShowInfo($"无法应用设置：{exception.Message}", InfoBarSeverity.Error);
        }
        finally
        {
            _settingsGate.Release();
        }
    }

    private async void AiSettingsEditor_SettingsChanged(object? sender, EventArgs e)
    {
        if (!_isInitializing) await ApplySettingsAsync(savingAi: true);
    }

    private async void CheckForUpdates_Click(object sender, RoutedEventArgs e)
    {
        var result = await ViewModel.CheckForUpdatesAsync();
        if (result is null)
        {
            return;
        }
        UpdateStatusText.Text = result.Message;
        OpenReleaseButton.Visibility = result.ReleasePage is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void OpenRelease_Click(object sender, RoutedEventArgs e)
    {
        var releasePage = ViewModel.LatestReleasePage;
        if (releasePage is null)
        {
            return;
        }
        if (!await Windows.System.Launcher.LaunchUriAsync(releasePage))
        {
            ViewModel.ShowInfo("无法打开软件更新页面。", InfoBarSeverity.Warning);
        }
    }

    private async void OpenIssueFeedback_Click(object sender, RoutedEventArgs e) =>
        await OpenUriAsync(ApplicationInformation.BugReportUri, "无法打开 GitHub Issue 反馈页面。");

    private async void OpenEmailFeedback_Click(object sender, RoutedEventArgs e) =>
        await OpenUriAsync(
            ApplicationInformation.CreateSupportEmailUri(UpdateService.CurrentVersionText),
            $"无法打开邮件应用，请手动发送至 {ApplicationInformation.SupportEmailAddress}。");

    private async void OpenProjectPage_Click(object sender, RoutedEventArgs e) =>
        await OpenUriAsync(ApplicationInformation.RepositoryUri, "无法打开项目主页。");

    private async void OpenLicense_Click(object sender, RoutedEventArgs e) =>
        await OpenUriAsync(ApplicationInformation.LicenseUri, "无法打开 MIT 许可证页面。");

    private async void OpenThirdPartyNotices_Click(object sender, RoutedEventArgs e) =>
        await OpenUriAsync(ApplicationInformation.ThirdPartyNoticesUri, "无法打开第三方声明页面。");

    private async Task OpenUriAsync(Uri uri, string failureMessage)
    {
        try
        {
            if (!await _externalUriLauncher.LaunchAsync(uri))
            {
                ViewModel.ShowInfo(failureMessage, InfoBarSeverity.Warning);
            }
        }
        catch (Exception exception)
        {
            _ = App.Logs.WriteExceptionDetailsAsync("外部链接", exception);
            ViewModel.ShowInfo(failureMessage, InfoBarSeverity.Warning);
        }
    }

    private async void BrowseSteamDirectory_Click(object sender, RoutedEventArgs e)
    {
        var path = await PickDirectoryAsync("SteamDirectoryPicker");
        if (path is null)
        {
            return;
        }
        _steamDirectory = path;
        await ApplySettingsAsync();
    }

    private async void BrowseDataDirectory_Click(object sender, RoutedEventArgs e)
    {
        var path = await PickDirectoryAsync("DataDirectoryPicker");
        if (path is null)
        {
            return;
        }
        _dataDirectory = path;
        await ApplySettingsAsync();
    }

    private async void ResetSteamDirectory_Click(object sender, RoutedEventArgs e)
    {
        _steamDirectory = string.Empty;
        await ApplySettingsAsync();
    }

    private async void ResetDataDirectory_Click(object sender, RoutedEventArgs e)
    {
        _dataDirectory = string.Empty;
        await ApplySettingsAsync();
    }

    private async void OfflineSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        UpdateToggleStateText(OfflineSwitch, OfflineStateText);
        UpdateToggleStateText(LegacyBinSwitch, LegacyBinStateText);
        SteamLibrarySettingsEditor.SetOffline(OfflineSwitch.IsOn);
        if (!_isInitializing)
        {
            await ApplySettingsAsync();
        }
    }

    private async void ThemeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitializing && IsLoaded)
        {
            await ApplySettingsAsync();
        }
    }

    private async void LoggingSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        UpdateToggleStateText(LoggingSwitch, LoggingStateText);
        if (!_isInitializing)
        {
            await ApplySettingsAsync();
        }
    }

    private async void LogSettings_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshLogLevelDescription();
        if (!_isInitializing && IsLoaded)
        {
            var level = (LogLevelBox.SelectedItem as ComboBoxItem)?.Tag?.ToString();
            if (level == "debug" && !await ConfirmDebugModeAsync())
            {
                _isInitializing = true;
                LogLevelBox.SelectedIndex = ViewModel.Settings.LogLevel == "detailed" ? 1 : 0;
                _isInitializing = false;
                RefreshLogLevelDescription();
                return;
            }
            await ApplySettingsAsync();
        }
    }

    private void RefreshLogLevelDescription()
    {
        if (LogLevelDescriptionText is null)
        {
            return;
        }

        var level = (LogLevelBox.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        LogLevelDescriptionText.Text = level switch
        {
            "detailed" => "包含基础日志，并增加 App ID、游戏名、语言、数量、文件名、工程与 AI 生成结果摘要、界面资源加载结果、逐项事件、后台预加载与并行准备耗时和异常类型。不记录 AI 密钥、授权凭据、请求或回复正文。",
            "debug" => "包含详细日志，并记录参数、CLI 事件摘要、标准错误、耗时、完整路径、异常堆栈和运行环境；不记录译文正文，重启后自动恢复为“详细”。",
            _ => "记录各功能的关键开始与结果、用户取消、警告和错误摘要，包括导出和发送前的 JSON 校验、本地译文发送、Millennium 与 lite 安装、旧方式安装开关、旧桥迁移、连接及请求结果；不记录译文正文。",
        };
    }

    private async Task<bool> ConfirmDebugModeAsync()
    {
        var content = new StackPanel { Spacing = 12, MaxWidth = 480 };
        content.Children.Add(new TextBlock
        {
            Text = "Debug 仅用于复现和追踪难以定位的软件问题。它会尽可能记录每次操作的参数、执行步骤、CLI 原始事件、耗时、标准错误和完整异常信息。",
            TextWrapping = TextWrapping.Wrap,
        });
        content.Children.Add(new TextBlock
        {
            Text = "可能的后果：日志会包含本机目录、Steam 路径、App ID、游戏名和文件诊断信息；日志体积会明显增长，并可能带来轻微性能开销。发送日志前请先检查并删除不希望分享的内容。Debug 不记录成就文件正文。",
            TextWrapping = TextWrapping.Wrap,
        });
        content.Children.Add(new TextBlock
        {
            Text = "Debug 只在本次软件运行期间有效。关闭并重新打开软件后会自动恢复为“详尽”。",
            TextWrapping = TextWrapping.Wrap,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        });

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "确认开启 Debug 日志",
            Content = content,
            PrimaryButtonText = "仍要开启",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async void LogWordWrapSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        UpdateToggleStateText(LogWordWrapSwitch, LogWordWrapStateText);
        if (!_isInitializing)
        {
            await ApplySettingsAsync();
        }
    }

    private async void UpdateCheckSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        UpdateToggleStateText(UpdateCheckSwitch, UpdateCheckStateText);
        if (!_isInitializing)
        {
            await ApplySettingsAsync();
        }
    }

    private void RefreshToggleStateLabels()
    {
        UpdateToggleStateText(OfflineSwitch, OfflineStateText);
        UpdateToggleStateText(LoggingSwitch, LoggingStateText);
        UpdateToggleStateText(LogWordWrapSwitch, LogWordWrapStateText);
        UpdateToggleStateText(UpdateCheckSwitch, UpdateCheckStateText);
    }

    private static void UpdateToggleStateText(ToggleSwitch toggleSwitch, TextBlock stateText)
    {
        stateText.Text = toggleSwitch.IsOn ? "开" : "关";
    }

    private async void NetworkSettingsEditor_SettingsChanged(object? sender, EventArgs e)
    {
        if (!_isInitializing)
        {
            await ApplySettingsAsync();
        }
    }

    private async void NetworkSettingsEditor_TestConnectionRequested(object? sender, EventArgs e)
    {
        NetworkSettingsEditor.SetTestState(true, "正在连接翻译目录和软件更新服务…");
        try
        {
            var settings = NetworkSettingsValidator.Normalize(NetworkSettingsEditor.ReadSettings());
            var result = await ViewModel.TestNetworkAsync(
                settings,
                DownloadSourceSettingsEditor.ReadSettings());
            NetworkSettingsEditor.SetTestState(false, result.Message);
        }
        catch (Exception exception)
        {
            _ = App.Logs.WriteExceptionDetailsAsync("网络测试", exception);
            var message = exception is ArgumentException
                ? exception.Message
                : NetworkErrorMessage.Describe(exception, "测试网络连接");
            NetworkSettingsEditor.SetTestState(false, message);
            ViewModel.ShowInfo(message, InfoBarSeverity.Warning);
        }
    }

    private async void DownloadSourceSettingsEditor_SettingsChanged(
        object? sender,
        EventArgs e)
    {
        if (!_isInitializing)
        {
            await ApplySettingsAsync();
        }
    }

    private async void SteamLibrarySettingsEditor_SettingsChanged(
        object? sender,
        EventArgs e)
    {
        if (!_isInitializing)
        {
            await ApplySettingsAsync();
        }
    }

    private async void SteamLibrarySettingsEditor_TestConnectionRequested(
        object? sender,
        EventArgs e)
    {
        SteamLibrarySettingsEditor.SetTestState(
            true,
            "正在验证 Steam Web API 凭据并读取游戏库…");
        var result = await _steamWebApiProbe.TestAsync(
            SteamLibrarySettingsEditor.ReadSettings(),
            NetworkSettingsEditor.ReadSettings());
        SteamLibrarySettingsEditor.SetTestState(false, result.Message);
        await App.Logs.WriteAsync(
            result.IsSuccess ? "信息" : "警告",
            "Steam 游戏库",
            result.Message);
        if (!result.IsSuccess)
        {
            ViewModel.ShowInfo(result.Message, InfoBarSeverity.Warning);
        }
    }

    private void SteamLibrarySettingsEditor_OpenApiKeyPageRequested(
        object? sender,
        EventArgs e)
    {
        Process.Start(new ProcessStartInfo("https://steamcommunity.com/dev/apikey")
        {
            UseShellExecute = true,
        });
    }

    private void OpenData_Click(object sender, RoutedEventArgs e)
    {
        var path = ViewModel.CurrentDataDirectory;
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo("explorer.exe", path) { UseShellExecute = true });
    }

    private void OpenLogs_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(App.Logs.DirectoryPath);
        Process.Start(new ProcessStartInfo("explorer.exe", App.Logs.DirectoryPath) { UseShellExecute = true });
    }

    private async Task<string?> PickDirectoryAsync(string settingsIdentifier)
    {
        try
        {
            var picker = new FolderPicker(App.Window.AppWindow.Id)
            {
                SuggestedStartLocation = PickerLocationId.ComputerFolder,
                SettingsIdentifier = settingsIdentifier,
                CommitButtonText = "选择此文件夹",
            };
            var folder = await picker.PickSingleFolderAsync();
            return folder?.Path;
        }
        catch (Exception exception)
        {
            ViewModel.ShowInfo($"无法打开文件夹选择器：{exception.Message}", InfoBarSeverity.Error);
            await App.Logs.WriteExceptionDetailsAsync("文件夹选择器", exception);
            return null;
        }
    }

    private void RefreshDirectoryLabels()
    {
        SteamDirectoryText.Text = ViewModel.CurrentSteamDirectory;
        DataDirectoryText.Text = ViewModel.CurrentDataDirectory;
        ToolTipService.SetToolTip(SteamDirectoryText, ViewModel.CurrentSteamDirectory);
        ToolTipService.SetToolTip(DataDirectoryText, ViewModel.CurrentDataDirectory);
    }
}
