using Everest.Core.Climbers;
using Everest.Core.Ropes;
using Xunit;
using static Everest.Tests.Ropes.Recorded;

namespace Everest.Tests.Ropes;

/// <summary>The tube along a rope's line as today's game makes it: a line of 23 points with two
/// the same, started 1.25 m along the rope.</summary>
public class RopeStrandTests
{
    [Fact]
    public void Its_rings_are_today_s_point_for_point()
    {
        var recorded = Json.GetProperty("strand");
        var points = recorded.GetProperty("points").EnumerateArray().Select(V).ToList();
        var strand = new RopeStrand(recorded.GetProperty("capacity").GetInt32(), 0.0045, 0xff6f3c);
        strand.Along(points, points.Count, recorded.GetProperty("start").GetDouble());
        var used = points.Count * RopeStrand.Ring;
        Assert.Equal(0, Differing(recorded.GetProperty("position"), strand.Centres[..(used * 3)]));
        Assert.Equal(0, Differing(recorded.GetProperty("across"), strand.Acrosses[..(used * 3)]));
        Assert.Equal(0, Differing(recorded.GetProperty("ahead"), strand.Aheads[..(used * 3)]));
        Assert.Equal(0, Differing(recorded.GetProperty("along"), strand.Alongs[..used]));
        Assert.Equal(0, Differing(recorded.GetProperty("round"), strand.Rounds));
        Assert.Equal(recorded.GetProperty("index").EnumerateArray().Select(index => index.GetInt32()), strand.Index);
        Assert.Equal(recorded.GetProperty("drawn").GetInt32(), strand.Drawn);
        Assert.Equal(recorded.GetProperty("triangles").GetInt32(), strand.Triangles);
        var colour = Colours.Linear(0xff6f3c);
        Assert.Equal(0, Differing(recorded.GetProperty("colour"), [(float)colour.X, (float)colour.Y, (float)colour.Z]));
    }
}
