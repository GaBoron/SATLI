using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Satli.Core.FileSystem;
using Satli.Core.Formats;
using Satli.Core.SatliLite;
using Satli.Core.State;
using Satli.Core.Steam;
using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

internal sealed record DownloadedJson(JsonObject Translation, ReplacementPreview Preview, string ContentHash);

/// <summary>Coordinates explicit user choices around the public lite client.</summary>
internal sealed class LiteWorkflowService
{
    private readonly SatliCliService _cli = new();

    public static string DataDirectory(GuiSettings settings) => string.IsNullOrWhiteSpace(settings.DataDirectory)
        ? ApplicationDataPaths.DefaultDataDirectory : settings.DataDirectory;

    public static LiteClient Client(GuiSettings settings) => new(
        SteamLocator.FindSteamDirectory(string.IsNullOrWhiteSpace(settings.SteamDirectory) ? null : settings.SteamDirectory),
        DataDirectory(settings));

    public async Task<DownloadedJson> DownloadAsync(
        GameItem game, string variantId, GuiSettings settings)
    {
        await App.Logs.WriteAsync("信息", "JSON 下载", $"开始读取在线 JSON。App ID={game.AppId}；Variant={variantId}。");
        var arguments = new TranslationCliArguments(() => settings).CatalogJson(game, variantId);
        var result = await Task.Run(() => _cli.RunAsync(arguments,
            networkSettings: settings.Network, downloadSourceSettings: settings.DownloadSources));
        if (!result.IsSuccess) throw new InvalidOperationException(result.ErrorMessage);
        var preview = await Task.Run(() => TranslationPreviewParser.ParseBatch(result, [game]).Single());
        var completed = result.Events.Single(item => item.Event == "completed");
        var path = completed.Payload.GetProperty("path").GetString()!;
        var expectedHash = completed.Payload.GetProperty("json_sha256").GetString();
        var translation = await Task.Run(async () =>
        {
            var bytes = await File.ReadAllBytesAsync(path);
            if (bytes.Length > TranslationJson.MaximumBytes || FileOperations.Sha256(bytes) != expectedHash)
                throw new InvalidDataException(UiText.Get("LiteJsonCacheChanged"));
            return JsonNode.Parse(bytes)!.AsObject();
        });
        await App.Logs.WriteAsync("信息", "JSON 下载", $"JSON 已下载并校验。App ID={game.AppId}；成就={preview.AchievementCount}；语言={preview.Languages.Count}。");
        return new(translation, preview, expectedHash!);
    }

    public async Task<LiteResult?> ApplyAsync(XamlRoot root, GameItem game, string variantId,
        string language, GuiSettings settings, bool local = false)
    {
        JsonObject translation;
        ReplacementPreview preview;
        string? sourceVersion = null;
        if (local)
        {
            var steam = SteamLocator.FindSteamDirectory(string.IsNullOrWhiteSpace(settings.SteamDirectory) ? null : settings.SteamDirectory);
            var data = DataDirectory(settings);
            (translation, preview) = await Task.Run(() =>
            {
                // Only the hash-verified installed snapshot is eligible after Steam overwrites a BIN.
                var source = new ManagedGameRegistry(data, steam).DisplayOverrideSource(game.AppId,
                    SteamLocator.SchemaTarget(steam, game.AppId));
                var bytes = File.ReadAllBytes(source);
                var converted = LiteTranslation.FromBin(bytes, game.AppId, game.InstalledVariantId);
                var payload = TranslationJson.Preview(converted);
                payload["app_id"] = game.AppId;
                payload["variant_id"] = converted["variant_id"]!.DeepClone();
                using var document = JsonDocument.Parse(payload.ToJsonString());
                return (converted, ReplacementPreview.FromPayload(document.RootElement, game.GameName));
            });
            language = await ChooseLanguageAsync(root, preview.Languages);
            if (language.Length == 0) return null;
        }
        else
        {
            var downloaded = await DownloadAsync(game, variantId, settings);
            translation = downloaded.Translation;
            preview = downloaded.Preview;
            sourceVersion = $"catalog-json:{downloaded.ContentHash}";
        }
        return await ApplyTranslationAsync(root, game, translation, preview, language, settings,
            local ? "converted" : "catalog_json", sourceVersion);
    }

    public async Task<LiteResult?> ApplyTranslationAsync(XamlRoot root, GameItem game, JsonObject translation,
        ReplacementPreview preview, string language, GuiSettings settings, string sourceKind, string? sourceVersion = null)
    {
        if (language.Length == 0) language = await ChooseLanguageAsync(root, preview.Languages);
        if (language.Length == 0) return null;
        if (!preview.Languages.Contains(language)) throw new InvalidDataException(UiText.Get("LiteTargetLanguageNotInTranslation"));
        if (!await ReplacementConfirmationDialog.ConfirmJsonAsync(root, preview, language)) return null;
        var client = Client(settings);
        return await new LiteImportWorkflow(client).ApplyAsync(game.AppId, translation, language, sourceKind,
            () => new LiteSetupService().EnsureReadyAsync(root, client, settings, game.AppId),
            async app =>
            {
                var dialog = new ContentDialog
                {
                    XamlRoot = root, Title = UiText.Get("LiteConfirmOverwrite"),
                    Content = app["local_edits"]?.GetValue<bool>() == true
                        ? UiText.Get("LiteOverwriteLocalChanges")
                        : UiText.Get("LiteOverwriteSavedTranslation"),
                    PrimaryButtonText = UiText.Get("LiteReplaceAndEnable"), CloseButtonText = UiText.Get("Cancel"),
                    DefaultButton = ContentDialogButton.Close,
                };
                return await dialog.ShowAsync() == ContentDialogResult.Primary;
            }, sourceVersion, message =>
            {
                App.ViewModel.Operation.SetStatus(message);
                _ = App.Logs.WriteAsync("信息", "SATLI-lite", message);
            });
    }

