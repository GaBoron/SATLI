using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

internal sealed record OnlineInstallationChoice(string Method, string VariantId, string Language);

internal static class OnlineInstallationDialog
{
    public static async Task<OnlineInstallationChoice?> ChooseAsync(XamlRoot root, GameItem game)
    {
        if (game.Variants.Count == 0) throw new InvalidOperationException(UiText.Get("NoOnlineTranslationForGame"));
        var variant = new ComboBox { Header = UiText.Get("TranslationVersion2"), ItemsSource = game.Variants, SelectedItem = game.SelectedVariant };
        var method = new ComboBox { Header = UiText.Get("InstallationMethod"), HorizontalAlignment = HorizontalAlignment.Stretch };
        var language = new ComboBox { Header = UiText.Get("Language"), HorizontalAlignment = HorizontalAlignment.Stretch };
        var description = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var content = new StackPanel { Spacing = 12, MinWidth = 420, MaxWidth = 560 };
        content.Children.Add(new TextBlock { Text = game.GameName, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(variant);
        content.Children.Add(method);
        content.Children.Add(language);
        content.Children.Add(description);
        var dialog = new ContentDialog { XamlRoot = root, Title = UiText.Get("InstallTranslation"), Content = content,
            PrimaryButtonText = UiText.Get("UseLite"), CloseButtonText = UiText.Get("Cancel") };
        bool IsBin() => (method.SelectedItem as ComboBoxItem)?.Tag?.ToString() == "bin";
        void UpdateMethod()
        {
            var selected = method.SelectedItem as ComboBoxItem;
            var bin = IsBin();
            language.Visibility = bin || selected is null ? Visibility.Collapsed : Visibility.Visible;
            description.Text = selected is null ? LegacyBinInstallation.LockedMessage
                : bin ? UiText.Get("LegacyInstallationWarning")
                : UiText.Get("LiteInstallationDescription");
            dialog.PrimaryButtonText = bin ? UiText.Get("InstallBin") : UiText.Get("UseLite");
            dialog.IsPrimaryButtonEnabled = selected?.IsEnabled == true;
        }
        void UpdateVariant()
        {
            if (variant.SelectedItem is not SchemaVariantOption option) return;
            var unlocked = App.ViewModel.Settings.UseLegacyBinInstallation;
            method.Items.Clear();
            method.Items.Add(new ComboBoxItem { Content = "JSON（lite）", Tag = "json", IsEnabled = option.HasJson });
            var binItem = new ComboBoxItem
            {
                Content = !option.HasBin ? UiText.Get("BinNotAvailableForVariant") : unlocked ? UiText.Get("BinLegacy") : UiText.Get("BinLocked"),
                Tag = "bin", IsEnabled = option.HasBin && unlocked,
            };
            ToolTipService.SetToolTip(binItem, !unlocked ? LegacyBinInstallation.LockedMessage
                : UiText.Get("LegacyWritesSteamCache"));
            method.Items.Add(binItem);
            method.SelectedIndex = option.HasJson ? 0 : option.HasBin && unlocked ? 1 : -1;
            method.PlaceholderText = UiText.Get("UnlockBinInSettings");
            language.ItemsSource = option.Languages.Select(SteamLanguageCatalog.CreateOption).ToArray();
            language.DisplayMemberPath = nameof(SteamLanguageOption.DisplayName);
            language.SelectedIndex = Math.Max(0, option.Languages.ToList().IndexOf("schinese"));
            UpdateMethod();
        }
        variant.SelectionChanged += (_, _) => UpdateVariant();
        method.SelectionChanged += (_, _) => UpdateMethod();
        UpdateVariant();
        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary || method.SelectedItem is not ComboBoxItem { IsEnabled: true }) return null;
        if (variant.SelectedItem is not SchemaVariantOption chosen) return null;
        game.SelectedVariant = chosen;
        return new(IsBin() ? "bin" : "json",
            chosen.VariantId, (language.SelectedItem as SteamLanguageOption)?.Code ?? "");
    }

    public static async Task RunAsync(XamlRoot root, GameItem game)
    {
        try
        {
            var choice = await ChooseAsync(root, game);
            if (choice is null) return;
            var model = App.ViewModel.Translations;
            if (choice.Method == "json") await model.ApplyLiteAsync(root, game, choice.VariantId, choice.Language);
            else
            {
                var previews = await model.PreviewInstallAsync([game]);
                if (previews is not null && await ReplacementConfirmationDialog.ShowAsync(root, previews, UiText.Get("ConfirmLocalBinInstall"), UiText.Get("InstallBin")))
                    await new SteamMutationDialogService().ExecuteAsync(root, () => model.InstallAsync([game]));
            }
        }
        catch (Exception exception)
        {
            App.ViewModel.ShowInfo(UiText.Format("TranslationInstallFailed", exception.Message), InfoBarSeverity.Error);
            await App.Logs.WriteExceptionDetailsAsync("在线译本安装", exception);
        }
    }
}
