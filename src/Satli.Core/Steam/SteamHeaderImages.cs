using System.Net;
using System.Text.Json;
using Satli.Core.FileSystem;

namespace Satli.Core.Steam;

public enum SteamHeaderSource
{
    AppCache,
    SteamCache,
    Network,
}

public enum SteamHeaderStatus
{
    Found,
    NotFound,
    Offline,
    TransientError,
}

public sealed record SteamHeaderResult(
    SteamHeaderStatus Status,
    string? FilePath = null,
    SteamHeaderSource? Source = null,
    string? Message = null);

public static class SteamHeaderImages
{
    public const int MaximumImageBytes = 5 * 1024 * 1024;
    private const int MaximumAppDetailsBytes = 512 * 1024;
    private static readonly TimeSpan PerRequestTimeout = TimeSpan.FromSeconds(10);

    public static bool IsValidAppId(string? appId) =>
        !string.IsNullOrWhiteSpace(appId)
        && appId.All(char.IsAsciiDigit)
        && ulong.TryParse(appId, out var numeric)
        && numeric > 0;

    public static string CacheFilePath(string dataDirectory, string appId)
    {
        if (!IsValidAppId(appId))
        {
            throw new ArgumentException($"Invalid Steam App ID: {appId}", nameof(appId));
        }

        return Path.Combine(dataDirectory, "cache", "steam-headers", $"{appId}.jpg");
    }

    public static IReadOnlyList<Uri> CandidateHeaderUrls(string appId)
    {
        if (!IsValidAppId(appId))
        {
            return [];
        }

        return
        [
            new Uri($"https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/{appId}/header.jpg"),
            new Uri($"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{appId}/header.jpg"),
            new Uri($"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/header.jpg"),
        ];
    }

