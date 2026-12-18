using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public sealed class TranslationUpdateDiffService
{
    public async Task<IReadOnlyList<TranslationUpdateDiff>?> CreateAsync(
        IReadOnlyList<GameItem> selected,
        IReadOnlyList<ReplacementPreview> targetPreviews,
        Func<GameItem, Task<ReplacementPreview?>> currentPreviewLoader)
    {
        var duplicateTarget = targetPreviews
            .GroupBy(preview => preview.AppId, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateTarget is not null)
        {
            throw new InvalidDataException(
                UiText.Format("UpdateDiffDuplicateAppId", duplicateTarget.Key));
        }

        var targetsByAppId = targetPreviews.ToDictionary(
            preview => preview.AppId,
            StringComparer.Ordinal);
        var results = new List<TranslationUpdateDiff>();
        foreach (var game in selected.Where(item => item.IsUpdateAvailable))
        {
            if (!targetsByAppId.TryGetValue(game.AppId, out var target))
            {
                throw new InvalidDataException(
                    UiText.Format("UpdateDiffMissingAppId", game.AppId));
            }
            if (target.DeletesTarget)
            {
                throw new InvalidDataException(
                    UiText.Format("UpdateDiffUnexpectedDeletion", game.AppId));
            }

            var current = await currentPreviewLoader(game);
            if (current is null)
            {
                return null;
            }
            if (!current.AppId.Equals(game.AppId, StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    UiText.Format("UpdateDiffCurrentAppIdMismatch", game.AppId));
            }

            results.Add(new TranslationUpdateDiff(
                game,
                new SchemaRevisionDiff(current, target)));
        }
        return results;
    }
}
