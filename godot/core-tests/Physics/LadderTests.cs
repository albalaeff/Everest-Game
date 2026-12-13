using Everest.Physics.Testing;
using Everest.Simulation;
using Xunit;

namespace Everest.Physics.Tests;

/// <summary>A ladder, held to today's numbers to the last digit (<see cref="Recorded"/>).</summary>
public class LadderTests
{
    /// <summary>Across the crevasse, crossed, creaking, breaking and hauled back: 20 steps a digest,
    /// the ladder as laid first.</summary>
    private static readonly string[] Crossed =
    [
        "bcce21e8", "d0333c8b", "0b86ee8d", "e264c355", "2362085e", "9dea8381", "ddb0fb31", "7b90ff21", "553cc325", "54b21e55",
        "29703907", "e922a461", "dc911e21", "36ea8237", "8fb2cbff", "2abeb2ec",
    ];

    private static readonly Terrain Crevasse = TestMountain.Crevasse.Terrain;

    [Fact]
    public void BouncesUnderStepsCreaksUnderATraineeBreaksAndIsHauledBackAsTodaysDoes()
    {
        // From lip to lip of the crevasse, 3 m, staged to break at its middle under "you".
        var ladder = new Ladder(new LadderLayout("across", 20, 83, Breaks: 1.5, Trainees: ["you"]), Crevasse);
        var rung = 0.0;
        var trace = new List<object> { ladder.Save() };
        for (var step = 1; step <= 300; step++)
        {
            var next = step <= 100 ? Math.Min(ladder.Length, rung + 0.03) : rung;
            ladder.Steady(step % 2 == 0 ? 0.4 : 1);
            ladder.Shake(next - rung, 0.5);
            ladder.Passed(rung, next, step, step <= 40 ? "pemba" : "you");
            rung = next;
            ladder.Settle(Recorded.Step, 0.8);
            var snapped = ladder.Snap(step, 40);
            if (step > 200)
            {
                ladder.Raise(0.013);
            }
            trace.Add(new
            {
                Ladder = ladder.Save(),
                ladder.Condition,
                Torn = (object?)ladder.Torn ?? "none",
                TornLip = ladder.TornLip ?? -1,
                ladder.Bounce,
                ladder.Slidable,
                ladder.Slipped,
                ladder.HauledBack,
                Snapped = snapped,
            });
        }

        Assert.Equal(Crossed, Recorded.Blocks(trace, 20));
        Assert.Equal(2.999999999999995, rung);
        Assert.Equal(new LadderLayout("across", 20, 83, Bounce: 0.00020968337972109471), ladder.Save());
    }

    [Fact]
    public void UpAWallGoesUpAndDownByTheKeysAndNeitherBouncesNorSlidesOff()
    {
        // From the wall's foot, 2 m short of it, to 2 m past its top.
        var ladder = new Ladder(new LadderLayout("up", 18, 32), TestMountain.Wall.Terrain);
        ladder.Shake(2, 0.5);
        ladder.SlideOff(3, LadderEnd.Start);
        Direction[] keys =
        [
            Direction.Up, Direction.Down, Direction.Left, Direction.Right, Direction.UpLeft,
            Direction.UpRight, Direction.DownLeft, Direction.DownRight, Direction.Stop,
        ];
        var (bottom, top) = (new Point(18, 0), new Point(22, 10));

        Assert.Equal(10.770329614269007, ladder.Length);
        Assert.Equal([bottom, top], ladder.Shape);
        Assert.Equal(
            [bottom, new Point(18.928476690885258, 2.3211917272131486), new Point(19.85695338177052, 4.642383454426297), top, top],
            ((double[])[0, 2.5, 5, ladder.Length, 12]).Select(ladder.Point));
        Assert.Equal([1, -1, 0, 0, 0, 1, -1, 0, 0], keys.Select(ladder.Way));
        Assert.Equal(0.9284766908852594, ladder.Steepness(1).Sine);
        Assert.Equal(-0.9284766908852594, ladder.Steepness(-1).Sine);
        Assert.Equal(new Point(0.3713906763541037, 0.9284766908852594), ladder.Ahead(1));
        Assert.Equal(new Point(-0.3713906763541037, -0.9284766908852594), ladder.Ahead(-1));
        Assert.Equal((18, bottom), ladder.NearerEnd(new Point(17, 1)));
        Assert.Equal((32, top), ladder.NearerEnd(new Point(23, 9)));
        Assert.Equal((18, bottom), ladder.NearerEnd(new Point(20, 5)));
        Assert.Equal([18, 32], ladder.Ends);
        Assert.Equal((10.770329614269007, 32), ladder.End(1));
        Assert.Equal((0, 18), ladder.End(-1));
        Assert.Equal([0, ladder.Length, 0], ((double[])[18, 32, 25]).Select(ladder.RungAt));
        Assert.Equal([1, -1, 0], ((double[])[18, 32, 25]).Select(ladder.Into));
        Assert.False(ladder.Across);
        Assert.False(ladder.Slidable);
        Assert.Equal(0, ladder.Bounce);
        Assert.Equal(new LadderLayout("up", 18, 32), ladder.Save());
    }

    [Fact]
    public void SlidesOffItsLipCreaksSnapsAndIsHauledBackSavingAsTodaysDoes()
    {
        var ladder = new Ladder(new LadderLayout("slid", 20, 83), Crevasse);
        var events = new List<object>();

        ladder.SlideOff(5, LadderEnd.Finish);
        events.AddRange([ladder.Save(), ladder.Condition]);
        Assert.Equal(new LadderLayout("slid", 20, 83, Creaking: 5, Free: LadderEnd.Finish, Slid: true), ladder.Save());
        events.AddRange([ladder.Snap(20, 40), ladder.Snap(45, 40), ladder.Save(), ladder.Condition]);
        Assert.Equal(new LadderLayout("slid", 20, 83, Broke: 45, Free: LadderEnd.Finish, Slid: true), ladder.Save());
        Assert.Equal(83, ladder.TornLip);
        ladder.Raise(0.5);
        events.AddRange([ladder.Save(), ladder.HauledBack]);
        Assert.Equal(0.5, ladder.HauledBack);
        ladder.Raise(0.5);
        events.AddRange([ladder.Save(), ladder.HauledBack, ladder.Condition]);

        Assert.Equal(new LadderLayout("slid", 20, 83), ladder.Save());
        Assert.Equal(LadderCondition.Whole, ladder.Condition);
        Assert.Equal("27fa710f", Recorded.Digest(events));
    }

    [Fact]
    public void SavesWhatItsStagedForAndLoadsItsSave()
    {
        var layout = new LadderLayout("staged", 20, 83, Breaks: 1.5, Trainees: ["you", "rope-mate"]);
        var json = JsonState.Text(new Ladder(layout, Crevasse).Save());

        Assert.Equal("""{"id":"staged","from":20,"to":83,"breaks":1.5,"trainees":["you","rope-mate"]}""", json);
        Assert.Equal(json, JsonState.Text(new Ladder(JsonState.To<LadderLayout>(JsonState.Parse(json)), Crevasse).Save()));
    }

    [Fact]
    public void GoesForwardAlongTheGround()
    {
        Expect.Throws<ArgumentException>(
            () => new Ladder(new LadderLayout("back", 83, 20), Crevasse),
            "The ladder back goes back along the ground, or has no length");
    }
}
