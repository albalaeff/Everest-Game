using System;
using System.IO;
using System.Linq;
using Everest.Core;
using Xunit;

namespace Everest.Tests;

public class KnowledgeTests
{
    /// <summary>The knowledge base, read from the repository's content/facts/ as the game reads it
    /// from the core's ContentFiles.</summary>
    public static Knowledge Facts() =>
        new(Directory.GetFiles(Path.Combine(Root(), "content", "facts"), "*.json").Order(StringComparer.Ordinal).Select(File.ReadAllText));

    private const string File1 = """
        { "facts": [
          { "id": "a.fact", "kind": "fact", "versions": [
            { "value": 3, "unit": "m" },
            { "range": { "min": 1, "max": 2 }, "unit": "m" } ] },
          { "id": "a.coefficient", "kind": "coefficient", "range": { "min": 2, "max": 6 } },
          { "id": "a.question", "kind": "question" } ] }
        """;

    private const string File2 = """{ "facts": [ { "id": "b.value", "kind": "coefficient", "value": 1.5 } ] }""";

    [Fact]
    public void AFactsNumberIsTheMiddleOfItsSourcesRange()
    {
        var knowledge = new Knowledge([File1, File2]);
        Assert.Equal(new Knowledge.Span(1, 3), knowledge.Range("a.fact"));
        Assert.Equal(2, knowledge.Number("a.fact"));
    }

    [Fact]
    public void ACoefficientsNumberIsItsValueOrTheMiddleOfItsRange()
    {
        var knowledge = new Knowledge([File1, File2]);
        Assert.Equal(4, knowledge.Number("a.coefficient"));
        Assert.Equal(new Knowledge.Span(1.5, 1.5), knowledge.Range("b.value"));
    }

    [Fact]
    public void ARecordWithoutANumberOrMissingThrows()
    {
        var knowledge = new Knowledge([File1, File2]);
        Assert.Equal("The record a.question has no number", Assert.Throws<ArgumentException>(() => knowledge.Number("a.question")).Message);
        Assert.Equal("The knowledge base has no record a.none", Assert.Throws<ArgumentException>(() => knowledge.Range("a.none")).Message);
    }

    [Fact]
    public void TheSnowsRecordsAreInTheKnowledgeBase()
    {
        var knowledge = Facts();
        Assert.Equal(new Knowledge.Span(0.8, 2.4), knowledge.Range("weather.graupel-fall-speed"));
        Assert.Equal(20, knowledge.Number("weather.icefall-wind-snow"));
        Assert.Equal(-10, knowledge.Number("weather.diamond-dust-air"));
    }

    /// <summary>The repository's root, the folder above this test's that holds content/facts/.</summary>
    public static string Root()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (Directory.Exists(Path.Combine(folder.FullName, "content", "facts")))
            {
                return folder.FullName;
            }
        }
        throw new DirectoryNotFoundException("No content/facts/ above the tests");
    }
}
