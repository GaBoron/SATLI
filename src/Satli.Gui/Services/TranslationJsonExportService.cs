using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli.Core;
using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public sealed record TranslationJsonDestination(string Output, string VariantId);

/// <summary>Shared variant selection, destination and read-only export flow.</summary>
public static partial class TranslationJsonExportService
{
    public static async Task<TranslationJsonDestination?> PickAsync(XamlRoot root, string appId, string variantId)
    {
        await App.Logs.WriteAsync("信息", "翻译 JSON", "开始准备独立翻译 JSON 导出。");
        var variantBox = new TextBox
        {
            Header = UiText.Get("TranslationVariantId"),
            Text = string.IsNullOrWhiteSpace(variantId) ? "default" : variantId,
            MaxLength = 64,
        };
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(new TextBlock
        {
            Text = UiText.Get("StandaloneJsonExportDescription"),
            TextWrapping = TextWrapping.Wrap,
        });
        content.Children.Add(variantBox);
        content.Children.Add(error);
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = UiText.Format("ExportTranslationJsonForApp", appId),
            Content = content,
            PrimaryButtonText = UiText.Get("ChooseSaveLocation"),
            CloseButtonText = UiText.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            if (!VariantPattern().IsMatch(variantBox.Text))
            {
                args.Cancel = true;
                error.Text = UiText.Get("TranslationVariantIdRules");
            }
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            await App.Logs.WriteAsync("信息", "翻译 JSON", "用户取消 JSON 导出。");
            return null;
        }
        var output = NativeFilePickerService.PickSaveFile(App.WindowHandle, UiText.Get("ExportTranslationJSON"),
            $"UserGameStatsSchema_{appId}.json", UiText.Get("TranslationJson"), ".json");
        if (output is null)
        {
            await App.Logs.WriteAsync("信息", "翻译 JSON", "用户取消选择 JSON 保存位置。");
            return null;
        }
        return new(output, variantBox.Text);
    }

    public static async Task ExportAsync(XamlRoot root, string appId, string variantId, List<string> arguments,
        GameItem? game = null)
    {
        try
        {
            var destination = await PickAsync(root, appId, variantId);
            if (destination is null) return;
            App.ViewModel.ShowInfo(UiText.Get("ValidatingExportingTranslationJson"), InfoBarSeverity.Informational);
            arguments.AddRange(["--format", "json", "--output", destination.Output,
                "--variant-id", destination.VariantId, "--jsonl"]);
            var settings = App.ViewModel.Settings;
            CliConfiguredPaths.AppendSteamDirectory(arguments, settings,
                App.ViewModel.Translations.DetectedSteamDirectory);
            CliConfiguredPaths.AppendDataDirectory(arguments, settings);
            var result = await Task.Run(() => new SatliCliService().RunAsync(arguments,
                networkSettings: settings.Network, downloadSourceSettings: settings.DownloadSources));
            if (!result.IsSuccess) throw new InvalidDataException(result.ErrorMessage);
            var payload = result.Events.Single(item => item.Event == "item-succeeded").Payload;
            if (payload.GetProperty("format").GetString() != "json" || !payload.GetProperty("validated").GetBoolean()
                || payload.GetProperty("app_id").GetString() != appId
                || payload.GetProperty("variant_id").GetString() != destination.VariantId
                || !Path.GetFullPath(payload.GetProperty("output").GetString()!).Equals(
                    Path.GetFullPath(destination.Output), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(UiText.Get("JsonExportReceiptMismatch"));
            var exported = SchemaEditorService.ParseResult(payload);
            await LogCompletedAsync(appId, destination);
            App.ViewModel.ShowInfo(UiText.Format("TranslationJsonExported", destination.Output), InfoBarSeverity.Success);
            await new ContributionWorkflowService().OfferAsync(root,
                game ?? new GameItem { AppId = appId, GameName = UiText.Format("SteamGameNameFallback", appId) }, exported);
        }
        catch (Exception exception)
        {
            await ReportFailureAsync(exception);
        }
    }

    public static async Task LogCompletedAsync(string appId, TranslationJsonDestination destination)
    {
        await App.Logs.WriteAsync("信息", "翻译 JSON", "翻译 JSON 已通过校验并导出。");
        await App.Logs.WriteAsync("详细", "翻译 JSON",
            $"App ID={appId}；Variant={destination.VariantId}；文件={Path.GetFileName(destination.Output)}。", detailed: true);
    }

    public static async Task ReportFailureAsync(Exception exception)
    {
        App.ViewModel.ShowInfo(UiText.Format("TranslationJsonExportFailed", exception.Message), InfoBarSeverity.Error);
        await App.Logs.WriteAsync("警告", "翻译 JSON", "翻译 JSON 未能导出，请检查界面中的校验结果。");
        await App.Logs.WriteAsync("详细", "翻译 JSON",
            $"异常类型={exception.GetType().Name}；HRESULT=0x{exception.HResult:X8}。", detailed: true);
        // Integrity messages can include placeholders copied from source and translated text.
        var details = exception is IntegrityException ? exception.StackTrace ?? "" : exception.ToString();
        await App.Logs.WriteAsync("调试", "翻译 JSON", details, debug: true);
    }

    [GeneratedRegex("\\A[a-z0-9][a-z0-9-]{0,63}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex VariantPattern();
}
