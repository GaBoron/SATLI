using System.Net;
using System.Text.Json;

namespace Satli.Core.SatliLite;

public enum LiteUpdateState
{
    NotInstalled,
    VersionUnknown,
    Incompatible,
    RestartSuggested,
    NoUpdate,
    UpdateAvailable,
}

public sealed record LiteUpdateResult(LiteUpdateState State, Version? Current = null, Version? Latest = null);

/// <summary>Compares the last version reported by lite with the public stable release. Never downloads a package.</summary>
public static class LiteUpdateChecker
{
    private const string Releases = "https://github.com/GaBoron/SATLI-lite/releases/";
    private const string TagPrefix = Releases + "tag/";
    private const string LatestApi = "https://api.github.com/repos/GaBoron/SATLI-lite/releases/latest";
    public static Uri ReleasePage { get; } = new(Releases + "latest");

    public static async Task<LiteUpdateResult> CheckAsync(LiteClient lite, HttpClient client,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var local = await InspectLocalAsync(lite, cancellationToken).ConfigureAwait(false);
        if (local.State is { } skip) return new(skip, local.Version);

        var latest = await LatestAsync(client, cancellationToken).ConfigureAwait(false);
        // Steam may have restarted or finished updating lite during the network request.
        local = await InspectLocalAsync(lite, cancellationToken).ConfigureAwait(false);
        if (local.State is { } changed) return new(changed, local.Version);
        var state = latest > local.Version ? LiteUpdateState.UpdateAvailable : LiteUpdateState.NoUpdate;
        return new(state, local.Version, latest);
    }

    private static async Task<(Version? Version, LiteUpdateState? State)> InspectLocalAsync(
        LiteClient lite, CancellationToken token)
    {
        if (!File.Exists(lite.PluginPath)) return (null, LiteUpdateState.NotInstalled);
        var connection = await lite.InspectAsync(token).ConfigureAwait(false);
        if (connection.State == "incompatible") return (null, LiteUpdateState.Incompatible);
        if (ParseVersion(connection.PluginVersion) is not { } current) return (null, LiteUpdateState.VersionUnknown);
        return (current, lite.PackageChangedSinceStartup() ? LiteUpdateState.RestartSuggested : null);
    }

    private static async Task<Version> LatestAsync(HttpClient client, CancellationToken token)
    {
        // The official redirect needs no API quota. Only accept a tag in the lite repository.
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(7));
            using var request = new HttpRequestMessage(HttpMethod.Head, ReleasePage);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Found or HttpStatusCode.MovedPermanently
                && response.Headers.Location is { IsAbsoluteUri: true } location
                && location.AbsoluteUri.StartsWith(TagPrefix, StringComparison.OrdinalIgnoreCase)
                && ParseVersion(location.AbsoluteUri[TagPrefix.Length..]) is { } version)
                return version;
        }
        catch (Exception exception) when (!token.IsCancellationRequested
            && exception is HttpRequestException or OperationCanceledException)
        {
            // Some networks block HEAD requests. Try the official API within the remaining time.
        }

        using var api = new HttpRequestMessage(HttpMethod.Get, LatestApi);
        api.Headers.UserAgent.ParseAdd("SATLI");
        using var result = await client.SendAsync(api, HttpCompletionOption.ResponseHeadersRead, token)
            .ConfigureAwait(false);
        result.EnsureSuccessStatusCode();
        await result.Content.LoadIntoBufferAsync(1024 * 1024, token).ConfigureAwait(false);
        using var document = JsonDocument.Parse(await result.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
        var release = document.RootElement;
        if (release.GetProperty("draft").ValueKind != JsonValueKind.False
            || release.GetProperty("prerelease").ValueKind != JsonValueKind.False
            || ParseVersion(release.GetProperty("tag_name").GetString()) is not { } latest)
            throw new InvalidDataException("SATLI-lite 正式版信息无效。");
        return latest;
    }

    private static Version? ParseVersion(string? value)
    {
        if (value is null) return null;
        var text = value.StartsWith('v') ? value[1..] : value;
        return Version.TryParse(text, out var version) && version.Build >= 0 && version.Revision < 0
            && version.ToString() == text ? version : null;
    }
}
