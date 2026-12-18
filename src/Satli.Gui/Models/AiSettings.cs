using Satli.Core.TranslationProjects;

namespace Satli_Gui.Models;

// Keep the active profile at the original JSON level for existing installations.
public sealed class AiSettings : AiProfile
{
    public Dictionary<string, AiProfile> OtherProviders { get; set; } = new();
}

public class AiProfile
{
    public string Protocol { get; set; } = "responses";
    public string Endpoint { get; set; } = AiProvider.OpenAiResponses;
    public string Model { get; set; } = "";
    public string ProtectedApiKey { get; set; } = "";
    public string AccountId { get; set; } = "";
    public bool StructuredOutput { get; set; } = true;
    public bool WebSearch { get; set; }
}
