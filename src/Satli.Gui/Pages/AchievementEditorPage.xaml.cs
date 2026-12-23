using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Satli_Gui.Models;
using Satli_Gui.Services;
using Satli.Core.TranslationProjects;
using Microsoft.UI.Xaml;
using Satli_Gui.Localization;

namespace Satli_Gui.Pages;

public sealed partial class AchievementEditorPage : Page
{
    private readonly SchemaEditorService _editor = new();
    private readonly SteamMutationDialogService _steamMutations = new();
    private readonly SchemaDraftStore _drafts = new();
    private readonly ContributionWorkflowService _contributions = new();
    private readonly AchievementEditState _editState = new();
    private SchemaInspection? _inspection;
    private GameItem? _game;
    private bool _isBusy;
    private bool _changingLanguage;
    private bool _allowNavigation;
    private bool _allowClose;
    private string _targetLanguage = "schinese";
    private TranslationProject? _project;
    private readonly DispatcherTimer _autosave = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly SemaphoreSlim _draftSaveGate = new(1, 1);
    private bool _draftNeedsRevision;

    public ObservableCollection<AchievementEditorRow> VisibleRows { get; } = [];

    public AchievementEditorPage()
    {
        InitializeComponent();
        _autosave.Tick += async (_, _) =>
        {
            _autosave.Stop();
            if (!_isBusy) await SaveDraftCheckpointAsync(recordHistory: false);
        };
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _project = e.Parameter as TranslationProject;
        _game = e.Parameter as GameItem ?? (_project is null ? null : new GameItem
        {
            AppId = _project.AppId, GameName = _project.GameName,
        });
        if (_game is null)
        {
            SetBusyState(false);
            App.ViewModel.ShowInfo(UiText.Get("AchievementEditorMissingGame"), InfoBarSeverity.Error);
            return;
        }
        GameHeader.AppId = _game.AppId;
        Frame.Navigating += Frame_Navigating;
        App.Window.AppWindow.Closing += AppWindow_Closing;
        await LoadAsync();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        Frame.Navigating -= Frame_Navigating;
        App.Window.AppWindow.Closing -= AppWindow_Closing;
        _autosave.Stop();
        if (_inspection is not null)
            foreach (var row in _inspection.Rows) row.PropertyChanged -= Row_PropertyChanged;
        base.OnNavigatedFrom(e);
    }

    private async Task LoadAsync()
    {
        if (_game is null)
        {
            return;
        }
        await RunBusyAsync(LoadCoreAsync);
    }

