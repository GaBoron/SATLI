using Satli.Core.TranslationProjects;

namespace Satli_Gui.Localization;

internal static class AiProviderText
{
    // Product names without a translated region or plan are identical in all languages.
    public static string Name(AiProvider provider) => provider.Id switch
    {
        AiProviderId.Copilot => "GitHub Copilot · CLI",
        AiProviderId.Responses => "OpenAI · Responses",
        AiProviderId.ChatCompletions => "OpenAI · Chat Completions",
        AiProviderId.Anthropic => "Anthropic Claude",
        AiProviderId.Gemini => "Google Gemini",
        AiProviderId.Poe => "Poe",
        AiProviderId.Ollama => "Ollama Cloud",
        AiProviderId.Synthetic => "Synthetic",
        AiProviderId.Chutes => "Chutes",
        AiProviderId.Inference => "Hugging Face Inference",
        AiProviderId.GoChat => "OpenCode Go · Chat",
        AiProviderId.GoResponses => "OpenCode Go · Responses",
        AiProviderId.GoMessages => "OpenCode Go · Messages",
        AiProviderId.DeepSeek => "DeepSeek",
        AiProviderId.Zai => "Z.AI",
        AiProviderId.OpenRouter => "OpenRouter",
        AiProviderId.Grok => "xAI Grok",
        AiProviderId.Mistral => "Mistral AI",
        AiProviderId.Groq => "Groq",
        AiProviderId.Together => "Together AI",
        AiProviderId.Sonar => "Perplexity Sonar",
        AiProviderId.Fireworks => "Fireworks AI",
        AiProviderId.Cerebras => "Cerebras",
        AiProviderId.Nim => "NVIDIA NIM",
        AiProviderId.Cohere => "Cohere",
        _ => UiText.Get($"AiName{provider.Id}"),
    };

    public static string Hint(AiProvider provider) => provider.Id switch
    {
        AiProviderId.Custom => UiText.Get("AiCustomHint"),
        AiProviderId.Plan => UiText.Get("AiHintPlan"),
        AiProviderId.Copilot => UiText.Get("AiHintCopilot"),
        AiProviderId.MiMoChina or AiProviderId.MiMoSingapore or AiProviderId.MiMoAmsterdam =>
            UiText.Get("AiHintMiMo"),
        AiProviderId.MiniMaxChina or AiProviderId.MiniMaxGlobal => UiText.Get("AiHintMiniMax"),
        AiProviderId.Poe => UiText.Get("AiHintPoe"),
        AiProviderId.Ollama => UiText.Get("AiHintOllama"),
        AiProviderId.Synthetic => UiText.Get("AiHintSynthetic"),
        AiProviderId.NanoSubscription => UiText.Get("AiHintPersonal"),
        AiProviderId.Chutes => UiText.Get("AiHintChutes"),
        AiProviderId.Inference => UiText.Get("AiHintInference"),
        AiProviderId.GoChat => UiText.Format("AiHintGo", "Chat Completions"),
        AiProviderId.GoResponses => UiText.Format("AiHintGo", "Responses"),
        AiProviderId.GoMessages => UiText.Format("AiHintGo", "Messages"),
        AiProviderId.ArkBeijing => UiText.Get("AiHintArk"),
        AiProviderId.Spark => UiText.Get("AiHintSpark"),
        AiProviderId.Sonar => UiText.Get("AiHintSonar"),
        _ => UiText.Get("AiKeyHint"),
    };
}
