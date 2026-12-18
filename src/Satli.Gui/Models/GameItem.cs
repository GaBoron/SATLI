using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Satli_Gui.Localization;

namespace Satli_Gui.Models;

public sealed class SchemaVariantOption
{
    public required string VariantId { get; init; }
    public bool Primary { get; init; }
    public string Note { get; init; } = string.Empty;
    public string Sha256 { get; init; } = string.Empty;
    public long FileSizeBytes { get; init; }
    public bool HasBin { get; init; } = true;
    public int? JsonVersion { get; init; }
    public string JsonSha256 { get; init; } = string.Empty;
    public IReadOnlyList<string> Languages { get; init; } = [];
    public bool HasJson => JsonVersion is 1 or 2;
    public string DisplayName => string.IsNullOrWhiteSpace(Note) ? VariantId : $"{VariantId} · {Note}";
    public override string ToString() => DisplayName;
}

public sealed class GameItem : ObservableObject
{
    private bool _isSelected;
    private SchemaVariantOption? _selectedVariant;
    private string _selectedVariantId = string.Empty;
    private string _installedState = "unmanaged";
    private string _installedVariantId = string.Empty;
    private string _installedSource = string.Empty;
    private string _installedAt = string.Empty;
    private string _installedSha256 = string.Empty;
    private bool _displayOverrideEnabled;
    private string _liteStateText = UiText.Get("LiteStatusNotChecked");
    private bool _liteKnown;
    private bool _liteStatusVisible;
    private bool _liteInstalled;
    private bool _litePending;
    private bool _liteEnabled;
    private bool _liteReadable;
    private string _liteVariantId = "";
    private string _liteLanguage = "";
    public bool LiteInstalled { get => _liteInstalled; set => SetProperty(ref _liteInstalled, value); }
    public bool LitePending { get => _litePending; set => SetProperty(ref _litePending, value); }
    public bool LiteEnabled { get => _liteEnabled; set => SetProperty(ref _liteEnabled, value); }
    public bool LiteReadable { get => _liteReadable; set => SetProperty(ref _liteReadable, value); }
    public string LiteVariantId { get => _liteVariantId; set => SetProperty(ref _liteVariantId, value); }
    public string LiteLanguage { get => _liteLanguage; set => SetProperty(ref _liteLanguage, value); }

    public bool LiteStatusVisible
    {
        get => _liteStatusVisible;
        set
        {
            if (SetProperty(ref _liteStatusVisible, value)) OnPropertyChanged(nameof(ProtectionVisibility));
        }
    }

    public string LiteStateText
    {
        get => _liteStateText;
        set
        {
            if (SetProperty(ref _liteStateText, value)) OnPropertyChanged(nameof(ProtectionStatusText));
            LiteStatusVisible = true;
        }
    }

    public bool LiteKnown
    {
        get => _liteKnown;
        set
        {
            if (SetProperty(ref _liteKnown, value))
            {
                OnPropertyChanged(nameof(ProtectionVisibility));
                OnPropertyChanged(nameof(CanToggleProtection));
            }
        }
    }

    public required string AppId { get; init; }
    public required string GameName { get; init; }
    public string CatalogStatus { get; init; } = "unknown";
    public string DiscoveryText { get; init; } = string.Empty;
    public IReadOnlyList<string> Contributors { get; init; } = [];
    public IReadOnlyList<string> NativeLanguages { get; init; } = [];
    public ObservableCollection<SchemaVariantOption> Variants { get; } = [];

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public SchemaVariantOption? SelectedVariant
    {
        get => _selectedVariant;
        set
        {
            var normalized = value
                ?? Variants.FirstOrDefault(item => item.Primary)
                ?? Variants.FirstOrDefault();
            if (SetProperty(ref _selectedVariant, normalized))
            {
                var variantId = normalized?.VariantId ?? string.Empty;
                if (_selectedVariantId != variantId)
                {
                    _selectedVariantId = variantId;
                    OnPropertyChanged(nameof(SelectedVariantId));
                }
            }
        }
    }

