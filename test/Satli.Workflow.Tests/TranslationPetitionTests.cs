using System.IO.Compression;
using System.Web;
using Satli_Gui.Services;
using Xunit;

namespace Satli.Workflow.Tests;

public sealed class TranslationPetitionTests
{
    [Theory]
    [InlineData("0", "english")]
    [InlineData("570", "，；")]
    [InlineData("570", "english, bad code")]
    public void RejectsInvalidInputBeforeExport(string appId, string languages)
    {
        Assert.Throws<ArgumentException>(() => new TranslationPetition("Game", appId, languages, ""));
    }

    [Fact]
    public void PreparesOnlyTheMatchingArchiveAndKeepsNotesInsideOneField()
    {
        var petition = new TranslationPetition(" A\nB ", " 570 ", "English，english；schinese", " A&B + #1 ");
        var directory = Directory.CreateTempSubdirectory();
        var path = Path.Combine(directory.FullName, "UserGameStatsSchema_570.zip");
        try
        {
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                zip.CreateEntry("UserGameStatsSchema_570.bin");
            }
            var draft = petition.Prepare(path);
            var query = HttpUtility.ParseQueryString(draft.IssueFormUri.Query);
            Assert.Equal("translation_petition_zh.yml", query["template"]);
            Assert.Equal("[翻译请愿] A B (570)", query["title"]);
            Assert.Equal("english, schinese", query["target_languages"]);
            Assert.Equal("A&B + #1", query["notes"]);
            Assert.Equal(path, draft.ZipPath);

            using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
            {
                zip.CreateEntry("extra.bin");
            }
            Assert.Throws<InvalidDataException>(() => petition.Prepare(path));
        }
        finally
        {
            File.Delete(path);
            directory.Delete();
        }
    }
}
