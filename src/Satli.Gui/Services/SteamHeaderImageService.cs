using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Satli.Core.Steam;
using Satli_Gui.Models;

namespace Satli_Gui.Services;

internal sealed class SteamHeaderImageService
{
    private const int MaximumParallelDownloads = 4;
    private static readonly TimeSpan NotFoundRetryInterval = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan TransientRetryInterval = TimeSpan.FromMinutes(2);

    private readonly LogService _logs;
    private readonly SemaphoreSlim _downloadGate = new(MaximumParallelDownloads, MaximumParallelDownloads);
    private readonly object _sync = new();
    private readonly Dictionary<string, string> _resolvedPaths = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTimeOffset> _retryAfter = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Task<string?>> _inFlight = new(StringComparer.Ordinal);

    private string _clientSignature = string.Empty;
    private HttpClient? _httpClient;
    private bool _lastOffline;
    private string _lastDataDirectory = string.Empty;
    private string _lastSteamDirectory = string.Empty;
    private int _loggedTransientWarning;

    public SteamHeaderImageService(LogService? logs = null)
    {
        _logs = logs ?? new LogService();
    }

    public string? TryGetCachedPath(string? appId)
    {
        if (!SteamHeaderImages.IsValidAppId(appId))
        {
            return null;
        }

        string? path;
        lock (_sync)
        {
            if (!_resolvedPaths.TryGetValue(appId!, out path))
            {
                return null;
            }
        }

        if (File.Exists(path))
        {
            return path;
        }

        lock (_sync)
        {
            _resolvedPaths.Remove(appId!);
        }

        return null;
    }

    public void NotifySettingsChanged(GuiSettings settings, string? detectedSteamDirectory)
    {
        var signature = BuildNetworkSignature(settings.Network);
        var dataDirectory = ResolveDataDirectory(settings);
        var steamDirectory = ResolveSteamDirectory(settings, detectedSteamDirectory);
        var cleared = false;

        lock (_sync)
        {
            if (_clientSignature != signature)
            {
                // Drop the reference so active requests finish cleanly on the old client.
                _httpClient = null;
                _clientSignature = signature;
                _retryAfter.Clear();
                cleared = true;
            }

            if (_lastOffline && !settings.Offline)
            {
                _retryAfter.Clear();
                cleared = true;
            }

            if (!string.Equals(_lastDataDirectory, dataDirectory, StringComparison.OrdinalIgnoreCase))
            {
                _resolvedPaths.Clear();
                _retryAfter.Clear();
                cleared = true;
            }

            if (!string.Equals(_lastSteamDirectory, steamDirectory, StringComparison.OrdinalIgnoreCase))
            {
                _retryAfter.Clear();
                cleared = true;
            }

            _lastOffline = settings.Offline;
            _lastDataDirectory = dataDirectory;
            _lastSteamDirectory = steamDirectory;
            if (cleared)
            {
                Interlocked.Exchange(ref _loggedTransientWarning, 0);
            }
        }
    }

    public Task<string?> GetHeaderPathAsync(string? appId)
    {
        if (!SteamHeaderImages.IsValidAppId(appId))
        {
            return Task.FromResult<string?>(null);
        }

        var id = appId!;
        var cached = TryGetCachedPath(id);
        if (cached is not null)
        {
            return Task.FromResult<string?>(cached);
        }

        var settings = App.ViewModel.Settings;
        var dataDirectory = ResolveDataDirectory(settings);
        var steamDirectory = ResolveSteamDirectory(settings, App.ViewModel.Translations.DetectedSteamDirectory);
        var offline = settings.Offline;
        var network = settings.Network;

        Task<string?> task;
        lock (_sync)
        {
            if (_resolvedPaths.TryGetValue(id, out var existing) && File.Exists(existing))
            {
                return Task.FromResult<string?>(existing);
            }

            if (_retryAfter.TryGetValue(id, out var retryAt) && DateTimeOffset.UtcNow < retryAt)
            {
                return Task.FromResult<string?>(null);
            }

            if (_inFlight.TryGetValue(id, out var active))
            {
                return active;
            }

            task = ResolveCoreAsync(id, dataDirectory, steamDirectory, offline, network);
            _inFlight[id] = task;
        }

        return task;
    }

    private async Task<string?> ResolveCoreAsync(
        string appId,
        string dataDirectory,
        string steamDirectory,
        bool offline,
        NetworkSettings network)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            // Check local app/Steam caches without consuming a network download slot.
            var cachePath = SteamHeaderImages.CacheFilePath(dataDirectory, appId);
            if (SteamHeaderImages.IsValidCachedFile(cachePath))
            {
                CacheResolved(appId, cachePath);
                return cachePath;
            }

