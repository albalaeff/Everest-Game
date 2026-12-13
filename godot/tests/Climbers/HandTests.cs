using System.Diagnostics;
using System.Text.Json;
using Everest.Core.Climbers;
using Xunit;
using Xunit.Abstractions;

namespace Everest.Tests.Climbers;

/// <summary>The scanned hand, its rig, a hand closed round a shaft and the player's own hands,
/// against what today's game makes of them (<c>climbers.json</c>'s <c>hands</c>).</summary>
public class HandTests(ITestOutputHelper output)
{
    private static readonly Lazy<HandScan> Scanned = new(() => HandScan.Read(Today.Bytes("hands/hand.glb")));

    private static HandScan Scan => Scanned.Value;

    private static JsonElement Hands => Today.Json.GetProperty("hands");

    private static readonly string[] Names = Hands.GetProperty("bones").EnumerateArray().Select(bone => bone[0].GetString()!).ToArray();

    /// <summary>A geometry's counts, sums and box as today's game recorded them: the counts exact,
    /// the sums and the box to a millionth (the skin is laid point for point as today's is).</summary>
    private static void Same(JsonElement expected, Geometry actual, string what, double within = 1e-6)
    {
        Assert.Equal(expected.GetProperty("points").GetInt32(), actual.Count);
        Assert.Equal(expected.GetProperty("triangles").GetInt32(), actual.Triangles);
        var bounds = actual.Bounds();
        Today.Near(Today.V(expected.GetProperty("min")), bounds.Min, within, $"{what}: lowest corner");
        Today.Near(Today.V(expected.GetProperty("max")), bounds.Max, within, $"{what}: highest corner");
        foreach (var name in actual.Names)
        {
            Assert.True(expected.TryGetProperty(name, out var sums), $"{what}: today's has no {name}");
            var channel = actual[name];
            Assert.Equal(sums.GetArrayLength(), channel.Size);
            for (var item = 0; item < channel.Size; item++)
            {
                var total = 0.0;
                for (var point = 0; point < channel.Count; point++)
                {
                    total += channel[point, item];
                }
                var today = sums[item].GetDouble();
                Today.Near(today, total, Math.Max(Math.Abs(today) * within, within * 10), $"{what}: {name}[{item}]");
            }
        }
        Assert.Equal(expected.EnumerateObject().Count(property => property.Name is not ("points" or "triangles" or "min" or "max")), actual.Names.Count);
    }

    /// <summary>A three.js matrix's sixteen numbers, column by column, as an affine matrix.</summary>
    private static Affine M(JsonElement e)
    {
        double At(int k) => e[k].GetDouble();
        return new Affine(new V3(At(0), At(1), At(2)), new V3(At(4), At(5), At(6)), new V3(At(8), At(9), At(10)), new V3(At(12), At(13), At(14)));
    }

    private static void Near(Affine expected, Affine actual, double within, string what)
    {
        Today.Near(expected.Ax, actual.Ax, within, $"{what}: x");
        Today.Near(expected.Ay, actual.Ay, within, $"{what}: y");
        Today.Near(expected.Az, actual.Az, within, $"{what}: z");
        Today.Near(expected.Origin, actual.Origin, within, $"{what}: place");
    }

    [Fact]
    public void TheScanReadsAsToday()
    {
        var bones = Hands.GetProperty("bones");
        Assert.Equal(bones.GetArrayLength(), Scan.Bones.Count);
        for (var place = 0; place < Scan.Bones.Count; place++)
        {
            var (name, parent, joint) = Scan.Bones[place];
            Assert.Equal(bones[place][0].GetString(), name);
            Assert.Equal(bones[place][1].GetInt32(), parent);
            Today.Near(Today.V(bones[place][2]), joint, 1e-9, $"{name}'s joint");
        }
        Same(Hands.GetProperty("model"), Scan.Geometry, "the scan");
        // Its pictures, JPEG both, and its roughness.
        Assert.Equal([0xFF, 0xD8], Scan.Colour[..2]);
        Assert.Equal([0xFF, 0xD8], Scan.Relief[..2]);
        Assert.Equal(0.92, Scan.Roughness);
    }