    public static bool IsAllowedImageUri(Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        var host = uri.Host;
        return host.Equals("steamstatic.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".steamstatic.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("akamaihd.net", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".akamaihd.net", StringComparison.OrdinalIgnoreCase)
            || host.Equals("steampowered.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".steampowered.com", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsSupportedImagePayload(ReadOnlySpan<byte> payload)
    {
        // JPEG: FF D8 FF
        if (payload.Length >= 3
            && payload[0] == 0xFF
            && payload[1] == 0xD8
            && payload[2] == 0xFF)
        {
            return true;
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (payload.Length >= 8
            && payload[0] == 0x89
            && payload[1] == 0x50
            && payload[2] == 0x4E
            && payload[3] == 0x47
            && payload[4] == 0x0D
            && payload[5] == 0x0A
            && payload[6] == 0x1A
            && payload[7] == 0x0A)
        {
            return true;
        }

        // WebP: RIFF????WEBP
        if (payload.Length >= 12
            && payload[0] == (byte)'R'
            && payload[1] == (byte)'I'
            && payload[2] == (byte)'F'
            && payload[3] == (byte)'F'
            && payload[8] == (byte)'W'
            && payload[9] == (byte)'E'
            && payload[10] == (byte)'B'
            && payload[11] == (byte)'P')
        {
            return true;
        }

        return false;
    }

    public static Uri? TryExtractAppDetailsHeaderUrl(ReadOnlySpan<byte> payload, string appId)
    {
        if (!IsValidAppId(appId))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(payload.ToArray());
            if (!document.RootElement.TryGetProperty(appId, out var entry)
                || !entry.TryGetProperty("success", out var success)
                || success.ValueKind != JsonValueKind.True
                || !entry.TryGetProperty("data", out var data)
                || !data.TryGetProperty("header_image", out var headerImage)
                || headerImage.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            var rawUrl = headerImage.GetString()?.Trim();
            if (Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri) && IsAllowedImageUri(uri))
            {
                return uri;
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }

    public static string? FindLocalSteamHeader(string? steamDirectory, string appId)
    {
        if (string.IsNullOrWhiteSpace(steamDirectory) || !IsValidAppId(appId))
        {
            return null;
        }

        var libraryCache = Path.Combine(steamDirectory, "appcache", "librarycache");
        if (!Directory.Exists(libraryCache))
        {
            return null;
        }

        var appFolder = Path.Combine(libraryCache, appId);
        var directCandidates = new[]
        {
            Path.Combine(appFolder, "header.jpg"),
            Path.Combine(libraryCache, $"{appId}_header.jpg"),
            Path.Combine(appFolder, "library_header.jpg"),
        };

        foreach (var candidate in directCandidates)
        {
            if (IsValidCachedFile(candidate))
            {
                return candidate;
            }
        }

        // Steam client stores newer cached assets inside a single-level hashed subdirectory per App ID.
        if (!Directory.Exists(appFolder))
        {
            return null;
        }

        try
        {
            foreach (var subDirectory in Directory.EnumerateDirectories(appFolder))
            {
                var candidate = Path.Combine(subDirectory, "header.jpg");
                if (IsValidCachedFile(candidate))
                {
                    return candidate;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }

        return null;
    }

    public static bool IsValidCachedFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length < 12 || info.Length > MaximumImageBytes)
            {
                return false;
            }

            Span<byte> header = stackalloc byte[12];
            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);
            var read = stream.Read(header);
            return read >= 12 && IsSupportedImagePayload(header[..read]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static async Task<SteamHeaderResult> TryGetOrDownloadAsync(
        HttpClient client,
        string dataDirectory,
        string? steamDirectory,
        string appId,
        bool offline,
        CancellationToken cancellationToken = default)
    {
        if (!IsValidAppId(appId))
        {
            return new SteamHeaderResult(SteamHeaderStatus.NotFound, Message: "Invalid App ID");
        }

        var cachePath = CacheFilePath(dataDirectory, appId);
        if (IsValidCachedFile(cachePath))
        {
            return new SteamHeaderResult(
                SteamHeaderStatus.Found,
                cachePath,
                SteamHeaderSource.AppCache);
        }

        var steamCachePath = FindLocalSteamHeader(steamDirectory, appId);
        if (steamCachePath is not null)
        {
            return new SteamHeaderResult(
                SteamHeaderStatus.Found,
                steamCachePath,
                SteamHeaderSource.SteamCache);
        }

        if (offline)
        {
            return new SteamHeaderResult(SteamHeaderStatus.Offline);
        }

        var triedUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sawTransientFailure = false;
        string? lastError = null;

        foreach (var candidate in CandidateHeaderUrls(appId))
        {
            cancellationToken.ThrowIfCancellationRequested();
            triedUrls.Add(candidate.AbsoluteUri);
            var attempt = await TryDownloadImageAsync(client, candidate, cancellationToken);
            if (attempt.Bytes is not null)
            {
                return PersistAndReturn(cachePath, attempt.Bytes);
            }
            sawTransientFailure |= attempt.IsTransient;
            lastError = attempt.Error ?? lastError;
        }

        // Newer Steam apps may host their header image under a hashed URL exposed only by appdetails.
        var fallback = await TryResolveHeaderFromAppDetailsAsync(client, appId, cancellationToken);
        sawTransientFailure |= fallback.IsTransient;
        lastError = fallback.Error ?? lastError;
        if (fallback.Uri is not null && triedUrls.Add(fallback.Uri.AbsoluteUri))
        {
            var attempt = await TryDownloadImageAsync(client, fallback.Uri, cancellationToken);
            if (attempt.Bytes is not null)
            {
                return PersistAndReturn(cachePath, attempt.Bytes);
            }
            sawTransientFailure |= attempt.IsTransient;
            lastError = attempt.Error ?? lastError;
        }

        return sawTransientFailure
            ? new SteamHeaderResult(SteamHeaderStatus.TransientError, Message: lastError)
            : new SteamHeaderResult(SteamHeaderStatus.NotFound, Message: lastError);
    }

    private static SteamHeaderResult PersistAndReturn(string cachePath, byte[] bytes)
    {
        try
        {
            FileOperations.WriteDurable(cachePath, bytes);
            return new SteamHeaderResult(
                SteamHeaderStatus.Found,
                cachePath,
                SteamHeaderSource.Network);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or TransactionException)
        {
            return new SteamHeaderResult(SteamHeaderStatus.TransientError, Message: exception.Message);
        }
    }

    private static async Task<(byte[]? Bytes, bool IsTransient, string? Error)> TryDownloadImageAsync(
        HttpClient client,
        Uri uri,
        CancellationToken cancellationToken)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(PerRequestTimeout);
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.UserAgent.ParseAdd("SATLI/4.1.0");
            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutCts.Token);

            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                return (null, false, $"HTTP {(int)response.StatusCode}");
            }
            if (!response.IsSuccessStatusCode)
            {
                return (null, true, $"HTTP {(int)response.StatusCode}");
            }

            var bytes = await ReadLimitedAsync(response, MaximumImageBytes, timeoutCts.Token);
            if (bytes is null || !IsSupportedImagePayload(bytes))
            {
                return (null, false, "Unsupported image payload");
            }

            return (bytes, false, null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (null, true, "Request timed out");
        }
        catch (HttpRequestException exception)
        {
            return (null, true, exception.Message);
        }
    }

    private static async Task<(Uri? Uri, bool IsTransient, string? Error)> TryResolveHeaderFromAppDetailsAsync(
        HttpClient client,
        string appId,
        CancellationToken cancellationToken)
    {
        var uri = new Uri($"https://store.steampowered.com/api/appdetails?appids={appId}&filters=basic");
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(PerRequestTimeout);
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.UserAgent.ParseAdd("SATLI/4.1.0");
            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutCts.Token);

            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                return (null, false, null);
            }
            if (!response.IsSuccessStatusCode)
            {
                return (null, true, $"HTTP {(int)response.StatusCode}");
            }

            var bytes = await ReadLimitedAsync(response, MaximumAppDetailsBytes, timeoutCts.Token);
            if (bytes is null)
            {
                return (null, false, "appdetails exceeded size limit");
            }

            return (TryExtractAppDetailsHeaderUrl(bytes, appId), false, null);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (null, true, "appdetails timed out");
        }
        catch (HttpRequestException exception)
        {
            return (null, true, exception.Message);
        }
    }

    private static async Task<byte[]?> ReadLimitedAsync(
        HttpResponseMessage response,
        int maximumBytes,
        CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength > maximumBytes)
        {
            return null;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var output = new MemoryStream();
        var buffer = new byte[32 * 1024];
        while (true)
        {
            var count = await stream.ReadAsync(buffer, cancellationToken);
            if (count == 0)
            {
                return output.ToArray();
            }
            if (output.Length + count > maximumBytes)
            {
                return null;
            }
            output.Write(buffer, 0, count);
        }
    }
}
