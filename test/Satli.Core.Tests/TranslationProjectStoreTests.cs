using Satli.Core.FileSystem;
using Satli.Core.Formats;
using Satli.Core.TranslationProjects;
using Xunit;

namespace Satli.Core.Tests;

public sealed class TranslationProjectStoreTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("satli-projects-");
    private TranslationProjectStore Store => new(Path.Combine(_root.FullName, "translation-projects"));

    [Fact]
    public async Task DeleteRemovesOnlyTheSelectedDraftAndPreventsLateAutosave()
    {
        var source = TranslationJson.FromRows("570", "default",
            [new(1, "FIRST", new Dictionary<string, AchievementTranslation> { ["english"] = new("First", "Win.") })]);
        var imported = Path.Combine(_root.FullName, "UserGameStatsSchema_570.json");
        var bytes = TranslationJsonExport.Serialize(source);
        await File.WriteAllBytesAsync(imported, bytes);
        var draft = TranslationProject.Create(source, "Game", "schinese", Path.GetFileName(imported));
        draft.Edits["FIRST"] = new("第一步", "获得胜利。");
        await Store.SaveAsync(draft);
        var copy = draft.Rebase(source, draft.Source);
        await Store.SaveAsync(copy);

        var selected = (await Store.LoadAllAsync()).Projects.Single(item => item.Id == draft.Id);
        await Store.DeleteAsync(selected);

        await Assert.ThrowsAsync<InvalidDataException>(() => Store.SaveAsync(draft));
        var (projects, failed) = await Store.LoadAllAsync();
        Assert.Equal(0, failed);
        var remaining = Assert.Single(projects);
        Assert.Equal(copy.Id, remaining.Id);
        Assert.Equal("第一步", remaining.Edits["FIRST"].Name);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(imported));
    }

    [Fact]
    public async Task PendingRecordCanBeDeletedAfterCancellingOnce()
    {
        await Store.SaveAsync(new TranslationProject { AppId = "570" });
        var pending = Assert.Single((await Store.LoadAllAsync()).Projects);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Store.DeleteAsync(pending, new CancellationToken(canceled: true)));
        Assert.Equal(pending.Id, Assert.Single((await Store.LoadAllAsync()).Projects).Id);

        await Store.DeleteAsync(pending);
        Assert.Empty(Directory.GetFiles(Path.Combine(_root.FullName, "translation-projects")));
    }

    [Fact]
    public async Task DeleteRefusesARecordChangedSinceListing()
    {
        var draft = new TranslationProject { AppId = "570" };
        await Store.SaveAsync(draft);
        var stale = Assert.Single((await Store.LoadAllAsync()).Projects);
        draft.GameName = "New name";
        await Store.SaveAsync(draft);

        await Assert.ThrowsAsync<InvalidDataException>(() => Store.DeleteAsync(stale));
        Assert.Equal("New name", Assert.Single((await Store.LoadAllAsync()).Projects).GameName);
    }

    [Fact]
    public async Task SaveRefusesToOverwriteWhenAnotherInstanceSavedNewerContent()
    {
        var source = TranslationJson.FromRows("570", "default",
            [new(1, "FIRST", new Dictionary<string, AchievementTranslation> { ["english"] = new("First", "Win.") })]);
        var initial = TranslationProject.Create(source, "Game", "schinese", "source.json");
        initial.Edits["FIRST"] = new("初版", "初版描述");
        await Store.SaveAsync(initial);

        var instanceA = Assert.Single((await Store.LoadAllAsync()).Projects);
        var instanceB = Assert.Single((await Store.LoadAllAsync()).Projects);

        instanceA.Edits["FIRST"] = new("A的新内容", "A的新描述");
        await Store.SaveAsync(instanceA);

        instanceB.Edits["FIRST"] = new("B的旧内容", "B的旧描述");
        await Assert.ThrowsAsync<InvalidDataException>(() => Store.SaveAsync(instanceB));

        var current = Assert.Single((await Store.LoadAllAsync()).Projects);
        Assert.Equal("A的新内容", current.Edits["FIRST"].Name);
        Assert.Equal("A的新描述", current.Edits["FIRST"].Description);

        // Instance A holds the updated fingerprint and can continue saving.
        instanceA.Edits["FIRST"] = new("A的二次保存", "A的二次描述");
        await Store.SaveAsync(instanceA);
        var latest = Assert.Single((await Store.LoadAllAsync()).Projects);
        Assert.Equal("A的二次保存", latest.Edits["FIRST"].Name);
    }

    [Fact]
    public async Task SaveRefusesUnsavedProjectWithCollidingId()
    {
        var existing = new TranslationProject { AppId = "570", GameName = "Original" };
        await Store.SaveAsync(existing);

        var colliding = new TranslationProject { Id = existing.Id, AppId = "570", GameName = "Overwrite" };
        await Assert.ThrowsAsync<InvalidDataException>(() => Store.SaveAsync(colliding));

        Assert.Equal("Original", Assert.Single((await Store.LoadAllAsync()).Projects).GameName);
    }

    [Fact]
    public async Task PendingProjectWithSourcePreservesFingerprintAcrossSave()
    {
        var pending = new TranslationProject { AppId = "570", GameName = "Game", TargetLanguage = "schinese" };
        await Store.SaveAsync(pending);

        var source = TranslationJson.FromRows("570", "default",
            [new(1, "FIRST", new Dictionary<string, AchievementTranslation> { ["english"] = new("First", "Win.") })]);
        var retrievedAt = DateTimeOffset.UtcNow;
        var ready = pending.WithSource(source, "Game", "Steam 公开页面 · english", retrievedAt);
        await Store.SaveAsync(ready);

        var loaded = Assert.Single((await Store.LoadAllAsync()).Projects);
        Assert.Equal(pending.Id, loaded.Id);
        Assert.True(loaded.IsReady);
        Assert.Equal(retrievedAt, loaded.RetrievedAt);

        // A stale pending reference cannot overwrite the promoted draft.
        pending.PreparationError = "stale error";
        await Assert.ThrowsAsync<InvalidDataException>(() => Store.SaveAsync(pending));
    }

    public void Dispose()
    {
        if (_root.Parent?.FullName != Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())))
            throw new InvalidOperationException("Unexpected test directory.");
        RecycleBin.DirectoryIfExists(_root.FullName);
    }
}
