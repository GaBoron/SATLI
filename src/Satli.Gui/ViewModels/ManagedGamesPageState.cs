using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.ViewModels;

public sealed class ManagedGameRow : ObservableObject, IDisposable
{
    private bool _isSelected;

    public GameItem Game { get; }
    private readonly bool _json;
    public ManagedGameRow(GameItem game, bool json)
    {
        Game = game;
        _json = json;
        Game.PropertyChanged += Changed;
    }
    public string Status => _json ? (Game.LitePending ? UiText.Get("WaitingForProcessing") : Game.LiteEnabled ? UiText.Get("LiteStatusEnabled") : UiText.Get("ManagedDisplayDisabled")) : Game.StateText;
    public string Summary => _json ? UiText.Format("ManagedLiteVariantAndLanguage", Game.LiteVariantId, Game.LiteLanguage) : Game.ManagedSummaryText;
    public string Hint => _json ? Game.LiteStateText : Game.IsModified ? UiText.Get("ManagedInstallationFileChanged") : "";
    public Visibility HintVisibility => Hint.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    public Visibility BinVisibility => _json ? Visibility.Collapsed : Visibility.Visible;
    public Visibility JsonVisibility => _json ? Visibility.Visible : Visibility.Collapsed;
    public bool CanEdit => _json ? Game.LiteInstalled && Game.LiteReadable : Game.CanViewInstalledTranslation;
    private void Changed(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        foreach (var name in new[] { nameof(Status), nameof(Summary), nameof(Hint), nameof(HintVisibility), nameof(CanEdit) }) OnPropertyChanged(name);
    }
    public void Dispose() => Game.PropertyChanged -= Changed;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

public sealed class ManagedGamesPageState : ObservableObject
{
    private bool _isLoading;

    public ManagedGamesPageState(
        ManagedGameFilter filter,
        IEnumerable<GameItem> source,
        bool isLoading)
    {
        Filter = filter;
        _isLoading = isLoading;
        Synchronize(source, isLoading);
    }

    public ManagedGameFilter Filter { get; }
    public ObservableCollection<ManagedGameRow> Items { get; } = [];
    public string Title => Filter == ManagedGameFilter.Json ? UiText.Get("ManagedJsonTranslations") : UiText.Get("ManagedBinTranslations");
    public string Description => Filter == ManagedGameFilter.Json ? UiText.Get("ReadLiteTranslationsPrompt") : UiText.Get("ManageBinTranslationsPrompt");
    public string EmptyTitle => Filter == ManagedGameFilter.Json ? UiText.Get("NoLiteTranslationsRead") : UiText.Get("NoManagedBinTranslations");
    public string EmptyDescription => Filter == ManagedGameFilter.Json ? UiText.Get("RefreshLiteInventoryHelp") : UiText.Get("ManagedBinTranslationsEmptyHelp");
    public int SelectedCount => Items.Count(item => item.IsSelected);
    public string SelectedCountText => UiText.Format("SelectedCount", SelectedCount);
    public string SelectionActionText =>
        Items.Count > 0 && Items.All(item => item.IsSelected) ? UiText.Get("DeselectAll") : UiText.Get("SelectAll");
    public Visibility LockActionVisibility => Filter == ManagedGameFilter.Bin
        ? Visibility.Visible
        : Visibility.Collapsed;
    public Visibility JsonVisibility => Filter == ManagedGameFilter.Json ? Visibility.Visible : Visibility.Collapsed;
    public void Release()
    {
        foreach (var row in Items) row.Dispose();
        Items.Clear();
    }
    public bool IsLoading => _isLoading;
    public Visibility ListVisibility => IsLoading ? Visibility.Collapsed : Visibility.Visible;
    public Visibility EmptyVisibility => !IsLoading && Items.Count == 0
        ? Visibility.Visible
        : Visibility.Collapsed;

    public IReadOnlyList<GameItem> SelectedGames => Items
        .Where(item => item.IsSelected)
        .Select(item => item.Game)
        .ToArray();

    public void Synchronize(IEnumerable<GameItem> source, bool isLoading)
    {
        var filtered = source
            .Where(item => ManagedGameFiltering.Matches(item, Filter))
            .ToArray();
        var collectionChanged = Items.Count != filtered.Length
            || Items.Where((item, index) => !ReferenceEquals(item.Game, filtered[index])).Any();
        if (collectionChanged)
        {
            var selectedAppIds = Items
                .Where(item => item.IsSelected)
                .Select(item => item.Game.AppId)
                .ToHashSet(StringComparer.Ordinal);
            foreach (var row in Items) row.Dispose();
            Items.Clear();
            foreach (var game in filtered)
            {
                Items.Add(new ManagedGameRow(game, Filter == ManagedGameFilter.Json)
                {
                    IsSelected = selectedAppIds.Contains(game.AppId),
                });
            }
        }
        var loadingChanged = SetProperty(ref _isLoading, isLoading, nameof(IsLoading));
        if (collectionChanged || loadingChanged)
        {
            OnPropertyChanged(nameof(ListVisibility));
            OnPropertyChanged(nameof(EmptyVisibility));
            RefreshSelection();
        }
    }

    public void ToggleSelection()
    {
        var selectAll = Items.Any(item => !item.IsSelected);
        foreach (var item in Items)
        {
            item.IsSelected = selectAll;
        }
        RefreshSelection();
    }

    public void RefreshSelection()
    {
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(SelectedCountText));
        OnPropertyChanged(nameof(SelectionActionText));
        OnPropertyChanged(nameof(SelectedGames));
    }
}