    [Fact]
    public void TheRigRestsAsToday()
    {
        var rig = new HandRig(Scan.Geometry, Scan.Bones);
        var today = Hands.GetProperty("rig");
        Today.Near(Today.V(today.GetProperty("along")), rig.Along, 1e-8, "along the palm");
        Today.Near(Today.V(today.GetProperty("across")), rig.Across, 1e-8, "across the palm");
        Today.Near(Today.V(today.GetProperty("palmar")), rig.Palmar, 1e-8, "out of the palm");
        for (var place = 0; place < Names.Length; place++)
        {
            var name = Names[place];
            Today.Near(today.GetProperty("rest")[place].GetDouble(), rig.RestBend(name), 1e-8, $"{name}'s bend at rest");
            Today.Near(Today.V(today.GetProperty("axes")[place]), rig.BendAxis(name), 1e-8, $"{name}'s axis");
            var (low, high) = rig.Range(name);
            Today.Near(today.GetProperty("ranges")[place][0].GetDouble(), low, 1e-8, $"{name}'s range back");
            Today.Near(today.GetProperty("ranges")[place][1].GetDouble(), high, 1e-8, $"{name}'s range forwards");
        }
        for (var finger = 0; finger < HandRig.Fingers.Length; finger++)
        {
            Today.Near(today.GetProperty("splay")[finger].GetDouble(), rig.Splay(HandRig.Fingers[finger]), 1e-8, $"{HandRig.Fingers[finger]}'s splay");
        }
        Assert.Equal(today.GetProperty("links")[0].GetInt32(), rig.Link("index2").Length);
        Assert.Equal(today.GetProperty("links")[1].GetInt32(), rig.Link("thumb3").Length);
        Assert.Equal(today.GetProperty("points")[0].GetInt32(), rig.PointsOf(["thumb1"]).Length);
        Assert.Equal(today.GetProperty("points")[1].GetInt32(), rig.PointsOf(["ring1"]).Length);
    }

    [Fact]
    public void ABentRigAsToday()
    {
        var rig = new HandRig(Scan.Geometry, Scan.Bones);
        for (var place = 0; place < Names.Length; place++)
        {
            var name = Names[place];
            if (name is not ("arm" or "hand") && !name.EndsWith('4'))
            {
                rig.Bend(name, 0.2 + 0.07 * place, name.EndsWith('1') ? 0.03 * (place % 3) - 0.03 : 0);
            }
        }
        rig.Turns[rig.Bone("arm")] = Quat.FromAxisAngle(new V3(0.6, 0.0, 0.8), 0.4);
        rig.Update();
        var today = Hands.GetProperty("bent");
        for (var place = 0; place < Names.Length; place++)
        {
            Near(M(today.GetProperty("matrices")[place]), rig.Matrices[place], 1e-8, $"{Names[place]}'s matrix");
            Today.Near(today.GetProperty("bent")[place].GetDouble(), rig.Bent(Names[place]), 1e-8, $"{Names[place]} bent");
        }
        var skin = Scan.Geometry.Clone();
        rig.Skin(skin);
        Same(today.GetProperty("skin"), skin, "the bent skin");
    }

    [Fact]
    public void TheSleeveAndTheLeftHandAsToday()
    {
        var rig = new HandRig(Scan.Geometry, Scan.Bones);
        Same(Hands.GetProperty("sleeve"), GloveHand.Sleeve(rig, 0.07), "the sleeve");
        Same(Hands.GetProperty("mirrored"), GloveHand.Mirrored(Scan.Geometry, 2), "the hand mirrored");
    }

