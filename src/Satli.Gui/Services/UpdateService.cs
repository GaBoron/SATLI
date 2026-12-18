using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Satli_Gui.Models;
using Satli_Gui.Localization;

namespace Satli_Gui.Services;

public sealed record UpdateCheckResult(
    bool IsUpdateAvailable,
    string CurrentVersion,
    string LatestVersion,
    Uri? ReleasePage,
    Uri? InstallerDownload,
    string ReleaseNotes,
    string Message,
    bool IsMicrosoftStoreUpdate = false);

public sealed class UpdateService
{
    public const string RepositoryUrl = "https://github.com/GaBoron/SATLI";
    private static readonly Uri DefaultEndpoint = new($"{RepositoryUrl}/releases/latest");
    private static readonly Uri DefaultFeedEndpoint = new($"{RepositoryUrl}/releases.atom");
    private static readonly Uri DefaultApiEndpoint = new(
        "https://api.github.com/repos/GaBoron/SATLI/releases/latest");
    private const long MaximumInstallerBytes = 1024L * 1024 * 1024;

    private HttpClient _client;
    private readonly bool _managesClient;
    private readonly Version _currentVersion;
    private readonly Uri _endpoint;
    private readonly Uri? _feedEndpoint;
    private readonly Uri? _apiEndpoint;
    private readonly bool _fallbackEnabled;
    private readonly string _updateDirectory;

    public UpdateService(
        HttpClient? client = null,
        Version? currentVersion = null,
        Uri? endpoint = null,
        string? updateDirectory = null,
        Uri? feedEndpoint = null,
        Uri? apiEndpoint = null)
    {
        _managesClient = client is null;
        _client = client ?? NetworkHttpClientFactory.Create();
        _currentVersion = currentVersion ?? CurrentVersion;
        _endpoint = endpoint ?? DefaultEndpoint;
        _fallbackEnabled = endpoint is null || feedEndpoint is not null || apiEndpoint is not null;
        _feedEndpoint = _fallbackEnabled ? feedEndpoint ?? DefaultFeedEndpoint : null;
        _apiEndpoint = _fallbackEnabled ? apiEndpoint ?? DefaultApiEndpoint : null;
        _updateDirectory = updateDirectory ?? Path.Combine(
            ApplicationDataPaths.DefaultDataDirectory,
            "updates");
    }

    public void ConfigureNetwork(NetworkSettings settings)
    {
        if (!_managesClient)
        {
            return;
        }
        var replacement = NetworkHttpClientFactory.Create(settings);
        var previous = _client;
        _client = replacement;
        previous.Dispose();
    }

    public static Version CurrentVersion =>
        typeof(UpdateService).Assembly.GetName().Version ?? new Version(0, 2, 0);

    public static string CurrentVersionText => FormatVersion(CurrentVersion);

