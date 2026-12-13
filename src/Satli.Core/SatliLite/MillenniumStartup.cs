using System.Reflection.PortableExecutable;
using Satli.Core.FileSystem;
using Satli.Core.Steam;

namespace Satli.Core.SatliLite;

/// <summary>Controls only the Windows bootstrap, never the user's plugins, settings or translations.</summary>
public static class MillenniumStartup
{
    private const string Bootstrap = "wsock32.dll";
    private const string Paused = "wsock32.dll.satli-disabled";

    // SHA-256 of the bootstrap and matching core extracted from verified official Windows x86_64 ZIPs.
    private static readonly Dictionary<string, string> KnownPairs = new()
    {
        // v3.6.3
        ["1a324a922067b325ea67223abd044d751ad7fc42713eb2f05cb6c3e93395249c"] =
            "e3f41b112f481e6d314dd3336ef260b56c2871e2965ad01dc9a83393bfb66fec",
        // v3.7.0
        ["dba18e3f19f16abcec5ff1cf9b43fb2d0a2361935c5fbfa4ff93ea0a1c94dae0"] =
            "2b503a3ddf73d54d662f4ac9077ae1b975897c4cff54adddbecb65c20cf43e0d",
    };

    internal static string CorePath(string steam) => Path.Combine(steam, "millennium", "lib", "millennium.dll");
    public static bool HasBootstrap(string steam) => File.Exists(Path.Combine(steam, Bootstrap));
    public static bool IsPaused(string steam) => !HasBootstrap(steam) && File.Exists(Path.Combine(steam, Paused));

    internal static void RequireCompatibleSteam(string steam)
    {
        // The Windows bootstrap builds the full core path in a MAX_PATH buffer.
        if (CorePath(steam).Length >= 260)
            throw new PreflightException("Steam 路径过长，Millennium 无法安全加载。请使用较短的 Steam 安装路径。");
        var path = Path.Combine(steam, "steam.exe");
        FileOperations.EnsureNoReparsePoints(path);
        try
        {
            using var file = File.OpenRead(path);
            using var reader = new PEReader(file);
            if (reader.PEHeaders.CoffHeader.Machine != Machine.Amd64 || reader.PEHeaders.PEHeader is null)
                throw new PreflightException("Millennium 自动安装仅支持 x64 版 Steam。请先更新 Steam。");
        }
        catch (BadImageFormatException exception)
        {
            throw new PreflightException("无法识别 steam.exe 的架构，请检查 Steam 安装。", exception);
        }
    }

    public static void SetPaused(string steamDirectory, bool pause, Func<bool>? steamRunning = null)
    {
        var steam = SteamLocator.ValidateSteamDirectory(steamDirectory);
        var source = Path.Combine(steam, pause ? Bootstrap : Paused);
        var destination = Path.Combine(steam, pause ? Paused : Bootstrap);
        FileOperations.EnsureNoReparsePoints(source);
        FileOperations.EnsureNoReparsePoints(destination);
        if (Path.Exists(destination) || !File.Exists(source))
            throw new PreflightException("启动文件已变化或目标已存在，未覆盖任何文件。请刷新状态。");
        if (new FileInfo(source).Length > 1024 * 1024
            || !KnownPairs.TryGetValue(FileOperations.Sha256(source), out var expectedCore))
            throw new PreflightException("无法确认启动文件属于受支持的 Millennium 版本。文件未改动，请使用 Millennium 官方安装器检查。");
        if (!pause)
        {
            RequireCompatibleSteam(steam);
            var core = CorePath(steam);
            FileOperations.EnsureNoReparsePoints(core);
            if (!File.Exists(core) || new FileInfo(core).Length > 64 * 1024 * 1024
                || FileOperations.Sha256(core) != expectedCore)
                throw new PreflightException("Millennium 核心缺失或版本不匹配，已保持暂停。请使用官方安装器修复。");
        }
        if ((steamRunning ?? SteamLocator.IsSteamRunning)())
            throw new PreflightException("请完全退出 Steam 后再更改 Millennium 启动状态。");
        File.Move(source, destination);
    }
}
