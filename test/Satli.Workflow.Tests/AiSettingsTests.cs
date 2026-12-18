using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Satli.Core;
using Satli.Core.FileSystem;
using Satli.Core.TranslationProjects;
using Satli_Gui.Models;
using Satli_Gui.Services;
using Xunit;

namespace Satli.Workflow.Tests;

public sealed class AiSettingsTests
{
    [Fact]
    public void ExistingKeySurvivesSwitchAndCannotCrossProtocolOrDestination()
    {
        var old = JsonSerializer.Deserialize<AiSettings>("""{"Model":"original"}""")!;
        old.ProtectedApiKey = ProtectedDataMigration.Protect("legacy-secret", "SATLI.AiApiKey.v1"u8.ToArray());
        var plan = AiTranslationSettings.Select(old, AiProvider.Plan);
        Assert.Empty(AiTranslationSettings.Key(plan));
        var active = AiTranslationSettings.Activate(old, plan, "");
        Assert.Empty(active.ProtectedApiKey);
        var custom = new AiProfile { Protocol = "chat", Endpoint = "https://example.org/test" };
        active = AiTranslationSettings.Activate(active, custom, "custom-secret");
        var serialized = JsonSerializer.Serialize(active);
        Assert.DoesNotContain("secret", serialized);
        active = JsonSerializer.Deserialize<AiSettings>(serialized)!;
        Assert.Equal("custom-secret", AiTranslationSettings.Key(active));
        var modified = JsonSerializer.Deserialize<AiSettings>(serialized)!;
        modified.Endpoint = "https://example.net/other";
        Assert.Empty(AiTranslationSettings.Key(modified));
        var restored = AiTranslationSettings.Select(active, AiProvider.Responses);
        Assert.Equal("original", restored.Model);
        Assert.Equal("legacy-secret", AiTranslationSettings.Key(restored));
        custom.Protocol = "anthropic";
        Assert.Empty(AiTranslationSettings.Activate(active, custom, "").ProtectedApiKey);
        custom.Protocol = "chat";
        custom.Endpoint += "/other";
        Assert.Empty(AiTranslationSettings.Activate(active, custom, "").ProtectedApiKey);
        var cleared = AiTranslationSettings.Activate(active, restored, "", clear: true);
        Assert.Empty(cleared.ProtectedApiKey);
        Assert.Equal("custom-secret", AiTranslationSettings.Key(AiTranslationSettings.Select(cleared, AiProvider.Custom)));
    }

    [Fact]
    public async Task SignInRefreshAndSignOutKeepOnlyTheRegistrationAndHost()
    {
        var folder = Directory.CreateTempSubdirectory("satli-plan-");
        try
        {
            using var stub = new SignInStub();
            using var http = new HttpClient(stub);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var file = Path.Combine(folder.FullName, "account.dat");
            var store = new OpenAiPlanAccounts(file);
            var result = await store.SignInAsync(http, null, stub.LaunchAsync, timeout.Token);
            Assert.True(result.First);
            Assert.DoesNotContain("secret", await File.ReadAllTextAsync(file));
            var host = stub.Host;
            store = new OpenAiPlanAccounts(file);
            var calls = Enumerable.Range(0, 4).Select(_ => store.AccessAsync(http, result.Id, timeout.Token));
            Assert.All(await Task.WhenAll(calls), value => Assert.Equal("new-access", value));
            Assert.Equal(1, stub.Refreshes);
            Assert.True(await store.SignOutAsync(http, result.Id, timeout.Token));
            Assert.False(Assert.Single(await store.ListAsync(timeout.Token)).SignedIn);
            await Assert.ThrowsAsync<UsageException>(() => store.AccessAsync(http, result.Id, timeout.Token));
            var again = await store.SignInAsync(http, result.Id, stub.LaunchAsync, timeout.Token);
            Assert.False(again.First);
            Assert.Equal("issued-client", stub.RequestedClient);
            Assert.Equal(host, stub.Host);
        }
        finally { RecycleBin.DirectoryIfExists(folder.FullName); }
    }

    [Theory]
    [InlineData("nonce")]
    [InlineData("scope")]
    [InlineData("audience")]
    [InlineData("subject")]
    [InlineData("client")]
    [InlineData("signature")]
    public async Task RejectsInvalidRegistration(string error)
    {
        using var stub = new SignInStub { Error = error };
        using var http = new HttpClient(stub);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var previous = new PlanRegistration("id", "issued-client", "person", "", null);
        await Assert.ThrowsAnyAsync<SatliException>(() => new OpenAiPlanAuthorization(http)
            .AuthorizeAsync($"urn:uuid:{Guid.NewGuid()}", previous, stub.LaunchAsync, timeout.Token));
    }

