using Satli.Core.FileSystem;

namespace Satli.Core.State;

public sealed record MigrationReport(int Copied, int Preserved, int Failed)
{
    public bool HasWarnings => Preserved > 0 || Failed > 0;

    public string Message => $"旧数据目录迁移结束。补拷 {Copied} 项，保留原位 {Preserved} 项，失败 {Failed} 项。"
        + (Failed > 0 ? "下次启动将重试。" : "")
        + (HasWarnings ? "如需恢复，请先备份 SATLI 和同级 SteamAchievementTranslationInstaller 目录，再核对旧目录中的文件，避免直接覆盖。" : "");
}

public static class DataDirectoryMigration
{
    private const string Completed = ".satli-legacy-merge-complete";
    private static readonly object MigrationLock = new();

    public static string MigrateDefault(Action<MigrationReport>? report = null) =>
        Migrate(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), report);

    public static string Migrate(string localAppData, Action<MigrationReport>? report = null)
    {
        var current = Path.Combine(localAppData, "SATLI");
        var legacy = Path.Combine(localAppData, "SteamAchievementTranslationInstaller");
        lock (MigrationLock)
        {
            if (!Directory.Exists(legacy)) return current;
            var merge = new Merge();
            try
            {
                if (IsLink(legacy) || (Directory.Exists(current) && IsLink(current)))
                {
                    report?.Invoke(new(0, 1, 0));
                    return current;
                }

                var marker = Path.Combine(current, Completed);
                if (File.Exists(marker)) return current;
                var moved = false;
                if (!Directory.Exists(current))
                {
                    try
                    {
                        Directory.Move(legacy, current);
                        moved = true;
                    }
                    catch (Exception ex) when (IsFileError(ex))
                    {
                        // MSIX virtualization can prohibit renaming the entire directory.
                    }
                }

                if (moved)
                {
                    DeleteLegacyUpdatePackages(current);
                }
                else
                {
                    merge.CopyMissing(legacy, current);
                    // Never reintroduce files deliberately removed after a completed merge.
                    if (merge.Failed == 0)
                    {
                        using var receipt = File.Open(marker, FileMode.CreateNew, FileAccess.Write);
                    }
                }
            }
            catch (Exception ex) when (IsFileError(ex))
            {
                merge.Failed++;
            }
            report?.Invoke(new(merge.Copied, merge.Preserved, merge.Failed));
            return current;
        }
    }

    private static bool IsFileError(Exception ex) => ex is IOException or UnauthorizedAccessException;

    private static bool IsLink(string path) =>
        File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);

    private sealed class Merge
    {
        public int Copied;
        public int Preserved;
        public int Failed;

        public void CopyMissing(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (var entry in new DirectoryInfo(source).EnumerateFileSystemInfos())
            {
                try
                {
                    var target = Path.Combine(destination, entry.Name);
                    if (entry.Name.Equals(Completed, StringComparison.OrdinalIgnoreCase)
                        || entry.Attributes.HasFlag(FileAttributes.ReparsePoint)
                        || File.Exists(target)
                        || (Directory.Exists(target) && (entry is not DirectoryInfo || IsLink(target))))
                    {
                        Preserved++;
                        continue;
                    }

                    if (entry is DirectoryInfo)
                    {
                        CopyMissing(entry.FullName, target);
                    }
                    else
                    {
                        // Publish only complete files, without replacing a concurrent writer.
                        var stage = Path.Combine(destination, $".satli-{Guid.NewGuid():N}.tmp");
                        File.Copy(entry.FullName, stage);
                        try
                        {
                            File.Move(stage, target);
                        }
                        catch (Exception ex) when (IsFileError(ex))
                        {
                            RecycleBin.FileIfExists(stage);
                            throw;
                        }
                        Copied++;
                    }
                }
                catch (Exception ex) when (IsFileError(ex))
                {
                    Failed++;
                }
            }
        }
    }

    private static void DeleteLegacyUpdatePackages(string current)
    {
        var updates = Path.Combine(current, "updates");
        if (!Directory.Exists(updates) || IsLink(updates)) return;
        foreach (var pattern in new[] { "SATLInstaller-Setup-v*.exe", "SATLInstaller-Setup-v*.exe.part" })
        {
            foreach (var path in Directory.EnumerateFiles(updates, pattern))
            {
                if (!IsLink(path)) RecycleBin.FileIfExists(path);
            }
        }
    }
}
