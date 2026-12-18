using Microsoft.UI.Xaml.Controls;
using Satli_Gui.Models;
using Satli_Gui.Services;
using Satli_Gui.Localization;

namespace Satli_Gui.ViewModels;

public sealed partial class TranslationManagementViewModel
{
    private readonly SteamSchemaChangeMonitor _schemaMonitor = new();
    private readonly SemaphoreSlim _schemaChangeRefresh = new(1, 1);

    public IDisposable BeginSchemaMonitoringSuppression(IEnumerable<string> appIds) =>
        _schemaMonitor.BeginSuppression(appIds);

    private void SchemaMonitor_SchemaChanged(object? sender, SteamSchemaChange change)
    {
        App.DispatcherQueue.TryEnqueue(() => _ = HandleSchemaChangeAsync(change));
    }

    private async Task HandleSchemaChangeAsync(SteamSchemaChange change)
    {
        if (ManagedGames.All(item => item.AppId != change.AppId))
        {
            return;
        }
        await _schemaChangeRefresh.WaitAsync();
        try
        {
            for (var attempt = 0; attempt < 8 && _operation.IsBusy; attempt++)
            {
                await Task.Delay(500);
            }
            if (!_operation.TryBegin())
            {
                return;
            }
            try
            {
                await LoadManagedCoreAsync(forceOffline: true);
                var game = ManagedGames.FirstOrDefault(item => item.AppId == change.AppId);
                if (game is null)
                {
                    return;
                }
                ShowInfo(
                    UiText.Format("SteamSchemaChanged", game.GameName, Describe(change.ChangeType))
                    + UiText.Format("SteamSchemaChangedLiteSuggestion", game.StateText),
                    InfoBarSeverity.Warning);
            }
            catch (Exception exception)
            {
                ShowException(UiText.Get("WatchingSteamFileChanges"), exception);
            }
            finally
            {
                _operation.Complete();
            }
        }
        finally
        {
            _schemaChangeRefresh.Release();
        }
    }

    private static string Describe(WatcherChangeTypes changeType) => changeType switch
    {
        WatcherChangeTypes.Created => UiText.Get("SteamFileRecreated"),
        WatcherChangeTypes.Deleted => UiText.Get("SteamFileDeleted"),
        WatcherChangeTypes.Renamed => UiText.Get("SteamFileRenamedOrReplaced"),
        _ => UiText.Get("SteamFileContentsOrAttributesChanged"),
    };
}
