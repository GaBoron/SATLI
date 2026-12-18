using Satli_Gui.Models;
using Windows.System;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public sealed class GitHubReportWorkflowService
{
    public Uri Prepare(GitHubReportDraft draft)
    {
        Validate(draft);
        var normalized = draft with { GameName = SingleLine(draft.GameName) };
        return GitHubIssueUriBuilder.Build(
        [
            new("title", $"[文件错误] {normalized.GameName} ({normalized.AppId})"),
            new("body", GitHubReportIssueBodyFormatter.Format(normalized)),
        ]);
    }

    public async Task OpenAsync(Uri issueFormUri)
    {
        if (!await Launcher.LaunchUriAsync(issueFormUri))
        {
            throw new InvalidOperationException(UiText.Get("GitHubReportDraftOpenFailed"));
        }
    }

    public static void Validate(GitHubReportDraft draft)
    {
        if (string.IsNullOrWhiteSpace(draft.GameName)
            || !draft.AppId.All(char.IsAsciiDigit)
            || draft.AppId.Length == 0
            || draft.ErrorType is not ("文件可能过期" or "文件可能不生效")
            || string.IsNullOrWhiteSpace(draft.Reason))
        {
            throw new ArgumentException(UiText.Get("GitHubReportInvalid"));
        }
    }

    private static string SingleLine(string value) =>
        value.Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal)
            .Trim();
}
