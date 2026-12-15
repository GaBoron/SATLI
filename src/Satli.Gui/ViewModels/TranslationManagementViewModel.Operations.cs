using System.Text.Json;
using Microsoft.UI.Xaml.Controls;
using Satli_Gui.Models;
using Satli_Gui.Services;
using Satli_Gui.Localization;

namespace Satli_Gui.ViewModels;

public sealed partial class TranslationManagementViewModel
{
    public async Task ScanAsync(bool refreshCatalog = true)
    {
        if (!_operation.TryBegin())
        {
            return;
        }
        BeginLoading();
        try
        {
            var settings = _settings();
            var refreshed = false;
            if (refreshCatalog && !settings.Offline)
            {
                refreshed = await RefreshCatalogCoreAsync();
            }
            await ScanCoreAsync(useCatalogCache: refreshed);
            await LoadManagedCoreAsync(forceOffline: refreshed || settings.Offline);
            if (refreshCatalog && UpdateAvailableCount > 0)
            {
                UpdatesDetected?.Invoke(UpdateAvailableCount, !refreshed);
            }
            else if (UpdateAvailableCount == 0 || !refreshCatalog)
            {
                ShowInfo(UiText.Format("ScanFoundTranslations", Games.Count), InfoBarSeverity.Success);
            }
        }
        catch (Exception exception)
        {
            ShowException(UiText.Get("Scan"), exception);
        }
        finally
        {
            CompleteLoading();
            _operation.Complete();
        }
    }

    public async Task<IReadOnlyList<ReplacementPreview>?> PreviewInstallAsync(
        IReadOnlyList<GameItem> selected) =>
        await PreviewCatalogEntriesAsync(selected, UiText.Get("ReadingFilesToInstall"));

    public async Task<IReadOnlyList<ReplacementPreview>?> PreviewCatalogAsync(GameItem game)
    {
        var previews = new List<ReplacementPreview>(game.Variants.Count);
        foreach (var variant in game.Variants.Where(item => item.HasJson))
        {
            var result = await RunPreviewAsync(
                _arguments.CatalogJson(game, variant.VariantId, useCatalogCache: true),
                UiText.Format("ReadingOnlineAchievementsVariant", variant.VariantId));
            if (result is null)
            {
                return null;
            }

            var parsed = TryParsePreviews(result, [game]);
            if (parsed is null)
            {
                return null;
            }
            previews.AddRange(parsed);
        }

        if (previews.Count == 0)
            ShowInfo(UiText.Get("CatalogNoJsonPreview"), InfoBarSeverity.Warning);
        return previews;
    }

    private async Task<IReadOnlyList<ReplacementPreview>?> PreviewCatalogEntriesAsync(
        IReadOnlyList<GameItem> selected,
        string status)
    {
        var result = await RunPreviewAsync(
            _arguments.Install(selected, dryRun: true, yes: false, previewContent: true),
            status);
        return result is null ? null : TryParsePreviews(result, selected);
    }

    public async Task<ReplacementPreview?> PreviewCurrentAsync(GameItem game)
    {
        var result = await RunPreviewAsync(
            _arguments.SchemaInspect(game.AppId),
            UiText.Get("ReadingCurrentTranslation"));
        if (result is null)
        {
            return null;
        }
        try
        {
            return TranslationPreviewParser.ParseCurrent(result, game);
        }
        catch (Exception exception)
        {
            ShowException(UiText.Get("ViewCurrentTranslation"), exception);
            return null;
        }
    }

    public static ReplacementPreview ParseCurrentPreview(CliRunResult result, GameItem game) =>
        TranslationPreviewParser.ParseCurrent(result, game);

    public async Task<bool> InstallAsync(IReadOnlyList<GameItem> selected)
    {
        if (!_operation.TryBegin())
        {
            return false;
        }
        try
        {
            using var monitoringSuppression = BeginSchemaMonitoringSuppression(
                selected.Select(item => item.AppId));
            var result = await RunCliAsync(
                _arguments.Install(selected, dryRun: false, yes: true, previewContent: false),
                UiText.Get("InstallingTranslation"));
            var summary = InstallOperationSummary.TryCreate(result);
            if (summary is not null)
            {
                if (summary.HasSucceededItems)
                {
                    await ReloadAfterMutationAsync();
                }
                ShowInfo(
                    summary.Message,
                    summary.Failed == 0
                        ? InfoBarSeverity.Success
                        : summary.HasSucceededItems
                            ? InfoBarSeverity.Warning
                            : InfoBarSeverity.Error);
                return summary.Failed == 0;
            }
            if (!result.IsSuccess)
            {
                ShowResultError(result);
                return false;
            }
            await ReloadAfterMutationAsync();
            ShowInfo(UiText.Get("SelectedTranslationInstalled"), InfoBarSeverity.Success);
            return true;
        }
        catch (Exception exception)
        {
            ShowException(UiText.Get("Install"), exception);
            return false;
        }
        finally
        {
            _operation.Complete();
        }
    }

    public async Task<IReadOnlyList<ReplacementPreview>?> PreviewRestoreAsync(
        IReadOnlyList<GameItem> selected,
        bool force)
    {
        var result = await RunPreviewAsync(
            _arguments.Restore(selected, dryRun: true, yes: false, force, previewContent: true),
            UiText.Get("ReadingFilesToRestore"));
        return result is null ? null : TryParsePreviews(result, selected);
    }

