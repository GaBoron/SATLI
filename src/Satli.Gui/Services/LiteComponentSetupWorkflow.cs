using Satli_Gui.Localization;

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
            progress?.Invoke(UiText.Get("ClosingSteam"));
            try { await steam.CloseForRestartAsync(); }
            catch (SteamProcessOperationException exception) when (exception.TimedOut)
            {
                progress?.Invoke(UiText.Get("ForceClosingAfterSteamTimeout"));
                await steam.ForceCloseAsync();
            }
        }
        // A bootstrap process may reappear while Steam finishes shutting down.
        if (steam.IsRunning())
        {
            progress?.Invoke(UiText.Get("ClosingRemainingSteamProcesses"));
            await steam.ForceCloseAsync();
        }
        if (steam.IsRunning()) throw new SteamProcessOperationException(UiText.Get("SteamStopFailedNoInstall"));

        progress?.Invoke(UiText.Get("InstallingMillenniumAndLite"));
        await installAsync();
        progress?.Invoke(UiText.Get("ComponentsInstalledCheckingSteam"));
        var startedAt = DateTime.UtcNow;
        try
        {
            await steam.RestartAsync(restartTarget);
            if (await Task.Run(() => HasNewCrashReport(steamDirectory, startedAt)))
                return new(true, true, false, UiText.Get("SteamStartupMillenniumCrash"));
            if (!steam.IsRunning(restartTarget.ExecutablePath))
                return new(true, true, false, UiText.Get("SteamStartupNotConfirmed"));
            progress?.Invoke(UiText.Get("ConfirmSteamWindowOpen"));
            return new(true, true, true);
        }
        catch (Exception exception)
        {
            return new(true, true, false, UiText.Format("InstalledButSteamStartupUnknown", exception.GetType().Name));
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
