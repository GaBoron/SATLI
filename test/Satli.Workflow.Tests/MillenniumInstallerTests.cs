using System.IO.Compression;
using System.Net;
using System.Text.Json;
using Satli.Core;
using Satli.Core.FileSystem;
using Satli.Core.SatliLite;
using Xunit;

namespace Satli.Workflow.Tests;

public sealed class MillenniumInstallerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("satli-setup-").FullName;
    private string Loader => Path.Combine(_root, "wsock32.dll");
    private string Core => Path.Combine(_root, "millennium", "lib", "millennium.dll");
    private string Plugin => LitePluginInstaller.PluginPath(_root);

    public MillenniumInstallerTests()
    {
        // Use an x64 PE as the target without executing it or consulting any local Steam installation.
        File.Copy(Environment.ProcessPath!, Path.Combine(_root, "steam.exe"));
    }

    [Fact]
    public void InvalidSteamExecutableIsRejectedBeforeSetup()
    {
        File.WriteAllText(Path.Combine(_root, "steam.exe"), "invalid");
        Assert.Throws<PreflightException>(() => MillenniumInstallation.NeedsInstallation(_root));
        Assert.False(File.Exists(Loader));
    }

    [Fact]
    public async Task SteamReturningBeforeActivationRollsBackWithoutEverExposingBootstrap()
    {
        using var http = new HttpClient(new Releases());
        bool SteamRunning()
        {
            Assert.False(File.Exists(Loader));
            return File.Exists(Plugin) && File.Exists(Core);
        }
        await Assert.ThrowsAsync<PreflightException>(() =>
            MillenniumInstaller.InstallWithLiteAsync(_root, http, steamRunning: SteamRunning));
        Assert.False(File.Exists(Loader) || File.Exists(Core) || File.Exists(Plugin));
    }

    [Fact]
    public async Task OldCachedHostIsSkippedAndExistingLiteIsPreserved()
    {
        var cache = Directory.CreateDirectory(Path.Combine(_root, "component-downloads", "SteamClientHomebrew-Millennium"));
        var old = Releases.Archive("old");
        const string name = "millennium-v3.6.3-windows-x86_64.zip";
        File.WriteAllBytes(Path.Combine(cache.FullName, "release.json"),
            Releases.Metadata("SteamClientHomebrew/Millennium", "v3.6.3", name, old));
        File.WriteAllBytes(Path.Combine(cache.FullName, name), old);
        Directory.CreateDirectory(Path.GetDirectoryName(Plugin)!);
        File.WriteAllText(Plugin, "existing");
        using var http = new HttpClient(new Releases());
        var result = await MillenniumInstaller.InstallWithLiteAsync(_root, http, _root, steamRunning: () => false);
        Assert.True(result.HostInstalled && result.Plugin.AlreadyInstalled);
        Assert.Equal("existing", File.ReadAllText(Plugin));
        Assert.Equal("new", File.ReadAllText(Core));
        Assert.True(File.Exists(Loader));
    }

    [Fact]
    public async Task PluginDownloadFailureLeavesSteamUntouched()
    {
        using var http = new HttpClient(new Releases(failPlugin: true));
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            MillenniumInstaller.InstallWithLiteAsync(_root, http, steamRunning: () => false));
        Assert.False(File.Exists(Loader) || File.Exists(Core) || File.Exists(Plugin));
    }

    [Fact]
    public async Task UnknownBootstrapCannotBePausedOrOverwritten()
    {
        File.WriteAllText(Loader, "another application");
        Assert.Throws<PreflightException>(() => MillenniumStartup.SetPaused(_root, true, () => false));
        Assert.Throws<PreflightException>(() => MillenniumInstallation.NeedsInstallation(_root));
        var status = await new LiteClient(_root, _root, () => false).InspectSetupAsync();
        Assert.Equal("millennium_incomplete", status.Connection.State);
        Assert.Equal("another application", File.ReadAllText(Loader));
    }

    [Fact]
    public async Task PausedBootstrapCannotBeReactivatedBySetupOrUnverifiedRestore()
    {
        File.WriteAllText(Loader + ".satli-disabled", "unknown");
        var status = await new LiteClient(_root, _root, () => false).InspectSetupAsync();
        Assert.Equal("millennium_paused", status.Connection.State);
        Assert.Throws<PreflightException>(() => MillenniumInstallation.NeedsInstallation(_root));
        Assert.Throws<PreflightException>(() => MillenniumStartup.SetPaused(_root, false, () => false));
        Assert.False(File.Exists(Loader));
    }

    public void Dispose()
    {
        if (Directory.GetParent(_root)?.FullName != Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())))
            throw new InvalidOperationException("Unexpected setup test directory");
        RecycleBin.DirectoryIfExists(_root);
    }

    private sealed class Releases(bool failPlugin = false) : HttpMessageHandler
    {
        private readonly byte[] _host = Archive("new");

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!;
            var lite = url.AbsolutePath.Contains("SATLI-lite");
            var bytes = lite ? "plugin"u8.ToArray() : _host;
            if (url.Host == "api.github.com")
                bytes = lite ? Metadata("GaBoron/SATLI-lite", "v0.3.0", "satli-lite.star", bytes)
                    : Metadata("SteamClientHomebrew/Millennium", "v3.7.0", "millennium-v3.7.0-windows-x86_64.zip", bytes);
            else if (lite && failPlugin)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        }

        public static byte[] Metadata(string repo, string tag, string name, byte[] bytes) =>
            JsonSerializer.SerializeToUtf8Bytes(new
            {
                tag_name = tag, draft = false, prerelease = false,
                assets = new[] { new { name, size = bytes.Length, state = "uploaded",
                    digest = "sha256:" + FileOperations.Sha256(bytes),
                    browser_download_url = $"https://github.com/{repo}/releases/download/{tag}/{name}" } },
            });

        public static byte[] Archive(string marker)
        {
            using var memory = new MemoryStream();
            using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (var path in new[] { "wsock32.dll", "millennium/lib/millennium.dll" })
                {
                    using var writer = new StreamWriter(zip.CreateEntry(path).Open());
                    writer.Write(marker);
                }
            }
            return memory.ToArray();
        }
    }
}
