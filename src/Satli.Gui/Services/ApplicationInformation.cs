using Satli_Gui.Localization;

namespace Satli_Gui.Services;

internal static class ApplicationInformation
{
    public const string SupportEmailAddress = "SATLI.support@proton.me";
    public const string CopyrightText = "Copyright © 2026 GaBoron";
    public static string SupportedPlatformText => UiText.Get("SupportedPlatform");

    public static Uri RepositoryUri { get; } = new($"{UpdateService.RepositoryUrl}/");
    public static Uri SponsorUri { get; } = new("https://www.ifdian.net/a/gaboron");
    public static Uri BugReportUri { get; } = new(
        $"{UpdateService.RepositoryUrl}/issues/new?template=bug_report_zh.yml");
    public static Uri LicenseUri { get; } = new($"{UpdateService.RepositoryUrl}/blob/main/LICENSE");
    public static Uri ThirdPartyNoticesUri { get; } = new(
        $"{UpdateService.RepositoryUrl}/blob/main/THIRD_PARTY_NOTICES.md");

    public static string CreateSupportEmailSubject(string version) =>
        UiText.Format("SupportEmailSubject", version);

    public static Uri CreateSupportEmailUri(string version) => new(
        $"mailto:{SupportEmailAddress}?subject="
        + Uri.EscapeDataString(CreateSupportEmailSubject(version)));
}
