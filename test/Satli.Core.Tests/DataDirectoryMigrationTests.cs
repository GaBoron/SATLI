using Satli.Core.FileSystem;
using Satli.Core.State;
using Xunit;

namespace Satli.Core.Tests;

public sealed class DataDirectoryMigrationTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("satli-migration-");
    private string Current => Path.Combine(_root.FullName, "SATLI");
    private string Legacy => Path.Combine(_root.FullName, "SteamAchievementTranslationInstaller");

    [Fact]
    public void LegacyOnlyMovesOnce()
    {
        Directory.CreateDirectory(Legacy);
        File.WriteAllText(Path.Combine(Legacy, "settings.json"), "old");
        Assert.Equal(Current, DataDirectoryMigration.Migrate(_root.FullName));
        Assert.False(Directory.Exists(Legacy));
        Assert.Equal(Current, DataDirectoryMigration.Migrate(_root.FullName));
        Assert.Equal("old", File.ReadAllText(Path.Combine(Current, "settings.json")));
    }

    [Fact]
    public void CoexistencePreservesBothVersionsAndDoesNotReplayAfterRestart()
    {
        Directory.CreateDirectory(Path.Combine(Legacy, "backups"));
        Directory.CreateDirectory(Current);
        File.WriteAllText(Path.Combine(Current, "settings.json"), "new");
        File.WriteAllText(Path.Combine(Legacy, "settings.json"), "old");
        File.WriteAllText(Path.Combine(Legacy, "backups", "original.bin"), "original");
        File.WriteAllText(Path.Combine(Current, "revisions"), "keep");
        Directory.CreateDirectory(Path.Combine(Legacy, "revisions"));

        MigrationReport? report = null;
        Assert.Equal(Current, DataDirectoryMigration.Migrate(_root.FullName, r => report = r));
        Assert.Equal(new MigrationReport(1, 2, 0), report);
        Assert.Equal("old", File.ReadAllText(Path.Combine(Legacy, "settings.json")));
        Assert.Equal("new", File.ReadAllText(Path.Combine(Current, "settings.json")));
        Assert.Equal("keep", File.ReadAllText(Path.Combine(Current, "revisions")));
        var backup = Path.Combine(Current, "backups", "original.bin");
        Assert.Equal("original", File.ReadAllText(backup));
        File.Move(backup, backup + ".archived");
        DataDirectoryMigration.Migrate(_root.FullName);
        Assert.False(File.Exists(backup));
    }

    [Fact]
    public void LockedFileDoesNotBlockOtherFilesAndIsRetried()
    {
        Directory.CreateDirectory(Legacy);
        Directory.CreateDirectory(Current);
        var locked = Path.Combine(Legacy, "translation.bin");
        File.WriteAllText(locked, "translation");
        File.WriteAllText(Path.Combine(Legacy, "history.json"), "history");
        MigrationReport? report = null;
        using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            DataDirectoryMigration.Migrate(_root.FullName, r => report = r);
            Assert.Equal(new MigrationReport(1, 0, 1), report);
            Assert.False(File.Exists(Path.Combine(Current, "translation.bin")));
            Assert.Equal("history", File.ReadAllText(Path.Combine(Current, "history.json")));
        }

        DataDirectoryMigration.Migrate(_root.FullName, r => report = r);
        Assert.Equal(new MigrationReport(1, 1, 0), report);
        Assert.Equal("translation", File.ReadAllText(Path.Combine(Current, "translation.bin")));
    }

    public void Dispose() => RecycleBin.DirectoryIfExists(_root.FullName);
}
