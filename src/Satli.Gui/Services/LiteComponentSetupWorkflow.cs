namespace Satli_Gui.Services;

/// <summary>Runs component setup after the user's single confirmation, then starts the selected Steam.</summary>
public sealed class LiteComponentSetupWorkflow(ISteamProcessController steam)
{
    public async Task<SteamMutationOutcome> ExecuteAsync(string steamDirectory, Func<Task> installAsync,
        Action<string>? progress = null)
    {
        var restartTarget = new SteamRestartTarget(Path.Combine(Path.GetFullPath(steamDirectory), "steam.exe"), ShowWindow: true);
        if (steam.IsRunning())
        {
            progress?.Invoke("正在关闭 Steam…");
            try { await steam.CloseForRestartAsync(); }
            catch (SteamProcessOperationException exception) when (exception.TimedOut)
            {
                progress?.Invoke("Steam 退出超时，正在强制关闭…");
                await steam.ForceCloseAsync();
            }
        }
        // A bootstrap process may reappear while Steam finishes shutting down.
        if (steam.IsRunning())
        {
            progress?.Invoke("正在结束剩余 Steam 进程…");
            await steam.ForceCloseAsync();
        }
        if (steam.IsRunning()) throw new SteamProcessOperationException("无法结束 Steam 进程，未开始组件安装。");

        progress?.Invoke("正在安装 Millennium 和 SATLI-lite…");
        await installAsync();
        progress?.Invoke("组件安装完成，正在检查 Steam 启动情况…");
        var startedAt = DateTime.UtcNow;
        try
        {
            await steam.RestartAsync(restartTarget);
            if (await Task.Run(() => HasNewCrashReport(steamDirectory, startedAt)))
                return new(true, true, false, "启动期间检测到新的 Millennium 崩溃报告。若 Steam 无法打开，请退出 Steam 后暂停 Millennium。");
            if (!steam.IsRunning(restartTarget.ExecutablePath))
                return new(true, true, false, "组件已安装，暂未检测到所选 Steam 持续运行。若更新结束后仍无法打开，可暂停 Millennium 再试。");
            progress?.Invoke("已检测到所选 Steam 进程仍在运行，请确认窗口已打开。");
            return new(true, true, true);
        }
        catch (Exception exception)
        {
            return new(true, true, false, $"组件已安装，但未能确认 Steam 启动（{exception.GetType().Name}）。请手动启动 Steam，仍无法打开时可暂停 Millennium。");
        }
    }

    private static bool HasNewCrashReport(string steamDirectory, DateTime startedAt)
    {
        var root = Path.Combine(steamDirectory, "millennium", "crashes");
        try
        {
            if (!Directory.Exists(root) || File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint)) return false;
            var options = new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint };
            return Directory.EnumerateDirectories(root, "millennium-*", options)
                .Any(dir => File.GetLastWriteTimeUtc(Path.Combine(dir, "crash.log")) >= startedAt);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
