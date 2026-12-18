using System.Collections.Immutable;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace Satli.Core.TranslationProjects;

public sealed record AiModel(string Id, string Name);

/// <summary>All destinations are pinned locally. Model list responses are never used to construct URLs.</summary>
public sealed record AiProvider(string Name, string Protocol, string Endpoint, string? ModelsEndpoint,
    string Hint = "", string? ModelApi = null)
{
    public const string OpenAiResponses = "https://api.openai.com/v1/responses";
    private const string OpenAiModels = "https://api.openai.com/v1/models";
    private const string GoModels = "https://opencode.ai/inference/go/v1/models";
    private const string MiMoPlan = "使用对应区域的 MiMo Token Plan 密钥，请先确认套餐支持当前用途。";
    private const string MiniMaxKey = "订阅密钥使用套餐额度，普通 API 密钥按量付费。请核对密钥类型和可用模型。";
    public bool IsPlan => Protocol == "openai-plan";
    public bool IsCustom => Endpoint == "";

    public static AiProvider Custom { get; } = new("自定义兼容接口", "", "", null);
    public static AiProvider Plan { get; } = new("ChatGPT 订阅", "openai-plan", OpenAiResponses, OpenAiModels,
        "使用已授权的 ChatGPT 套餐或点数。请登录后选择此账户可用的模型。");
    public static AiProvider Copilot { get; } = new("GitHub Copilot · CLI", "copilot-cli", "copilot.exe", null,
        "请先安装独立版 GitHub Copilot CLI 并登录。核对下方程序路径，仅使用可信的本机客户端。使用 CLI 自身的账户和网络设置，可能保留本地会话。模型可填 auto。");
    public static AiProvider Responses { get; } = new("OpenAI · Responses", "responses", OpenAiResponses, OpenAiModels);
    public static AiProvider ChatCompletions { get; } = Chat("OpenAI · Chat Completions", "https://api.openai.com/v1");
    public static AiProvider Anthropic { get; } = new("Anthropic Claude", "anthropic",
        "https://api.anthropic.com/v1/messages", "https://api.anthropic.com/v1/models");
    public static AiProvider Gemini { get; } = new("Google Gemini", "chat",
        "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions",
        "https://generativelanguage.googleapis.com/v1beta/models?pageSize=1000");

    public static ImmutableArray<AiProvider> All { get; } =
    [
        Plan, Copilot,
        Chat("小米 MiMo Token Plan · 中国", "https://token-plan-cn.xiaomimimo.com/v1", MiMoPlan),
        Chat("小米 MiMo Token Plan · 新加坡", "https://token-plan-sgp.xiaomimimo.com/v1", MiMoPlan),
        Chat("小米 MiMo Token Plan · 阿姆斯特丹", "https://token-plan-ams.xiaomimimo.com/v1", MiMoPlan),
        Chat("MiniMax · 国内", "https://api.minimaxi.com/v1", MiniMaxKey),
        Chat("MiniMax · 国际", "https://api.minimax.io/v1", MiniMaxKey),
        Chat("Poe", "https://api.poe.com/v1", "可使用 Poe 订阅点数。请选用支持文本对话的机器人。"),
        Chat("Ollama Cloud", "https://ollama.com/v1", "使用 Ollama 云端账户的模型额度。"),
        Chat("Synthetic", "https://api.synthetic.new/openai/v1", "请核对所选模型是否包含在订阅内。"),
        Chat("NanoGPT · 订阅专用", "https://api.nano-gpt.com/api/subscription/v1", "仅限订阅内的个人非商业使用。"),
        Chat("Chutes", "https://llm.chutes.ai/v1", "订阅仅限个人交互及低频 API 使用，请留意套餐限制。"),
        Chat("Hugging Face Inference", "https://router.huggingface.co/v1", "可使用账户的推理额度，超出后可能另行收费。"),
        new("OpenCode Go · Chat", "chat", "https://opencode.ai/inference/go/openai/v1/chat/completions",
            GoModels, "使用 Go 套餐密钥，限 Chat Completions 模型。", "chat-completions"),
        new("OpenCode Go · Responses", "responses", "https://opencode.ai/inference/go/openai/v1/responses",
            GoModels, "使用 Go 套餐密钥，限 Responses 模型。", "responses"),
        new("OpenCode Go · Messages", "anthropic", "https://opencode.ai/inference/go/anthropic/v1/messages",
            GoModels, "使用 Go 套餐密钥，限 Messages 模型。", "messages"),
        Responses, ChatCompletions, Anthropic, Gemini,
        Chat("DeepSeek", "https://api.deepseek.com"),
        Chat("阿里云百炼 · 北京", "https://dashscope.aliyuncs.com/compatible-mode/v1"),
        Chat("阿里云百炼 · 新加坡", "https://dashscope-intl.aliyuncs.com/compatible-mode/v1"),
        Chat("智谱 GLM", "https://open.bigmodel.cn/api/paas/v4"),
        Chat("Z.AI", "https://api.z.ai/api/paas/v4"),
        Chat("Kimi · 国内", "https://api.moonshot.cn/v1"),
        Chat("Kimi · 国际", "https://api.moonshot.ai/v1"),
        Chat("小米 MiMo", "https://api.xiaomimimo.com/v1"),
        Chat("火山方舟 · 北京", "https://ark.cn-beijing.volces.com/api/v3", "可填写已开通的模型 ID 或推理接入点 ID。"),
        Chat("腾讯混元", "https://api.hunyuan.cloud.tencent.com/v1"),
        Chat("百度千帆", "https://qianfan.baidubce.com/v2"),
        Chat("讯飞星火 · v1", "https://spark-api-open.xf-yun.com/v1", "填写服务控制台的 API Password 和模型 ID。"),
        Chat("阶跃星辰", "https://api.stepfun.com/v1"),
        Chat("硅基流动", "https://api.siliconflow.cn/v1"),
        Chat("SiliconFlow · 国际", "https://api.siliconflow.com/v1"),
        Chat("魔搭 ModelScope", "https://api-inference.modelscope.cn/v1"),
        Chat("OpenRouter", "https://openrouter.ai/api/v1"),
        new("xAI Grok", "responses", "https://api.x.ai/v1/responses", "https://api.x.ai/v1/models"),
        Chat("Mistral AI", "https://api.mistral.ai/v1"),
        Chat("Groq", "https://api.groq.com/openai/v1"),
        Chat("Together AI", "https://api.together.ai/v1"),
        new("Perplexity Sonar", "chat", "https://api.perplexity.ai/chat/completions", null,
            "请填写 Sonar 模型 ID。此服务可能自行联网检索，不受下方联网选项控制。"),
        Chat("Fireworks AI", "https://api.fireworks.ai/inference/v1"),
        Chat("Cerebras", "https://api.cerebras.ai/v1"),
        Chat("NVIDIA NIM", "https://integrate.api.nvidia.com/v1"),
        Chat("Cohere", "https://api.cohere.ai/compatibility/v1"),
        Chat("NanoGPT · 通用 API", "https://api.nano-gpt.com/api/v1"),
        Custom,
    ];

    private static AiProvider Chat(string name, string root, string hint = "") =>
        new(name, "chat", root + "/chat/completions", root + "/models", hint);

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
