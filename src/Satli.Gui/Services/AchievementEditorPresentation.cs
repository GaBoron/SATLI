using System.Text.RegularExpressions;
using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public readonly record struct AchievementContentGaps(
    int MissingNames,
    int MissingDescriptions)
{
    public bool IsComplete => MissingNames == 0 && MissingDescriptions == 0;
}

public static partial class AchievementEditorPresentation
{
    public static IReadOnlyList<AchievementEditorRow> Filter(
        IEnumerable<AchievementEditorRow> rows,
        string? searchText)
    {
        var query = searchText?.Trim() ?? string.Empty;
        return rows.Where(row =>
                string.IsNullOrWhiteSpace(query)
                || row.ApiName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || row.ReferenceName.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || row.ReferenceDescription.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || row.TargetName.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || row.TargetDescription.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .ToArray();
    }

    public static bool TryNormalizeLanguage(
        string? value,
        out string language,
        out string error)
    {
        language = value?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!LanguagePattern().IsMatch(language) || language is "token" or "tokens")
        {
            error = UiText.Format("InvalidSteamLanguageCode", language);
            return false;
        }
        error = string.Empty;
        return true;
    }

    public static AchievementContentGaps CountGaps(IEnumerable<AchievementEditorRow> rows)
    {
        var missingNames = 0;
        var missingDescriptions = 0;
        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.TargetName)
                && row.Translations.Values.Any(value => !string.IsNullOrWhiteSpace(value.Name)))
            {
                missingNames++;
            }
            if (string.IsNullOrWhiteSpace(row.TargetDescription)
                && row.Translations.Values.Any(value => !string.IsNullOrWhiteSpace(value.Description)))
            {
                missingDescriptions++;
            }
        }
        return new AchievementContentGaps(missingNames, missingDescriptions);
    }

    public static string BuildStatus(
        string targetLanguage,
        int visibleCount,
        IReadOnlyList<AchievementEditorRow> rows,
        bool hasUnsavedChanges)
    {
        var gaps = CountGaps(rows);
        return UiText.Format("AchievementFilterSummary", targetLanguage, visibleCount, rows.Count) +
            UiText.Format("AchievementMissingFields", gaps.MissingNames, gaps.MissingDescriptions) +
            (hasUnsavedChanges ? UiText.Get("AchievementHasUnsavedChanges") : string.Empty);
    }

    [GeneratedRegex("^[a-z][a-z0-9_]{1,31}$", RegexOptions.CultureInvariant)]
    private static partial Regex LanguagePattern();
}
