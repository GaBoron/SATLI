using Satli_Gui.Localization;

namespace Satli_Gui.Models;

public static class CatalogStatusPresentation
{
    public static string Label(string status) => Normalize(status) switch
    {
        "current" => UiText.Get("CatalogStatusCurrent"),
        "possibly-outdated" or "outdated" or "stale" => UiText.Get("CatalogStatusPossiblyOutdated"),
        "possibly-ineffective" or "possibly-not-working" or "may-not-work" => UiText.Get("CatalogStatusPossiblyIneffective"),
        "ineffective" or "not-working" or "broken" or "invalid" => UiText.Get("CatalogStatusBroken"),
        "pending" or "pending-review" or "under-review" or "reviewing" => UiText.Get("CatalogStatusPending"),
        "unavailable" or "disabled" => UiText.Get("CatalogStatusUnavailable"),
        "deprecated" or "retired" => UiText.Get("CatalogStatusRetired"),
        "unlisted" or "missing" => UiText.Get("CatalogStatusUnlisted"),
        "unknown" => UiText.Get("CatalogStatusNotKnown"),
        _ => UiText.Get("CatalogStatusUnrecognized"),
    };

    public static string Warning(string status) => Normalize(status) switch
    {
        "possibly-outdated" or "outdated" or "stale" =>
            UiText.Get("CatalogOutdatedWarning"),
        "possibly-ineffective" or "possibly-not-working" or "may-not-work" =>
            UiText.Get("CatalogIneffectiveWarning"),
        "ineffective" or "not-working" or "broken" or "invalid" =>
            UiText.Get("CatalogBrokenWarning"),
        "pending" or "pending-review" or "under-review" or "reviewing" =>
            UiText.Get("CatalogPendingWarning"),
        "unavailable" or "disabled" =>
            UiText.Get("CatalogUnavailableWarning"),
        "deprecated" or "retired" =>
            UiText.Get("CatalogRetiredWarning"),
        "unlisted" or "missing" =>
            UiText.Get("CatalogUnlistedWarning"),
        "unknown" =>
            UiText.Get("CatalogUnknownWarning"),
        _ => UiText.Get("CatalogUnrecognizedWarning"),
    };

    private static string Normalize(string status) =>
        status.Trim().ToLowerInvariant().Replace('_', '-').Replace(' ', '-');
}
