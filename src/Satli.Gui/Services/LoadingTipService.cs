using System.Diagnostics;
using System.Text;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

internal sealed class LoadingTipService
{
    private const string FileName = "loading-tips.txt";
    private readonly Func<int, int> _selectIndex;

    private static readonly (string Text, bool Localize)[] BuiltInTips =
    [
        ("LoadingTipLocalizing", true),
        ("LoadingTipCounting", true),
        ("LoadingTipElevator", true),
        ("LoadingTipAllAchievements", true),
        ("LoadingTipCache", true),
        ("LoadingTipBin", true),
        ("LoadingTipHidden", true),
        ("LoadingTipUnlocked", true),
        ("LoadingTipStretch", true),
        ("LoadingTipSpinner", true),
        ("LoadingTipPixels", true),
        ("LoadingTipCatalog", true),
        ("LoadingTipCustomizable", true),
        ("Ciallo～(∠・ω< )⌒★", false),
        ("LoadingTipFileReports", true),
        ("LoadingTipIsATip", true),
        ("LoadingTipNotATip", true),
        ("LoadingTipAgain", true),
        ("LoadingTipDonate", true),
        ("LoadingTipContribute", true),
        ("LoadingTipRap", true),
        ("LoadingTipBug", true),
        ("LoadingTipBark", true),
        ("LoadingTipMeow", true),
        ("LoadingTipLifetime", true),
        ("LoadingTipFollow", true),
        ("LoadingTipJump", true),
        ("X X XXX", false),
        ("LoadingTipWhoWroteThese", true),
        ("LoadingTipSupportEmail", true),
        ("Tip: Tip: Tip: Tip: Tip: Null", false),
        ("LoadingTipTranslationEasy", true),
        ("LoadingTipThinking", true),
        ("LoadingTipGitHub", true),
        ("LoadingTipDisk", true),
        ("LoadingTipMac", true),
        ("LoadingTipTrivia", true),
        ("LoadingTipSatli", true),
        ("sk-kfccrazythursdayvme50", false),
    ];

    private static readonly IReadOnlyDictionary<string, string> DefaultTipKeys = BuiltInTips
        .Where(tip => tip.Localize)
        .SelectMany(tip => new[]
        {
            KeyValuePair.Create(UiText.GetDefault(tip.Text), tip.Text),
            KeyValuePair.Create(UiText.GetEnglish(tip.Text), tip.Text),
        })
        .GroupBy(tip => tip.Key, StringComparer.Ordinal)
        .ToDictionary(group => group.Key, group => group.First().Value, StringComparer.Ordinal);

    internal static IReadOnlyList<string> DefaultTips { get; } = BuiltInTips
        .Select(tip => tip.Localize ? UiText.Get(tip.Text) : tip.Text)
        .ToArray();

    public LoadingTipService(string dataDirectory, Func<int, int>? selectIndex = null)
    {
        FilePath = Path.Combine(dataDirectory, FileName);
        _selectIndex = selectIndex ?? Random.Shared.Next;
    }

    public string FilePath { get; }

    public async Task<string> GetTipAsync()
    {
        var tips = await LoadOrCreateAsync();
        var index = Math.Clamp(_selectIndex(tips.Count), 0, tips.Count - 1);
        return tips[index];
    }

    internal async Task<IReadOnlyList<string>> LoadOrCreateAsync()
    {
        await EnsureFileAsync();
        var lines = await File.ReadAllLinesAsync(FilePath, Encoding.UTF8);
        var tips = lines
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .Select(line => DefaultTipKeys.TryGetValue(line, out var key) ? UiText.Get(key) : line)
            .ToArray();
        return tips.Length == 0 ? DefaultTips : tips;
    }

    public async Task<bool> OpenForEditingAsync()
    {
        try
        {
            await EnsureFileAsync();
            Process.Start(new ProcessStartInfo(FilePath) { UseShellExecute = true });
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task EnsureFileAsync()
    {
        if (File.Exists(FilePath))
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var lines = new[]
        {
            UiText.Get("LoadingTipsFileHeader"),
            UiText.Get("LoadingTipsFilePersistence"),
            UiText.Get("LoadingTipsFileShortcut"),
            string.Empty,
        }.Concat(DefaultTips);
        try
        {
            await File.WriteAllLinesAsync(FilePath, lines, Encoding.UTF8);
        }
        catch (IOException) when (File.Exists(FilePath))
        {
            // Another startup path created the same file first.
        }
    }
}
