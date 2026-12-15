using System.Collections.Specialized;
using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Satli_Gui.Models;
using Satli_Gui.Pages;
using Satli_Gui.Services;
using Satli_Gui.ViewModels;
using Windows.Foundation;
using Windows.System;
using Satli_Gui.Localization;

namespace Satli_Gui.Controls;

public sealed partial class ManagedGamesView : UserControl
{
    private readonly Action<Type, object> _navigate;
    private readonly SteamMutationDialogService _steamMutations = new();
    private bool _stateSyncQueued;
    private bool _subscribed;
    private readonly HashSet<GameItem> _observedGames = [];
    private readonly DispatcherTimer _liteRefresh = new() { Interval = TimeSpan.FromSeconds(3) };

    public TranslationManagementViewModel ViewModel => App.ViewModel.Translations;
    public ManagedGamesPageState State { get; }

    internal ManagedGamesView(ManagedGameFilter filter, Action<Type, object> navigate)
    {
        _navigate = navigate;
        State = new ManagedGamesPageState(filter, ViewModel.ManagedGames, ViewModel.IsLoading);
        InitializeComponent();
        Loaded += ManagedGamesView_Loaded;
        Unloaded += ManagedGamesView_Unloaded;
        AddShortcut(VirtualKey.A, VirtualKeyModifiers.Control, ToggleSelection_Invoked);
        AddShortcut(VirtualKey.F5, VirtualKeyModifiers.None, Refresh_Invoked);
        _liteRefresh.Tick += async (_, _) => await ViewModel.RefreshLiteLibraryAsync(quiet: true);
    }

    private void ManagedGamesView_Loaded(object sender, RoutedEventArgs e)
    {
        if (_subscribed)
        {
            return;
        }
        _subscribed = true;
        ViewModel.ManagedGames.CollectionChanged += ManagedGames_CollectionChanged;
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        State.Synchronize(ViewModel.ManagedGames, ViewModel.IsLoading);
        ObserveGames();
        if (State.Filter == ManagedGameFilter.Json)
        {
            _ = ViewModel.RefreshLiteLibraryAsync();
            _liteRefresh.Start();
        }
    }

    private void ManagedGamesView_Unloaded(object sender, RoutedEventArgs e)
    {
        if (!_subscribed)
        {
            return;
        }
        _subscribed = false;
        ViewModel.ManagedGames.CollectionChanged -= ManagedGames_CollectionChanged;
        ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
        _liteRefresh.Stop();
        foreach (var game in _observedGames) game.PropertyChanged -= Game_Changed;
        _observedGames.Clear();
        State.Release();
    }

