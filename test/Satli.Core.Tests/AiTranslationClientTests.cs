using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Satli.Core.Formats;
using Satli.Core.TranslationProjects;
using Xunit;

namespace Satli.Core.Tests;

public sealed class AiTranslationClientTests
{
    private const string Answer = """{"target_language":"schinese","rows":[{"api_name":"ONE","name":"第一个","description":""}]}""";
    private static readonly AchievementPreviewRow[] Rows =
    [
        new(1, "ONE", new Dictionary<string, AchievementTranslation> { ["english"] = new("First", "") }),
    ];

    private static Task<AiTranslationResult> Translate(AiTranslationClient client, AiProvider provider) =>
        client.TranslateAsync(new(provider.Protocol, provider.Endpoint, "model"), "only-api", "1", "Game",
            "schinese", Rows, null, CancellationToken.None);

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> handle) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            => Task.FromResult(handle(request));
    }

    private static HttpResponseMessage Reply(string text, string type = "application/json") =>
        new(HttpStatusCode.OK) { Content = new StringContent(text, Encoding.UTF8, type) };

    [Fact]
    public async Task PresetsAreUniqueAndRouteCredentialsOnlyToTheirOwnService()
    {
        foreach (var provider in AiProvider.All.Where(p => !p.IsCustom && p != AiProvider.Copilot))
        {
            Assert.Same(provider, AiProvider.Find(provider.Protocol, provider.Endpoint));
            var endpoint = new Uri(provider.Endpoint);
            AiTranslationClient.ValidateOptions(new(provider.Protocol, provider.Endpoint, "model"), "key");
            if (provider.ModelsEndpoint is null) continue;
            var models = new Uri(provider.ModelsEndpoint!);
            Assert.Equal("https", models.Scheme);
            Assert.Equal(endpoint.Authority, models.Authority);
            using var http = new HttpClient(new Handler(request =>
            {
                Assert.Equal(models, request.RequestUri);
                if (provider == AiProvider.Gemini)
                {
                    Assert.Equal("key", Assert.Single(request.Headers.GetValues("x-goog-api-key")));
                    return Reply("""
                        {"models":[{"name":"models/other","supportedGenerationMethods":["embedContent"]},
                            {"name":"models/one","supportedGenerationMethods":["generateContent"]}]}
                        """);
                }
                if (provider == AiProvider.Anthropic)
                    Assert.Equal("key", Assert.Single(request.Headers.GetValues("x-api-key")));
                else Assert.Equal("Bearer key", request.Headers.Authorization!.ToString());
                return Reply("""
                    {"data":[{"id":"one","api":{"chat-completions":{},"responses":{},"messages":{}}},
                             {"id":"two","api":{"embeddings":{}}}],
                     "models":[{"visibility":"hide","slug":"hide"},{"visibility":"list","slug":"one","display_name":"Visible"}]}
                    """);
            }));
            var items = await provider.ListModelsAsync(http, "key", default);
            Assert.Equal("one", items.First().Id);
            Assert.Equal(provider.IsPlan || provider == AiProvider.Gemini || provider.ModelApi is not null ? 1 : 2, items.Count);
        }
    }

    [Fact]
    public void CopilotRequiresStandaloneExecutableAndSingleModelIdentifier()
    {
        var options = new AiTranslationOptions("copilot-cli", @"C:\Tools\copilot.exe", "auto");
        AiTranslationClient.ValidateOptions(options, "");
        Assert.Throws<UsageException>(() => AiTranslationClient.ValidateOptions(options with { Endpoint = "copilot.exe" }, ""));
        Assert.Throws<UsageException>(() => AiTranslationClient.ValidateOptions(options with { Model = "auto --allow-all" }, ""));
    }

    [Fact]
    public async Task PlanCannotBeRedirectedToCustomAddressOrDowngradedToAnApiKey()
    {
        var attempts = 0;
        using var http = new HttpClient(new Handler(request =>
        {
            attempts++;
            Assert.Equal(AiProvider.OpenAiResponses, request.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer plan-token", request.Headers.Authorization!.ToString());
            var body = JsonNode.Parse(request.Content!.ReadAsStringAsync().GetAwaiter().GetResult())!;
            Assert.True(body["stream"]!.GetValue<bool>());
            Assert.False(body["store"]!.GetValue<bool>());
            Assert.Null(body["max_output_tokens"]);
            Assert.Equal("user", body["input"]![0]!["role"]!.GetValue<string>());
            if (attempts == 1) return new(HttpStatusCode.BadRequest);
            Assert.Null(body["text"]);
            var message = new { type = "message", content = new[] { new { type = "output_text", text = Answer } } };
            var done = JsonSerializer.Serialize(new { type = "response.completed", response = new { output = new[] { message } } });
            return Reply($"data: {done}\n\n", "text/event-stream");
        }));
        var client = new AiTranslationClient(http, _ => Task.FromResult("plan-token"));
        await Assert.ThrowsAsync<UsageException>(() => Translate(client, AiProvider.Plan with { Endpoint = "https://example.org/" }));
        var result = await Translate(client, AiProvider.Plan);
        Assert.Equal("第一个", result.Translations["ONE"].Name);
        Assert.Equal(2, attempts);
    }

    [Fact]
    public async Task PlanRejectsTruncatedStreamEvenWhenItContainsValidText()
    {
        var delta = JsonSerializer.Serialize(new { type = "response.output_text.delta", delta = Answer });
        using var http = new HttpClient(new Handler(_ => Reply($"data: {delta}\n\ndata: [DONE]\n\n", "text/event-stream")));
        var result = await Translate(new AiTranslationClient(http, _ => Task.FromResult("token")), AiProvider.Plan);
        Assert.Empty(result.Translations);
        Assert.Contains("ONE", result.Errors.Keys);
    }

    [Fact]
    public async Task QuotaExhaustionStopsPendingBatchesWithoutEchoingProviderData()
    {
        var calls = 0;
        using var http = new HttpClient(new Handler(_ =>
        {
            calls++;
            return new(HttpStatusCode.TooManyRequests) { Content = new StringContent("PRIVATE") };
        }));
        var rows = Enumerable.Range(0, 41).Select(i => Rows[0] with { ApiName = $"ID{i}" }).ToArray();
        var client = new AiTranslationClient(http, _ => Task.FromResult("token"));
        var result = await client.TranslateAsync(new(AiProvider.Plan.Protocol, AiProvider.Plan.Endpoint, "test"),
            "", "1", "Game", "schinese", rows, null, default);
        Assert.Equal(1, calls);
        Assert.Equal(rows.Length, result.Errors.Count);
        Assert.All(result.Errors.Values, error => Assert.DoesNotContain("PRIVATE", error));
    }

    [Fact]
    public async Task CompatibleChatFallsBackToJsonObjectAndValidatesFencedText()
    {
        var calls = 0;
        using var http = new HttpClient(new Handler(request =>
        {
            var body = JsonNode.Parse(request.Content!.ReadAsStringAsync().GetAwaiter().GetResult())!;
            Assert.Equal("Bearer only-api", request.Headers.Authorization!.ToString());
            Assert.Equal(++calls == 1 ? "json_schema" : "json_object", body["response_format"]!["type"]!.GetValue<string>());
            if (calls == 1) return new(HttpStatusCode.BadRequest);
            var choice = new { message = new { content = $"<think>ignored</think>\n```json\n{Answer}\n```" }, finish_reason = "stop" };
            return Reply(JsonSerializer.Serialize(new { choices = new[] { choice } }));
        }));
        var result = await Translate(new(http), AiProvider.ChatCompletions);
        Assert.Equal("第一个", result.Translations["ONE"].Name);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task MessagesUsesProviderHeadersAndToolResult()
    {
        using var http = new HttpClient(new Handler(request =>
        {
            Assert.Null(request.Headers.Authorization);
            Assert.Equal("only-api", Assert.Single(request.Headers.GetValues("x-api-key")));
            var tool = new { type = "tool_use", name = "submit_translations", input = JsonNode.Parse(Answer) };
            return Reply(JsonSerializer.Serialize(new { content = new[] { tool }, stop_reason = "tool_use" }));
        }));
        var result = await Translate(new(http), AiProvider.Anthropic);
        Assert.Equal("第一个", result.Translations["ONE"].Name);
    }

    [Fact]
    public void ManualPromptsAreBatchedAndRejectOtherBatchesOrTrailingProse()
    {
        var rows = Enumerable.Range(0, 21).Select(i => Rows[0] with { ApiName = $"ID{i}" }).ToArray();
        var batches = AiTranslationClient.PrepareBatches("1", "游戏名", "schinese", rows).ToArray();
        Assert.Equal(2, batches.Length);
        Assert.Contains("游戏名", AiTranslationClient.ChatPrompt(batches[0]));
        Assert.DoesNotContain("ID20", AiTranslationClient.ChatPrompt(batches[0]));
        Assert.Contains("ID20", AiTranslationClient.ChatPrompt(batches[1]));
        Assert.Throws<IntegrityException>(() => AiTranslationClient.Parse(Answer, "schinese", batches[1].Rows));
        Assert.Throws<IntegrityException>(() => AiTranslationClient.Parse(Answer.Replace("ONE", "ID20"), "english", batches[1].Rows));
        Assert.ThrowsAny<JsonException>(() => AiTranslationClient.Parse(Answer + "\nextra", "schinese", Rows));
    }
}
