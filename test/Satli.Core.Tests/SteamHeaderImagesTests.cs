using System.Net;
using System.Text;
using Satli.Core.FileSystem;
using Satli.Core.Steam;
using Xunit;

namespace Satli.Core.Tests;

public sealed class SteamHeaderImagesTests : IDisposable
{
    private static readonly byte[] MinimalJpeg =
    [
        0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0xFF, 0xD9,
    ];
    private static readonly byte[] MinimalPng =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D,
    ];
    private static readonly byte[] MinimalWebp =
        "RIFF\x10\x00\x00\x00WEBPVP8 "u8.ToArray();

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("satli-headers-");

    public void Dispose()
    {
        if (_root.Parent?.FullName != Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())))
        {
            throw new InvalidOperationException("Unexpected test directory");
        }
        RecycleBin.DirectoryIfExists(_root.FullName);
    }

    [Theory]
    [InlineData("440", true)]
    [InlineData("1091500", true)]
    [InlineData("0", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("../440", false)]
    [InlineData("440a", false)]
    public void ValidatesAppIds(string appId, bool expected) =>
        Assert.Equal(expected, SteamHeaderImages.IsValidAppId(appId));

    [Fact]
    public void DetectsSupportedImageMagicBytesAndRejectsHtml()
    {
        Assert.True(SteamHeaderImages.IsSupportedImagePayload(MinimalJpeg));
        Assert.True(SteamHeaderImages.IsSupportedImagePayload(MinimalPng));
        Assert.True(SteamHeaderImages.IsSupportedImagePayload(MinimalWebp));
        Assert.False(SteamHeaderImages.IsSupportedImagePayload("<html>404</html>"u8));
        Assert.False(SteamHeaderImages.IsSupportedImagePayload([0xFF, 0xD8]));
    }

    [Theory]
    [InlineData("https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/440/header.jpg", true)]
    [InlineData("https://cdn.cloudflare.steamstatic.com/steam/apps/440/header.jpg", true)]
    [InlineData("https://steamcdn-a.akamaihd.net/steam/apps/440/header.jpg", true)]
    [InlineData("http://shared.fastly.steamstatic.com/store_item_assets/steam/apps/440/header.jpg", false)]
    [InlineData("https://evil.example/header.jpg", false)]
    [InlineData("https://steamstatic.com.evil.example/header.jpg", false)]
    public void AllowsOnlyHttpsSteamAssetHosts(string url, bool expected) =>
        Assert.Equal(expected, SteamHeaderImages.IsAllowedImageUri(new Uri(url)));

    [Fact]
    public void ExtractsValidatedHeaderUrlFromAppDetails()
    {
        var payload = Encoding.UTF8.GetBytes("""
            {
              "31337": {
                "success": true,
                "data": {
                  "header_image": "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/31337/abc123/header.jpg"
                }
              }
            }
            """);
        var uri = SteamHeaderImages.TryExtractAppDetailsHeaderUrl(payload, "31337");
        Assert.Equal(
            "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/31337/abc123/header.jpg",
            uri?.AbsoluteUri);

        var untrusted = Encoding.UTF8.GetBytes("""
            {
              "31337": {
                "success": true,
                "data": { "header_image": "https://example.invalid/header.jpg" }
              }
            }
            """);
        Assert.Null(SteamHeaderImages.TryExtractAppDetailsHeaderUrl(untrusted, "31337"));
    }

    [Fact]
    public void FindsLocalSteamHeadersAcrossFlatAndFolderLayouts()
    {
        var steamDir = Path.Combine(_root.FullName, "steam");
        var libraryCache = Path.Combine(steamDir, "appcache", "librarycache");
        Directory.CreateDirectory(libraryCache);

        var flat = Path.Combine(libraryCache, "440_header.jpg");
        File.WriteAllBytes(flat, MinimalJpeg);
        Assert.Equal(flat, SteamHeaderImages.FindLocalSteamHeader(steamDir, "440"));

        var appFolder = Path.Combine(libraryCache, "730");
        var hashedFolder = Path.Combine(appFolder, "abcdef0123");
        Directory.CreateDirectory(hashedFolder);
        var hashedHeader = Path.Combine(hashedFolder, "header.jpg");
        File.WriteAllBytes(hashedHeader, MinimalJpeg);
        Assert.Equal(hashedHeader, SteamHeaderImages.FindLocalSteamHeader(steamDir, "730"));

        var directHeader = Path.Combine(appFolder, "header.jpg");
        File.WriteAllBytes(directHeader, MinimalJpeg);
        Assert.Equal(directHeader, SteamHeaderImages.FindLocalSteamHeader(steamDir, "730"));
    }

    [Fact]
    public async Task OfflineReturnsOfflineWhenNotCachedAndUsesSteamCacheWhenAvailable()
    {
        var dataDir = Path.Combine(_root.FullName, "data");
        var steamDir = Path.Combine(_root.FullName, "steam");
        var handler = new StubHttpHandler(_ => throw new InvalidOperationException("Network should not be called"));
        using var client = new HttpClient(handler);

        var missing = await SteamHeaderImages.TryGetOrDownloadAsync(client, dataDir, steamDir, "550", offline: true);
        Assert.Equal(SteamHeaderStatus.Offline, missing.Status);

        var cachePath = Path.Combine(steamDir, "appcache", "librarycache", "550_header.jpg");
        Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
        File.WriteAllBytes(cachePath, MinimalJpeg);

        var found = await SteamHeaderImages.TryGetOrDownloadAsync(client, dataDir, steamDir, "550", offline: true);
        Assert.Equal(SteamHeaderStatus.Found, found.Status);
        Assert.Equal(SteamHeaderSource.SteamCache, found.Source);
        Assert.Equal(cachePath, found.FilePath);
    }

    [Fact]
    public async Task FallsBackToAppDetailsHashedUrlAndCachesAtomically()
    {
        var dataDir = Path.Combine(_root.FullName, "data");
        var hashedUrl = "https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/22222/deadbeef/header.jpg";
        var requested = new List<string>();
        var handler = new StubHttpHandler(request =>
        {
            var url = request.RequestUri!.AbsoluteUri;
            requested.Add(url);
            if (url == hashedUrl)
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(MinimalJpeg) };
            }
            if (request.RequestUri.Host == "store.steampowered.com")
            {
                var json = "{\"22222\":{\"success\":true,\"data\":{\"header_image\":\"" + hashedUrl + "\"}}}";
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json"),
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        using var client = new HttpClient(handler);

        var first = await SteamHeaderImages.TryGetOrDownloadAsync(client, dataDir, null, "22222", offline: false);
        Assert.Equal(SteamHeaderStatus.Found, first.Status);
        Assert.Equal(SteamHeaderSource.Network, first.Source);
        Assert.NotNull(first.FilePath);
        Assert.Equal(MinimalJpeg, File.ReadAllBytes(first.FilePath!));

        requested.Clear();
        var second = await SteamHeaderImages.TryGetOrDownloadAsync(client, dataDir, null, "22222", offline: false);
        Assert.Equal(SteamHeaderStatus.Found, second.Status);
        Assert.Equal(SteamHeaderSource.AppCache, second.Source);
        Assert.Empty(requested);
    }

    [Fact]
    public async Task ReplacesCorruptCacheAndDistinguishesNotFoundFromTransientFailure()
    {
        var dataDir = Path.Combine(_root.FullName, "data");
        var corruptCache = SteamHeaderImages.CacheFilePath(dataDir, "33333");
        Directory.CreateDirectory(Path.GetDirectoryName(corruptCache)!);
        File.WriteAllBytes(corruptCache, "not-an-image-at-all"u8.ToArray());

        var notFoundHandler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        using (var notFoundClient = new HttpClient(notFoundHandler))
        {
            var notFound = await SteamHeaderImages.TryGetOrDownloadAsync(
                notFoundClient, dataDir, null, "33333", offline: false);
            Assert.Equal(SteamHeaderStatus.NotFound, notFound.Status);
        }

        var errorHandler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        using (var errorClient = new HttpClient(errorHandler))
        {
            var transient = await SteamHeaderImages.TryGetOrDownloadAsync(
                errorClient, dataDir, null, "33333", offline: false);
            Assert.Equal(SteamHeaderStatus.TransientError, transient.Status);
        }
    }

    private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