    [Fact]
    public void AHandClosesOnAShaftAsToday()
    {
        var watch = Stopwatch.StartNew();
        var rig = new HandRig(Scan.Geometry, Scan.Bones);
        var plain = new Shaft(0, 0.032, 0.022);
        var grip = new HandGrip(rig, ToolHands.GripOf(plain, ToolHands.Hold));
        output.WriteLine($"A hand closed round a shaft in {watch.ElapsedMilliseconds} ms");
        var today = Hands.GetProperty("grip");
        Near(M(today.GetProperty("place")), grip.Place, 1e-7, "the hand on the shaft");
        Today.Near(Today.V(today.GetProperty("pad")), grip.Pad, 1e-8, "the thumb's pad at rest");
        Today.Near(Today.V(today.GetProperty("thumbPad")), grip.ThumbPad(), 1e-6, "the thumb's pad on the shaft");
        for (var place = 0; place < Names.Length; place++)
        {
            Today.Near(Today.Q(today.GetProperty("turns")[place]), rig.Turns[place], 1e-9, $"{Names[place]}'s turn");
        }
        var tool = new ToolHands(Scan, 0.3, plain);
        var hands = Hands.GetProperty("tool");
        Assert.Equal(hands.GetProperty("triangles").GetInt32(), tool.Triangles);
        for (var side = 0; side < 2; side++)
        {
            var glove = hands.GetProperty("gloves")[side];
            Same(glove.GetProperty("glove"), tool.Gloves[side].Glove, $"glove {side} on the tool");
            Same(glove.GetProperty("cuff"), tool.Gloves[side].Cuff, $"cuff {side} on the tool");
            Today.Near(Today.V(glove.GetProperty("wrist")), tool.Gloves[side].Wrist, 1e-7, $"wrist {side} on the tool");
            Today.Near(Today.V(glove.GetProperty("forearm")), tool.Gloves[side].Forearm, 1e-7, $"forearm {side} on the tool");
        }
    }

    [Fact]
    public void TheOwnHandsAsToday()
    {
        var watch = Stopwatch.StartNew();
        var own = new OwnHands(Scan);
        output.WriteLine($"The player's own hands made in {watch.ElapsedMilliseconds} ms");
        var today = Hands.GetProperty("own");
        Assert.Equal(today.GetProperty("each").GetInt32(), own.Each);
        foreach (var (worn, key) in new[] { (own.Open, "open"), (own.Closed, "closed") })
        {
            for (var side = 0; side < 2; side++)
            {
                var hand = today.GetProperty(key)[side];
                Same(hand.GetProperty("glove"), worn[side].Glove, $"the {key} glove {side}");
                Same(hand.GetProperty("cuff"), worn[side].Cuff, $"the {key} cuff {side}");
                Near(M(hand.GetProperty("fit")), worn[side].Fit, 1e-7, $"the {key} glove {side}'s fit");
            }
        }
    }

    [Fact]
    public void OwnHandsTakeTheFiguresPlaceAndCloseAsItGrips()
    {
        var own = new OwnHands(Scan);
        var pose = new FigurePose();
        pose.Pose(new ClimberGait().Next(new GaitFrame(0, 1.0 / 60, GaitMode.Ground, _ => 0)), 1.0 / 60);
        var open = own.Place(pose, 0, 0.3);
        Assert.True(open.Shown);
        Assert.False(open.Closed);
        Assert.Equal(pose.HandFrame(0) * own.Open[0].Fit, open.Frame);
        // The figure's own hand shrinks into its wrist while ours is drawn in its place.
        Assert.Equal(FigurePose.Hidden, pose.Size(ClimberRig.HandL));
        var closed = own.Place(pose, 1, 0.9);
        Assert.True(closed.Closed);
        Assert.Equal(pose.HandFrame(1) * own.Closed[1].Fit, closed.Frame);
        // A glove on a tool or a device in its place: ours isn't drawn, and the figure's own is
        // left to that glove.
        pose.HideHand(0, true);
        Assert.False(own.Place(pose, 0, 0).Shown);
        pose.HideHand(0, false);
        Assert.True(own.Place(pose, 0, 0).Shown);
    }
}