    public async Task<bool> RestoreAsync(IReadOnlyList<GameItem> selected, bool force)
    {
        if (!_operation.TryBegin())
        {
            return false;
        }
        try
        {
            using var monitoringSuppression = BeginSchemaMonitoringSuppression(
                selected.Select(item => item.AppId));
            var result = await RunCliAsync(
                _arguments.Restore(selected, dryRun: false, yes: true, force, previewContent: false),
                force ? UiText.Get("ForceRestoringArchiving") : UiText.Get("RestoringPreInstallFile"));
            if (!result.IsSuccess)
            {
                ShowResultError(result);
                return false;
            }
            await ReloadAfterMutationAsync();
            ShowInfo(force ? UiText.Get("FileArchivedAndRestored") : UiText.Get("PreInstallFileRestored"), InfoBarSeverity.Success);
            return true;
        }
        catch (Exception exception)
        {
            ShowException(UiText.Get("Restore"), exception);
            return false;
        }
        finally
        {
            _operation.Complete();
        }
    }

    public async Task<bool> ExportPetitionAsync(string appId, string outputPath)
    {
        if (!_operation.TryBegin())
        {
            return false;
        }
        try
        {
            var result = await RunCliAsync(
                _arguments.PetitionExport(appId, outputPath),
                UiText.Format("ExportingPetitionForApp", appId));
            if (!result.IsSuccess)
            {
                ShowResultError(result);
                return false;
            }
            ShowInfo(UiText.Format("PetitionZipExported", outputPath), InfoBarSeverity.Success);
            return true;
        }
        catch (Exception exception)
        {
            ShowException(UiText.Get("ExportPetitionFiles"), exception);
            return false;
        }
        finally
        {
            _operation.Complete();
        }
    }

    private async Task<CliRunResult?> RunPreviewAsync(IReadOnlyList<string> arguments, string status)
    {
        if (!_operation.TryBegin())
        {
            return null;
        }
        try
        {
            var result = await RunCliAsync(arguments, status);
            if (!result.IsSuccess)
            {
                ShowResultError(result);
                return null;
            }
            return result;
        }
        catch (Exception exception)
        {
            ShowException(UiText.Get("Preview"), exception);
            return null;
        }
        finally
        {
            _operation.Complete();
        }
    }

    private IReadOnlyList<ReplacementPreview>? TryParsePreviews(
        CliRunResult result,
        IReadOnlyList<GameItem> selected)
    {
        try
        {
            return TranslationPreviewParser.ParseBatch(result, selected);
        }
        catch (Exception exception)
        {
            ShowException(UiText.Get("ReplacementPreview"), exception);
            return null;
        }
    }

    private async Task<bool> RefreshCatalogCoreAsync()
    {
        var result = await RunCliAsync(_arguments.CacheRefresh(), UiText.Get("RefreshingOnlineTranslationCatalog"));
        if (result.IsSuccess)
        {
            return true;
        }
        ShowInfo(
            UiText.Get("CatalogRefreshFailedUseCache") + Environment.NewLine + ResultError(result),
            InfoBarSeverity.Warning);
        return false;
    }

    private async Task ScanCoreAsync(bool useCatalogCache = false)
    {
        var arguments = _arguments.Scan(useCatalogCache, out var steamLibraryWarning);
        if (steamLibraryWarning is not null)
        {
            ShowInfo(steamLibraryWarning, InfoBarSeverity.Warning);
        }
        var result = await RunCliAsync(arguments, UiText.Get("ScanningLocalSteamData"));
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException(ResultError(result));
        }

        var plan = result.Events.FirstOrDefault(item => item.Event == "plan");
        if (plan is not null
            && plan.Payload.TryGetProperty("steam_dir", out var steamDirectory)
            && steamDirectory.ValueKind == JsonValueKind.String)
        {
            DetectedSteamDirectory = steamDirectory.GetString() ?? string.Empty;
        }

        Games.Clear();
        foreach (var satliEvent in result.Events.Where(item => item.Event == "item-succeeded"))
        {
            Games.Add(GameItem.FromPayload(satliEvent.Payload));
        }
        ApplyFilter();
    }

    private async Task LoadManagedCoreAsync(bool forceOffline = false)
    {
        var result = await RunCliAsync(_arguments.Status(forceOffline), UiText.Get("ReadingInstallationStatus"));
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException(ResultError(result));
        }

        ManagedGames.Clear();
        foreach (var satliEvent in result.Events.Where(item => item.Event == "item-succeeded"))
        {
            var managed = GameItem.FromPayload(satliEvent.Payload);
            ManagedGames.Add(managed);
            var scanned = Games.FirstOrDefault(item => item.AppId == managed.AppId);
            if (scanned is not null)
            {
                scanned.InstalledState = managed.InstalledState;
                scanned.InstalledVariantId = managed.InstalledVariantId;
                scanned.InstalledSource = managed.InstalledSource;
                scanned.InstalledAt = managed.InstalledAt;
                scanned.InstalledSha256 = managed.InstalledSha256;
                scanned.DisplayOverrideEnabled = managed.DisplayOverrideEnabled;
            }
        }
        UpdateAvailableCount = GameInstallFiltering.CountUpdates(Games);
        await LoadKnownLiteAsync();
        ApplyFilter();
    }

    private async Task ReloadAfterMutationAsync()
    {
        await ScanCoreAsync(useCatalogCache: true);
        await LoadManagedCoreAsync(forceOffline: true);
    }
}
