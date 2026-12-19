using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli.Core.SatliLite;
using Satli_Gui.Controls;
using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

/// <summary>Installs and explains lite independently of translation selection, while sharing migration prompts.</summary>
internal sealed class LiteSetupService
{
    public async Task ManageAsync(XamlRoot root, GuiSettings settings)
    {
        var client = await Task.Run(() => LiteWorkflowService.Client(settings));
        await PromptAsync(root, client, settings, requireReady: false);
    }

    public Task<bool> EnsureReadyAsync(XamlRoot root, LiteClient client, GuiSettings settings, string appId) =>
        PromptAsync(root, client, settings, requireReady: true, appId);

    private static async Task<bool> PromptAsync(XamlRoot root, LiteClient client, GuiSettings settings,
        bool requireReady, string? appId = null)
    {
        var startupWarning = "";
        while (true)
        {
            var status = await client.InspectSetupAsync();
            var connection = status.Connection;
            App.ViewModel.LiteUpdates.ObserveConnection(settings, connection);
            await App.Logs.WriteAsync("信息", "SATLI-lite 安装",
                $"安装状态：Millennium={status.MillenniumInstalled}；lite={status.PluginInstalled}；启用={status.PluginEnabled?.ToString() ?? "未知"}；连接={connection.State}。");
            if (requireReady && connection.Connected && startupWarning.Length == 0) return true;
            var migration = "";
            if (connection.State == "legacy_bridge")
            {
                var ids = await client.LegacyAppIdsAsync();
                migration = appId is not null && ids.Contains(appId)
                    ? UiText.Get("MigrationGameHasLegacyLock")
                    : UiText.Format("MigrationLegacySnapshotCount", ids.Count);
                await App.Logs.WriteAsync("信息", "SATLI-lite 安装", $"检测到旧桥迁移记录。游戏数={ids.Count}。");
            }
            var action = connection.State switch
            {
                "not_installed" => UiText.Get("InstallLite"),
                "millennium_missing" => UiText.Get("InstallMillenniumAndLite"),
                "legacy_bridge" => UiText.Get("RecycleLegacyBridge"),
                _ => UiText.Get("RefreshStatus"),
            };
            var statusView = new LiteSetupStatusControl();
            statusView.Update(status);
            var paused = connection.State == "millennium_paused";
            var canPause = !connection.Connected && MillenniumStartup.HasBootstrap(client.SteamDirectory);
            var content = new StackPanel { Spacing = 16, MinWidth = 340, MaxWidth = 480 };
            content.Children.Add(statusView);
            if (startupWarning.Length > 0) content.Children.Add(new TextBlock
            {
                Text = startupWarning, TextWrapping = TextWrapping.Wrap,
            });
            if (connection.State is "not_installed" or "millennium_missing") content.Children.Add(new TextBlock
            {
                Text = UiText.Get("LiteSetupCloseSteamWarning"),
                TextWrapping = TextWrapping.Wrap,
            });
            if (migration.Length > 0) content.Children.Add(new TextBlock { Text = migration.Trim(), TextWrapping = TextWrapping.Wrap });
            if (requireReady && !paused && connection.State != "millennium_incomplete") content.Children.Add(new TextBlock
            {
                Text = UiText.Get("LiteEnableThenRefresh"),
                TextWrapping = TextWrapping.Wrap,
            });
            var dialog = new ContentDialog
            {
                XamlRoot = root, Title = requireReady ? UiText.Get("UseSatliLite") : UiText.Get("InstallManageSATLILite"),
                Content = content,
                PrimaryButtonText = action, CloseButtonText = requireReady ? UiText.Get("DoNotApplyYet") : UiText.Get("Close"),
                SecondaryButtonText = paused ? UiText.Get("ResumeLoading") : canPause ? UiText.Get("SteamWillNotStart") : "",
                DefaultButton = ContentDialogButton.Close,
            };
            var choice = await dialog.ShowAsync();
            startupWarning = "";
            if (choice == ContentDialogResult.Secondary)
            {
                await ChangeStartupAsync(root, client.SteamDirectory, settings, pause: !paused);
                continue;
            }
            if (choice != ContentDialogResult.Primary)
            {
                await App.Logs.WriteAsync("信息", "SATLI-lite 安装", "用户关闭安装或连接提示；未执行后续操作。");
                return false;
            }
            if (connection.State == "legacy_bridge")
            {
                if (new SteamProcessController().IsRunning())
                    throw new InvalidOperationException(UiText.Get("RecycleLegacyBridgeSafely"));
                await RunSetupCommandAsync(["lite", "retire-legacy", "--steam-dir", client.SteamDirectory, "--yes", "--jsonl"], settings);
            }
            if (connection.State is "not_installed" or "millennium_missing")
            {
                if (settings.Offline) throw new InvalidOperationException(UiText.Get("LiteFirstInstallRequiresNetwork"));
                await Task.Run(() => MillenniumInstallation.NeedsInstallation(client.SteamDirectory));
                var arguments = new List<string> { "lite-install", "--steam-dir", client.SteamDirectory, "--yes", "--jsonl" };
                CliConfiguredPaths.AppendDataDirectory(arguments, settings);
                var outcome = await new LiteComponentSetupWorkflow(new SteamProcessController()).ExecuteAsync(
                    client.SteamDirectory,
                    async () => { await RunSetupCommandAsync(arguments.ToArray(), settings); },
                    message =>
                    {
                        App.ViewModel.Operation.SetStatus(message);
                        _ = App.Logs.WriteAsync("信息", "SATLI-lite 安装", message);
                    });
                if (!string.IsNullOrEmpty(outcome.RestartWarning))
                {
                    startupWarning = outcome.RestartWarning;
                    await App.Logs.WriteAsync("警告", "SATLI-lite 安装", startupWarning);
                }
            }
        }
    }