            var steamCachePath = SteamHeaderImages.FindLocalSteamHeader(steamDirectory, appId);
            if (steamCachePath is not null)
            {
                CacheResolved(appId, steamCachePath);
                await _logs.WriteAsync(
                    "调试",
                    "游戏头图",
                    $"命中 Steam 本地缓存。App ID={appId}；耗时={stopwatch.ElapsedMilliseconds} ms。",
                    debug: true);
                return steamCachePath;
            }

            if (offline)
            {
                return null;
            }

            await _downloadGate.WaitAsync();
            try
            {
                var client = GetOrCreateClient(network);
                var result = await SteamHeaderImages.TryGetOrDownloadAsync(
                    client,
                    dataDirectory,
                    steamDirectory,
                    appId,
                    offline: false);

                if (result.Status == SteamHeaderStatus.Found && result.FilePath is not null)
                {
                    CacheResolved(appId, result.FilePath);
                    await _logs.WriteAsync(
                        "调试",
                        "游戏头图",
                        $"头图获取成功。App ID={appId}；来源={result.Source}；耗时={stopwatch.ElapsedMilliseconds} ms。",
                        debug: true);
                    return result.FilePath;
                }

                var delay = result.Status == SteamHeaderStatus.NotFound
                    ? NotFoundRetryInterval
                    : TransientRetryInterval;
                lock (_sync)
                {
                    _retryAfter[appId] = DateTimeOffset.UtcNow.Add(delay);
                }

                if (result.Status == SteamHeaderStatus.TransientError
                    && Interlocked.Exchange(ref _loggedTransientWarning, 1) == 0)
                {
                    await _logs.WriteAsync(
                        "警告",
                        "游戏头图",
                        $"从 Steam 获取部分游戏头图失败，将稍后重试。App ID={appId}；原因={result.Message}。");
                }
                else
                {
                    await _logs.WriteAsync(
                        "调试",
                        "游戏头图",
                        $"未获取到头图。App ID={appId}；状态={result.Status}；原因={result.Message}；" +
                        $"耗时={stopwatch.ElapsedMilliseconds} ms。",
                        debug: true);
                }

                return null;
            }
            finally
            {
                _downloadGate.Release();
            }
        }
        catch (Exception exception)
        {
            lock (_sync)
            {
                _retryAfter[appId] = DateTimeOffset.UtcNow.Add(TransientRetryInterval);
            }
            await _logs.WriteAsync(
                "调试",
                "游戏头图",
                $"头图加载异常。App ID={appId}；耗时={stopwatch.ElapsedMilliseconds} ms；类型={exception.GetType().Name}。",
                debug: true);
            return null;
        }
        finally
        {
            lock (_sync)
            {
                _inFlight.Remove(appId);
            }
        }
    }

    private void CacheResolved(string appId, string path)
    {
        lock (_sync)
        {
            _resolvedPaths[appId] = path;
            _retryAfter.Remove(appId);
        }
    }

    private HttpClient GetOrCreateClient(NetworkSettings network)
    {
        var signature = BuildNetworkSignature(network);
        lock (_sync)
        {
            if (_httpClient is not null && _clientSignature == signature)
            {
                return _httpClient;
            }

            _httpClient = NetworkHttpClientFactory.Create(network);
            _clientSignature = signature;
            return _httpClient;
        }
    }

    private static string ResolveDataDirectory(GuiSettings settings) =>
        !string.IsNullOrWhiteSpace(settings.DataDirectory)
            ? settings.DataDirectory
            : ApplicationDataPaths.DefaultDataDirectory;

    private static string ResolveSteamDirectory(GuiSettings settings, string? detectedSteamDirectory) =>
        !string.IsNullOrWhiteSpace(settings.SteamDirectory)
            ? settings.SteamDirectory
            : detectedSteamDirectory ?? string.Empty;

    private static string BuildNetworkSignature(NetworkSettings? raw)
    {
        var normalized = NetworkSettingsValidator.Normalize(raw);
        var passwordHash = string.IsNullOrEmpty(normalized.ProxyPassword)
            ? string.Empty
            : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized.ProxyPassword)));
        return $"{normalized.DnsMode}|{normalized.DnsServers}|{normalized.ProxyMode}|" +
            $"{normalized.ProxyAddress}|{normalized.ProxyUsername}|{passwordHash}";
    }
}
