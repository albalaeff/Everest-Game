using Xunit;

namespace Everest.Content.Tests;

/// <summary>The knowledge base, as <c>knowledge-base.test.ts</c> says.</summary>
public class KnowledgeBaseTests
{
    private static readonly KnowledgeSource Source = new("A source", "https://example.com/");

    private static readonly KnowledgeFile[] Files =
    [
        new(
        [
            new("body.rate", "coefficient", "source only", Value: 0.2),
            new("body.spread", "coefficient", "source only", Range: new(1, 3)),
            Fact("oxygen.flow", new KnowledgeVersion(Value: 3, Source: Source, Checked: "2026-11-01")),
            new("oxygen.swap", "question"),
        ]),
        new(
        [
            Fact(
                "route.camp",
                new KnowledgeVersion(Range: new(6400, 6500), Source: Source, Checked: "2026-11-01"),
                new KnowledgeVersion(Value: 6300, Source: Source, Checked: "2026-11-01")),
            Fact("medicine.descent", new KnowledgeVersion(Note: "Descend.", Source: Source, Checked: "2026-11-01")),
            new("accidents.a-fall", "accident", "source only", Date: "2012-04-21"),
        ]),
    ];

    private readonly KnowledgeBase _base = new(Files);

    private static KnowledgeRecord Fact(string id, params KnowledgeVersion[] versions) => new(id, "fact", "source only", versions);

    [Fact]
    public void GivesACoefficientsValue()
    {
        Assert.Equal(0.2, _base.Number("body.rate"));
    }

    [Fact]
    public void GivesTheMiddleOfACoefficientsRange()
    {
        Assert.Equal(2, _base.Number("body.spread"));
    }

    [Fact]
    public void GivesAFactsValue()
    {
        Assert.Equal(3, _base.Number("oxygen.flow"));
    }

    [Fact]
    public void GivesTheMiddleOfWhatAFactsSourcesSayWhereTheyDisagree()
    {
        Assert.Equal(6400, _base.Number("route.camp"));
    }

    [Fact]
    public void HasNoNumberForAQuestionAClaimInWordsOrARecordThatIsNotThere()
    {
        Expect.Throws<ArgumentException>(() => _base.Number("oxygen.swap"), "oxygen.swap");
        Expect.Throws<ArgumentException>(() => _base.Number("medicine.descent"), "medicine.descent");
        Expect.Throws<ArgumentException>(() => _base.Number("route.summit"), "route.summit");
    }

    [Fact]
    public void GivesTheRangeARecordsNumberLiesInFromTheLowestItsSourcesSayToTheHighest()
    {
        Assert.Equal(new KnowledgeRange(6300, 6500), _base.Range("route.camp"));
        Assert.Equal(new KnowledgeRange(1, 3), _base.Range("body.spread"));
        Assert.Equal(new KnowledgeRange(3, 3), _base.Range("oxygen.flow"));
        Expect.Throws<ArgumentException>(() => _base.Range("medicine.descent"), "medicine.descent");
    }

    [Fact]
    public void GivesTheYearOfADatedRecordAnAccidentsAndNoneOfAnUndatedOne()
    {
        Assert.Equal(2012, _base.Year("accidents.a-fall"));
        Expect.Throws<ArgumentException>(() => _base.Year("oxygen.flow"), "oxygen.flow");
        Expect.Throws<ArgumentException>(() => _base.Year("route.summit"), "route.summit");
    }

    [Fact]
    public void ReadsTheGamesOwnRecordsTheScaleAndTheSummitDayItsFittedTo()
    {
        var real = new KnowledgeBase([ContentFiles.Read<KnowledgeFile>("facts/time.json"), ContentFiles.Read<KnowledgeFile>("facts/crowds.json")]);

        Assert.True(real.Number("time.compression") > 1);
        Assert.True(real.Number("crowds.south-col-to-summit-2026") > 0);
    }

    [Fact]
    public void TakesALaterRecordOfAnIdInAnEarliersPlaceAsAMapDoes()
    {
        var twice = new KnowledgeBase(
        [
            new([new KnowledgeRecord("body.rate", "coefficient", Value: 1)]),
            new([new KnowledgeRecord("body.rate", "coefficient", Value: 2)]),
        ]);

        Assert.Equal(2, twice.Number("body.rate"));
    }
}
