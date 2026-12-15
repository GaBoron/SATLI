using System.Globalization;
using System.Resources;

namespace Satli_Gui.Localization;

internal static class UiText
{
    public const string SystemLanguage = "system";
    public const string SimplifiedChinese = "zh-CN";
    public const string English = "en-US";

    private static readonly ResourceManager Resources = new(
        "Satli_Gui.Localization.Strings", typeof(UiText).Assembly);

    private static CultureInfo _culture = CultureInfo.GetCultureInfo(SimplifiedChinese);

    public static string LanguageTag => _culture.Name;

    public static string Normalize(string? value) => value switch
    {
        SimplifiedChinese => SimplifiedChinese,
        English => English,
        _ => SystemLanguage,
    };

    public static CultureInfo Resolve(string? preference, CultureInfo systemUiCulture)
    {
        var tag = Normalize(preference);
        if (tag == SystemLanguage)
        {
            tag = systemUiCulture.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase)
                ? SimplifiedChinese
                : English;
        }

        return CultureInfo.GetCultureInfo(tag);
    }

    public static void Initialize(string? preference) =>
        _culture = Resolve(preference, CultureInfo.CurrentUICulture);

    public static string Get(string key) => Resources.GetString(key, _culture) ?? key;

    internal static string GetDefault(string key) => Resources.GetString(key, CultureInfo.InvariantCulture) ?? key;

    internal static string GetEnglish(string key) =>
        Resources.GetString(key, CultureInfo.GetCultureInfo(English)) ?? key;

    public static string Format(string key, params object?[] values) =>
        string.Format(_culture, Get(key), values);
}
