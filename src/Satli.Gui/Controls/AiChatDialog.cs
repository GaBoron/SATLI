using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli.Core;
using Satli.Core.TranslationProjects;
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
            Text = "将提示词发送到你选择的聊天应用，把完整 JSON 回复粘贴到下方。SATLI 不会自动联网，也不会读取剪贴板。",
            TextWrapping = TextWrapping.Wrap,
        });
        var prompt = new TextBox
        {
            Text = AiTranslationClient.ChatPrompt(batch), Header = "提示词与成就原文",
            Height = 100, IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
        };
        var copy = new Button { Content = "复制提示词" };
        copy.Click += (_, _) =>
        {
            try
            {
                var data = new DataPackage();
                data.SetText(prompt.Text);
                Clipboard.SetContent(data);
                copy.Content = "已复制";
            }
            catch
            {
                prompt.Focus(FocusState.Programmatic);
                prompt.SelectAll();
                copy.Content = "请按 Ctrl+C 复制";
            }
        };
        var answer = new TextBox
        {
            Header = "模型回复", Height = Math.Clamp(root.Size.Height / 4, 90, 240),
            TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, IsSpellCheckEnabled = false,
            IsTextPredictionEnabled = false, PlaceholderText = "粘贴此批次的完整回复",
        };
        var warning = new TextBlock { TextWrapping = TextWrapping.Wrap };
        content.Children.Add(prompt);
        content.Children.Add(copy);
        content.Children.Add(answer);
        content.Children.Add(warning);
        var end = completed + batch.Rows.Count;
        var dialog = new ContentDialog
        {
            XamlRoot = root, Content = content, Title = $"手动翻译 · {completed + 1}–{end} / {total}",
            PrimaryButtonText = end < total ? "校验并继续" : "校验并预览",
            CloseButtonText = "停止并保留已完成结果", IsPrimaryButtonEnabled = false,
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
            warning.Text = "未找到有效译文。请检查 JSON、目标语言、成就 ID 和占位符，再粘贴完整回复。";
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary ? result : null;
    }
}