    public async Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken = default)
    {
        var failures = new List<Exception>();
        ReleaseMetadata? metadata = null;
        try
        {
            metadata = await FetchReleaseMetadataAsync(_endpoint, cancellationToken);
        }
        catch (Exception exception) when (_fallbackEnabled && exception is not OperationCanceledException)
        {
            failures.Add(exception);
        }

        if (_apiEndpoint is not null
            && (metadata is null || string.IsNullOrWhiteSpace(metadata.ReleaseNotes)))
        {
            try
            {
                var api = await FetchReleaseMetadataAsync(_apiEndpoint, cancellationToken);
                metadata = MergeMetadata(metadata, api);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failures.Add(exception);
            }
        }

        if (_feedEndpoint is not null
            && (metadata is null
                || string.IsNullOrWhiteSpace(metadata.ReleaseNotes)))
        {
            try
            {
                var feed = await FetchReleaseMetadataAsync(_feedEndpoint, cancellationToken);
                metadata = MergeMetadata(metadata, feed);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failures.Add(exception);
            }
        }

        if (metadata is null)
        {
            var reason = failures.LastOrDefault()?.Message ?? UiText.Get("UpdateSourcesNoVersion");
            throw new HttpRequestException(
                UiText.Format("GitHubUpdateSourcesUnavailable", reason));
        }

        var releasePage = metadata.ReleasePage;
        var tag = metadata.Tag;
        Version latestVersion;
        if (!TryParseVersion(tag, out latestVersion))
        {
            throw new InvalidDataException(UiText.Get("GitHubReleaseInvalidVersion"));
        }

        var isAvailable = latestVersion > Normalize(_currentVersion);
        var currentText = FormatVersion(_currentVersion);
        var latestText = FormatVersion(latestVersion);
        releasePage ??= new Uri($"{RepositoryUrl}/releases/tag/{tag}");
        var installerName = $"SATLI-Setup-v{latestText}.exe";
        var installerAsset = metadata.Asset(installerName);
        var installer = installerAsset?.Download
            ?? new Uri($"{RepositoryUrl}/releases/download/{tag}/{installerName}");
        var message = isAvailable
            ? UiText.Format("UpdateFoundSentence", latestText)
            : UiText.Format("AlreadyUpToDate", currentText);
        return new UpdateCheckResult(
            isAvailable,
            currentText,
            latestText,
            releasePage,
            installer,
            string.IsNullOrWhiteSpace(metadata.ReleaseNotes)
                ? UiText.Get("ReleaseNotesReadFailed")
                : metadata.ReleaseNotes,
            message);
    }

    private async Task<ReleaseMetadata?> FetchReleaseMetadataAsync(
        Uri endpoint,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
        request.Headers.UserAgent.ParseAdd($"SATLI/{FormatVersion(_currentVersion)}");
        request.Headers.Accept.ParseAdd("text/html");
        request.Headers.Accept.ParseAdd("application/atom+xml");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        HttpResponseMessage response;
        try
        {
            response = await _client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(UiText.Format("UpdateCheckEndpointTimeout", endpoint.Host));
        }
        using (response)
        {
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            {
                throw new HttpRequestException(
                    UiText.Get("GitHubUpdateTemporarilyRefused"),
                    null,
                    response.StatusCode);
            }
            response.EnsureSuccessStatusCode();

            var finalUri = response.RequestMessage?.RequestUri;
            if (TryGetReleaseVersion(finalUri, out _, out var redirectedTag))
            {
                return EmptyMetadata(redirectedTag, finalUri);
            }

            var payload = await response.Content.ReadAsStringAsync(timeout.Token);
            return TryParseReleaseMetadata(payload)
                ?? TryParseAtomMetadata(payload);
        }
    }

    private static ReleaseMetadata? MergeMetadata(
        ReleaseMetadata? primary,
        ReleaseMetadata? supplement)
    {
        if (primary is null)
        {
            return supplement;
        }
        if (supplement is null
            || !primary.Tag.Equals(supplement.Tag, StringComparison.OrdinalIgnoreCase))
        {
            return primary;
        }

        var assets = new Dictionary<string, ReleaseAsset>(
            supplement.Assets,
            StringComparer.OrdinalIgnoreCase);
        foreach (var asset in primary.Assets)
        {
            assets[asset.Key] = asset.Value;
        }
        return new ReleaseMetadata(
            primary.Tag,
            primary.ReleasePage ?? supplement.ReleasePage,
            string.IsNullOrWhiteSpace(primary.ReleaseNotes)
                ? supplement.ReleaseNotes
                : primary.ReleaseNotes,
            assets);
    }

    private static ReleaseMetadata? TryParseAtomMetadata(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            return null;
        }
        try
        {
            var document = XDocument.Parse(payload);
            XNamespace atom = "http://www.w3.org/2005/Atom";
            foreach (var entry in document.Root?.Elements(atom + "entry") ?? [])
            {
                var link = entry.Elements(atom + "link")
                    .FirstOrDefault(element =>
                        element.Attribute("rel")?.Value is null or "alternate")
                    ?.Attribute("href")?.Value;
                if (!Uri.TryCreate(link, UriKind.Absolute, out var releasePage)
                    || !TryGetReleaseVersion(releasePage, out _, out var tag))
                {
                    continue;
                }
                var content = entry.Element(atom + "content")?.Value ?? string.Empty;
                return new ReleaseMetadata(
                    tag,
                    releasePage,
                    HtmlToPlainText(content),
                    new Dictionary<string, ReleaseAsset>(StringComparer.OrdinalIgnoreCase));
            }
        }
        catch (System.Xml.XmlException)
        {
            return null;
        }
        return null;
    }

    private static string HtmlToPlainText(string html)
    {
        var text = Regex.Replace(html, "<\\s*br\\s*/?\\s*>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "<\\s*li(?:\\s[^>]*)?>", "- ", RegexOptions.IgnoreCase);
        text = Regex.Replace(
            text,
            "</\\s*(?:p|li|h[1-6]|ul|ol|blockquote)\\s*>",
            "\n",
            RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "<[^>]+>", string.Empty);
        text = WebUtility.HtmlDecode(text).Replace("\u00a0", " ");
        return string.Join(
            "\n",
            text.Split(['\r', '\n'])
                .Select(line => line.Trim())
                .Where(line => line.Length > 0));
    }

    private static ReleaseMetadata EmptyMetadata(string tag, Uri? releasePage) => new(
        tag,
        releasePage,
        string.Empty,
        new Dictionary<string, ReleaseAsset>(StringComparer.OrdinalIgnoreCase));

    public async Task<string> DownloadInstallerAsync(
        UpdateCheckResult update,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!update.IsUpdateAvailable
            || update.InstallerDownload is null)
        {
            throw new InvalidOperationException(UiText.Get("UpdateHasNoInstaller"));
        }

        var fileName = Path.GetFileName(update.InstallerDownload.LocalPath);
        var expectedName = $"SATLI-Setup-v{update.LatestVersion}.exe";
        if (!fileName.Equals(expectedName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(UiText.Format("InvalidInstallerFilename", fileName));
        }
        Directory.CreateDirectory(_updateDirectory);
        var destination = Path.Combine(_updateDirectory, fileName);
        var partial = destination + ".part";
        try
        {
            File.Delete(partial);
            using var request = new HttpRequestMessage(HttpMethod.Get, update.InstallerDownload);
            request.Headers.UserAgent.ParseAdd($"SATLI/{FormatVersion(_currentVersion)}");
            using var response = await _client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength;
            if (total is > MaximumInstallerBytes)
            {
                throw new InvalidDataException(UiText.Get("InstallerTooLarge"));
            }
            long received = 0;
            {
                await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
                await using var target = new FileStream(
                    partial,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    1024 * 1024,
                    FileOptions.Asynchronous | FileOptions.WriteThrough);
                var buffer = new byte[1024 * 1024];
                while (true)
                {
                    var count = await source.ReadAsync(buffer, cancellationToken);
                    if (count == 0)
                    {
                        break;
                    }
                    received += count;
                    if (received > MaximumInstallerBytes)
                    {
                        throw new InvalidDataException(UiText.Get("InstallerTooLarge"));
                    }
                    await target.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                    if (total is > 0)
                    {
                        progress?.Report((double)received / total.Value);
                    }
                }
                await target.FlushAsync(cancellationToken);
            }
            if (total is >= 0 && received != total.Value)
            {
                throw new InvalidDataException(
                    UiText.Format("InstallerIncompleteDownload", total.Value, received));
            }
            File.Move(partial, destination, overwrite: true);
            progress?.Report(1);
            return destination;
        }
        finally
        {
            File.Delete(partial);
        }
    }

    private static ReleaseMetadata? TryParseReleaseMetadata(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            return null;
        }
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (!root.TryGetProperty("tag_name", out var tagValue)
                || tagValue.ValueKind != JsonValueKind.String)
            {
                return null;
            }
            var assets = new Dictionary<string, ReleaseAsset>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty("assets", out var assetValues)
                && assetValues.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetValues.EnumerateArray())
                {
                    var name = asset.TryGetProperty("name", out var nameValue)
                        ? nameValue.GetString()
                        : null;
                    var url = asset.TryGetProperty("browser_download_url", out var urlValue)
                        ? urlValue.GetString()
                        : null;
                    if (!string.IsNullOrWhiteSpace(name)
                        && Uri.TryCreate(url, UriKind.Absolute, out var assetUri))
                    {
                        assets[name] = new ReleaseAsset(assetUri);
                    }
                }
            }
            var releasePage = root.TryGetProperty("html_url", out var htmlValue)
                && Uri.TryCreate(htmlValue.GetString(), UriKind.Absolute, out var page)
                ? page
                : null;
            var notes = root.TryGetProperty("body", out var bodyValue)
                && bodyValue.ValueKind == JsonValueKind.String
                ? bodyValue.GetString() ?? string.Empty
                : string.Empty;
            return new ReleaseMetadata(tagValue.GetString() ?? string.Empty, releasePage, notes, assets);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool TryGetReleaseVersion(Uri? uri, out Version version, out string tag)
    {
        version = new Version(0, 0, 0);
        tag = string.Empty;
        if (uri is null)
        {
            return false;
        }

        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (!segments[index].Equals("tag", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            tag = Uri.UnescapeDataString(segments[index + 1]);
            return TryParseVersion(tag, out version);
        }
        return false;
    }

    private static bool TryParseVersion(string value, out Version version)
    {
        var normalized = value.Trim().TrimStart('v', 'V');
        var separator = normalized.IndexOfAny(['-', '+']);
        if (separator >= 0)
        {
            normalized = normalized[..separator];
        }
        if (Version.TryParse(normalized, out var parsed)
            && normalized.Split('.').Length == 3)
        {
            version = Normalize(parsed);
            return true;
        }
        version = new Version(0, 0, 0);
        return false;
    }

    internal static Version Normalize(Version value) => new(
        Math.Max(value.Major, 0),
        Math.Max(value.Minor, 0),
        Math.Max(value.Build, 0));

    internal static string FormatVersion(Version value)
    {
        var normalized = Normalize(value);
        return $"{normalized.Major}.{normalized.Minor}.{normalized.Build}";
    }

    private sealed record ReleaseAsset(Uri Download);

    private sealed record ReleaseMetadata(
        string Tag,
        Uri? ReleasePage,
        string ReleaseNotes,
        IReadOnlyDictionary<string, ReleaseAsset> Assets)
    {
        public ReleaseAsset? Asset(string name) =>
            Assets.TryGetValue(name, out var value) ? value : null;
    }
}
