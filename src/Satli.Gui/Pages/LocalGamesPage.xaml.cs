using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli_Gui.Models;
using Satli_Gui.Services;
using Satli_Gui.ViewModels;
using Windows.System;
using Satli_Gui.Localization;

namespace Satli_Gui.Pages;

public sealed partial class LocalGamesPage : Page
{
    private static readonly Uri LocalizerUri = new(
        "https://github.com/GaBoron/steam-achievement-localizer-skill");
    private readonly LocalImportService _localImport = new();
    private readonly SteamMutationDialogService _steamMutations = new();
    private bool _isImporting;

    public GameInventoryViewModel ViewModel { get; } = new(GameInventoryScope.Local);
    public MainViewModel Main => App.ViewModel;

    public LocalGamesPage()
    {
        InitializeComponent();
        NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Required;
        Loaded += LocalGamesPage_Loaded;
    }

    private async void LocalGamesPage_Loaded(object sender, RoutedEventArgs e) =>
        await ViewModel.InitializeAsync();

    private async void Refresh_Click(object sender, RoutedEventArgs e) =>
        await ViewModel.RefreshAsync();

    private async void Localizer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!await Launcher.LaunchUriAsync(LocalizerUri))
            {
                App.ViewModel.ShowInfo(UiText.Get("LocalizerSkillOpenFailed"), InfoBarSeverity.Error);
            }
        }
        catch (Exception exception)
        {
            App.ViewModel.ShowInfo(UiText.Format("LocalizerSkillOpenError", exception.Message), InfoBarSeverity.Error);
        }
    }

    private async void Import_Click(object sender, RoutedEventArgs e)
    {
        if (_isImporting)
        {
            return;
        }
        _isImporting = true;
        if (sender is AppBarButton importButton)
        {
            importButton.IsEnabled = false;
        }
        try
        {
            var sourcePath = await PickImportSourceAsync();
            if (sourcePath is null)
            {
                return;
            }
            var preview = await _localImport.PreviewAsync(sourcePath, App.ViewModel.Settings);
            if (!await ReplacementConfirmationDialog.ShowAsync(
                    XamlRoot,
                    [preview.Replacement],
                    UiText.Get("ConfirmLocalTranslationImport"),
                    UiText.Get("ImportAndInstall")))
            {
                return;
            }
            await _steamMutations.ExecuteAsync(XamlRoot, async () =>
            {
                using var monitoringSuppression = App.ViewModel.Translations
                    .BeginSchemaMonitoringSuppression([preview.Replacement.AppId]);
                await _localImport.InstallAsync(
                    sourcePath,
                    preview.SchemaSha256,
                    App.ViewModel.Settings);
                await ViewModel.RefreshAsync();
                await App.ViewModel.Translations.ScanAsync(refreshCatalog: false);
                App.ViewModel.ShowInfo(
                    UiText.Format("LocalTranslationImported", preview.Replacement.GameName, preview.Replacement.AppId),
                    InfoBarSeverity.Success);
                return true;
            });
        }
        catch (Exception exception)
        {
            App.ViewModel.ShowInfo(UiText.Format("LocalTranslationImportFailed", exception.Message), InfoBarSeverity.Error);
            await App.Logs.WriteExceptionDetailsAsync("本地导入", exception);
        }
        finally
        {
            _isImporting = false;
            if (sender is AppBarButton completedButton)
            {
                completedButton.IsEnabled = Main.Settings.UseLegacyBinInstallation;
            }
        }
    }

    private async void SendLite_Click(object sender, RoutedEventArgs e)
    {
        if (_isImporting) return;
        _isImporting = true;
        try
        {
            var source = await PickImportSourceAsync();
            if (source is not null) await App.ViewModel.Translations.ImportLiteFileAsync(XamlRoot, source);
            else await App.Logs.WriteAsync("信息", "SATLI-lite", "用户取消选择本地译文文件。");
        }
        finally { _isImporting = false; }
    }

    private async void ExportJson_Click(object sender, RoutedEventArgs e)
    {
        if (_isImporting) return;
        _isImporting = true;
        try
        {
            var source = await PickImportSourceAsync();
            if (source is null)
            {
                await App.Logs.WriteAsync("信息", "翻译 JSON", "用户取消选择 BIN/ZIP 来源。");
                return;
            }
            var artifact = await Task.Run(() => Satli.Core.Imports.LocalImportReader.Read(source, requireAchievements: false));
            await TranslationJsonExportService.ExportAsync(XamlRoot, artifact.AppId, "default",
                ["schema", "export", artifact.AppId, "--source", source]);
        }
        catch (Exception exception)
        {
            await TranslationJsonExportService.ReportFailureAsync(exception);
        }
        finally { _isImporting = false; }
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: GameItem game })
        {
            Frame.Navigate(typeof(AchievementEditorPage), game);
        }
    }

    private async void ViewAchievements_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: GameItem game })
        {
            return;
        }

        var preview = await App.ViewModel.Translations.PreviewCurrentAsync(game);
        if (preview is not null)
        {
            await ReplacementConfirmationDialog.ShowReadOnlyAsync(
                XamlRoot,
                [preview],
                UiText.Format("ViewLocalAchievementsFor", game.GameName));
        }
    }

    private async void RequestTranslation_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: GameItem game })
        {
            await TranslationPetitionDialogService.RunAsync(XamlRoot, game);
        }
    }

    private async Task<string?> PickImportSourceAsync()
    {
        try
        {
            return NativeFilePickerService.PickOpenFile(
                App.WindowHandle,
                UiText.Get("PickLocalizerSkillFile"),
                (UiText.Get("SteamAchievementSchema"), "*.bin"),
                (UiText.Get("ZipArchive"), "*.zip"));
        }
        catch (Exception exception)
        {
            App.ViewModel.ShowInfo(UiText.Format("ImportPickerFailed", exception.Message), InfoBarSeverity.Error);
            await App.Logs.WriteExceptionDetailsAsync("文件选择器", exception);
            return null;
        }
    }
}
