using System.Text;
using Satli.Core.FileSystem;
using Satli.Core.Models;
using Satli.Core.State;
using Satli.Core.Transactions;
using Xunit;

namespace Satli.Core.Tests;

public sealed class TransactionManagerTests : IDisposable
{
    private const string AppId = "620";
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("satli-tx-");
    private string DataDirectory => Path.Combine(_root.FullName, "data");
    private string TargetPath => Path.Combine(_root.FullName, "steam", $"UserGameStatsSchema_{AppId}.bin");
    private string SourcePath => Path.Combine(_root.FullName, "source", $"UserGameStatsSchema_{AppId}.bin");

    [Fact]
    public void ReplaceStagedSucceedsWhenTemporaryBackupCleanupFails()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(TargetPath)!);
        File.WriteAllBytes(TargetPath, Encoding.UTF8.GetBytes("original-payload"));
        var stage = Path.Combine(Path.GetDirectoryName(TargetPath)!, ".stage.tmp");
        var replacement = Encoding.UTF8.GetBytes("translated-payload");
        File.WriteAllBytes(stage, replacement);

        FileOperations.ReplaceStaged(
            stage,
            TargetPath,
            _ => throw new IOException("simulated recycle bin failure"));

        Assert.Equal(replacement, File.ReadAllBytes(TargetPath));
        Assert.False(File.Exists(stage));
    }

    [Fact]
    public void InstallPersistsRecoveryRecordBeforeReplacingTarget()
    {
        var original = Encoding.UTF8.GetBytes("original-schema");
        var translated = Encoding.UTF8.GetBytes("translated-schema");
        var variant = PrepareFiles(original, translated);
        var manager = new TransactionManager(DataDirectory);
        var observedBeforeReplace = false;

        manager.Install(
            AppId,
            TargetPath,
            SourcePath,
            variant,
            "catalog",
            "Portal 2",
            dryRun: false,
            replaceStaged: (stage, target) =>
            {
                // Before target is mutated, state.json must already contain a valid recovery record.
                Assert.Equal(original, File.ReadAllBytes(target));
                var freshStore = new StateStore(DataDirectory);
                var active = freshStore.ActiveTransaction(AppId);
                Assert.NotNull(active);
                var snapshotRelative = StateStore.String(active!, "snapshot");
                Assert.NotNull(snapshotRelative);
                var snapshotFull = Path.Combine(DataDirectory, snapshotRelative!);
                Assert.True(File.Exists(snapshotFull));
                Assert.Equal(original, File.ReadAllBytes(snapshotFull));
                observedBeforeReplace = true;

                FileOperations.ReplaceStaged(stage, target);
            });

        Assert.True(observedBeforeReplace);
        Assert.Equal(translated, File.ReadAllBytes(TargetPath));

        var freshManager = new TransactionManager(DataDirectory);
        Assert.Equal("installed", freshManager.Status(AppId));
        freshManager.Restore(AppId, TargetPath);
        Assert.Equal(original, File.ReadAllBytes(TargetPath));
    }

    [Fact]
    public void InstallSucceedsAndRemainsRestorableWhenReplaceBackupCleanupFails()
    {
        var original = Encoding.UTF8.GetBytes("original-schema");
        var translated = Encoding.UTF8.GetBytes("translated-schema");
        var variant = PrepareFiles(original, translated);
        var manager = new TransactionManager(DataDirectory);

        manager.Install(
            AppId,
            TargetPath,
            SourcePath,
            variant,
            "catalog",
            "Portal 2",
            dryRun: false,
            replaceStaged: (stage, target) =>
                FileOperations.ReplaceStaged(
                    stage,
                    target,
                    _ => throw new IOException("simulated backup cleanup failure")));

        Assert.Equal(translated, File.ReadAllBytes(TargetPath));
        Assert.NotNull(manager.Store.ActiveTransaction(AppId));

        manager.Restore(AppId, TargetPath);
        Assert.Equal(original, File.ReadAllBytes(TargetPath));
    }

    [Fact]
    public void InstallRollsBackRecoveryRecordWhenReplaceFailsBeforeMutatingTarget()
    {
        var original = Encoding.UTF8.GetBytes("original-schema");
        var translated = Encoding.UTF8.GetBytes("translated-schema");
        var variant = PrepareFiles(original, translated);
        var manager = new TransactionManager(DataDirectory);

        Assert.Throws<TransactionException>(() =>
            manager.Install(
                AppId,
                TargetPath,
                SourcePath,
                variant,
                "catalog",
                "Portal 2",
                dryRun: false,
                replaceStaged: (_, _) => throw new IOException("target locked")));

        Assert.Equal(original, File.ReadAllBytes(TargetPath));
        Assert.Null(manager.Store.ActiveTransaction(AppId));
        Assert.Empty(manager.Store.ManagedAppIds());
        Assert.Equal("unmanaged", manager.Status(AppId));
        var appBackups = Path.Combine(DataDirectory, "backups", AppId);
        Assert.True(!Directory.Exists(appBackups) || Directory.GetDirectories(appBackups).Length == 0);
    }

    [Fact]
    public void InstallKeepsRecoveryRecordAndBackupWhenReplaceThrowsAfterMutatingTarget()
    {
        var original = Encoding.UTF8.GetBytes("original-schema");
        var translated = Encoding.UTF8.GetBytes("translated-schema");
        var variant = PrepareFiles(original, translated);
        var manager = new TransactionManager(DataDirectory);

        Assert.Throws<TransactionException>(() =>
            manager.Install(
                AppId,
                TargetPath,
                SourcePath,
                variant,
                "catalog",
                "Portal 2",
                dryRun: false,
                replaceStaged: (stage, target) =>
                {
                    FileOperations.ReplaceStaged(stage, target);
                    throw new IOException("post-replace failure");
                }));

        Assert.Equal(translated, File.ReadAllBytes(TargetPath));
        var freshManager = new TransactionManager(DataDirectory);
        Assert.NotNull(freshManager.Store.ActiveTransaction(AppId));
        Assert.Equal("installed", freshManager.Status(AppId));

        freshManager.Restore(AppId, TargetPath);
        Assert.Equal(original, File.ReadAllBytes(TargetPath));
    }

    [Fact]
    public void InstallPreservesRecoveryRecordWhenNewTargetCreatedBeforeFailure()
    {
        var translated = Encoding.UTF8.GetBytes("translated-schema");
        var variant = PrepareFiles(original: null, translated);
        var manager = new TransactionManager(DataDirectory);

        Assert.Throws<TransactionException>(() =>
            manager.Install(
                AppId,
                TargetPath,
                SourcePath,
                variant,
                "catalog",
                "Portal 2",
                dryRun: false,
                replaceStaged: (stage, target) =>
                {
                    FileOperations.ReplaceStaged(stage, target);
                    throw new IOException("post-move failure");
                }));

        Assert.True(File.Exists(TargetPath));
        var freshManager = new TransactionManager(DataDirectory);
        var active = freshManager.Store.ActiveTransaction(AppId);
        Assert.NotNull(active);
        Assert.False(StateStore.Boolean(active!, "previous_exists"));

        freshManager.Restore(AppId, TargetPath);
        Assert.False(File.Exists(TargetPath));
    }

    private SchemaVariant PrepareFiles(byte[]? original, byte[] translated)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(TargetPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(SourcePath)!);
        if (original is not null)
        {
            File.WriteAllBytes(TargetPath, original);
        }
        File.WriteAllBytes(SourcePath, translated);
        return new SchemaVariant(
            "default",
            true,
            Path.GetFileName(SourcePath),
            FileOperations.Sha256(translated),
            translated.Length);
    }

    public void Dispose() => RecycleBin.DirectoryIfExists(_root.FullName);
}
