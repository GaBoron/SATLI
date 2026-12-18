using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Web;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Satli.Core;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

internal sealed record PlanTokens(string Access, string Refresh, string Identity, string Scope, DateTimeOffset Expires);
internal sealed record PlanRegistration(string Id, string Client, string Subject, string Email, PlanTokens? Tokens);

/// <summary>Public-client OAuth for open-source apps. No browser state or other apps' credentials are read.</summary>
internal sealed class OpenAiPlanAuthorization(HttpClient http)
{
    private const string Issuer = "https://auth.openai.com";
    private const string Resource = "https://api.openai.com/v1";
    private const string Registration = "dynamic_agent_client";
    private const string Permission = "chatgpt.tokens.use.direct";
    private const string Callback = "/auth/callback";

    public async Task<PlanRegistration> AuthorizeAsync(string host, PlanRegistration? existing,
        Func<Uri, Task<bool>> launch, CancellationToken token)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0) { ExclusiveAddressUse = true };
        listener.Start();
        var redirect = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}{Callback}";
        var state = RandomValue();
        var nonce = RandomValue();
        var verifier = RandomValue();
        var query = new Dictionary<string, string>
        {
            ["client_id"] = existing?.Client ?? Registration,
            ["ext_agent_host_id"] = host,
            ["response_type"] = "code",
            ["redirect_uri"] = redirect,
            ["scope"] = $"openid profile email offline_access resource.invoke {Permission}",
            ["resource"] = Resource,
            ["state"] = state,
            ["nonce"] = nonce,
            ["code_challenge_method"] = "S256",
            ["code_challenge"] = Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
        };
        if (existing is null) query["agent_name_hint"] = "SATLI";
        else if (existing.Email.Length > 0) query["login_hint"] = existing.Email;
        using var form = new FormUrlEncodedContent(query);
        var uri = new Uri($"{Issuer}/api/accounts/authorize?{await form.ReadAsStringAsync(token)}");
        if (!await launch(uri)) throw new UsageException(UiText.Get("AiBrowserFailed"));
        var (code, client) = await ReceiveAsync(listener, state, existing?.Client, token);
        listener.Stop();

        var tokens = await ExchangeAsync(new()
        {
            ["client_id"] = client, ["grant_type"] = "authorization_code",
            ["code"] = code, ["code_verifier"] = verifier, ["redirect_uri"] = redirect,
        }, null, token);
        var keys = await ReadAsync(await http.GetAsync(Issuer + "/.well-known/jwks.json",
            HttpCompletionOption.ResponseHeadersRead, token), token);
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(tokens.Identity, new TokenValidationParameters
        {
            ValidIssuer = Issuer, ValidAudience = client,
            IgnoreTrailingSlashWhenValidatingAudience = false,
            ValidateIssuerSigningKey = true, RequireSignedTokens = true, ValidateLifetime = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            IssuerSigningKeys = new JsonWebKeySet(keys.ToJsonString()).GetSigningKeys(),
            ClockSkew = TimeSpan.FromSeconds(30),
        });
        if (!result.IsValid || result.SecurityToken is not JsonWebToken id
            || !id.TryGetPayloadValue<string>("nonce", out var actualNonce) || actualNonce != nonce
            || string.IsNullOrWhiteSpace(id.Subject) || existing is not null && existing.Subject != id.Subject
            || id.Audiences.Skip(1).Any() && !id.TryGetPayloadValue<string>("azp", out _)
            || id.TryGetPayloadValue<string>("azp", out var party) && party != client)
            throw new IntegrityException("账户验证失败。");
        id.TryGetPayloadValue<string>("email", out var email);
        return new(existing?.Id ?? Guid.NewGuid().ToString("N"), client, id.Subject, email ?? "", tokens);
    }

    public Task<PlanTokens> RefreshAsync(PlanRegistration account, CancellationToken token) =>
        ExchangeAsync(new()
        {
            ["grant_type"] = "refresh_token", ["refresh_token"] = account.Tokens!.Refresh,
            ["client_id"] = account.Client,
        }, account.Tokens, token);

    public async Task<bool> RevokeAsync(PlanRegistration account, CancellationToken token)
    {
        try
        {
            var metadata = await ReadAsync(await http.GetAsync(Issuer + "/.well-known/openid-configuration",
                HttpCompletionOption.ResponseHeadersRead, token), token);
            if (metadata["issuer"]?.ToString() != Issuer ||
                metadata["revocation_endpoint"]?.ToString() != Issuer + "/api/accounts/oauth/revoke") return false;
            for (var attempt = 0; attempt < 2; attempt++)
            {
                if (attempt > 0) await Task.Delay(1000, token);
                using var request = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["client_id"] = account.Client, ["token_type_hint"] = "refresh_token",
                    ["token"] = account.Tokens!.Refresh,
                });
                try
                {
                    using var response = await http.PostAsync(Issuer + "/api/accounts/oauth/revoke", request, token);
                    if ((int)response.StatusCode < 500) return response.StatusCode == HttpStatusCode.OK;
                }
                catch (HttpRequestException) when (attempt == 0) { }
            }
        }
        catch (Exception e) when (e is HttpRequestException or IOException or OperationCanceledException
            or JsonException or InvalidOperationException or SatliException) { }
        return false;
    }

    private async Task<PlanTokens> ExchangeAsync(Dictionary<string, string> fields, PlanTokens? previous,
        CancellationToken token)
    {
        fields["resource"] = Resource;
        using var request = new HttpRequestMessage(HttpMethod.Post, Issuer + "/api/accounts/oauth/token")
        {
            Content = new FormUrlEncodedContent(fields),
        };
        var data = await ReadAsync(await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token), token);
        var scope = data["scope"]?.GetValue<string>() ?? previous?.Scope ?? "";
        var access = data["access_token"]?.GetValue<string>();
        var refresh = data["refresh_token"]?.GetValue<string>();
        var identity = previous?.Identity ?? data["id_token"]?.GetValue<string>();
        var seconds = data["expires_in"]?.GetValue<int>() ?? 0;
        if (string.IsNullOrWhiteSpace(access) || string.IsNullOrWhiteSpace(refresh) || string.IsNullOrWhiteSpace(identity)
            || !string.Equals(data["token_type"]?.ToString(), "Bearer", StringComparison.OrdinalIgnoreCase)
            || !scope.Split(' ').Contains(Permission) || seconds <= 0)
            throw new UsageException(UiText.Get("AiSignInAgain"));
        return new(access, refresh, identity, scope, DateTimeOffset.UtcNow.AddSeconds(seconds));
    }

    private static async Task<JsonObject> ReadAsync(HttpResponseMessage response, CancellationToken token)
    {
        using (response)
        {
            response.EnsureSuccessStatusCode();
            await response.Content.LoadIntoBufferAsync(256 * 1024, token);
            return JsonNode.Parse(await response.Content.ReadAsByteArrayAsync(token)) as JsonObject
                ?? throw new IntegrityException("授权响应无效。");
        }
    }

    private static string RandomValue() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

    // Accept only a bounded loopback GET. Ignore unrelated requests (including browser preconnects).
    private static async Task<(string Code, string Client)> ReceiveAsync(TcpListener listener, string state,
        string? existing, CancellationToken token)
    {
        while (true)
        {
            using var connection = await listener.AcceptTcpClientAsync(token);
            using var stream = connection.GetStream();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            var buffer = new byte[16384];
            var count = 0;
            try
            {
                while (count < buffer.Length)
                {
                    var n = await stream.ReadAsync(buffer.AsMemory(count), timeout.Token);
                    if (n == 0) break;
                    count += n;
                    if (buffer.AsSpan(0, count).IndexOf("\r\n\r\n"u8) >= 0) break;
                }
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { continue; }
            catch (IOException) { continue; }
            var lines = Encoding.ASCII.GetString(buffer, 0, count).Split("\r\n");
            var request = lines[0].Split(' ');
            if (request.Length != 3 || request[0] != "GET" || !request[1].StartsWith(Callback + "?", StringComparison.Ordinal)
                || !lines.Contains($"Host: {listener.LocalEndpoint}", StringComparer.OrdinalIgnoreCase)) continue;
            var query = HttpUtility.ParseQueryString(request[1][(Callback.Length + 1)..]);
            if (query["state"] != state) continue;
            var code = query["code"];
            var client = query["client_id"] ?? existing;
            var valid = query["error"] is null && !string.IsNullOrWhiteSpace(code)
                && !string.IsNullOrWhiteSpace(client) && client != Registration && (existing is null || existing == client);
            var message = valid ? "Return to SATLI to check sign-in." : "Sign-in cancelled. Return to SATLI.";
            await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\n" +
                "Cache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n\r\n" + message), token);
            if (query["error"] == "access_denied") throw new OperationCanceledException();
            if (!valid) throw new IntegrityException("授权回调无效。");
            return (code!, client!);
        }
    }
}
