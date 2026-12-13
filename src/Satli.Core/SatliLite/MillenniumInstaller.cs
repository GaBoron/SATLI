using System.IO.Compression;
using Satli.Core.FileSystem;
using Satli.Core.Steam;

namespace Satli.Core.SatliLite;

/// <summary>Installs the official Windows payload without running a second network-dependent installer.</summary>
public static class MillenniumInstaller
{
    private static readonly SemaphoreSlim InstallGate = new(1, 1);

    public static async Task<(bool HostInstalled, LitePluginInstallResult Plugin)> InstallWithLiteAsync(
        string steamDirectory, HttpClient client,
        string? cacheDirectory = null, CancellationToken cancellationToken = default, Func<bool>? steamRunning = null,
        Action<string>? onProgress = null)
    {
        steamDirectory = Path.TrimEndingDirectorySeparator(SteamLocator.ValidateSteamDirectory(steamDirectory));
        await InstallGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var installHost = MillenniumInstallation.NeedsInstallation(steamDirectory);
            RequireSteamStopped(steamRunning);
            var plugin = await LitePluginInstaller.PrepareAsync(steamDirectory, client, cacheDirectory,
                cancellationToken, onProgress).ConfigureAwait(false);
            if (!installHost)
            {
                RequireSteamStopped(steamRunning);
                if (MillenniumInstallation.NeedsInstallation(steamDirectory))
                    throw new PreflightException("安装期间 Millennium 发生变化，请重新检查。");
                return (false, LitePluginInstaller.Publish(steamDirectory, plugin, cancellationToken));
            }

            var payload = await OfficialReleaseDownloader.DownloadAsync("SteamClientHomebrew/Millennium", tag =>
            {
                // Older cached installers predate the Windows CDP shutdown fix (Millennium #986).
                if (!Version.TryParse(tag.TrimStart('v'), out var version) || version < new Version(3, 7, 0))
                    throw new IntegrityException("为避免旧版启动兼容性问题，新安装需要 Millennium 3.7.0 或更高版本。");
                return $"millennium-{tag}-windows-x86_64.zip";
            }, client, cacheDirectory, cancellationToken, onProgress, ComponentReleaseFallbacks.Millennium).ConfigureAwait(false);
            if (!MillenniumInstallation.NeedsInstallation(steamDirectory))
                throw new PreflightException("下载期间检测到新的 Millennium 安装，请重新检查。");
            RequireSteamStopped(steamRunning);
            onProgress?.Invoke("正在安装已校验的组件，最后写入 Millennium 启动文件。");
            return (true, InstallArchive(payload, plugin, steamDirectory, cancellationToken, steamRunning));
        }
        finally { InstallGate.Release(); }
    }

    private static void RequireSteamStopped(Func<bool>? steamRunning)
    {
        if ((steamRunning ?? SteamLocator.IsSteamRunning)())
            throw new PreflightException("检测到 Steam 仍在运行，未写入 Millennium 组件。");
    }

    private static LitePluginInstallResult InstallArchive(byte[] payload, byte[]? plugin, string steam,
        CancellationToken cancellationToken, Func<bool>? steamRunning)
    {
        using var archive = new ZipArchive(new MemoryStream(payload), ZipArchiveMode.Read);
        if (archive.Entries.Count is < 1 or > 512) throw new IntegrityException("Millennium 安装包文件数量无效。");
        var files = new List<(ZipArchiveEntry Entry, string Relative, string Destination)>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var entry in archive.Entries)
        {
            var relative = entry.FullName.Replace('\\', '/');
            var parts = relative.TrimEnd('/').Split('/');
            if (parts.Any(part => string.IsNullOrWhiteSpace(part) || part is "." or ".."
                || part.EndsWith('.') || part.EndsWith(' ') || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                || !names.Add(relative.TrimEnd('/')) || (entry.ExternalAttributes >> 16 & 0xF000) == 0xA000)
                throw new IntegrityException("Millennium 安装包包含不安全或重复路径。");
            if (relative != "wsock32.dll" && relative != "millennium/"
                && !relative.StartsWith("millennium/lib/", StringComparison.Ordinal)
                && !relative.StartsWith("millennium/bin/", StringComparison.Ordinal))
                throw new IntegrityException("Millennium 安装包包含不支持的文件路径，请使用官方安装器检查。");
            if (relative.EndsWith('/')) continue;
            total = checked(total + entry.Length);
            if (entry.Length < 1 || total > 256 * 1024 * 1024) throw new IntegrityException("Millennium 解压大小无效。");
            var destination = Path.GetFullPath(Path.Combine(steam, relative));
            if (!destination.StartsWith(steam + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IntegrityException("Millennium 文件路径超出 Steam 目录。");
            FileOperations.EnsureNoReparsePoints(destination);
            if (File.Exists(destination) || Directory.Exists(destination))
                throw new PreflightException($"Millennium 安装位置已有文件：{relative}。为保留现有组件，本次未覆盖，请检查安装状态。");
            files.Add((entry, relative, destination));
        }
        if (!files.Any(file => file.Relative == "wsock32.dll")
            || !files.Any(file => file.Relative == "millennium/lib/millennium.dll"))
            throw new IntegrityException("Millennium 安装包缺少启动或核心组件。");

        var staging = Path.Combine(steam, ".satli-millennium-" + Guid.NewGuid().ToString("N"));
        FileOperations.EnsureNoReparsePoints(staging);
        var committed = new List<string>();
        try
        {
            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var staged = Path.Combine(staging, file.Relative);
                Directory.CreateDirectory(Path.GetDirectoryName(staged)!);
                using var source = file.Entry.Open();
                using var target = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                source.CopyTo(target);
                if (target.Length != file.Entry.Length) throw new IntegrityException("Millennium 文件解压不完整。");
                target.Flush(true);
            }
            // Steam loads wsock32.dll on startup. Keep it out of reach until all dependencies and lite are ready.
            var bootstrap = files.Single(file => file.Relative == "wsock32.dll");
            foreach (var file in files.Where(file => file.Relative != "wsock32.dll"))
            {
                cancellationToken.ThrowIfCancellationRequested();
                RequireSteamStopped(steamRunning);
                FileOperations.EnsureNoReparsePoints(file.Destination);
                Directory.CreateDirectory(Path.GetDirectoryName(file.Destination)!);
                File.Move(Path.Combine(staging, file.Relative), file.Destination);
                committed.Add(file.Destination);
            }
            RequireSteamStopped(steamRunning);
            var result = LitePluginInstaller.Publish(steam, plugin, cancellationToken);
            if (!result.AlreadyInstalled) committed.Add(result.PluginPath);
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var file in files.Where(file => file.Relative != "wsock32.dll"))
            {
                FileOperations.EnsureNoReparsePoints(file.Destination);
                if (!File.Exists(file.Destination) || new FileInfo(file.Destination).Length != file.Entry.Length)
                    throw new IntegrityException("Millennium 组件丢失或不完整，未启用启动文件。请检查安全软件的隔离记录。");
            }
            FileOperations.EnsureNoReparsePoints(bootstrap.Destination);
            RequireSteamStopped(steamRunning);
            File.Move(Path.Combine(staging, bootstrap.Relative), bootstrap.Destination);
            return result;
        }
        catch
        {
            foreach (var path in committed.AsEnumerable().Reverse()) RecycleBin.FileIfExists(path);
            throw;
        }
        finally { RecycleBin.DirectoryIfExists(staging); }
    }
}
