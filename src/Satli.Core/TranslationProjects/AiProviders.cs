using System.Collections.Immutable;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace Satli.Core.TranslationProjects;

public sealed record AiModel(string Id, string Name);

public enum AiProviderId
{
    Custom,
    Plan,
    Copilot,
    Responses,
    ChatCompletions,
    Anthropic,
    Gemini,
    MiMoChina,
    MiMoSingapore,
    MiMoAmsterdam,
    MiniMaxChina,
    MiniMaxGlobal,
    Poe,
    Ollama,
    Synthetic,
    NanoSubscription,
    Chutes,
    Inference,
    GoChat,
    GoResponses,
    GoMessages,
    DeepSeek,
    BailianBeijing,
    BailianSingapore,
    Glm,
    Zai,
    KimiChina,
    KimiGlobal,
    MiMo,
    ArkBeijing,
    Hunyuan,
    Qianfan,
    Spark,
    StepFun,
    SiliconFlowChina,
    SiliconFlowGlobal,
    ModelScope,
    OpenRouter,
    Grok,
    Mistral,
    Groq,
    Together,
    Sonar,
    Fireworks,
    Cerebras,
    Nim,
    Cohere,
    NanoApi,
}

/// <summary>All destinations are pinned locally. Model list responses are never used to construct URLs.</summary>
public sealed record AiProvider(AiProviderId Id, string Protocol, string Endpoint, string? ModelsEndpoint,
    string? ModelApi = null)
{
    public const string OpenAiResponses = "https://api.openai.com/v1/responses";
    private const string OpenAiModels = "https://api.openai.com/v1/models";
    private const string GoModels = "https://opencode.ai/inference/go/v1/models";

    public bool IsPlan => Protocol == "openai-plan";
    public bool IsCustom => Endpoint == "";

    public static AiProvider Custom { get; } = new(AiProviderId.Custom, "", "", null);
    public static AiProvider Plan { get; } = new(AiProviderId.Plan, "openai-plan", OpenAiResponses, OpenAiModels);
    public static AiProvider Copilot { get; } = new(AiProviderId.Copilot, "copilot-cli", "copilot.exe", null);
    public static AiProvider Responses { get; } = new(AiProviderId.Responses, "responses", OpenAiResponses, OpenAiModels);
    public static AiProvider ChatCompletions { get; } = Chat(AiProviderId.ChatCompletions, "https://api.openai.com/v1");
    public static AiProvider Anthropic { get; } = new(AiProviderId.Anthropic, "anthropic",
        "https://api.anthropic.com/v1/messages", "https://api.anthropic.com/v1/models");
    public static AiProvider Gemini { get; } = new(AiProviderId.Gemini, "chat",
        "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions",
        "https://generativelanguage.googleapis.com/v1beta/models?pageSize=1000");

    public static ImmutableArray<AiProvider> All { get; } =
    [
        Plan, Copilot,
        Chat(AiProviderId.MiMoChina, "https://token-plan-cn.xiaomimimo.com/v1"),
        Chat(AiProviderId.MiMoSingapore, "https://token-plan-sgp.xiaomimimo.com/v1"),
        Chat(AiProviderId.MiMoAmsterdam, "https://token-plan-ams.xiaomimimo.com/v1"),
        Chat(AiProviderId.MiniMaxChina, "https://api.minimaxi.com/v1"),
        Chat(AiProviderId.MiniMaxGlobal, "https://api.minimax.io/v1"),
        Chat(AiProviderId.Poe, "https://api.poe.com/v1"),
        Chat(AiProviderId.Ollama, "https://ollama.com/v1"),
        Chat(AiProviderId.Synthetic, "https://api.synthetic.new/openai/v1"),
        Chat(AiProviderId.NanoSubscription, "https://api.nano-gpt.com/api/subscription/v1"),
        Chat(AiProviderId.Chutes, "https://llm.chutes.ai/v1"),
        Chat(AiProviderId.Inference, "https://router.huggingface.co/v1"),
        new(AiProviderId.GoChat, "chat", "https://opencode.ai/inference/go/openai/v1/chat/completions",
            GoModels, "chat-completions"),
        new(AiProviderId.GoResponses, "responses", "https://opencode.ai/inference/go/openai/v1/responses",
            GoModels, "responses"),
        new(AiProviderId.GoMessages, "anthropic", "https://opencode.ai/inference/go/anthropic/v1/messages",
            GoModels, "messages"),
        Responses, ChatCompletions, Anthropic, Gemini,
        Chat(AiProviderId.DeepSeek, "https://api.deepseek.com"),
        Chat(AiProviderId.BailianBeijing, "https://dashscope.aliyuncs.com/compatible-mode/v1"),
        Chat(AiProviderId.BailianSingapore, "https://dashscope-intl.aliyuncs.com/compatible-mode/v1"),
        Chat(AiProviderId.Glm, "https://open.bigmodel.cn/api/paas/v4"),
        Chat(AiProviderId.Zai, "https://api.z.ai/api/paas/v4"),
        Chat(AiProviderId.KimiChina, "https://api.moonshot.cn/v1"),
        Chat(AiProviderId.KimiGlobal, "https://api.moonshot.ai/v1"),
        Chat(AiProviderId.MiMo, "https://api.xiaomimimo.com/v1"),
        Chat(AiProviderId.ArkBeijing, "https://ark.cn-beijing.volces.com/api/v3"),
        Chat(AiProviderId.Hunyuan, "https://api.hunyuan.cloud.tencent.com/v1"),
        Chat(AiProviderId.Qianfan, "https://qianfan.baidubce.com/v2"),
        Chat(AiProviderId.Spark, "https://spark-api-open.xf-yun.com/v1"),
        Chat(AiProviderId.StepFun, "https://api.stepfun.com/v1"),
        Chat(AiProviderId.SiliconFlowChina, "https://api.siliconflow.cn/v1"),
        Chat(AiProviderId.SiliconFlowGlobal, "https://api.siliconflow.com/v1"),
        Chat(AiProviderId.ModelScope, "https://api-inference.modelscope.cn/v1"),
        Chat(AiProviderId.OpenRouter, "https://openrouter.ai/api/v1"),
        new(AiProviderId.Grok, "responses", "https://api.x.ai/v1/responses", "https://api.x.ai/v1/models"),
        Chat(AiProviderId.Mistral, "https://api.mistral.ai/v1"),
        Chat(AiProviderId.Groq, "https://api.groq.com/openai/v1"),
        Chat(AiProviderId.Together, "https://api.together.ai/v1"),
        new(AiProviderId.Sonar, "chat", "https://api.perplexity.ai/chat/completions", null),
        Chat(AiProviderId.Fireworks, "https://api.fireworks.ai/inference/v1"),
        Chat(AiProviderId.Cerebras, "https://api.cerebras.ai/v1"),
        Chat(AiProviderId.Nim, "https://integrate.api.nvidia.com/v1"),
        Chat(AiProviderId.Cohere, "https://api.cohere.ai/compatibility/v1"),
        Chat(AiProviderId.NanoApi, "https://api.nano-gpt.com/api/v1"),
        Custom,
    ];

    private static AiProvider Chat(AiProviderId id, string root) =>
        new(id, "chat", root + "/chat/completions", root + "/models");

    public static AiProvider Find(string protocol, string endpoint) =>
        protocol == Copilot.Protocol ? Copilot : All.FirstOrDefault(p => p.Protocol == protocol && p.Endpoint == endpoint) ?? Custom;

    internal static void Authenticate(HttpRequestMessage request, string protocol, string key)
    {
        if (protocol == "anthropic")
        {
            request.Headers.Add("x-api-key", key);
            request.Headers.Add("anthropic-version", "2023-06-01");
        }
        else request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
    }

    public async Task<IReadOnlyList<AiModel>> ListModelsAsync(HttpClient client, string key, CancellationToken token)
    {
        if (ModelsEndpoint is null || !All.Contains(this) || string.IsNullOrWhiteSpace(key))
            throw new UsageException("请先登录或填写所选服务的 API 密钥。");
        using var request = new HttpRequestMessage(HttpMethod.Get, ModelsEndpoint);
        if (this == Gemini) request.Headers.Add("x-goog-api-key", key);
        else Authenticate(request, ModelApi is null ? Protocol : "chat", key);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        var root = JsonNode.Parse(await SteamPublicAchievements.ReadLimitedAsync(response, 8 * 1024 * 1024, token));
        if (root?[IsPlan || this == Gemini ? "models" : "data"] is not JsonArray models)
            throw new IntegrityException("服务未返回可用模型列表。");

        var result = new List<AiModel>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var model in models.OfType<JsonObject>())
        {
            if (IsPlan && model["visibility"]?.ToString() != "list") continue;
            if (ModelApi is not null && model["api"]?[ModelApi] is null) continue;
            if (this == Gemini && (model["supportedGenerationMethods"] is not JsonArray methods
                || !methods.Any(method => method?.ToString() == "generateContent"))) continue;
            var id = this == Gemini ? model["name"]?.GetValue<string>().Split('/').Last()
                : model[IsPlan ? "slug" : "id"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(id) || id.Length > 256 || id.Any(char.IsControl) || !seen.Add(id)) continue;
            var name = model[this == Gemini ? "displayName" : "display_name"]?.ToString();
            result.Add(new(id, name is { Length: > 0 and <= 256 } && !name.Any(char.IsControl) && name != id
                ? $"{name} ({id})" : id));
        }
        return result;
    }
}