    private async Task LoadCoreAsync()
    {
        var game = _game ?? throw new InvalidOperationException(UiText.Get("NoGameToEdit"));
        if (_inspection is not null)
            foreach (var row in _inspection.Rows) row.PropertyChanged -= Row_PropertyChanged;
        _inspection = _project is null ? await _editor.InspectAsync(game)
            : await Task.Run(() => TranslationProjectService.Inspect(_project));
        _changingLanguage = true;
        TitleText.Text = UiText.Format("EditGameFormat", game.GameName);
        MetadataText.Text =
            UiText.Format("AchievementEditorSummary", _game.AppId, _inspection.Rows.Count) + (_project is null ? UiText.Get("LocalBin") :
                UiText.Format("JsonProjectSourceSummary", _project.VariantId, _project.Source, _project.RetrievedAt.ToLocalTime()));
        SaveButton.Label = _project is null ? UiText.Get("SaveLocally") : UiText.Get("SaveDraft");
        SaveButton.IsEnabled = _project is not null || App.ViewModel.Settings.UseLegacyBinInstallation;
        ToolTipService.SetToolTip(SaveButton, _project is null && !SaveButton.IsEnabled
            ? LegacyBinInstallation.LockedMessage : null);
        ExportBinButton.Visibility = ExportZipButton.Visibility = HistoryButton.Visibility =
            _project is null ? Visibility.Visible : Visibility.Collapsed;
        var referenceLanguageOptions = _inspection.Languages
            .Select(SteamLanguageCatalog.CreateOption)
            .ToArray();
        ReferenceLanguageBox.ItemsSource = referenceLanguageOptions;
        TargetLanguageBox.ItemsSource = SteamLanguageCatalog.CreateEditorOptions(
            _inspection.Languages);
        var reference = _inspection.Languages.Contains("english", StringComparer.OrdinalIgnoreCase)
            ? "english"
            : _inspection.Languages.FirstOrDefault() ?? string.Empty;
        ReferenceLanguageBox.SelectedItem = referenceLanguageOptions.FirstOrDefault(option =>
            option.Code.Equals(reference, StringComparison.OrdinalIgnoreCase));
        _targetLanguage = _project?.TargetLanguage ?? (_inspection.Languages.Contains("schinese", StringComparer.OrdinalIgnoreCase)
            ? "schinese"
            : _inspection.Languages.FirstOrDefault() ?? "schinese");
        SelectTargetLanguageOption(_targetLanguage);
        foreach (var row in _inspection!.Rows)
        {
            row.PropertyChanged += Row_PropertyChanged;
            row.SelectReference(reference);
            row.SelectTarget(_targetLanguage);
        }
        if (_project is null) await RestoreDraftAsync();
        _changingLanguage = false;
        ApplyFilter();
        _editState.Accept(_targetLanguage, _inspection.Rows);
        UpdateStatus();
        await App.Logs.WriteAsync(
            "详细",
            "成就编辑",
            $"编辑器已加载。App ID={game.AppId}；游戏={game.GameName}；成就数={_inspection.Rows.Count}；" +
            $"语言={string.Join(", ", _inspection.Languages)}；目标语言={_targetLanguage}。",
            detailed: true);
    }

    private async Task RestoreDraftAsync()
    {
        SchemaDraft? draft;
        try
        {
            draft = await _drafts.LoadAsync(_inspection!, _targetLanguage);
        }
        catch (Exception exception)
        {
            App.ViewModel.ShowInfo(UiText.Format("DraftReadFailed", exception.Message), InfoBarSeverity.Warning);
            await App.Logs.WriteExceptionDetailsAsync("成就草稿", exception);
            return;
        }
        if (draft is null)
        {
            return;
        }
        var compatibilityError = SchemaDraftStore.CompatibilityError(draft, _inspection!);
        if (compatibilityError is not null)
        {
            App.ViewModel.ShowInfo(compatibilityError, InfoBarSeverity.Warning);
            return;
        }
        if (draft.Version == 1 && !await ConfirmAsync(UiText.Get("RecoverLegacyDraft"),
                UiText.Format("LegacyDraftHasNoVariant", draft.TargetLanguage), UiText.Get("RestoreDraft")))
            return;

        _changingLanguage = true;
        _targetLanguage = draft.TargetLanguage;
        SelectTargetLanguageOption(_targetLanguage);
        var values = draft.Rows.ToDictionary(row => row.ApiName, StringComparer.Ordinal);
        foreach (var row in _inspection!.Rows)
        {
            row.SelectTarget(_targetLanguage);
            row.TargetName = values[row.ApiName].Name;
            row.TargetDescription = values[row.ApiName].Description;
        }
        _changingLanguage = false;
        App.ViewModel.ShowInfo(
            UiText.Format("DraftRestored", _targetLanguage, draft.SavedAt.ToLocalTime()),
            InfoBarSeverity.Informational);
    }

    private void SelectTargetLanguageOption(string language)
    {
        var option = (TargetLanguageBox.ItemsSource as IEnumerable<SteamLanguageOption>)
            ?.FirstOrDefault(item =>
                item.Code.Equals(language, StringComparison.OrdinalIgnoreCase));
        TargetLanguageBox.SelectedItem = option;
        TargetLanguageBox.Text = option?.DisplayName ?? language;
    }
}
