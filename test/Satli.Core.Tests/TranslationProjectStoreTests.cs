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

    public void Dispose()
    {
        if (_root.Parent?.FullName != Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())))
            throw new InvalidOperationException("Unexpected test directory.");
        RecycleBin.DirectoryIfExists(_root.FullName);
    }
}
