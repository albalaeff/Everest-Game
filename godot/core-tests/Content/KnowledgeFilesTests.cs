using Xunit;

namespace Everest.Content.Tests;

/// <summary>Every file of the knowledge base, as <c>knowledge-files.test.ts</c> checks today's
/// list of them.</summary>
public class KnowledgeFilesTests
{
    /// <summary>content/facts/, found from the tests' own folder.</summary>
    private static readonly string Folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../content/facts"));

    [Fact]
    public void ReadsEveryFileOfContentFactsSoTheGameReadsTheWholeKnowledgeBase()
    {
        var onDisk = Directory.EnumerateFiles(Folder, "*.json")
            .Select(file => "facts/" + Path.GetFileName(file))
            .Order(StringComparer.Ordinal);

        Assert.Equal(onDisk, KnowledgeFiles.Paths);
        Assert.Equal(KnowledgeFiles.Paths.Count, KnowledgeFiles.All.Count);
    }

    [Fact]
    public void ReadsEachRecordWithItsIdAndKind()
    {
        var records = KnowledgeFiles.All.SelectMany(file => file.Facts).ToList();

        Assert.NotEmpty(records);
        Assert.All(records, record =>
        {
            Assert.False(string.IsNullOrEmpty(record.Id));
            Assert.False(string.IsNullOrEmpty(record.Kind));
        });
    }

    [Fact]
    public void GivesTheRulesTheirNumbersFromTheWholeKnowledgeBase()
    {
        var knowledge = new KnowledgeBase(KnowledgeFiles.All);

        Assert.True(knowledge.Number("time.compression") > 1);
        Assert.True(knowledge.Number("body.saturation-sea-level") > 90);
    }
}
