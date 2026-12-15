using System.Diagnostics;
using System.Globalization;
using Satli_Gui.Models;
using Windows.System;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public sealed record TranslationPetitionInput(
    string GameName,
    string AppId,
    string TargetLanguages,
    string Notes);

public sealed record TranslationPetitionDraft(
    string ZipPath,
    Uri IssueFormUri,
    TranslationPetitionInput Input);

public sealed class TranslationPetitionWorkflowService
{
    public TranslationPetitionInput NormalizeInput(TranslationPetitionInput input)
    {
        var gameName = SingleLine(input.GameName);
        var appId = input.AppId.Trim();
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

        var languages = input.TargetLanguages
            .Split([',', '，', ';', '；'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(language => language.ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (languages.Length == 0
            || languages.Any(language => language.Length > 32 || !language.All(IsLanguageCodeCharacter)))
        {
            throw new ArgumentException(UiText.Get("PetitionTargetLanguageCodes"));
        }

        return new TranslationPetitionInput(
            gameName,
            appId,
            string.Join(", ", languages),
            input.Notes.Trim());
    }

    public TranslationPetitionDraft Prepare(
        TranslationPetitionInput input,
        string zipPath)
    {
        var normalized = NormalizeInput(input);
        var fullPath = Path.GetFullPath(zipPath);
        var expectedName = $"UserGameStatsSchema_{normalized.AppId}.zip";
        if (!Path.GetFileName(fullPath).Equals(expectedName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(UiText.Format("PetitionFilenameRequired", expectedName));
        }
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException(UiText.Get("PetitionExportedZipNotFound"), fullPath);
        }

        _ = SchemaZipArchive.ReadSingleSchema(fullPath, normalized.AppId);
        var fields = new Dictionary<string, string?>
        {
            ["game_name"] = normalized.GameName,
            ["app_id"] = normalized.AppId,
            ["target_languages"] = normalized.TargetLanguages,
            ["notes"] = normalized.Notes,
        };
        return new TranslationPetitionDraft(
            fullPath,
            GitHubIssueFormUriBuilder.Build(
                "translation_petition_zh.yml",
                $"[翻译请愿] {normalized.GameName} ({normalized.AppId})",
                fields),
            normalized);
    }

    public async Task OpenAsync(TranslationPetitionDraft draft)
    {
        if (!await Launcher.LaunchUriAsync(draft.IssueFormUri))
        {
            throw new InvalidOperationException(UiText.Get("OpenTranslationPetitionFailed"));
        }
        var startInfo = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
        startInfo.ArgumentList.Add($"/select,{draft.ZipPath}");
        Process.Start(startInfo);
    }

    private static bool IsLanguageCodeCharacter(char value) =>
        char.IsAsciiLetterOrDigit(value) || value is '_' or '-';

    private static string SingleLine(string value) =>
        value.Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal)
            .Trim();
}