    private void ManagedGames_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        ObserveGames();
        QueueStateSynchronization();
    }
    private void ObserveGames()
    {
        foreach (var game in _observedGames.Where(game => !ViewModel.ManagedGames.Contains(game)).ToArray())
        {
            game.PropertyChanged -= Game_Changed;
            _observedGames.Remove(game);
        }
        foreach (var game in ViewModel.ManagedGames)
            if (_observedGames.Add(game)) game.PropertyChanged += Game_Changed;
    }
    private void Game_Changed(object? sender, PropertyChangedEventArgs e) => QueueStateSynchronization();

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TranslationManagementViewModel.IsLoading))
        {
            QueueStateSynchronization();
        }
    }

    private void QueueStateSynchronization()
    {
        if (_stateSyncQueued)
        {
            return;
        }
        _stateSyncQueued = true;
        if (!DispatcherQueue.TryEnqueue(() =>
            {
                _stateSyncQueued = false;
                if (_subscribed) State.Synchronize(ViewModel.ManagedGames, ViewModel.IsLoading);
            }))
        {
            _stateSyncQueued = false;
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        if (State.Filter == ManagedGameFilter.Json) await ViewModel.RefreshLiteLibraryAsync();
        else await ViewModel.ScanAsync();
        State.Synchronize(ViewModel.ManagedGames, ViewModel.IsLoading);
    }
    private async Task ConfirmRestoreAsync(IReadOnlyList<GameItem> selected, bool force)
    {
        var previews = await ViewModel.PreviewRestoreAsync(selected, force);
        if (previews is null)
        {
            return;
        }
        if (await ReplacementConfirmationDialog.ShowAsync(
                XamlRoot,
                previews,
                force
                    ? UiText.Format("ConfirmForceRestoreGames", selected.Count)
                    : UiText.Format("ConfirmRestoreGames", selected.Count),
                force ? UiText.Get("ConfirmArchiveAndRestore") : UiText.Get("ConfirmRestore")))
        {
            await _steamMutations.ExecuteAsync(
                XamlRoot,
                () => ViewModel.RestoreAsync(selected, force));
            State.Synchronize(ViewModel.ManagedGames, ViewModel.IsLoading);
        }
    }

    private async void ViewCurrent_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: GameItem game } || !game.CanViewInstalledTranslation)
        {
            return;
        }
        var preview = await ViewModel.PreviewCurrentAsync(game);
        if (preview is not null)
        {
            await ReplacementConfirmationDialog.ShowReadOnlyAsync(
                XamlRoot,
                [preview],
                UiText.Format("ViewCurrentTranslationForGame", game.GameName));
        }
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: GameItem game }) return;
        if (State.Filter == ManagedGameFilter.Json)
        {
            var project = await ViewModel.OpenLiteEditorAsync(game);
            if (project is not null) _navigate(typeof(AchievementEditorPage), project);
        }
        else if (game.CanViewInstalledTranslation)
        {
            _navigate(typeof(AchievementEditorPage), game);
        }
    }

    private void History_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: GameItem game })
        {
            _navigate(typeof(RevisionHistoryPage), game);
        }
    }

    private async void ExportJson_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuFlyoutItem { Tag: GameItem game } item) return;
        item.IsEnabled = false;
        try
        {
            await TranslationJsonExportService.ExportAsync(XamlRoot, game.AppId,
                game.InstalledVariantId, ["schema", "export", game.AppId, "--managed"], game);
        }
        finally { item.IsEnabled = game.CanViewInstalledTranslation; }
    }

    private async void RestoreItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: GameItem game } && game.CanRestore)
        {
            await ConfirmRestoreAsync([game], force: game.RequiresForceRestore);
        }
    }

    private async void Protection_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: GameItem game }) return;
        if (State.Filter == ManagedGameFilter.Json)
            await ViewModel.RefreshLiteLibraryAsync();
        else if (game.CanRestore || game.InstalledState == "unreadable")
            await ViewModel.ApplyLiteAsync(XamlRoot, game, local: true);
        else
            await ViewModel.RefreshLiteAsync(game);
        State.Synchronize(ViewModel.ManagedGames, ViewModel.IsLoading);
    }

    private void ManagedSelection_Click(object sender, RoutedEventArgs e) => State.RefreshSelection();
    private void ToggleSelection_Click(object sender, RoutedEventArgs e) => State.ToggleSelection();

    private async void LockSelected_Click(object sender, RoutedEventArgs e)
    {
        foreach (var game in State.SelectedGames)
        {
            if (game.CanRestore || game.InstalledState == "unreadable") await ViewModel.ApplyLiteAsync(XamlRoot, game, local: true);
            else await ViewModel.RefreshLiteAsync(game);
        }
        State.Synchronize(ViewModel.ManagedGames, ViewModel.IsLoading);
    }

    private async void UnlockSelected_Click(object sender, RoutedEventArgs e)
    {
        foreach (var game in State.SelectedGames) await ViewModel.RefreshLiteAsync(game);
        State.Synchronize(ViewModel.ManagedGames, ViewModel.IsLoading);
    }

    private void AddShortcut(
        VirtualKey key,
        VirtualKeyModifiers modifiers,
        TypedEventHandler<KeyboardAccelerator, KeyboardAcceleratorInvokedEventArgs> handler)
    {
        var accelerator = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
        accelerator.Invoked += handler;
        KeyboardAccelerators.Add(accelerator);
    }

    private async void Refresh_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (State.Filter == ManagedGameFilter.Json) await ViewModel.RefreshLiteLibraryAsync();
        else await ViewModel.ScanAsync();
        State.Synchronize(ViewModel.ManagedGames, ViewModel.IsLoading);
    }

    private void ToggleSelection_Invoked(
        KeyboardAccelerator sender,
        KeyboardAcceleratorInvokedEventArgs args)
    {
        State.ToggleSelection();
        args.Handled = true;
    }
}
