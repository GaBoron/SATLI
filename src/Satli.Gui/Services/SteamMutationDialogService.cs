using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public sealed class SteamMutationDialogService
{
    private readonly SteamMutationWorkflow _workflow;

    public SteamMutationDialogService(ISteamProcessController? steam = null)
    {
        _workflow = new SteamMutationWorkflow(steam ?? new SteamProcessController());
    }

    public async Task<bool> ExecuteAsync(XamlRoot xamlRoot, Func<Task<bool>> operationAsync, string? explanation = null)
    {
        SteamMutationOutcome outcome;
        try
        {
            outcome = await _workflow.ExecuteAsync(
                async () =>
                {
                    var choice = await ShowChoiceAsync(xamlRoot, explanation);
                    await App.Logs.WriteAsync(
                        "详细",
                        "Steam 进程控制",
                        $"Steam 正在运行；用户选择={Describe(choice)}。",
                        detailed: true);
                    return choice;
                },
                operationAsync);
        }
        catch (SteamProcessOperationException exception)
        {
            App.ViewModel.ShowInfo(exception.Message, InfoBarSeverity.Error);
            await App.Logs.WriteExceptionDetailsAsync("Steam 进程控制", exception);
            return false;
        }

        await App.Logs.WriteAsync(
            "详细",
            "Steam 进程控制",
            $"流程结束。操作已开始={outcome.OperationStarted}；操作成功={outcome.OperationSucceeded}；" +
            $"Steam 已重启={outcome.SteamRestarted}。",
            detailed: true);
        if (!outcome.OperationStarted)
        {
            await App.Logs.WriteAsync("信息", "Steam 进程控制", "用户已取消需要关闭 Steam 的操作。");
        }
        else if (outcome.SteamRestarted)
        {
            await App.Logs.WriteAsync("信息", "Steam 进程控制", "操作成功，Steam 已在后台重新启动。");
        }
        if (!string.IsNullOrWhiteSpace(outcome.RestartWarning))
        {
            App.ViewModel.ShowInfo(outcome.RestartWarning, InfoBarSeverity.Warning);
            await App.Logs.WriteAsync("警告", "Steam 进程控制", outcome.RestartWarning);
        }
        return outcome.OperationSucceeded;
    }

    private static string Describe(SteamRunningChoice choice) => choice switch
    {
        SteamRunningChoice.ForceClose => UiText.Get("ForceClose"),
        SteamRunningChoice.CloseAndRestart => UiText.Get("CloseAndRestart"),
        _ => UiText.Get("Cancel"),
    };

    private static async Task<SteamRunningChoice> ShowChoiceAsync(XamlRoot xamlRoot, string? explanation)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = UiText.Get("SteamIsRunning"),
            Content = new TextBlock
            {
                Text = (explanation ?? UiText.Get("SteamMayOverwriteFiles")) + UiText.Get("SteamRestartsAfterSuccess"),
                TextWrapping = TextWrapping.Wrap,
            },
            PrimaryButtonText = UiText.Get("ForceClose"),
            SecondaryButtonText = UiText.Get("CloseAndRestart"),
            CloseButtonText = UiText.Get("Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        return await dialog.ShowAsync() switch
        {
            ContentDialogResult.Primary => SteamRunningChoice.ForceClose,
            ContentDialogResult.Secondary => SteamRunningChoice.CloseAndRestart,
            _ => SteamRunningChoice.Cancel,
        };
    }
}
