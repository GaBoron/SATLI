using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Satli_Gui.Models;
using Windows.System;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public static class TranslationPetitionDialogService
{
    private static readonly Uri ContributionUri = new(
        "https://github.com/GaBoron/steam-achievement-translation-library/issues/new?template=translation_contribution_zh.yml");

    public static async Task RunAsync(XamlRoot xamlRoot, GameItem? game = null)
    {
        if (App.ViewModel.Settings.Offline)
        {
            App.ViewModel.ShowInfo(UiText.Get("TranslationPetitionOffline"), InfoBarSeverity.Warning);
            return;
        }

        try
        {
            var input = await EditAsync(xamlRoot, game);
            if (input is null)
            {
                await App.Logs.WriteAsync(
                    "详细",
                    "翻译请愿",
                    $"用户取消翻译请愿。App ID={game?.AppId ?? "未填写"}。",
                    detailed: true);
                return;
            }

            var workflow = new TranslationPetitionWorkflowService();
            var normalized = workflow.NormalizeInput(input);
            var output = PickDestination(normalized.AppId);
            if (output is null
                || !await App.ViewModel.Translations.ExportPetitionAsync(normalized.AppId, output))
            {
                return;
            }

            var draft = workflow.Prepare(normalized, output);
            await workflow.OpenAsync(draft);
            await App.Logs.WriteAsync("信息", "翻译请愿", "已导出请愿 ZIP，并打开预填的 GitHub 表单。");
            await App.Logs.WriteAsync(
                "详细",
                "翻译请愿",
                $"请愿已准备。App ID={normalized.AppId}；游戏={normalized.GameName}；" +
                $"目标语言={normalized.TargetLanguages}；文件={Path.GetFileName(draft.ZipPath)}。",
                detailed: true);
            App.ViewModel.ShowInfo(
                UiText.Get("TranslationPetitionDraftReady"),
                InfoBarSeverity.Success);
        }
        catch (Exception exception)
        {
            App.ViewModel.ShowInfo(UiText.Format("TranslationPetitionPreparationFailed", exception.Message), InfoBarSeverity.Error);
            await App.Logs.WriteExceptionDetailsAsync("翻译请愿", exception);
        }
    }

    private static async Task<TranslationPetitionInput?> EditAsync(
        XamlRoot xamlRoot,
        GameItem? game)
    {
        var workflow = new TranslationPetitionWorkflowService();
        var gameName = new TextBox
        {
            Header = UiText.Get("GameName"),
            PlaceholderText = UiText.Get("SteamStoreGameName"),
            Text = game?.GameName ?? string.Empty,
            MaxLength = 200,
        };
        var appId = new TextBox
        {
            Header = "Steam App ID",
            PlaceholderText = UiText.Get("ExampleAppId"),
            Text = game?.AppId ?? string.Empty,
            IsReadOnly = game is not null,
            MaxLength = 20,
        };
        var targetLanguages = new TextBox
        {
            Header = UiText.Get("RequestedTargetLanguages"),
            PlaceholderText = "schinese",
            Text = "schinese",
        };
        var notes = new TextBox
        {
            Header = UiText.Get("NotesOptional"),
            PlaceholderText = UiText.Get("PetitionNotesPlaceholder"),
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 96,
        };
        AutomationProperties.SetName(gameName, UiText.Get("GameName"));
        AutomationProperties.SetName(appId, "Steam App ID");
        AutomationProperties.SetName(targetLanguages, UiText.Get("RequestedTargetLanguages"));
        AutomationProperties.SetName(notes, UiText.Get("TranslationRequestNotes"));

        var validation = new TextBlock
        {
            Foreground = Application.Current.Resources["SystemFillColorCriticalBrush"] as Microsoft.UI.Xaml.Media.Brush,
            TextWrapping = TextWrapping.Wrap,
        };
        var content = new StackPanel { Spacing = 12, MaxWidth = 560 };
        content.Children.Add(new InfoBar
        {
            IsOpen = true,
            IsClosable = false,
            Severity = InfoBarSeverity.Informational,
            Title = UiText.Get("UseGitHubWebForm"),
            Message = UiText.Get("TranslationPetitionFlow")
                + UiText.Get("TranslationPetitionUploadInstruction"),
        });
        content.Children.Add(gameName);
        content.Children.Add(appId);
        content.Children.Add(targetLanguages);
        content.Children.Add(notes);
        content.Children.Add(validation);
        var contributionButton = new Button
        {
            Content = UiText.Get("ContributeInstead"),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        contributionButton.Click += async (_, _) => await Launcher.LaunchUriAsync(ContributionUri);
        content.Children.Add(contributionButton);

        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = UiText.Get("RequestACommunityTranslation"),
            Content = content,
            PrimaryButtonText = UiText.Get("ExportZipAndPrepareIssue"),
            CloseButtonText = UiText.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };
        dialog.Resources["ContentDialogMaxWidth"] = 660d;

        TranslationPetitionInput ReadInput() => new(
            gameName.Text,
            appId.Text,
            targetLanguages.Text,
            notes.Text);
        void UpdateReady() => dialog.IsPrimaryButtonEnabled =
            !string.IsNullOrWhiteSpace(gameName.Text)
            && !string.IsNullOrWhiteSpace(appId.Text)
            && !string.IsNullOrWhiteSpace(targetLanguages.Text);
        gameName.TextChanged += (_, _) => UpdateReady();
        appId.TextChanged += (_, _) => UpdateReady();
        targetLanguages.TextChanged += (_, _) => UpdateReady();
        dialog.PrimaryButtonClick += (_, args) =>
        {
            try
            {
                workflow.NormalizeInput(ReadInput());
                validation.Text = string.Empty;
            }
            catch (ArgumentException exception)
            {
                args.Cancel = true;
                validation.Text = exception.Message;
            }
        };
        UpdateReady();
        return await dialog.ShowAsync() == ContentDialogResult.Primary
            ? workflow.NormalizeInput(ReadInput())
            : null;
    }

    private static string? PickDestination(string appId) =>
        NativeFilePickerService.PickSaveFile(
            App.WindowHandle,
            UiText.Get("ExportTranslationRequestZip"),
            $"UserGameStatsSchema_{appId}.zip",
            UiText.Get("ZipArchive"),
            ".zip");
}
