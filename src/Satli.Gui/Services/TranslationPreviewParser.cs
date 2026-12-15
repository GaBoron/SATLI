using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public static class TranslationPreviewParser
{
    public static ReplacementPreview ParseCurrent(CliRunResult result, GameItem game)
    {
        var payloads = result.Events
            .Where(item => item.Operation == "schema-inspect" && item.Event == "item-succeeded")
            .Select(item => item.Payload)
            .ToList();
        if (payloads.Count != 1)
        {
            throw new InvalidDataException(
                UiText.Format("CurrentTranslationPreviewCountError", payloads.Count));
        }
        var preview = ReplacementPreview.FromPayload(payloads[0], game.GameName);
        if (!preview.AppId.Equals(game.AppId, StringComparison.Ordinal))
        {
            throw new InvalidDataException(UiText.Get("CurrentPreviewAppIdMismatch"));
        }
        return preview with
        {
            GameName = game.GameName,
            VariantId = string.IsNullOrWhiteSpace(game.InstalledVariantId)
                ? UiText.Get("CurrentFile")
                : game.InstalledVariantId,
        };
    }

    public static IReadOnlyList<ReplacementPreview> ParseBatch(
        CliRunResult result,
        IReadOnlyList<GameItem> selected)
    {
        var selectedById = selected.ToDictionary(item => item.AppId);
        var previews = result.Events
            .Where(item => item.Event == "item-preview")
            .Select(item =>
            {
                var appId = item.Payload.TryGetProperty("app_id", out var value)
                    ? value.GetString() ?? string.Empty
                    : string.Empty;
                var fallbackName = selectedById.TryGetValue(appId, out var game)
                    ? game.GameName
                    : appId;
                return ReplacementPreview.FromPayload(item.Payload, fallbackName);
            })
            .ToList();
        if (previews.Count != selected.Count)
        {
            throw new InvalidDataException(
                UiText.Format("IncompleteReplacementPreviews", selected.Count, previews.Count));
        }
        return previews;
    }
}
