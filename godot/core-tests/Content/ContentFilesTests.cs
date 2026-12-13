using Everest.Content;
using Xunit;

namespace Everest.Content.Tests;

public class ContentFilesTests
{
    /// <summary>content/, found from the tests' own folder: the files the library was built from.</summary>
    private static readonly string Folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../content"));

    [Fact]
    public void HasEveryJsonFileOfTheContentFolderAndNothingElse()
    {
        var onDisk = Directory.EnumerateFiles(Folder, "*.json", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(Folder, file).Replace('\\', '/'))
            .Order(StringComparer.Ordinal);

        Assert.Equal(onDisk, ContentFiles.Paths);
    }

    [Fact]
    public void ReadsAFileAsItIsOnDisk()
    {
        Assert.Equal(File.ReadAllText(Path.Combine(Folder, "facts/time.json")), ContentFiles.Text("facts/time.json"));
    }

    [Fact]
    public void ReadsAFileAsPlainData()
    {
        var facts = ContentFiles.Json("facts/time.json").GetProperty("facts");

        Assert.Contains(facts.EnumerateArray(), record => record.GetProperty("id").GetString() == "time.compression");
    }

    [Fact]
    public void RefusesAFileContentDoesNotHave()
    {
        Expect.Throws<ArgumentException>(() => ContentFiles.Text("facts/nothing.json"), "nothing.json");
    }
}