    private sealed class SignInStub : HttpMessageHandler
    {
        private readonly RSA _rsa = RSA.Create(2048);
        private string _nonce = "";
        private string _challenge = "";
        private string _redirect = "";
        public string? Error { get; init; }
        public string? Host { get; private set; }
        public string? RequestedClient { get; private set; }
        public int Refreshes { get; private set; }

        public Task<bool> LaunchAsync(Uri uri)
        {
            Assert.Equal("https://auth.openai.com/api/accounts/authorize", uri.GetLeftPart(UriPartial.Path));
            var fields = HttpUtility.ParseQueryString(uri.Query);
            Assert.Equal("S256", fields["code_challenge_method"]);
            Host = fields["ext_agent_host_id"];
            Assert.StartsWith("urn:uuid:", Host);
            RequestedClient = fields["client_id"];
            _challenge = fields["code_challenge"]!;
            _redirect = fields["redirect_uri"]!;
            _nonce = fields["nonce"]!;
            Assert.StartsWith("http://127.0.0.1:", _redirect);
            var client = Error == "client" ? "different-client" : "issued-client";
            var callback = $"{_redirect}?code=code&state={fields["state"]}&client_id={client}";
            _ = Task.Run(async () =>
            {
                using var local = new HttpClient(new HttpClientHandler { UseProxy = false });
                await local.GetStringAsync(callback);
            });
            return Task.FromResult(true);
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.Equal("https://auth.openai.com", request.RequestUri!.GetLeftPart(UriPartial.Authority));
            var fields = HttpUtility.ParseQueryString(request.Content is null ? "" : await request.Content.ReadAsStringAsync(token));
            switch (request.RequestUri.AbsolutePath)
            {
                case "/.well-known/jwks.json":
                    var key = _rsa.ExportParameters(false);
                    return Json(new { keys = new[] { new { kty = "RSA", use = "sig", kid = "demo",
                        n = Base64UrlEncoder.Encode(key.Modulus!), e = Base64UrlEncoder.Encode(key.Exponent!) } } });
                case "/.well-known/openid-configuration":
                    return Json(new { issuer = "https://auth.openai.com",
                        revocation_endpoint = "https://auth.openai.com/api/accounts/oauth/revoke" });
                case "/api/accounts/oauth/revoke":
                    Assert.Equal("new-refresh", fields["token"]);
                    return new(HttpStatusCode.OK);
            }
            Assert.Equal("/api/accounts/oauth/token", request.RequestUri.AbsolutePath);
            Assert.Equal("issued-client", fields["client_id"]);
            Assert.Equal("https://api.openai.com/v1", fields["resource"]);
            if (fields["grant_type"] == "refresh_token")
            {
                Assert.Equal("secret-refresh", fields["refresh_token"]);
                Refreshes++;
                return Json(new { access_token = "new-access", refresh_token = "new-refresh",
                    token_type = "Bearer", expires_in = 3600 });
            }
            Assert.Equal(_redirect, fields["redirect_uri"]);
            Assert.Equal(_challenge, Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(fields["code_verifier"]!))));
            using var other = RSA.Create(2048);
            var identity = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = "https://auth.openai.com", Audience = Error == "audience" ? "wrong" : "issued-client",
                Claims = new Dictionary<string, object>
                {
                    ["sub"] = Error == "subject" ? "other" : "person",
                    ["nonce"] = Error == "nonce" ? "bad" : _nonce, ["email"] = "test@example.org",
                },
                SigningCredentials = new(new RsaSecurityKey(Error == "signature" ? other : _rsa) { KeyId = "demo" },
                    SecurityAlgorithms.RsaSha256),
            });
            return Json(new { access_token = "secret-access", refresh_token = "secret-refresh", id_token = identity,
                scope = Error == "scope" ? "openid" : "openid resource.invoke chatgpt.tokens.use.direct",
                token_type = "Bearer", expires_in = 30 });
        }

        private static HttpResponseMessage Json(object value) => new(HttpStatusCode.OK)
            { Content = new StringContent(JsonSerializer.Serialize(value)) };

        protected override void Dispose(bool disposing)
        {
            if (disposing) _rsa.Dispose();
            base.Dispose(disposing);
        }
    }
}