    public string SelectedVariantId
    {
        get => _selectedVariantId;
        set
        {
            var selected = Variants.FirstOrDefault(item => item.VariantId == value)
                ?? Variants.FirstOrDefault(item => item.Primary)
                ?? Variants.FirstOrDefault();
            var normalized = selected?.VariantId ?? string.Empty;
            var idChanged = SetProperty(ref _selectedVariantId, normalized);
            if (!ReferenceEquals(_selectedVariant, selected))
            {
                _selectedVariant = selected;
                OnPropertyChanged(nameof(SelectedVariant));
            }
            else if (!idChanged)
            {
                return;
            }
        }
    }

    public string InstalledState
    {
        get => _installedState;
        set
        {
            if (SetProperty(ref _installedState, value))
            {
                OnPropertyChanged(nameof(StateText));
                OnPropertyChanged(nameof(IsModified));
                OnPropertyChanged(nameof(InstalledVersionText));
                OnPropertyChanged(nameof(ManagedSummaryText));
                OnPropertyChanged(nameof(IsUpdateAvailable));
                OnPropertyChanged(nameof(UpdateVisibility));
                OnPropertyChanged(nameof(NeedsAttention));
                OnPropertyChanged(nameof(CanViewInstalledTranslation));
                OnPropertyChanged(nameof(CanRestore));
                OnPropertyChanged(nameof(CanToggleProtection));
                OnPropertyChanged(nameof(RequiresForceRestore));
                OnPropertyChanged(nameof(RestoreActionText));
            }
        }
    }

    public string InstalledVariantId
    {
        get => _installedVariantId;
        set
        {
            if (SetProperty(ref _installedVariantId, value))
            {
                if (Variants.Any(item => item.VariantId.Equals(value, StringComparison.Ordinal)))
                {
                    SelectedVariantId = value;
                }
                OnPropertyChanged(nameof(InstalledVersionText));
                OnPropertyChanged(nameof(ManagedSummaryText));
                OnPropertyChanged(nameof(IsUpdateAvailable));
                OnPropertyChanged(nameof(UpdateVisibility));
                OnPropertyChanged(nameof(NeedsAttention));
            }
        }
    }

    public string InstalledSource
    {
        get => _installedSource;
        set
        {
            if (SetProperty(ref _installedSource, value))
            {
                OnPropertyChanged(nameof(IsLocalImport));
                OnPropertyChanged(nameof(IsLocalEdit));
                OnPropertyChanged(nameof(InstalledSourceText));
                OnPropertyChanged(nameof(ManagedSummaryText));
                OnPropertyChanged(nameof(CatalogText));
                OnPropertyChanged(nameof(HasCatalogWarning));
                OnPropertyChanged(nameof(CatalogWarningText));
                OnPropertyChanged(nameof(IsUpdateAvailable));
                OnPropertyChanged(nameof(UpdateVisibility));
                OnPropertyChanged(nameof(NeedsAttention));
            }
        }
    }

    public string InstalledAt
    {
        get => _installedAt;
        set => SetProperty(ref _installedAt, value);
    }

    public string InstalledSha256
    {
        get => _installedSha256;
        set
        {
            if (SetProperty(ref _installedSha256, value))
            {
                OnPropertyChanged(nameof(IsUpdateAvailable));
                OnPropertyChanged(nameof(UpdateVisibility));
            }
        }
    }

    public bool DisplayOverrideEnabled
    {
        get => _displayOverrideEnabled;
        set
        {
            if (SetProperty(ref _displayOverrideEnabled, value))
            {
                OnPropertyChanged(nameof(StateText));
                OnPropertyChanged(nameof(ProtectionStatusText));
                OnPropertyChanged(nameof(ProtectionActionText));
                OnPropertyChanged(nameof(ProtectionVisibility));
            }
        }
    }

    public string StateText => InstalledState switch
    {
        "installed" => UiText.Get("FilterInstalled"),
        "modified" => UiText.Get("ManagedFileChanged"),
        "missing" => UiText.Get("ManagedFileMissing"),
        "restored" => UiText.Get("ManagedFileRestored"),
        "unreadable" => UiText.Get("ManagedFileUnreadable"),
        _ => UiText.Get("ManagedFileUnmanaged"),
    };

