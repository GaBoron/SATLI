using System.Globalization;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

internal sealed class TranslationPetition
{
    public string AppId { get; }
    private string GameName { get; }
    private string TargetLanguages { get; }
    private string Notes { get; }

    public TranslationPetition(string gameName, string appId, string targetLanguages, string notes)
    {
        gameName = SingleLine(gameName);
        appId = appId.Trim();
        if (string.IsNullOrWhiteSpace(gameName))
        {
            throw new ArgumentException(UiText.Get("EnterSteamStoreGameName"));
        }
        if (appId.Length > 20
            || !ulong.TryParse(appId, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            || parsed == 0)
        {
            throw new ArgumentException(UiText.Get("SteamAppIdMustBePositive"));
        }

        var languages = targetLanguages
            .Split([',', '，', ';', '；'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(language => language.ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (languages.Length == 0
            || languages.Any(language => language.Length > 32 || !language.All(IsLanguageCodeCharacter)))
        {
            throw new ArgumentException(UiText.Get("PetitionTargetLanguageCodes"));
        }

        GameName = gameName;
        AppId = appId;
        TargetLanguages = string.Join(", ", languages);
        Notes = notes.Trim();
    }

    public (Uri IssueFormUri, string ZipPath) Prepare(string zipPath)
    {
        var fullPath = Path.GetFullPath(zipPath);
        var expectedName = $"UserGameStatsSchema_{AppId}.zip";
        if (!Path.GetFileName(fullPath).Equals(expectedName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(UiText.Format("PetitionFilenameRequired", expectedName));
        }
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException(UiText.Get("PetitionExportedZipNotFound"), fullPath);
        }

        _ = SchemaZipArchive.ReadSingleSchema(fullPath, AppId);
        var fields = new Dictionary<string, string?>
        {
            ["game_name"] = GameName,
            ["app_id"] = AppId,
            ["target_languages"] = TargetLanguages,
            ["notes"] = Notes,
        };
        var uri = GitHubIssueUriBuilder.BuildForm(
            "translation_petition_zh.yml",
            $"[翻译请愿] {GameName} ({AppId})",
            fields);
        return (uri, fullPath);
    }

    private static bool IsLanguageCodeCharacter(char value) =>
        char.IsAsciiLetterOrDigit(value) || value is '_' or '-';

    private static string SingleLine(string value) =>
        value.Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal)
            .Trim();
}
