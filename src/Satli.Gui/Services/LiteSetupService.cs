using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli.Core.SatliLite;
using Satli_Gui.Controls;
using Satli_Gui.Models;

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
            await App.Logs.WriteAsync("信息", "SATLI-lite 安装",
                $"安装状态：Millennium={status.MillenniumInstalled}；lite={status.PluginInstalled}；启用={status.PluginEnabled?.ToString() ?? "未知"}；连接={connection.State}。");
            if (requireReady && connection.Connected && startupWarning.Length == 0) return true;
            var migration = "";
            if (connection.State == "legacy_bridge")
            {
                var ids = await client.LegacyAppIdsAsync();
                migration = appId is not null && ids.Contains(appId)
                    ? "\n发现此游戏的旧显示锁定记录。将使用已预览译文通过新协议迁移；旧桥快照不会直接导入。"
                    : $"\n旧桥记录了 {ids.Count} 个游戏。移除安装包会保留这些快照，可随后逐个选择可信译文发送到 lite。";
                await App.Logs.WriteAsync("信息", "SATLI-lite 安装", $"检测到旧桥迁移记录。游戏数={ids.Count}。");
            }
            var action = connection.State switch
            {
                "not_installed" => "下载并安装 lite",
                "millennium_missing" => "安装 Millennium 和 lite",
                "legacy_bridge" => "将旧桥移入回收站",
                _ => "刷新状态",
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
                Text = "请先保存进度并退出游戏。确认后将自动关闭 Steam、安装组件并重新启动。退出超时时会强制结束 Steam。",
                TextWrapping = TextWrapping.Wrap,
            });
            if (migration.Length > 0) content.Children.Add(new TextBlock { Text = migration.Trim(), TextWrapping = TextWrapping.Wrap });
            if (requireReady && !paused && connection.State != "millennium_incomplete") content.Children.Add(new TextBlock
            {
                Text = "在 Steam 中启用 SATLI lite 后点击“刷新状态”；连接成功后将自动继续安装刚才选中的译文。",
                TextWrapping = TextWrapping.Wrap,
            });
            var dialog = new ContentDialog
            {
                XamlRoot = root, Title = requireReady ? "使用 SATLI-lite" : "安装 / 管理 SATLI-lite",
                Content = content,
                PrimaryButtonText = action, CloseButtonText = requireReady ? "暂不应用" : "关闭",
                SecondaryButtonText = paused ? "恢复加载" : canPause ? "Steam 无法启动？" : "",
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
                    throw new InvalidOperationException("请先正常退出 Steam，再将旧桥移入回收站；原快照、译文和备份会保留。");
                await RunSetupCommandAsync(["lite", "retire-legacy", "--steam-dir", client.SteamDirectory, "--yes", "--jsonl"], settings);
            }
            if (connection.State is "not_installed" or "millennium_missing")
            {
                if (settings.Offline) throw new InvalidOperationException("离线模式下无法首次下载 Millennium 或 SATLI-lite；本地译文和 JSON 缓存保留。");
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
        var action = pause ? "暂停 Millennium" : "恢复 Millennium";
        var confirm = new ContentDialog
        {
            XamlRoot = root, Title = action,
            Content = pause
                ? "请先完全退出 Steam。SATLI 会核对 Steam 目录下的 wsock32.dll 并将其改名，暂时停用所有 Millennium 插件和主题。译文和设置保留，可在此恢复。"
                : "请先完全退出 Steam。恢复后将再次加载 Millennium 和已启用的插件。如果启动问题尚未解决，Steam 可能再次无法打开。",
            PrimaryButtonText = action, CloseButtonText = "取消", DefaultButton = ContentDialogButton.Close,
        };
        if (await confirm.ShowAsync() != ContentDialogResult.Primary)
        {
            await App.Logs.WriteAsync("信息", "SATLI-lite 安装", $"已取消{action}。");
            return;
        }
        if (new SteamProcessController().IsRunning())
            throw new InvalidOperationException("请完全退出 Steam 后再更改 Millennium 启动状态。");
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
            "pause-millennium" => "正在核对启动文件并暂停 Millennium…",
            "resume-millennium" => "正在核对启动文件并恢复 Millennium…",
            "retire-legacy" => "正在将旧显示桥移入回收站…",
            _ => "正在准备 Millennium 和 SATLI-lite，下载并校验缺少的组件…",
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
        message ??= "安装或迁移操作完成；显示译文仍需另行确认。";
        await App.Logs.WriteAsync("信息", "SATLI-lite 安装", message);
        return message;
    }
}
