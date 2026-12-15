using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public static class ReplacementConfirmationDialog
{
    private const double DefaultDialogMaxHeight = 756;
    private const double DialogViewportMargin = 48;
    private const double DialogChromeHeight = 180;

    public static Task<bool> ShowAsync(
        XamlRoot xamlRoot,
        IReadOnlyList<ReplacementPreview> previews,
        string title,
        string confirmText) => ShowCoreAsync(xamlRoot, previews, title, confirmText);

    public static async Task ShowReadOnlyAsync(
        XamlRoot xamlRoot,
        IReadOnlyList<ReplacementPreview> previews,
        string title) => await ShowCoreAsync(xamlRoot, previews, title, confirmText: null);

    public static async Task ShowCatalogReadOnlyAsync(
        XamlRoot xamlRoot,
        IReadOnlyList<ReplacementPreview> previews,
        string title) => await ShowCoreAsync(
            xamlRoot,
            previews,
            title,
            confirmText: null,
            readOnlyExplanation: UiText.Get("TranslationPreviewIntro"));

    public static Task<bool> ConfirmJsonAsync(XamlRoot root, ReplacementPreview preview, string language) =>
        ShowCoreAsync(root, [preview], UiText.Format("UseLiteForGame", preview.GameName), UiText.Get("ApplyJson"),
            UiText.Format("ApplyLiteJsonExplanation", language));

    private static async Task<bool> ShowCoreAsync(
        XamlRoot xamlRoot,
        IReadOnlyList<ReplacementPreview> previews,
        string title,
        string? confirmText,
        string? readOnlyExplanation = null)
    {
        if (previews.Count == 0)
        {
            return false;
        }

        var page = 0;
        var selectedLanguages = new Dictionary<int, string>();
        var heading = new TextBlock
        {
            Style = Application.Current.Resources["SubtitleTextBlockStyle"] as Style,
            TextWrapping = TextWrapping.Wrap,
        };
        var explanation = new TextBlock
        {
            Text = readOnlyExplanation ?? (confirmText is null
                ? readOnlyExplanation ?? UiText.Get("CurrentBinPreviewSource")
                : UiText.Get("ReplacementBinPreviewSource")),
            TextWrapping = TextWrapping.Wrap,
            Foreground = Application.Current.Resources["TextFillColorSecondaryBrush"] as Brush,
        };
        var languageBox = new ComboBox
        {
            MinWidth = 220,
            DisplayMemberPath = nameof(SteamLanguageOption.DisplayName),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        AutomationProperties.SetName(languageBox, UiText.Get("SelectAchievementDisplayLanguage"));
        var languageBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
        };
        languageBar.Children.Add(new TextBlock
        {
            Text = UiText.Get("AchievementDisplayLanguage"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        languageBar.Children.Add(languageBox);

        var tableHost = new Grid
        {
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        var previous = new Button { Content = UiText.Get("PreviousPage") };
        var next = new Button { Content = UiText.Get("NextPage") };
        var pageText = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(previous, UiText.Get("ShowPreviousGame"));
        AutomationProperties.SetName(next, UiText.Get("ShowNextGame"));

        void RenderTable()
        {
            var preview = previews[page];
            var language = selectedLanguages.TryGetValue(page, out var selected)
                ? selected
                : preview.DefaultLanguage;
            tableHost.Children.Clear();
            tableHost.Children.Add(BuildTable(preview, language));
        }

        void RenderPage()
        {
            var preview = previews[page];
            heading.Text = preview.DeletesTarget
                ? UiText.Format("RestoreWillDeleteFile", preview.GameName, preview.AppId)
                : UiText.Format("GamePreviewSummary", preview.GameName, preview.AppId, preview.VariantId, preview.AchievementCount);
            pageText.Text = UiText.Format("PageNumberFormat", page + 1, previews.Count);
            previous.IsEnabled = page > 0;
            next.IsEnabled = page + 1 < previews.Count;

            var options = preview.Languages
                .Select(SteamLanguageCatalog.CreateOption)
                .ToList();
            languageBar.Visibility = preview.DeletesTarget || options.Count == 0
                ? Visibility.Collapsed
                : Visibility.Visible;
            languageBox.ItemsSource = options;
            var selected = selectedLanguages.TryGetValue(page, out var remembered)
                && options.Any(option => option.Code.Equals(remembered, StringComparison.OrdinalIgnoreCase))
                    ? remembered
                    : preview.DefaultLanguage;
            selectedLanguages[page] = selected;
            languageBox.SelectedItem = options.FirstOrDefault(
                option => option.Code.Equals(selected, StringComparison.OrdinalIgnoreCase));
            RenderTable();
        }

        languageBox.SelectionChanged += (_, _) =>
        {
            if (languageBox.SelectedItem is SteamLanguageOption option)
            {
                selectedLanguages[page] = option.Code;
                RenderTable();
            }
        };
        previous.Click += (_, _) =>
        {
            if (page > 0)
            {
                page--;
                RenderPage();
            }
        };
        next.Click += (_, _) =>
        {
            if (page + 1 < previews.Count)
            {
                page++;
                RenderPage();
            }
        };

        var pager = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Spacing = 12,
        };
        pager.Children.Add(previous);
        pager.Children.Add(pageText);
        pager.Children.Add(next);

        var content = new Grid
        {
            RowSpacing = 10,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.Children.Add(heading);
        Grid.SetRow(explanation, 1);
        content.Children.Add(explanation);
        Grid.SetRow(languageBar, 2);
        content.Children.Add(languageBar);
        Grid.SetRow(tableHost, 3);
        content.Children.Add(tableHost);
        Grid.SetRow(pager, 4);
        content.Children.Add(pager);

        RenderPage();
        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = title,
            Content = content,
            PrimaryButtonText = confirmText ?? string.Empty,
            CloseButtonText = confirmText is null ? UiText.Get("Close") : UiText.Get("Cancel"),
            DefaultButton = confirmText is null ? ContentDialogButton.Close : ContentDialogButton.Primary,
        };

        void ApplyAdaptiveSize()
        {
            var dialogWidth = Math.Clamp(xamlRoot.Size.Width - 48, 420, 1280);
            var contentWidth = Math.Max(340, dialogWidth - 48);
            var dialogHeight = Math.Min(
                DefaultDialogMaxHeight,
                Math.Max(320, xamlRoot.Size.Height - DialogViewportMargin));
            var contentHeight = Math.Max(140, dialogHeight - DialogChromeHeight);
            dialog.Resources["ContentDialogMaxWidth"] = dialogWidth;
            dialog.Resources["ContentDialogMinWidth"] = Math.Min(640, dialogWidth);
            dialog.Resources["ContentDialogMaxHeight"] = dialogHeight;
            content.Width = contentWidth;
            content.MaxWidth = contentWidth;
            content.Height = contentHeight;
        }

        void RootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => ApplyAdaptiveSize();
        ApplyAdaptiveSize();
        xamlRoot.Changed += RootChanged;
        try
        {
            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }
        finally
        {
            xamlRoot.Changed -= RootChanged;
        }
    }

    private static UIElement BuildTable(ReplacementPreview preview, string language)
    {
        if (preview.DeletesTarget)
        {
            return new InfoBar
            {
                IsOpen = true,
                IsClosable = false,
                Severity = InfoBarSeverity.Warning,
                Title = UiText.Get("NoOriginalBinToRestore"),
                Message = UiText.Get("RestoreDeletesInstalledBin"),
            };
        }

        var rows = new StackPanel { Spacing = 1 };
        rows.Children.Add(BuildRow("#", UiText.Get("AchievementId"), UiText.Get("AchievementName"), UiText.Get("AchievementDescription"), isHeader: true));
        foreach (var row in preview.Rows)
        {
            var translation = row.TranslationFor(language);
            rows.Children.Add(BuildRow(
                row.Index.ToString(),
                row.ApiName,
                translation.Name,
                translation.Description,
                isHeader: false));
        }
        if (preview.Rows.Count == 0)
        {
            rows.Children.Add(new TextBlock
            {
                Text = UiText.Get("NoAchievementsInBin"),
                Padding = new Thickness(10),
                TextWrapping = TextWrapping.Wrap,
            });
        }
        return new ScrollViewer
        {
            Content = rows,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Enabled,
        };
    }

    private static Grid BuildRow(
        string index,
        string apiName,
        string name,
        string description,
        bool isHeader)
    {
        var grid = new Grid
        {
            Padding = new Thickness(8, 7, 8, 7),
            ColumnSpacing = 8,
            Background = isHeader
                ? Application.Current.Resources["SubtleFillColorSecondaryBrush"] as Brush
                : null,
        };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.7, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        var values = new[] { index, apiName, name, description };
        for (var column = 0; column < values.Length; column++)
        {
            var text = new TextBlock
            {
                Text = values[column],
                TextWrapping = TextWrapping.Wrap,
                FontWeight = isHeader
                    ? Microsoft.UI.Text.FontWeights.SemiBold
                    : Microsoft.UI.Text.FontWeights.Normal,
            };
            Grid.SetColumn(text, column);
            grid.Children.Add(text);
        }
        return grid;
    }

}
