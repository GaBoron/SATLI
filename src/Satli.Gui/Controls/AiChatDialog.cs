using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli.Core;
using Satli.Core.TranslationProjects;
using Satli_Gui.Localization;
using Windows.ApplicationModel.DataTransfer;

namespace Satli_Gui.Controls;

/// <summary>Manual exchange for plans that only offer their own chat interface.</summary>
internal static class AiChatDialog
{
    public static async Task<AiTranslationResult?> ShowAsync(XamlRoot root, AiTranslationBatch batch,
        string language, int completed, int total)
    {
        var content = new StackPanel { Spacing = 10 };
        content.Children.Add(new TextBlock
        {
            Text = UiText.Get("AiManualHelp"),
            TextWrapping = TextWrapping.Wrap,
        });
        var prompt = new TextBox
        {
            Text = AiTranslationClient.ChatPrompt(batch), Header = UiText.Get("AiPromptAndSource"),
            Height = 100, IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
        };
        var copy = new Button { Content = UiText.Get("AiCopyPrompt") };
        copy.Click += (_, _) =>
        {
            try
            {
                var data = new DataPackage();
                data.SetText(prompt.Text);
                Clipboard.SetContent(data);
                copy.Content = UiText.Get("AiPromptCopied");
            }
            catch
            {
                prompt.Focus(FocusState.Programmatic);
                prompt.SelectAll();
                copy.Content = UiText.Get("AiCopyManually");
            }
        };
        var answer = new TextBox
        {
            Header = UiText.Get("AiModelReply"), Height = Math.Clamp(root.Size.Height / 4, 90, 240),
            TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, IsSpellCheckEnabled = false,
            IsTextPredictionEnabled = false, PlaceholderText = UiText.Get("AiPasteReply"),
        };
        var warning = new TextBlock { TextWrapping = TextWrapping.Wrap };
        content.Children.Add(prompt);
        content.Children.Add(copy);
        content.Children.Add(answer);
        content.Children.Add(warning);
        var end = completed + batch.Rows.Count;
        var dialog = new ContentDialog
        {
            XamlRoot = root, Content = content, Title = UiText.Format("AiManualBatch", completed + 1, end, total),
            PrimaryButtonText = end < total ? UiText.Get("AiCheckContinue") : UiText.Get("AiCheckPreview"),
            CloseButtonText = UiText.Get("AiCancelKeepCompleted"), IsPrimaryButtonEnabled = false,
        };
        answer.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(answer.Text);
        AiTranslationResult? result = null;
        dialog.PrimaryButtonClick += (sender, args) =>
        {
            try
            {
                if (answer.Text.Length > 4 * 1024 * 1024) throw new IntegrityException("回复过长。");
                result = AiTranslationClient.Parse(answer.Text, language, batch.Rows);
                if (result.Translations.Count > 0) return;
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or SatliException) { }
            _ = App.Logs.WriteAsync("警告", "AI 翻译", "手动回复未通过校验。");
            args.Cancel = true;
            warning.Text = UiText.Get("AiCheckReply");
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary ? result : null;
    }
}
