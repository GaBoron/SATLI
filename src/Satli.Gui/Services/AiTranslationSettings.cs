using System.Text;
using Satli.Core.TranslationProjects;
using Satli_Gui.Models;

namespace Satli_Gui.Services;

internal static class AiTranslationSettings
{
    private static byte[] Entropy(AiProfile profile) =>
        Encoding.UTF8.GetBytes($"SATLI.AiApiKey.v2|{profile.Protocol}|{profile.Endpoint}");

    public static string Key(AiProfile profile)
    {
        if (profile.Protocol is "openai-plan" or "copilot-cli" || string.IsNullOrEmpty(profile.ProtectedApiKey))
            return "";
        // Legacy keys used a single entropy value. New keys also require the original destination.
        return profile.ProtectedApiKey.StartsWith("v2:", StringComparison.Ordinal)
            ? ProtectedDataMigration.Unprotect(profile.ProtectedApiKey[3..], Entropy(profile)).Value
            : ProtectedDataMigration.Unprotect(profile.ProtectedApiKey, "SATLI.AiApiKey.v1"u8.ToArray()).Value;
    }

    public static AiTranslationOptions Options(AiProfile profile) => new(profile.Protocol,
        profile.Endpoint.Trim(), profile.Model.Trim(), profile.StructuredOutput, profile.WebSearch);

    public static AiTranslationClient Client(HttpClient http, AiProfile profile, OpenAiPlanAccounts accounts) =>
        new(http, token => accounts.AccessAsync(http, profile.AccountId, token));

    private static string Slot(AiProvider provider) => provider.IsCustom ? "custom"
        : $"{provider.Protocol}|{provider.Endpoint}";

    public static AiProfile Select(AiSettings settings, AiProvider provider)
    {
        if (AiProvider.Find(settings.Protocol, settings.Endpoint) == provider) return settings;
        if (settings.OtherProviders?.TryGetValue(Slot(provider), out var saved) == true && saved is not null
            && AiProvider.Find(saved.Protocol, saved.Endpoint) == provider) return saved;
        return provider.IsCustom ? new AiProfile { Endpoint = "" }
            : new AiProfile { Protocol = provider.Protocol, Endpoint = provider.Endpoint };
    }

    public static AiSettings Activate(AiSettings current, AiProfile next, string password, bool clear = false)
    {
        var provider = AiProvider.Find(next.Protocol, next.Endpoint);
        var previous = Select(current, provider);
        var key = "";
        if (!clear && !provider.IsPlan && provider != AiProvider.Copilot)
        {
            if (password.Length > 0) key = "v2:" + ProtectedDataMigration.Protect(password, Entropy(next));
            else if (previous.Protocol == next.Protocol && previous.Endpoint == next.Endpoint)
                key = previous.ProtectedApiKey;
        }
        var others = new Dictionary<string, AiProfile>(current.OtherProviders ?? new());
        var active = AiProvider.Find(current.Protocol, current.Endpoint);
        if (active != provider) others[Slot(active)] = new AiProfile
        {
            Protocol = current.Protocol, Endpoint = current.Endpoint, Model = current.Model,
            AccountId = current.AccountId, ProtectedApiKey = current.ProtectedApiKey,
            StructuredOutput = current.StructuredOutput, WebSearch = current.WebSearch,
        };
        others.Remove(Slot(provider));
        return new AiSettings
        {
            Protocol = next.Protocol, Endpoint = next.Endpoint, Model = next.Model, ProtectedApiKey = key,
            StructuredOutput = next.StructuredOutput && provider != AiProvider.Copilot,
            WebSearch = next.WebSearch && next.Protocol is "openai-plan" or "responses" or "anthropic",
            AccountId = provider.IsPlan ? next.AccountId : "", OtherProviders = others,
        };
    }
}
