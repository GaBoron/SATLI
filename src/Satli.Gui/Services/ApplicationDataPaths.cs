using Satli.Core.State;

namespace Satli_Gui.Services;

internal static class ApplicationDataPaths
{
    private const string CurrentDirectoryName = "SATLI";
    private const string LegacyDirectoryName = "SteamAchievementTranslationInstaller";
    private static readonly Lazy<string> DefaultLocalRoot = new(
        () => DefaultLocalApplicationDataRoot(),
        LazyThreadSafetyMode.ExecutionAndPublication);
    public static string DefaultDataDirectory => Path.Combine(
        DefaultLocalRoot.Value,
        CurrentDirectoryName);
    internal static string WebViewUserDataDirectory => WebViewUserDataDirectoryFor(
        DefaultDataDirectory);

    internal static string WebViewUserDataDirectoryFor(string applicationDataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationDataDirectory);
        return Path.Combine(applicationDataDirectory, "WebView2");
    }

    public static void MigrateDefaultDirectory(Action<MigrationReport> report) => DataDirectoryMigration.Migrate(
        DefaultLocalApplicationDataRoot(), report);

    internal static string DefaultLocalApplicationDataRoot(
        Func<string>? packagedLocalCachePath = null,
        Func<bool>? packageIdentityProbe = null)
    {
        var packaged = packageIdentityProbe?.Invoke()
            ?? new ApplicationDistributionService().UsesStoreManagedUpdates;
        if (packaged)
        {
            var localCache = packagedLocalCachePath?.Invoke()
                ?? Windows.Storage.ApplicationData.Current.LocalCacheFolder.Path;
            return Path.Combine(localCache, "Local");
        }

        return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    }

    internal static string MigrateStoredDataDirectory(
        string storedDirectory,
        string? localAppData = null)
    {
        if (string.IsNullOrWhiteSpace(storedDirectory))
        {
            return storedDirectory;
        }

        localAppData ??= Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);
        var legacy = Path.Combine(localAppData, LegacyDirectoryName);
        return Path.TrimEndingDirectorySeparator(storedDirectory).Equals(
            Path.TrimEndingDirectorySeparator(legacy),
            StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(localAppData, CurrentDirectoryName)
            : storedDirectory;
    }
}
