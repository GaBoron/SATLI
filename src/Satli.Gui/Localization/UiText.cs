using System.Globalization;
using System.Resources;

namespace Satli_Gui.Localization;

public sealed record UiLanguageOption(string Code, string NativeName);

internal static class UiText
{
    public const string SystemLanguage = "system";
    public const string SimplifiedChinese = "zh-CN";
    public const string English = "en-US";

    private static readonly UiLanguageOption[] Languages =
    [
        new(SimplifiedChinese, "简体中文"),
        new("zh-TW", "繁體中文"),
        new(English, "English"),
        new("ja-JP", "日本語"),
        new("ko-KR", "한국어"),
        new("es-ES", "Español"),
    ];

    private static readonly ResourceManager Resources = new(
        "Satli_Gui.Localization.Strings", typeof(UiText).Assembly);

    private static CultureInfo _culture = CultureInfo.GetCultureInfo(SimplifiedChinese);

    public static string LanguageTag => _culture.Name;

    public static IReadOnlyList<UiLanguageOption> GetLanguageOptions() =>
        [new(SystemLanguage, Get("FollowWindows")), .. Languages];

    public static string Normalize(string? value) => Languages.FirstOrDefault(language =>
        language.Code.Equals(value, StringComparison.OrdinalIgnoreCase))?.Code ?? SystemLanguage;

    public static CultureInfo Resolve(string? preference, CultureInfo systemUiCulture)
    {
        var tag = Normalize(preference);
        if (tag != SystemLanguage)
        {
            return CultureInfo.GetCultureInfo(tag);
        }

        // Check script before region: Windows can report either zh-Hant or a
        // region such as zh-HK, and can report a language with no region.
        var systemTag = systemUiCulture.Name.Split('-');
        var language = systemUiCulture.TwoLetterISOLanguageName;
        if (language == "zh")
        {
            var hasSimplifiedScript = systemTag.Contains("Hans", StringComparer.OrdinalIgnoreCase);
            var hasTraditionalScript = systemTag.Contains("Hant", StringComparer.OrdinalIgnoreCase);
            var traditionalRegion = systemTag.Skip(1).Any(part => part is "TW" or "HK" or "MO");
            tag = !hasSimplifiedScript && (hasTraditionalScript || traditionalRegion)
                ? "zh-TW"
                : SimplifiedChinese;
        }
        else
        {
            tag = Languages.FirstOrDefault(option =>
                option.Code.StartsWith(language + "-", StringComparison.OrdinalIgnoreCase))?.Code ?? English;
        }

        return CultureInfo.GetCultureInfo(tag);
    }

    public static void Initialize(string? preference) =>
        _culture = Resolve(preference, CultureInfo.CurrentUICulture);

    public static string Get(string key) => Resources.GetString(key, _culture) ?? key;

    internal static IEnumerable<string> GetTranslations(string key) =>
        Languages.Select(language => Resources.GetString(key, CultureInfo.GetCultureInfo(language.Code)))
            .OfType<string>().Distinct(StringComparer.Ordinal);

    // Keep the TimeSpan format in code so localized resources only receive a string.
    internal static string FormatElapsed(TimeSpan elapsed) =>
        Format("AiElapsed", elapsed.ToString(@"mm\:ss", CultureInfo.InvariantCulture));

    public static string Format(string key, params object?[] values) =>
        string.Format(_culture, Get(key), values);
}
