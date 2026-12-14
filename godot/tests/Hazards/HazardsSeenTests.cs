using Everest.Core.Hazards;
using Everest.Simulation;
using Xunit;

namespace Everest.Tests.Hazards;

/// <summary>The route's hazards as the picture follows them (<see cref="HazardsSeen"/>).</summary>
public class HazardsSeenTests
{
    private static Strike Strike(string zone, int step, HazardKind kind = HazardKind.Serac, params string[] under) =>
        new(zone, kind, step, 40000, under, []);

    [Fact]
    public void LaysWhatCameDownBeforeItBeganAndShowsWhatIsGoingFromWhereItIs()
    {
        var seen = new HazardsSeen();
        var going = new Warning("hanging-glacier", HazardKind.Serac, 90, 95, 133);

        var old = Strike("football-field", 12);

        var first = seen.Follow([going], [old]);

        Assert.Same(old, Assert.Single(first.Settled));
        var shown = Assert.Single(first.Going);
        Assert.Equal(("hanging-glacier@90", "hanging-glacier", HazardKind.Serac, 90, 95, 133), (shown.Key, shown.Zone, shown.Kind, shown.Began, shown.Breaks, shown.Comes));
        // Its strike, once it comes down, was shown with it.
        var down = seen.Follow([], [old, Strike("hanging-glacier", 133)]);
        Assert.Empty(down.Going);
        Assert.Empty(down.Settled);
    }

    [Fact]
    public void ShowsEachWarningOnceAsItBeginsWithTheStepsItBreaksAndComesDownOn()
    {
        var seen = new HazardsSeen();
        seen.Follow([], []);
        var slab = new Warning("nuptse-slope", HazardKind.Avalanche, 200, null, 209);

        var begun = seen.Follow([slab], []);

        var shown = Assert.Single(begun.Going);
        Assert.Equal((HazardKind.Avalanche, 200, 200, 209, false), (shown.Kind, shown.Began, shown.Breaks, shown.Comes, shown.Unwarned));
        Assert.Empty(seen.Follow([slab], []).Going);
        Assert.Empty(seen.Follow([], [Strike("nuptse-slope", 209, HazardKind.Avalanche)]).Going);
    }

    [Fact]
    public void ShowsOneComeDownUnwarnedAtOnceOnWhoeverItCameDownOn()
    {
        var seen = new HazardsSeen();
        seen.Follow([], []);

        var gone = seen.Follow([], [Strike("popcorn-bridges", 300, HazardKind.Crevasse, "player")]);

        var shown = Assert.Single(gone.Going);
        Assert.Equal(("popcorn-bridges", 300, 300, 300, true), (shown.Zone, shown.Began, shown.Breaks, shown.Comes, shown.Unwarned));
        Assert.Equal(["player"], shown.Under);
    }

    [Fact]
    public void StartsAfreshForAClimbBegunOver()
    {
        var seen = new HazardsSeen();
        seen.Follow([], []);
        seen.Follow([], [Strike("maze-towers", 50)]);

        seen.Forget();
        var lies = Strike("maze-towers", 8);
        var again = seen.Follow([], [lies]);

        Assert.Same(lies, Assert.Single(again.Settled));
        Assert.Empty(again.Going);
    }
}
