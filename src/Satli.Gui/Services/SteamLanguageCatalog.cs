using Satli_Gui.Localization;

namespace Satli_Gui.Services;

internal sealed record SteamLanguageOption(string Code, string DisplayName);

internal static class SteamLanguageCatalog
{
    private static readonly IReadOnlyList<SteamLanguageOption> Presets =
    [
        Option("schinese", UiText.Get("SteamLanguageSimplifiedChinese")),
        Option("tchinese", UiText.Get("SteamLanguageTraditionalChinese")),
        Option("english", UiText.Get("SteamLanguageEnglish")),
        Option("japanese", UiText.Get("SteamLanguageJapanese")),
        Option("koreana", UiText.Get("SteamLanguageKorean")),
        Option("arabic", UiText.Get("SteamLanguageArabic")),
        Option("bulgarian", UiText.Get("SteamLanguageBulgarian")),
        Option("czech", UiText.Get("SteamLanguageCzech")),
        Option("danish", UiText.Get("SteamLanguageDanish")),
        Option("dutch", UiText.Get("SteamLanguageDutch")),
        Option("finnish", UiText.Get("SteamLanguageFinnish")),
        Option("french", UiText.Get("SteamLanguageFrench")),
        Option("german", UiText.Get("SteamLanguageGerman")),
        Option("greek", UiText.Get("SteamLanguageGreek")),
        Option("hungarian", UiText.Get("SteamLanguageHungarian")),
        Option("indonesian", UiText.Get("SteamLanguageIndonesian")),
        Option("italian", UiText.Get("SteamLanguageItalian")),
        Option("malay", UiText.Get("SteamLanguageMalay")),
        Option("norwegian", UiText.Get("SteamLanguageNorwegian")),
        Option("polish", UiText.Get("SteamLanguagePolish")),
        Option("portuguese", UiText.Get("SteamLanguagePortuguese")),
        Option("brazilian", UiText.Get("SteamLanguageBrazilianPortuguese")),
        Option("romanian", UiText.Get("SteamLanguageRomanian")),
        Option("russian", UiText.Get("SteamLanguageRussian")),
        Option("spanish", UiText.Get("SteamLanguageSpanish")),
        Option("latam", UiText.Get("SteamLanguageLatinAmericanSpanish")),
        Option("swedish", UiText.Get("SteamLanguageSwedish")),
        Option("thai", UiText.Get("SteamLanguageThai")),
        Option("turkish", UiText.Get("SteamLanguageTurkish")),
        Option("ukrainian", UiText.Get("SteamLanguageUkrainian")),
        Option("vietnamese", UiText.Get("SteamLanguageVietnamese")),
    ];

    private static readonly IReadOnlyDictionary<string, SteamLanguageOption> ByCode =
        Presets.ToDictionary(option => option.Code, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<SteamLanguageOption> CreateEditorOptions(
        IEnumerable<string> existingLanguages)
    {
        var options = Presets.ToList();
        var codes = new HashSet<string>(
            options.Select(option => option.Code),
            StringComparer.OrdinalIgnoreCase);
        foreach (var value in existingLanguages)
        {
            var code = value.Trim().ToLowerInvariant();
            if (code.Length > 0 && codes.Add(code))
            {
                options.Add(CreateOption(code));
            }
        }
        return options;
    }

    public static SteamLanguageOption CreateOption(string code)
    {
        var normalized = code.Trim().ToLowerInvariant();
        return ByCode.TryGetValue(normalized, out var option)
            ? option
            : new SteamLanguageOption(normalized, normalized);
    }

    private static SteamLanguageOption Option(string code, string displayName) =>
        new(code, $"{displayName} ({code})");
}
