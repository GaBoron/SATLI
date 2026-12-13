using Satli.Core.FileSystem;
using Satli_Gui.Services;
using Xunit;

namespace Satli.Workflow.Tests;

public sealed class LiteComponentSetupTests
{
    [Fact]
    public async Task ConfirmationRunsCloseInstallRestartInOrder()
    {
        var steam = new SteamStub();
        var outcome = await new LiteComponentSetupWorkflow(steam).ExecuteAsync("C:/SelectedSteam", () =>
        {
            Assert.False(steam.Running);
            steam.Events.Add("install");
            return Task.CompletedTask;
        });
        Assert.Equal(new[] { "close", "install", "restart" }, steam.Events);
        Assert.True(outcome.OperationSucceeded && outcome.SteamRestarted);
        Assert.Equal(Path.GetFullPath("C:/SelectedSteam/steam.exe"), steam.RestartTarget!.ExecutablePath);
        Assert.True(steam.RestartTarget.ShowWindow);
    }

    [Fact]
    public async Task ExitTimeoutFallsBackToForceWithoutAnotherPrompt()
    {
        var steam = new SteamStub { CloseError = new SteamProcessOperationException("timeout", timedOut: true) };
        await new LiteComponentSetupWorkflow(steam).ExecuteAsync("C:/SelectedSteam", () =>
        {
            steam.Events.Add("install");
            return Task.CompletedTask;
        });
        Assert.Equal(new[] { "close", "force", "install", "restart" }, steam.Events);
    }

    [Fact]
    public async Task RemainingBootstrapIsStoppedBeforeInstall()
    {
        var steam = new SteamStub { RemainsRunningAfterClose = true };
        await new LiteComponentSetupWorkflow(steam).ExecuteAsync("C:/SelectedSteam", () =>
        {
            Assert.False(steam.Running);
            steam.Events.Add("install");
            return Task.CompletedTask;
        });
        Assert.Equal(new[] { "close", "force", "install", "restart" }, steam.Events);
    }

    [Fact]
    public async Task AlreadyStoppedSteamIsStartedAfterInstallation()
    {
        var steam = new SteamStub { Running = false };
        await new LiteComponentSetupWorkflow(steam).ExecuteAsync("C:/SelectedSteam", () =>
        {
            steam.Events.Add("install");
            return Task.CompletedTask;
        });
        Assert.Equal(new[] { "install", "restart" }, steam.Events);
    }

    [Fact]
    public async Task ShutdownFailureNeverStartsInstallation()
    {
        var steam = new SteamStub { CloseError = new SteamProcessOperationException("permission denied") };
        await Assert.ThrowsAsync<SteamProcessOperationException>(() =>
            new LiteComponentSetupWorkflow(steam).ExecuteAsync("C:/SelectedSteam", () => throw new Exception("must not run")));
        Assert.Equal(new[] { "close" }, steam.Events);
    }

    [Fact]
    public async Task InstallationFailureDoesNotReportSuccessOrRestart()
    {
        var steam = new SteamStub();
        await Assert.ThrowsAsync<IOException>(() => new LiteComponentSetupWorkflow(steam).ExecuteAsync(
            "C:/SelectedSteam", () => throw new IOException("download interrupted")));
        Assert.Equal(new[] { "close" }, steam.Events);
    }

    [Fact]
    public async Task RestartFailurePreservesSuccessfulInstallWithWarning()
    {
        var steam = new SteamStub { RestartError = true };
        var outcome = await new LiteComponentSetupWorkflow(steam).ExecuteAsync("C:/SelectedSteam", () => Task.CompletedTask);
        Assert.True(outcome.OperationSucceeded);
        Assert.False(outcome.SteamRestarted);
        Assert.Contains("组件已安装", outcome.RestartWarning);
    }

    [Fact]
    public async Task LaunchThatExitsImmediatelyWarnsWithoutReinstalling()
    {
        var steam = new SteamStub { ExitOnLaunch = true };
        var outcome = await new LiteComponentSetupWorkflow(steam).ExecuteAsync("C:/SelectedSteam", () => Task.CompletedTask);
        Assert.True(outcome.OperationSucceeded);
        Assert.False(outcome.SteamRestarted);
        Assert.Contains("暂停 Millennium", outcome.RestartWarning);
        Assert.Equal(new[] { "close", "restart" }, steam.Events);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnlyFreshCrashReportsWarnEvenWhenSteamProcessSurvives(bool fresh)
    {
        var root = Directory.CreateTempSubdirectory("satli-crash-check-");
        try
        {
            var path = Path.Combine(root.FullName, "millennium", "crashes", "millennium-001", "crash.log");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-1));
            var steam = new SteamStub
            {
                OnRestart = () => { if (fresh) File.SetLastWriteTimeUtc(path, DateTime.UtcNow); },
            };
            var outcome = await new LiteComponentSetupWorkflow(steam).ExecuteAsync(root.FullName, () => Task.CompletedTask);
            Assert.True(steam.Running);
            Assert.Equal(!fresh, outcome.SteamRestarted);
            if (fresh) Assert.Contains("崩溃报告", outcome.RestartWarning);
        }
        finally
        {
            if (root.Parent?.FullName != Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())))
                throw new InvalidOperationException("Unexpected crash test directory");
            RecycleBin.DirectoryIfExists(root.FullName);
        }
    }

    private sealed class SteamStub : ISteamProcessController
    {
        public List<string> Events { get; } = [];
        public bool Running { get; set; } = true;
        public bool RemainsRunningAfterClose { get; init; }
        public SteamProcessOperationException? CloseError { get; init; }
        public bool RestartError { get; init; }
        public SteamRestartTarget? RestartTarget { get; private set; }
        public bool ExitOnLaunch { get; init; }
        public Action? OnRestart { get; init; }
        public bool IsRunning(string? executablePath = null) => Running &&
            (executablePath is null || RestartTarget?.ExecutablePath == executablePath);
        public Task ForceCloseAsync() { Events.Add("force"); Running = false; return Task.CompletedTask; }
        public Task<SteamRestartTarget> CloseForRestartAsync()
        {
            Events.Add("close");
            if (CloseError is not null) throw CloseError;
            Running = RemainsRunningAfterClose;
            return Task.FromResult(new SteamRestartTarget("C:/OriginalSteam/steam.exe"));
        }
        public Task RestartAsync(SteamRestartTarget target)
        {
            Events.Add("restart");
            RestartTarget = target;
            if (RestartError) throw new IOException("launch failed");
            Running = !ExitOnLaunch;
            OnRestart?.Invoke();
            return Task.CompletedTask;
        }
    }
}