    public bool IsModified => InstalledState == "modified";
    public bool IsLocalImport => InstalledSource == "local-import"
        || (string.IsNullOrWhiteSpace(InstalledSource)
            && InstalledVariantId.StartsWith("local-", StringComparison.OrdinalIgnoreCase)
            && !InstalledVariantId.StartsWith("local-edit-", StringComparison.OrdinalIgnoreCase));
    public bool IsLocalEdit => InstalledSource == "local-edit";
    public bool CanViewInstalledTranslation => InstalledState is "installed" or "modified";
    public bool CanRestore => InstalledState is "installed" or "modified" or "missing";
    public bool CanToggleProtection => LiteKnown
        || InstalledState is "installed" or "modified" or "missing" or "unreadable";
    public string ProtectionStatusText => LiteStateText;
    public string ProtectionActionText => UiText.Get("ManageWithSATLILite");
    public Visibility ProtectionVisibility => LiteKnown || LiteStatusVisible ? Visibility.Visible : Visibility.Collapsed;
    public bool RequiresForceRestore => InstalledState is "modified" or "missing";
    public bool IsUpdateAvailable
    {
        get
        {
            if (InstalledState != "installed"
                || InstalledSource != "catalog"
                || string.IsNullOrWhiteSpace(InstalledVariantId)
                || string.IsNullOrWhiteSpace(InstalledSha256))
            {
                return false;
            }
            var catalogVariant = Variants.FirstOrDefault(item =>
                item.VariantId == InstalledVariantId);
            return catalogVariant is not null
                && !string.IsNullOrWhiteSpace(catalogVariant.Sha256)
                && !catalogVariant.Sha256.Equals(
                    InstalledSha256,
                    StringComparison.OrdinalIgnoreCase);
        }
    }
    public Visibility UpdateVisibility => IsUpdateAvailable ? Visibility.Visible : Visibility.Collapsed;
    public bool NeedsAttention => InstalledState is "modified" or "missing" or "unreadable"
        || (InstalledState == "installed"
            && InstalledSource == "catalog"
            && !string.IsNullOrWhiteSpace(InstalledVariantId)
            && Variants.All(item => item.VariantId != InstalledVariantId));
    public string RestoreActionText => RequiresForceRestore ? UiText.Get("ForceRestore") : UiText.Get("Restore");
    public string InstalledSourceText => IsLocalEdit
        ? UiText.Get("SourceLocalEdit")
        : IsLocalImport
            ? UiText.Get("SourceLocalImport")
            : InstalledSource == "catalog"
            ? UiText.Get("SourceCommunityCatalog")
            : UiText.Get("SourceInstallationHistory");
    public string InstalledVersionText
    {
        get
        {
            if (string.IsNullOrWhiteSpace(InstalledVariantId) || InstalledState is "unmanaged" or "restored")
            {
                return UiText.Get("InstalledVersionNone");
            }
            var variant = Variants.FirstOrDefault(item => item.VariantId == InstalledVariantId);
            return UiText.Format("InstalledVersionName", variant?.DisplayName ?? InstalledVariantId);
        }
    }
    public string ManagedSummaryText => $"{InstalledSourceText} · {InstalledVersionText}";
    public bool IsCurrent => CatalogStatus == "current";
    public bool HasNativeChinese => NativeLanguages.Any(language =>
        language.Equals("schinese", StringComparison.OrdinalIgnoreCase)
        || language.Equals("tchinese", StringComparison.OrdinalIgnoreCase));
    public bool CanRequestTranslation => NativeLanguages.Count > 0
        && !HasNativeChinese
        && CatalogStatus.Equals("unlisted", StringComparison.OrdinalIgnoreCase)
        && Variants.Count == 0;
    public Visibility TranslationRequestVisibility => CanRequestTranslation
        ? Visibility.Visible
        : Visibility.Collapsed;
    public bool HasCatalogWarning => !IsLocalEdit && !IsLocalImport && !IsCurrent && !HasNativeChinese;
    public string CatalogText => IsLocalEdit
        ? UiText.Get("LocallyEditedTranslation")
        : IsLocalImport
            ? UiText.Get("LocallyImportedTranslation")
        : HasNativeChinese
        ? UiText.Get("GameHasBuiltInChinese")
        : UiText.Format("CatalogStatusFormat", CatalogStatusPresentation.Label(CatalogStatus));
    public string CatalogWarningText => IsLocalEdit || IsLocalImport || HasNativeChinese
        ? string.Empty
        : CatalogStatusPresentation.Warning(CatalogStatus);
    public string Subtitle => $"App ID {AppId}" + (string.IsNullOrWhiteSpace(DiscoveryText) ? string.Empty : $" · {DiscoveryText}");
    public string ContributorText => Contributors.Count == 0
        ? UiText.Get("TranslationAuthorsUnknown")
        : UiText.Format("TranslationAuthorsFormat", string.Join("、", Contributors));
    public string CloudMetadataText => $"App ID {AppId} · {ContributorText}";
    public bool HasBinAsset => Variants.Any(option => option.HasBin);
    public bool HasJsonAsset => Variants.Any(option => option.HasJson);

