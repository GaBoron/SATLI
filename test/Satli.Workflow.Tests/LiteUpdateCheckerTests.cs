using System.Net;
using System.Text.Json;
using Satli.Core.FileSystem;
using Satli.Core.SatliLite;
using Xunit;

namespace Satli.Workflow.Tests;

public sealed class LiteUpdateCheckerTests : IDisposable
{
    private readonly string _steam = Directory.CreateTempSubdirectory("satli-lite-check-").FullName;
    private readonly LiteClient _lite;
    private readonly string _protocol;

    public LiteUpdateCheckerTests()
    {
        _lite = new LiteClient(_steam, _steam, () => false);
        _protocol = Path.Combine(_steam, "millennium", "config", "satli-lite", "external", "v1", "protocol.json");
        Directory.CreateDirectory(Path.GetDirectoryName(_protocol)!);
        Directory.CreateDirectory(Path.GetDirectoryName(_lite.PluginPath)!);
        File.WriteAllText(Path.Combine(_steam, "millennium.dll"), "fixture");
    }

    [Theory]
    [InlineData("0.9.9", LiteUpdateState.UpdateAvailable)]
    [InlineData("0.10.0", LiteUpdateState.NoUpdate)]
    [InlineData("1.0.0", LiteUpdateState.NoUpdate)]
    public async Task ComparesReportedVersionNumericallyEvenWhenSteamIsClosed(string current, LiteUpdateState state)
    {
        Install(current);
        using var http = new HttpClient(new Handler(request =>
        {
            Assert.Equal(HttpMethod.Head, request.Method);
            Assert.Equal("https://github.com/GaBoron/SATLI-lite/releases/latest", request.RequestUri!.AbsoluteUri);
            return Redirect("https://github.com/GaBoron/SATLI-lite/releases/tag/v0.10.0");
        }));
        var result = await LiteUpdateChecker.CheckAsync(_lite, http);
        Assert.Equal(state, result.State);
        Assert.Equal(Version.Parse(current), result.Current);
        Assert.Equal(new Version(0, 10, 0), result.Latest);
        Assert.Equal("original", File.ReadAllText(_lite.PluginPath));
    }

