using System.Text.Json;
using Satli.Core.FileSystem;
using Satli_Gui.Localization;
using Satli_Gui.Services;
using Xunit;

namespace Satli.Workflow.Tests;

public sealed class PrivacyPolicyTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("satli-consent-");

    public void Dispose()
    {
        if (_root.Parent?.FullName != Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())))
            throw new InvalidOperationException("Unexpected privacy test directory");
        RecycleBin.DirectoryIfExists(_root.FullName);
    }

    [Fact]
    public void EveryInterfaceLanguageHasAnOfflinePolicyWithTheCurrentRevision()
    {
        Assert.Equal("zh-CN", PrivacyPolicy.LanguageFor("zh-TW"));
        Assert.Equal("en-US", PrivacyPolicy.LanguageFor("ja-JP"));
        var languages = UiText.GetLanguageOptions().Select(item => PrivacyPolicy.LanguageFor(item.Code)).Distinct();
        Assert.Equal(new[] { "en-US", "zh-CN" }, languages.Order());
        foreach (var language in languages)
        {
            var document = PrivacyPolicy.Read(language);
            Assert.Contains(PrivacyPolicy.Revision, document);
            Assert.Contains("SATLI.support@proton.me", document);
            var parts = document.Split("\n\n");
            Assert.Equal("# " + PrivacyPolicy.Label("PrivacyTitle", language), parts[0]);
            Assert.Equal(language == "zh-CN" ? "同意并继续" : "Agree and continue", PrivacyPolicy.Label("PrivacyAccept", language));
            Assert.All(parts, part => Assert.DoesNotContain("\n", part));
            Assert.Contains(parts, part => part.StartsWith("## ", StringComparison.Ordinal));
            Assert.Contains(PrivacyPolicy.Label("PrivacyWithdraw", language), document);
        }
    }

    [Fact]
    public void OnlyACurrentCompleteReceiptSurvivesRestartAndWithdrawalRevokesIt()
    {
        var policy = new PrivacyPolicy(_root.FullName);
        Assert.False(policy.IsAccepted());
        Assert.Empty(_root.GetFiles());
        policy.Accept();
        var receipt = Assert.Single(_root.GetFiles());
        Assert.True(new PrivacyPolicy(_root.FullName).IsAccepted());
        var contents = File.ReadAllText(receipt.FullName);
        File.WriteAllText(receipt.FullName, contents.Replace(PrivacyPolicy.Revision, "2000-01-01"));
        Assert.False(policy.IsAccepted());
        File.WriteAllText(receipt.FullName, PrivacyPolicy.Revision);
        Assert.False(policy.IsAccepted());
        policy.Accept();
        policy.Withdraw();
        Assert.False(new PrivacyPolicy(_root.FullName).IsAccepted());
    }

    [Fact]
    public void OfflineChoicePreservesOtherSettingsAndDoesNotGrantConsent()
    {
        var path = Path.Combine(_root.FullName, "gui-settings.json");
        var startup = new StartupPreferences(path);
        Assert.Equal(UiText.SystemLanguage, startup.ReadUiLanguage());
        Assert.False(File.Exists(path));
        startup.EnableOffline();
        using var fresh = JsonDocument.Parse(File.ReadAllText(path));
        Assert.True(fresh.RootElement.GetProperty("Offline").GetBoolean());
        File.WriteAllText(path, """{"UiLanguage":"en-US","Offline":false,"Unknown":{"Value":23}}""");
        startup.EnableOffline();
        Assert.Equal("en-US", startup.ReadUiLanguage());
        using var result = JsonDocument.Parse(File.ReadAllText(path));
        Assert.True(result.RootElement.GetProperty("Offline").GetBoolean());
        Assert.Equal(23, result.RootElement.GetProperty("Unknown").GetProperty("Value").GetInt32());
        Assert.False(new PrivacyPolicy(_root.FullName).IsAccepted());
    }

    [Fact]
    public void UnreadableSettingsAreNeverReplacedDuringConsent()
    {
        var path = Path.Combine(_root.FullName, "gui-settings.json");
        File.WriteAllText(path, "{");
        var startup = new StartupPreferences(path);
        Assert.Equal(UiText.SystemLanguage, startup.ReadUiLanguage());
        Assert.ThrowsAny<JsonException>(startup.EnableOffline);
        Assert.Equal("{", File.ReadAllText(path));
    }
}
