using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Satli_Gui.Models;
using Satli_Gui.Services;
using Satli_Gui.Localization;

namespace Satli_Gui.Pages;

public sealed partial class RevisionHistoryPage : Page
{
    private readonly SchemaRevisionService _revisions = new();
    private readonly SteamMutationDialogService _steamMutations = new();
    private GameItem? _game;
    private bool _isBusy;

    public ObservableCollection<SchemaRevisionItem> Revisions { get; } = [];

    public RevisionHistoryPage()
    {
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _game = e.Parameter as GameItem;
        if (_game is null)
        {
            SetBusyState(false);
            App.ViewModel.ShowInfo(UiText.Get("RevisionHistoryMissingGame"), InfoBarSeverity.Error);
            return;
        }
        GameHeader.AppId = _game.AppId;
        TitleText.Text = UiText.Format("RevisionHistoryForGame", _game.GameName);
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        await RunBusyAsync(LoadCoreAsync);
    }

    private async Task LoadCoreAsync()
    {
        var items = await _revisions.ListAsync(_game!);
        Revisions.Clear();
        foreach (var item in items)
        {
            Revisions.Add(item);
        }
        StatusText.Text = items.Count == 0
            ? UiText.Get("NoPublishedRevisions")
            : UiText.Format("GitRevisionCount", items.Count);
        await App.Logs.WriteAsync(
            "详细",
            "Git 修订",
            $"修订历史已加载。App ID={_game!.AppId}；修订数={items.Count}。",
            detailed: true);
    }

    private async void Preview_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: SchemaRevisionItem revision } || _game is null)
        {
            return;
        }
        await RunBusyAsync(async () =>
        {
            var diff = await _revisions.PreviewDiffAsync(_game, revision);
            await App.Logs.WriteAsync(
                "详细",
                "Git 修订",
                $"正在预览修订差异。App ID={_game.AppId}；修订={revision.ShortCommit}。",
                detailed: true);
            await SchemaRevisionDiffDialog.ShowAsync(
                XamlRoot,
                diff,
                UiText.Format("GitDiffTitle", revision.TitleText, revision.ShortCommit));
        });
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: SchemaRevisionItem revision } || _game is null)
        {
            return;
        }
        var formatDialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = UiText.Format("ExportSpecificRevision", revision.ShortCommit),
            Content = UiText.Get("ChooseRevisionExportFormat"),
            PrimaryButtonText = UiText.Get("ExportZip"),
            SecondaryButtonText = UiText.Get("ExportBIN"),
            CloseButtonText = UiText.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary,
        };
        var formatResult = await formatDialog.ShowAsync();
        if (formatResult == ContentDialogResult.None)
        {
            return;
        }
        var format = formatResult == ContentDialogResult.Secondary ? "bin" : "zip";
        var extension = format == "bin" ? ".bin" : ".zip";
        string? output;
        try
        {
            output = NativeFilePickerService.PickSaveFile(
                App.WindowHandle,
                UiText.Get("ExportGitRevision"),
                $"UserGameStatsSchema_{_game.AppId}{extension}",
                format == "bin" ? UiText.Get("BinFile") : UiText.Get("ZipArchive"),
                extension);
        }
        catch (Exception exception)
        {
            App.ViewModel.ShowInfo(UiText.Format("SavePickerFailed", exception.Message), InfoBarSeverity.Error);
            await App.Logs.WriteExceptionDetailsAsync("文件选择器", exception);
            return;
        }
        if (output is null)
        {
            return;
        }
        await RunBusyAsync(async () =>
        {
            await _revisions.ExportAsync(_game, revision, format, output);
            await App.Logs.WriteAsync("信息", "Git 修订", $"已导出修订 {revision.ShortCommit}。");
            await App.Logs.WriteAsync(
                "详细",
                "Git 修订",
                $"修订导出完成。App ID={_game.AppId}；修订={revision.ShortCommit}；" +
                $"格式={format}；文件={Path.GetFileName(output)}。",
                detailed: true);
            App.ViewModel.ShowInfo(UiText.Format("GitRevisionExported", output), InfoBarSeverity.Success);
        });
    }

    private async void ExportJson_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: SchemaRevisionItem revision } || _game is null) return;
        await RunBusyAsync(() => TranslationJsonExportService.ExportAsync(XamlRoot,
            _game.AppId, revision.VariantId,
            ["schema", "revisions", "export", _game.AppId, revision.Commit], _game));
    }

    private async void Activate_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: SchemaRevisionItem revision }
            || _game is null
            || revision.IsCurrent)
        {
            return;
        }
        await RunBusyAsync(async () =>
        {
            var previews = await _revisions.CompareAsync(_game, revision);
            if (!await ReplacementConfirmationDialog.ShowAsync(
                    XamlRoot,
                    previews,
                    UiText.Format("CompareCurrentWithRevision", revision.ShortCommit),
                    UiText.Get("BackUpAndMakeCurrent")))
            {
                return;
            }
            await _steamMutations.ExecuteAsync(XamlRoot, async () =>
            {
                using var monitoringSuppression = App.ViewModel.Translations
                    .BeginSchemaMonitoringSuppression([_game.AppId]);
                await _revisions.ActivateAsync(_game, revision, force: false);
                await App.ViewModel.Translations.ScanAsync(refreshCatalog: false);
                await App.Logs.WriteAsync("信息", "Git 修订", $"修订 {revision.ShortCommit} 已设为当前版本。");
                await App.Logs.WriteAsync(
                    "详细",
                    "Git 修订",
                    $"修订已激活。App ID={_game.AppId}；修订={revision.ShortCommit}。",
                    detailed: true);
                App.ViewModel.ShowInfo(UiText.Get("RevisionMadeCurrent"), InfoBarSeverity.Success);
                await LoadCoreAsync();
                return true;
            });
        });
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (Frame.CanGoBack)
        {
            Frame.GoBack();
        }
    }

    private async Task RunBusyAsync(Func<Task> action)
    {
        if (_isBusy)
        {
            return;
        }
        _isBusy = true;
        SetBusyState(true);
        PageLayout.IsHitTestVisible = false;
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            App.ViewModel.ShowInfo(UiText.Format("RevisionOperationFailed", exception.Message), InfoBarSeverity.Error);
            await App.Logs.WriteExceptionDetailsAsync("Git 修订", exception);
        }
        finally
        {
            PageLayout.IsHitTestVisible = true;
            SetBusyState(false);
            _isBusy = false;
        }
    }

    private void SetBusyState(bool isBusy)
    {
        BusyProgress.Visibility = isBusy ? Visibility.Visible : Visibility.Collapsed;
        LoadingState.IsActive = isBusy;
        RevisionContent.Visibility = isBusy ? Visibility.Collapsed : Visibility.Visible;
    }
}
