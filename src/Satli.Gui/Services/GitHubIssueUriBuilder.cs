namespace Satli_Gui.Services;

public static class GitHubIssueUriBuilder
{
    private const string IssueBase =
        "https://github.com/GaBoron/steam-achievement-translation-library/issues/new";

    public const string ContributionTemplate = "translation_contribution_zh.yml";

    public static Uri BuildForm(
        string template,
        string title,
        IEnumerable<KeyValuePair<string, string?>> fields)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(template);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        return Build([new("template", template), new("title", title), .. fields]);
    }

    public static Uri Build(KeyValuePair<string, string?>[] fields)
    {
        var query = string.Join(
            "&",
            fields
                .Where(pair => !string.IsNullOrWhiteSpace(pair.Key)
                    && !string.IsNullOrWhiteSpace(pair.Value))
                .Select(pair =>
                    $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value!)}"));
        return new Uri($"{IssueBase}?{query}");
    }
}
