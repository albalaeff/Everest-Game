using System.Linq;
using Everest.Core.Camps;
using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Camps;

/// <summary>The other teams' tents in the groups each is drawn by (#454).</summary>
public class FarTeamsTests
{
    private static FarStand Tent(double x, double z, int colour = 0xe6ad3f) => new(new V3(x, 0, z), 0, colour, false, false);

    private static FarStand Dome(double x, double z) => new(new V3(x, 0, z), 0, 0xdf6b32, true, true);

    [Fact]
    public void Keeps_a_row_of_tents_of_a_colour_together_and_apart_from_the_next_team()
    {
        var row = Enumerable.Range(0, 4).Select(at => Tent(10, -3.5 * at)).ToArray();
        var next = Enumerable.Range(0, 3).Select(at => Tent(40, -3.5 * at)).ToArray();
        var teams = FarTeams.Of([.. row, .. next], 6);
        Assert.Equal(2, teams.Count);
        Assert.Equal(row, teams[0]);
        Assert.Equal(next, teams[1]);
        Assert.Equal(new V3(10, 0, -5.25), FarTeams.Middle(teams[0]));
    }

    [Fact]
    public void Draws_each_colour_and_the_domes_apart_however_near_they_stand()
    {
        var teams = FarTeams.Of([Tent(0, 0), Tent(2, 0, 0x4a78c9), Dome(0, 3), Dome(30, 0)], 6);
        Assert.Equal(4, teams.Count);
        Assert.Equal(2, FarTeams.Of([Dome(0, 3), Dome(30, 0)], 40)[0].Count);
    }

    [Fact]
    public void Joins_two_groups_a_tent_between_them_is_near_to_both()
    {
        var teams = FarTeams.Of([Tent(0, 0), Tent(10, 0), Tent(5, 0)], 6);
        Assert.Single(teams);
        Assert.Equal(3, teams[0].Count);
    }
}
