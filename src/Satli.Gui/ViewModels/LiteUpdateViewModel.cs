using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Satli.Core;
using Satli.Core.SatliLite;
using Satli_Gui.Localization;
using Satli_Gui.Models;
using Satli_Gui.Services;

namespace Satli_Gui.ViewModels;

/// <summary>Plugin checks run independently of the desktop updater and translation operations.</summary>
public sealed class LiteUpdateViewModel : ObservableObject
{
    private const string Category = "SATLI-lite 更新";
    private CancellationTokenSource? _active;
    private Version? _checkedVersion;
    private string _status = "";
    private string _notice = "";
    private bool _isNoticeOpen;

    public string Status
    {
        get => _status;
        private set
        {
            if (SetProperty(ref _status, value)) OnPropertyChanged(nameof(StatusVisibility));
        }
    }

    public Visibility StatusVisibility => Status.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    public bool CanCheck => _active is null;
    public Uri ReleasePage => LiteUpdateChecker.ReleasePage;

    public string Notice
    {
        get => _notice;
        private set => SetProperty(ref _notice, value);
    }

    public bool IsNoticeOpen
    {
        get => _isNoticeOpen;
        set => SetProperty(ref _isNoticeOpen, value);
    }

    public void Clear()
    {
        _active?.Cancel();
        _active = null;
        _checkedVersion = null;
        OnPropertyChanged(nameof(CanCheck));
        Status = "";
        IsNoticeOpen = false;
    }

    // A first install or Steam restart can make a new version visible after the startup check.
    internal void ObserveConnection(GuiSettings settings, LiteConnection connection)
    {
        if (!settings.CheckForUpdatesOnStartup || settings.Offline || !connection.Connected || !CanCheck) return;
        if (!Version.TryParse(connection.PluginVersion, out var version) || version == _checkedVersion) return;
        _checkedVersion = version;
        _ = CheckAsync(settings);
    }

    public async Task CheckAsync(GuiSettings settings)
    {
        if (!CanCheck) return;
        if (settings.Offline)
        {
            Status = UiText.Get("LiteUpdateOffline");
            await App.Logs.WriteAsync("信息", Category, "离线模式，跳过检查。");
            return;
        }

        using var check = new CancellationTokenSource();
        _active = check;
        OnPropertyChanged(nameof(CanCheck));
        IsNoticeOpen = false;
        Status = UiText.Get("CheckingLiteUpdates");
        var timer = Stopwatch.StartNew();
        try
        {
            await App.Logs.WriteAsync("信息", Category, "开始检查插件更新。");
            var result = await Task.Run(async () =>
            {
                var lite = LiteWorkflowService.Client(settings);
                using var http = NetworkHttpClientFactory.Create(settings.Network, allowAutoRedirect: false);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(check.Token);
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                return await LiteUpdateChecker.CheckAsync(lite, http, timeout.Token);
            }, check.Token);
            check.Token.ThrowIfCancellationRequested();
            Present(result);
            await App.Logs.WriteAsync(result.State is LiteUpdateState.Incompatible or LiteUpdateState.VersionUnknown
                ? "警告" : "信息", Category, $"插件检查完成。状态={result.State}。");
            await App.Logs.WriteAsync("详细", Category, $"上次运行版本={result.Current}，正式版={result.Latest}。", detailed: true);
        }
        catch (OperationCanceledException) when (check.IsCancellationRequested)
        {
            await App.Logs.WriteAsync("信息", Category, "已取消插件检查。");
        }
        catch (Exception exception)
        {
            if (!check.IsCancellationRequested)
                Status = UiText.Get(exception is SatliException ? "LiteStatusUnconfirmedHelp" : "LiteUpdateFailed");
            await App.Logs.WriteAsync("警告", Category, $"插件检查失败。异常类型={exception.GetType().Name}。");
        }
        finally
        {
            if (_active == check)
            {
                _active = null;
                OnPropertyChanged(nameof(CanCheck));
            }
            await App.Logs.WriteAsync("调试", Category, $"插件检查耗时={timer.ElapsedMilliseconds} ms。", debug: true);
        }
    }

    private void Present(LiteUpdateResult result)
    {
        _checkedVersion = result.Current;
        Status = result.State switch
        {
            LiteUpdateState.UpdateAvailable => UiText.Format("LiteUpdateAvailable", result.Current, result.Latest),
            LiteUpdateState.NoUpdate => UiText.Format("LiteNoUpdate", result.Current),
            LiteUpdateState.Incompatible => UiText.Get("LiteSetupInstalledNeedsUpdate"),
            LiteUpdateState.RestartSuggested => UiText.Get("LiteUpdateRestart"),
            LiteUpdateState.VersionUnknown => UiText.Get("LiteVersionUnknown"),
            _ => "",
        };
        Notice = result.State switch
        {
            LiteUpdateState.UpdateAvailable => UiText.Format("LiteUpdateNotice", result.Current, result.Latest),
            LiteUpdateState.Incompatible => UiText.Get("LiteSetupUpdateAndRestart"),
            LiteUpdateState.RestartSuggested => Status,
            _ => "",
        };
        IsNoticeOpen = Notice.Length != 0;
    }
}
