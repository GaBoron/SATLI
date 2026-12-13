using Satli.Core.FileSystem;
using Satli.Core.Steam;

namespace Satli.Core.SatliLite;

public sealed record LitePluginInstallResult(string PluginPath, bool AlreadyInstalled);

/// <summary>Installs the official plugin once and retires only the explicitly selected legacy package.</summary>
public static class LitePluginInstaller
{
    public static string PluginPath(string steamDirectory) => Path.Combine(
        Path.GetFullPath(steamDirectory), "millennium", "plugins", "satli-lite.star");

    public static string LegacyPluginPath(string steamDirectory) => Path.Combine(
        Path.GetFullPath(steamDirectory), "millennium", "plugins", "satli.star");

    public static bool RetireLegacyBridge(string steamDirectory, Func<bool>? steamRunning = null)
    {
        steamDirectory = SteamLocator.ValidateSteamDirectory(steamDirectory);
        var legacy = LegacyPluginPath(steamDirectory);
        FileOperations.EnsureNoReparsePoints(legacy);
        if (!File.Exists(legacy)) return false;
        if ((steamRunning ?? SteamLocator.IsSteamRunning)())
            throw new PreflightException("请先正常退出 Steam，再将旧 satli.star 移入回收站；快照、译文和备份会保留。");
        RecycleBin.FileIfExists(legacy);
        return true;
    }

    internal static async Task<byte[]?> PrepareAsync(string steamDirectory, HttpClient client,
        string? cacheDirectory, CancellationToken cancellationToken, Action<string>? onProgress)
    {
        var destination = PluginPath(steamDirectory);
        FileOperations.EnsureNoReparsePoints(destination);
        if (Directory.Exists(destination)) throw new PreflightException("插件目标路径已被目录占用，请检查 Steam 路径。");
        if (File.Exists(destination)) return null; // lite owns its subsequent updates and private data.
        if (File.Exists(LegacyPluginPath(steamDirectory)))
            throw new PreflightException("发现旧 SATLI 显示桥。请退出 Steam 并确认移除旧桥后，再安装 lite。");
        return await OfficialReleaseDownloader.DownloadAsync("GaBoron/SATLI-lite", _ => "satli-lite.star",
            client, cacheDirectory, cancellationToken, onProgress, ComponentReleaseFallbacks.Lite).ConfigureAwait(false);
    }

    internal static LitePluginInstallResult Publish(string steamDirectory, byte[]? bytes, CancellationToken cancellationToken)
    {
        var destination = PluginPath(steamDirectory);
        FileOperations.EnsureNoReparsePoints(destination);
        if (File.Exists(destination)) return new(destination, true);
        if (bytes is null) throw new PreflightException("安装期间 lite 文件发生变化，请重新检查。");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                65536, FileOptions.WriteThrough))
            {
                output.Write(bytes);
                output.Flush(true);
            }
            cancellationToken.ThrowIfCancellationRequested();
            FileOperations.EnsureNoReparsePoints(destination);
            if (File.Exists(LegacyPluginPath(steamDirectory)))
                throw new PreflightException("下载期间出现旧显示桥，请先确认迁移；本次不会安装 lite。");
            try { File.Move(temporary, destination); }
            catch (IOException) when (File.Exists(destination)) { return new(destination, true); }
            return new(destination, false);
        }
        finally { RecycleBin.FileIfExists(temporary); }
    }
}