    [Fact]
    public async Task ConnectedCompatiblePluginCanStillNeedAnUpdate()
    {
        Install("0.3.0");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(_protocol)!, "runtime.json"), JsonSerializer.Serialize(new
        {
            protocol = 1, backend_running = true, accepting_requests = true,
            heartbeat_at = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        }));
        var live = new LiteClient(_steam, _steam, () => true);
        Assert.True((await live.InspectAsync()).Connected);
        using var http = new HttpClient(new Handler(_ =>
            Redirect("https://github.com/GaBoron/SATLI-lite/releases/tag/v0.4.0")));
        Assert.Equal(LiteUpdateState.UpdateAvailable, (await LiteUpdateChecker.CheckAsync(live, http)).State);
    }

    [Fact]
    public async Task RestartDuringCheckUsesNewlyPublishedVersion()
    {
        Install("0.3.0");
        using var http = new HttpClient(new Handler(_ =>
        {
            Install("0.4.0");
            return Redirect("https://github.com/GaBoron/SATLI-lite/releases/tag/v0.4.0");
        }));
        var result = await LiteUpdateChecker.CheckAsync(_lite, http);
        Assert.Equal(LiteUpdateState.NoUpdate, result.State);
        Assert.Equal(new Version(0, 4, 0), result.Current);
    }

    [Fact]
    public async Task UnreachableReleaseSourcesDoNotClaimThereIsNoUpdate()
    {
        Install("0.3.0");
        using var http = new HttpClient(new Handler(request => request.Method == HttpMethod.Head
            ? throw new HttpRequestException()
            : new(HttpStatusCode.TooManyRequests)));
        var failure = await Assert.ThrowsAsync<HttpRequestException>(() => LiteUpdateChecker.CheckAsync(_lite, http));
        Assert.Equal(HttpStatusCode.TooManyRequests, failure.StatusCode);
    }

    [Fact]
    public async Task MissingUninitializedAndInvalidVersionsNeverProduceNetworkRequestsOrCurrentStatus()
    {
        using var http = new HttpClient(new Handler(_ => throw new InvalidOperationException("Unexpected request")));
        Assert.Equal(LiteUpdateState.NotInstalled, (await LiteUpdateChecker.CheckAsync(_lite, http)).State);
        File.WriteAllText(_lite.PluginPath, "original");
        Assert.Equal(LiteUpdateState.VersionUnknown, (await LiteUpdateChecker.CheckAsync(_lite, http)).State);
        Install("0.4");
        Assert.Equal(LiteUpdateState.VersionUnknown, (await LiteUpdateChecker.CheckAsync(_lite, http)).State);
        Install("0.4.0", protocol: 2);
        Assert.Equal(LiteUpdateState.Incompatible, (await LiteUpdateChecker.CheckAsync(_lite, http)).State);
    }

    [Fact]
    public async Task PackageReplacedDuringCheckRequiresRestartInsteadOfAnotherDownload()
    {
        Install("0.3.0");
        using var http = new HttpClient(new Handler(_ =>
        {
            File.SetLastWriteTimeUtc(_lite.PluginPath, File.GetLastWriteTimeUtc(_protocol).AddSeconds(5));
            return Redirect("https://github.com/GaBoron/SATLI-lite/releases/tag/v0.4.0");
        }));
        Assert.Equal(LiteUpdateState.RestartSuggested, (await LiteUpdateChecker.CheckAsync(_lite, http)).State);
        using var offline = new HttpClient(new Handler(_ => throw new InvalidOperationException("Unexpected request")));
        Assert.Equal(LiteUpdateState.RestartSuggested, (await LiteUpdateChecker.CheckAsync(_lite, offline)).State);
    }

    [Fact]
    public async Task RejectsUnrelatedRedirectAndUsesOfficialApiInstead()
    {
        Install("0.3.0");
        using var http = new HttpClient(new Handler(request =>
        {
            if (request.Method == HttpMethod.Head)
                return Redirect("https://github.com/GaBoron/SATLI/releases/tag/v4.0.0");
            Assert.Equal("https://api.github.com/repos/GaBoron/SATLI-lite/releases/latest", request.RequestUri!.AbsoluteUri);
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"draft":false,"prerelease":false,"tag_name":"v0.4.0"}"""),
            };
        }));
        var result = await LiteUpdateChecker.CheckAsync(_lite, http);
        Assert.Equal(new Version(0, 4, 0), result.Latest);
    }

    [Theory]
    [InlineData(true, false, "v1.0.0")]
    [InlineData(false, true, "v1.0.0")]
    [InlineData(false, false, "v1.0.0-rc1")]
    [InlineData(false, false, "v1.0.0.1")]
    public async Task InvalidReleasesCannotTriggerUpdateOrClaimCurrent(bool draft, bool prerelease, string tag)
    {
        Install("0.3.0");
        using var http = new HttpClient(new Handler(request => request.Method == HttpMethod.Head
            ? Redirect("https://github.com/GaBoron/SATLI-lite/releases/tag/v1.0.0-beta")
            : new(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { draft, prerelease, tag_name = tag })),
            }));
        await Assert.ThrowsAsync<InvalidDataException>(() => LiteUpdateChecker.CheckAsync(_lite, http));
    }

    [Fact]
    public async Task CancellationDoesNotFallThroughToAlternateSource()
    {
        Install("0.3.0");
        using var cancellation = new CancellationTokenSource();
        using var http = new HttpClient(new Handler(request =>
        {
            Assert.Equal(HttpMethod.Head, request.Method);
            cancellation.Cancel();
            throw new OperationCanceledException(cancellation.Token);
        }));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            LiteUpdateChecker.CheckAsync(_lite, http, cancellation.Token));
    }

    private void Install(string version, int protocol = 1)
    {
        File.WriteAllText(_lite.PluginPath, "original");
        File.WriteAllText(_protocol, JsonSerializer.Serialize(new
        {
            protocol, plugin_id = "com.gaboron.satli-lite", plugin_version = version,
            operations = new[] { "import", "query_app" },
        }));
        File.SetLastWriteTimeUtc(_lite.PluginPath, File.GetLastWriteTimeUtc(_protocol).AddMinutes(-1));
    }

    private static HttpResponseMessage Redirect(string url) =>
        new(HttpStatusCode.Found) { Headers = { Location = new Uri(url) } };

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(respond(request));
    }

    public void Dispose()
    {
        if (Directory.GetParent(_steam)?.FullName != Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())))
            throw new InvalidOperationException("Unexpected test directory");
        RecycleBin.DirectoryIfExists(_steam);
    }
}