    private static async Task ChangeStartupAsync(XamlRoot root, string steam, GuiSettings settings, bool pause)
    {
        var action = pause ? UiText.Get("PauseMillennium") : UiText.Get("ResumeMillennium");
        var confirm = new ContentDialog
        {
            XamlRoot = root, Title = action,
            Content = pause
                ? UiText.Get("PauseMillenniumExplanation")
                : UiText.Get("ResumeMillenniumExplanation"),
            PrimaryButtonText = action, CloseButtonText = UiText.Get("Cancel"), DefaultButton = ContentDialogButton.Close,
        };
        if (await confirm.ShowAsync() != ContentDialogResult.Primary)
        {
            await App.Logs.WriteAsync("信息", "SATLI-lite 安装", $"已取消{action}。");
            return;
        }
        if (new SteamProcessController().IsRunning())
            throw new InvalidOperationException(UiText.Get("ExitSteamToChangeMillennium"));
        var arguments = new List<string> { "lite", pause ? "pause-millennium" : "resume-millennium",
            "--steam-dir", steam, "--yes", "--jsonl" };
        CliConfiguredPaths.AppendDataDirectory(arguments, settings);
        var message = await RunSetupCommandAsync(arguments.ToArray(), settings);
        App.ViewModel.ShowInfo(message, InfoBarSeverity.Success);
    }

    private static async Task<string> RunSetupCommandAsync(string[] arguments, GuiSettings settings)
    {
        var progress = arguments[1] switch
        {
            "pause-millennium" => UiText.Get("VerifyingAndPausingMillennium"),
            "resume-millennium" => UiText.Get("VerifyingAndResumingMillennium"),
            "retire-legacy" => UiText.Get("RecyclingLegacyBridge"),
            _ => UiText.Get("PreparingLiteComponents"),
        };
        App.ViewModel.Operation.SetStatus(progress);
        await App.Logs.WriteAsync("信息", "SATLI-lite 安装", progress);
        var result = await new SatliCliService().RunAsync(arguments,
            onEvent: item =>
            {
                if (item.Event == "item-progress" && item.Payload.TryGetProperty("message", out var progress))
                    _ = App.Logs.WriteAsync("信息", "SATLI-lite 安装", progress.GetString() ?? "组件处理完成。");
            },
            networkSettings: settings.Network, downloadSourceSettings: settings.DownloadSources);
        if (!result.IsSuccess) throw new InvalidOperationException(result.ErrorMessage);
        var completed = result.Events.LastOrDefault(item => item.Event == "completed");
        var message = completed?.Payload.TryGetProperty("message", out var value) == true ? value.GetString() : null;
        message ??= UiText.Get("LiteSetupOperationComplete");
        await App.Logs.WriteAsync("信息", "SATLI-lite 安装", message);
        return message;
    }
}
