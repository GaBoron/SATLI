using System.Globalization;
using System.Resources;
using System.Text;
using Satli.Core.FileSystem;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

/// <summary>One consent per Windows data directory and policy revision, independent of app updates and language.</summary>
internal sealed class PrivacyPolicy(string directory)
{
    public const string Revision = "2026-12-24";
    private static readonly ResourceManager Labels = new("Satli_Gui.Localization.Privacy", typeof(PrivacyPolicy).Assembly);
    private readonly string _path = Path.Combine(directory, "privacy-consent.txt");

    public static string LanguageFor(string uiLanguage) =>
        uiLanguage.StartsWith("zh-", StringComparison.OrdinalIgnoreCase) ? "zh-CN" : "en-US";

    public static string Label(string key, string? language = null) =>
        Labels.GetString(key, CultureInfo.GetCultureInfo(language ?? LanguageFor(UiText.LanguageTag))) ?? key;

    public static string Read(string language)
    {
        using var stream = typeof(PrivacyPolicy).Assembly.GetManifestResourceStream($"Satli.Privacy.{language}.md")
            ?? throw new InvalidDataException("缺少隐私条款。");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var text = reader.ReadToEnd().ReplaceLineEndings("\n").Trim();
        if (!text.StartsWith("# ", StringComparison.Ordinal) || !text.Contains(Revision, StringComparison.Ordinal)
            || !text.Contains("\n## ", StringComparison.Ordinal))
            throw new InvalidDataException("隐私条款内容或日期无效。");
        return text;
    }

    public bool IsAccepted()
    {
        try
        {
            if (!File.Exists(_path) || new FileInfo(_path).Length > 128) return false;
            var lines = File.ReadAllLines(_path);
            return lines.Length == 2 && lines[0] == Revision
                && DateTimeOffset.TryParseExact(lines[1], "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void Accept()
    {
        var receipt = FormattableString.Invariant($"{Revision}\n{DateTimeOffset.UtcNow:O}");
        FileOperations.WriteDurable(_path, Encoding.UTF8.GetBytes(receipt));
    }

    public void Withdraw() => FileOperations.WriteDurable(_path, "withdrawn"u8.ToArray());
}
