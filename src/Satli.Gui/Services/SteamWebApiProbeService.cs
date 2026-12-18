using System.Net;
using System.Text.Json;
using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public sealed record SteamWebApiProbeResult(bool IsSuccess, string Message, int GameCount = 0);

public sealed class SteamWebApiProbeService
{
    private const string Endpoint =
        "https://api.steampowered.com/IPlayerService/GetOwnedGames/v0001/";
    private readonly Func<NetworkSettings?, HttpClient> _clientFactory;

    public SteamWebApiProbeService(Func<NetworkSettings?, HttpClient>? clientFactory = null)
    {
        _clientFactory = clientFactory ?? NetworkHttpClientFactory.Create;
    }

    public async Task<SteamWebApiProbeResult> TestAsync(
        SteamLibrarySettings rawSettings,
        NetworkSettings networkSettings,
        CancellationToken cancellationToken = default)
    {
        SteamLibrarySettings settings;
        try
        {
            settings = SteamLibrarySettingsValidator.RequireConfigured(rawSettings);
        }
        catch (ArgumentException exception)
        {
            return new SteamWebApiProbeResult(false, exception.Message);
        }

        var query =
            $"key={Uri.EscapeDataString(settings.ApiKey)}" +
            $"&steamid={Uri.EscapeDataString(settings.SteamId)}" +
            "&include_appinfo=false&include_played_free_games=true&format=json";
        using var client = _clientFactory(networkSettings);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{Endpoint}?{query}");
        request.Headers.UserAgent.ParseAdd("SATLI/SteamLibraryTest");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                timeout.Token);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return new SteamWebApiProbeResult(
                    false,
                    UiText.Get("SteamCredentialsRejected"));
            }
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var document = await JsonDocument.ParseAsync(
                stream,
                cancellationToken: timeout.Token);
            if (!document.RootElement.TryGetProperty("response", out var payload)
                || payload.ValueKind != JsonValueKind.Object)
            {
                return new SteamWebApiProbeResult(false, UiText.Get("SteamLibraryResponseInvalid"));
            }

            var count = payload.TryGetProperty("game_count", out var gameCount)
                && gameCount.TryGetInt32(out var parsedCount)
                    ? parsedCount
                    : payload.TryGetProperty("games", out var games)
                        && games.ValueKind == JsonValueKind.Array
                            ? games.GetArrayLength()
                            : 0;
            return new SteamWebApiProbeResult(
                true,
                UiText.Format("SteamLibraryProbeSucceeded", count),
                count);
        }
        catch (Exception exception) when (
            exception is HttpRequestException
            or OperationCanceledException
            or JsonException)
        {
            var message = exception is JsonException
                ? UiText.Get("SteamLibraryUnparseable")
                : NetworkErrorMessage.Describe(exception, UiText.Get("TestSteamLibraryConnectionOperation"));
            return new SteamWebApiProbeResult(false, message);
        }
    }
}
