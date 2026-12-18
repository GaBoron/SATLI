using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text;
using System.Text.RegularExpressions;
using Satli.Core.TranslationProjects;
using Satli_Gui.Localization;
using Xunit;

namespace Satli.Workflow.Tests;

// The desktop app selects its language once per process, before constructing views.
[CollectionDefinition("UI language", DisableParallelization = true)]
public sealed class UiLanguageCollection;

[Collection("UI language")]
public sealed class UiTextTests
{
    [Theory]
    [InlineData("system", "zh-Hant", "zh-TW")]
    [InlineData(null, "zh-HK", "zh-TW")]
    [InlineData("system", "zh-MO", "zh-TW")]
    [InlineData("system", "zh-Hans-HK", "zh-CN")]
    [InlineData("system", "zh-Hant-CN", "zh-TW")]
    [InlineData("system", "zh-SG", "zh-CN")]
    [InlineData("system", "zh", "zh-CN")]
    [InlineData("system", "ja", "ja-JP")]
    [InlineData("system", "ko-KR", "ko-KR")]
    [InlineData("unknown", "es-MX", "es-ES")]
    [InlineData("system", "fr-FR", "en-US")]
    [InlineData("es-es", "zh-TW", "es-ES")]
    public void PreferenceOverridesWindowsAndScriptsOverrideRegions(string? preference, string system, string expected)
    {
        Assert.Equal(expected, UiText.Resolve(preference, CultureInfo.GetCultureInfo(system)).Name);
    }

    [Theory]
    [InlineData("zh-CN", "界面语言")]
    [InlineData("zh-TW", "介面語言")]
    [InlineData("en-US", "Display language")]
    [InlineData("es-ES", "Idioma de la interfaz")]
    [InlineData("ja-JP", "表示言語")]
    [InlineData("ko-KR", "표시 언어")]
    public void DisplayLanguageAndElapsedTimeUseTheSelectedResources(string language, string label)
    {
        var previous = UiText.LanguageTag;
        try
        {
            UiText.Initialize(language);
            Assert.Equal(label, UiText.Get("AppLanguage"));
            var names = AiProvider.All.Select(AiProviderText.Name).ToArray();
            Assert.Distinct(names);
            Assert.DoesNotContain(names, name => name.StartsWith("AiName", StringComparison.Ordinal));
            Assert.DoesNotContain(AiProvider.All.Select(AiProviderText.Hint),
                hint => hint.StartsWith("AiHint", StringComparison.Ordinal));
            Assert.Contains("00:00", UiText.FormatElapsed(TimeSpan.Zero));
            Assert.Contains("01:03", UiText.FormatElapsed(TimeSpan.FromSeconds(63)));
            Assert.Contains("59:59", UiText.FormatElapsed(TimeSpan.FromSeconds(3599)));
        }
        finally
        {
            UiText.Initialize(previous);
        }
    }

    [Fact]
    public void AllSelectableLanguagesShipCompleteResourcesWithMatchingArguments()
    {
        var manager = new ResourceManager("Satli_Gui.Localization.Strings", typeof(UiText).Assembly);
        var baseline = Read(CultureInfo.InvariantCulture);
        foreach (var stage in Enum.GetValues<AiStreamStage>())
            Assert.True(baseline.ContainsKey($"AiStage{stage}"), $"Missing AI progress text for {stage}");

        foreach (var option in UiText.GetLanguageOptions())
        {
            if (option.Code is UiText.SystemLanguage or UiText.SimplifiedChinese) continue;
            var localized = Read(CultureInfo.GetCultureInfo(option.Code));
            Assert.Equal(baseline.Keys.Order(), localized.Keys.Order());
            foreach (var (key, text) in baseline)
            {
                var translation = localized[key];
                Assert.False(string.IsNullOrWhiteSpace(translation), $"{option.Code}: {key}");
                Assert.Equal(CompositeFormat.Parse(text).MinimumArgumentCount,
                    CompositeFormat.Parse(translation).MinimumArgumentCount);
                Assert.Equal(Arguments(text), Arguments(translation));
            }
        }

        Dictionary<string, string> Read(CultureInfo culture)
        {
            // A normal GetString lookup would mask missing satellite assemblies and keys.
            var set = manager.GetResourceSet(culture, createIfNotExists: true, tryParents: false);
            Assert.NotNull(set);
            return set.Cast<DictionaryEntry>().ToDictionary(item => (string)item.Key, item => (string)item.Value!);
        }

        static IEnumerable<string> Arguments(string text) =>
            Regex.Matches(text, @"(?<!\{)\{\d+[^}]*\}").Select(match => match.Value).Order();
    }
}