    public static GameItem FromPayload(JsonElement payload)
    {
        var item = new GameItem
        {
            AppId = GetString(payload, "app_id", "0"),
            GameName = GetString(payload, "game_name", UiText.Get("UnknownGame")),
            CatalogStatus = GetString(payload, "catalog_status", "unknown"),
            Contributors = GetStringArray(payload, "contributors"),
            DiscoveryText = payload.TryGetProperty("discovery", out var discovery)
                ? string.Join(
                    " / ",
                    discovery.EnumerateArray()
                        .Select(source => source.GetString())
                        .Where(source => !string.IsNullOrWhiteSpace(source))
                        .Select(source => DiscoveryLabel(source!)))
                : string.Empty,
            NativeLanguages = GetStringArray(payload, "native_languages"),
            InstalledState = GetString(payload, "installed_state", "unmanaged"),
            InstalledVariantId = GetString(payload, "installed_variant_id", string.Empty),
            InstalledSource = GetString(payload, "installed_source", string.Empty),
            InstalledAt = GetString(payload, "installed_at", string.Empty),
            InstalledSha256 = GetString(payload, "installed_sha256", string.Empty),
            DisplayOverrideEnabled = payload.TryGetProperty(
                    "display_override_enabled",
                    out var displayOverride)
                && displayOverride.ValueKind is JsonValueKind.True,
        };

        if (payload.TryGetProperty("variants", out var variants) && variants.ValueKind == JsonValueKind.Array)
        {
            foreach (var variant in variants.EnumerateArray())
            {
                item.Variants.Add(new SchemaVariantOption
                {
                    VariantId = GetString(variant, "variant_id", "default"),
                    Primary = variant.TryGetProperty("primary", out var primary) && primary.GetBoolean(),
                    Note = GetString(variant, "note_zh", string.Empty),
                    Sha256 = GetString(variant, "sha256", string.Empty),
                    HasBin = !variant.TryGetProperty("has_bin", out var hasBin) || hasBin.ValueKind == JsonValueKind.True,
                    JsonVersion = variant.TryGetProperty("json_version", out var jsonVersion)
                        && jsonVersion.ValueKind == JsonValueKind.Number ? jsonVersion.GetInt32() : null,
                    JsonSha256 = GetString(variant, "json_sha256", string.Empty),
                    Languages = GetStringArray(variant, "languages"),
                    FileSizeBytes = variant.TryGetProperty("file_size_bytes", out var size)
                        && size.ValueKind == JsonValueKind.Number
                        && size.TryGetInt64(out var fileSize)
                            ? fileSize
                            : 0,
                });
            }
        }

        item.SelectedVariantId = (
            item.Variants.FirstOrDefault(variant => variant.VariantId == item.InstalledVariantId)
            ?? item.Variants.FirstOrDefault(variant => variant.Primary)
            ?? item.Variants.FirstOrDefault())?.VariantId ?? string.Empty;
        return item;
    }

    private static string GetString(JsonElement element, string name, string fallback) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? fallback
            : fallback;

    private static IReadOnlyList<string> GetStringArray(JsonElement element, string name) =>
        element.TryGetProperty(name, out var values) && values.ValueKind == JsonValueKind.Array
            ? values.EnumerateArray()
                .Where(value => value.ValueKind == JsonValueKind.String)
                .Select(value => value.GetString())
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value!)
                .ToArray()
            : [];

    private static string DiscoveryLabel(string source) => source switch
    {
        "installed" => UiText.Get("FilterInstalled"),
        "account-cache" => UiText.Get("AccountCache"),
        "steam-web-api" => "Steam Web API",
        _ => source,
    };
}
