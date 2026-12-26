using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Windows.AppLifecycle;
using Satli_Gui.Services;
using Satli_Gui.Localization;
using Satli_Gui.ViewModels;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace Satli_Gui;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : Application
{
    private AppInstance? _mainInstance;
    /// <summary>
    /// The main application window. Use <c>App.Window</c> from any class that needs
    /// the window reference (for dialogs, pickers, interop, etc.).
    /// </summary>
    public static Window Window { get; private set; } = null!;

    /// <summary>
    /// The UI thread dispatcher. Use <c>App.DispatcherQueue</c> to marshal calls
    /// to the UI thread. Fully qualified to avoid CS0104 ambiguity with
    /// <see cref="Windows.System.DispatcherQueue"/>.
    /// </summary>
    public static Microsoft.UI.Dispatching.DispatcherQueue DispatcherQueue { get; private set; } = null!;
    public static LogService Logs { get; } = new();
    internal static PrivacyPolicy Privacy { get; } = new(SettingsService.DefaultDataDirectory);
    internal static OpenAiPlanAccounts AiAccounts { get; } = new(Path.Combine(
        SettingsService.DefaultDataDirectory, "ai-plan.dat"));
    internal static GameInventoryPreloader InventoryPreloader { get; } = new(logs: Logs);
    internal static SteamHeaderImageService SteamHeaders { get; } = new(logs: Logs);
    private static readonly Lazy<MainViewModel> ViewModelInstance = new(() => new MainViewModel());
    public static MainViewModel ViewModel => ViewModelInstance.Value;

    /// <summary>
    /// The native window handle (HWND). Use for file pickers,
    /// <c>DataTransferManager</c>, and any WinRT interop that requires
    /// <c>InitializeWithWindow</c>.
    /// </summary>
    public static nint WindowHandle =>
        WinRT.Interop.WindowNative.GetWindowHandle(Window);

    /// <summary>
    /// Initializes the singleton application object.
    /// </summary>
    public App()
    {
        UnhandledException += App_UnhandledException;
        try
        {
            UiText.Initialize(new SettingsService().Startup.ReadUiLanguage());
            InitializeComponent();
        }
        catch (Exception exception)
        {
            LogStartupException(exception);
            throw;
        }
    }

    /// <summary>
    /// Invoked when the application is launched.
    /// </summary>
    /// <param name="args">Details about the launch request and process.</param>
    protected override async void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        try
        {
            DispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
            if (ElevatedCliWorker.TryGetPipeName(Environment.GetCommandLineArgs(), out var pipeName))
            {
                await ElevatedCliWorker.RunAsync(pipeName);
                Exit();
                return;
            }
            var current = AppInstance.GetCurrent();
            var activation = current.GetActivatedEventArgs();
            _mainInstance = AppInstance.FindOrRegisterForKey("SATLI.MainWindow");
            if (!_mainInstance.IsCurrent)
            {
                WindowActivationService.AllowForegroundActivation(_mainInstance.ProcessId);
                await _mainInstance.RedirectActivationToAsync(activation);
                Exit();
                return;
            }
            _mainInstance.Activated += MainInstance_Activated;
            var window = new MainWindow();
            Window = window;
            window.Closed += (_, _) =>
            {
                if (ViewModelInstance.IsValueCreated) ViewModel.LiteDiagnostics.Stop();
            };
            if (Privacy.IsAccepted())
            {
                await Task.Run(PrepareUserData);
                window.OpenDesktop();
            }
            else
            {
                window.ShowPrivacyPolicy();
            }
            WindowActivationService.ShowAndActivate(Window);
        }
        catch (Exception exception)
        {
            LogStartupException(exception);
            throw;
        }
    }

    internal static Satli.Core.State.MigrationReport? Migration { get; private set; }

    // Migrate only after consent, before creating a receipt in an otherwise empty destination.
    internal static void PrepareUserData()
    {
        try
        {
            ApplicationDataPaths.MigrateDefaultDirectory(result => Migration = result);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogStartupException(exception);
        }
    }

    internal static void StartMaintenance()
    {
        _ = CleanupLegacyGitHubCredentialsAsync();
        _ = CleanupCompletedUpdatesAsync();
    }

    private static async Task CleanupLegacyGitHubCredentialsAsync()
    {
        var result = new LegacyGitHubCredentialCleanupService().Cleanup();
        if (result.RecycledFiles.Count > 0)
        {
            await Logs.WriteAsync(
                "信息",
                "GitHub",
                $"已将 {result.RecycledFiles.Count} 个旧 GitHub 本地凭据文件移入回收站。");
        }
        foreach (var failure in result.Failures)
        {
            await Logs.WriteAsync("警告", "GitHub", failure);
        }
    }

    private static async Task CleanupCompletedUpdatesAsync()
    {
        var result = await new UpdatePackageCleanupService().CleanupWithRetryAsync();
        if (result.DeletedFiles.Count > 0)
        {
            await Logs.WriteAsync(
                "信息",
                "更新",
                $"已清理 {result.DeletedFiles.Count} 个当前或更早版本的更新安装包。");
        }
        foreach (var failure in result.Failures)
        {
            await Logs.WriteAsync("警告", "更新", failure);
        }
    }

    private static void MainInstance_Activated(object? sender, AppActivationArguments args)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (Window is null)
            {
                return;
            }
            WindowActivationService.ShowAndActivate(Window);
        });
    }

    private static void App_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        _ = Logs.WriteAsync("错误", "应用", $"发生未处理异常：{e.Exception.Message}");
        _ = Logs.WriteExceptionDetailsAsync("应用", e.Exception);
        LogStartupException(e.Exception);
    }

    private static void LogStartupException(Exception exception)
    {
        try
        {
            var directory = ApplicationDataPaths.DefaultDataDirectory;
            Directory.CreateDirectory(directory);
            File.WriteAllText(
                Path.Combine(directory, "startup-error.log"),
                $"{DateTimeOffset.Now:O}{Environment.NewLine}{exception}");
        }
        catch
        {
            // Startup logging must never hide the original exception.
        }
    }
}