    private static async Task<string> ChooseLanguageAsync(XamlRoot root, IReadOnlyList<string> languages)
    {
        var box = new ComboBox { ItemsSource = languages, SelectedItem = languages.Contains("schinese") ? "schinese" : languages.FirstOrDefault() };
        var dialog = new ContentDialog { XamlRoot = root, Title = UiText.Get("LiteChooseLanguage"), Content = box,
            PrimaryButtonText = UiText.Get("Continue"), CloseButtonText = UiText.Get("Cancel") };
        return await dialog.ShowAsync() == ContentDialogResult.Primary ? box.SelectedItem?.ToString() ?? "" : "";
    }

    public static string Describe(LiteResult result) => DescribeCurrent(result)
        + (result.ProcessedAt is { } time ? UiText.Format("LiteProcessedAt", DateTimeOffset.FromUnixTimeSeconds(time).ToLocalTime()) : "")
        + (result.LastImport is { } last ? UiText.Format("LiteLastSent", DescribeCurrent(last)) : "");

    private static string DescribeCurrent(LiteResult result) => result.Pending
        ? UiText.Format("LiteRequestPrefix", result.RequestId) + (result.State switch
        {
            "prepared" => UiText.Get("LiteSavedNotDelivered"),
            "accepted" => UiText.Get("LiteReceivedPending"),
            _ => UiText.Get("LiteDeliveredPending"),
        }) + UiText.Get("LiteRefreshResultPending")
        : !result.Succeeded ? UiText.Format("LiteRequestFailed", result.ErrorCode, DescribeError(result.ErrorCode))
        : result.App?["exists"]?.GetValue<bool>() != true ? UiText.Get("LiteNotImported")
        : UiText.Format("LiteSavedVariantLanguage", result.App["variant_id"], result.App["language"])
            + (result.App["effective_enabled"]?.GetValue<bool>() == true ? UiText.Get("LiteDisplayEnabled") : UiText.Get("LiteDisplayDisabled"))
            + (result.App["local_edits"]?.GetValue<bool>() == true ? UiText.Get("LiteLocalEditProtected") : "")
            + UiText.Get("LiteVerifyDisplayInSteam");

    private static string DescribeError(string code) => code switch
    {
        "CONFLICT" or "LOCAL_EDITS_CONFLICT" or "STALE_REVISION" => UiText.Get("LiteErrorReconnectAndConfirm"),
        "UNSUPPORTED_PROTOCOL" => UiText.Get("LiteErrorUpgrade"),
        "INVALID_TRANSLATION" or "APP_ID_MISMATCH" or "LANGUAGE_UNAVAILABLE" => UiText.Get("LiteErrorCheckFormat"),
        "STORAGE_ERROR" or "APPLY_FAILED" => UiText.Get("LiteErrorCheckStorage"),
        "REQUEST_ID_REUSED" => UiText.Get("LiteErrorRequestIdConflict"),
        _ => UiText.Get("LiteErrorCheckLogs"),
    };

    public static string DescribeUpdate(GameItem game, JsonObject app)
    {
        var variant = game.Variants.FirstOrDefault(item => item.VariantId == app["variant_id"]?.ToString());
        if (variant is null) return game.Variants.Count == 0 ? UiText.Get("LiteCatalogStatusNotLoaded") : UiText.Get("LiteCatalogStatusMissingTranslation");
        string? identity;
        string latest;
        if (variant.JsonVersion == 2)
        {
            latest = variant.JsonSha256;
            var origin = app["origin"] as JsonObject;
            var version = origin?["version"]?.ToString() ?? "";
            identity = origin?["kind"]?.ToString() == "community" ? app["json_sha256"]?.ToString()
                : origin?["kind"]?.ToString() == "external" && origin["client_id"]?.ToString() == LiteClient.ClientId
                    && origin["source_kind"]?.ToString() == "catalog_json" && version.StartsWith("catalog-json:", StringComparison.Ordinal)
                    ? version["catalog-json:".Length..] : null;
        }
        else
        {
            latest = variant.Sha256;
            identity = app["source_sha256"]?.ToString();
        }
        if (app["origin"]?["kind"]?.ToString() == "local_edit" || string.IsNullOrEmpty(identity) || latest.Length == 0)
            return UiText.Get("LiteLocalOrUnknownSource");
        return identity == latest ? UiText.Get("LiteMatchesCatalog") : UiText.Get("LiteCatalogHasDifferentVersion");
    }
}
