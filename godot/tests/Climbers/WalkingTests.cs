using Everest.Core;
using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Climbers;

public class WalkingTests
{
    private static readonly Lazy<Route> Icefall = new(() => Route.Parse(File.ReadAllText(Path.Combine(Today.Project, "level", "route.json"))));

    /// <summary>Pemba's walk up the real route's first stretch, on the snow before the first ladder.</summary>
    private static Walking Pemba() => new(Icefall.Value, Footfalls.Gait.Pemba);

    /// <summary>Where a body this far along has a boot, in the world: its ankle.</summary>
    private static V3 Ankle(Walking walking, double distance, int foot, double pace = 1) =>
        walking.Root(distance).Point(walking.At(distance, pace).Ankles[foot]);

    private static double OnPrint(Walking walking, double distance, int foot) => walking.OnPrint(foot, distance);

    [Fact]
    public void ABootFlatOnItsPrintStaysPut()
    {
        var walking = Pemba();
        var checkedBoots = 0;
        for (var foot = 0; foot < 2; foot++)
        {
            V3? held = null;
            for (var distance = 12.0; distance < 18; distance += 0.002)
            {
                var share = OnPrint(walking, distance, foot);
                if (share is < 0.17 or > 0.56)
                {
                    held = null;
                    continue;
                }
                var ankle = Ankle(walking, distance, foot);
                if (held is { } before)
                {
                    Assert.True(before.DistanceTo(ankle) < 1e-9, $"boot {foot} slid at {distance:F3}: {before} to {ankle}");
                    checkedBoots++;
                }
                held = ankle;
            }
        }
        Assert.True(checkedBoots > 1000);
    }

    /// <summary>A point of a boot's sole in the world, <paramref name="forward"/> metres in front of
    /// its ankle along the sole.</summary>
    private static V3 Sole(Walking walking, double distance, int foot, double forward, double pace = 1)
    {
        var stance = walking.At(distance, pace);
        var heading = walking.Heading(distance) + stance.Splay!.Value[foot];
        var pitch = stance.Toes[foot];
        var ahead = new V3(-Math.Sin(heading), 0, -Math.Cos(heading));
        return walking.Root(distance).Point(stance.Ankles[foot])
            + ahead * (forward * Math.Cos(pitch) - ClimberGait.Ankle * Math.Sin(pitch))
            + V3.Up * (-forward * Math.Sin(pitch) - ClimberGait.Ankle * Math.Cos(pitch));
    }

    [Fact]
    public void ABootRollsAboutItsHeelAndItsToeWithoutSliding()
    {
        var walking = Pemba();
        var rolls = 0;
        for (var foot = 0; foot < 2; foot++)
        {
            for (var distance = 12.0; distance < 18; distance += 0.002)
            {
                var (share, later) = (OnPrint(walking, distance, foot), OnPrint(walking, distance + 0.002, foot));
                // The point of the sole it rolls on, its heel or its front points, stays where it touched.
                var pivot = share is >= 0 and < 0.15 && later is >= 0 and < 0.15 ? -0.104
                    : share > 0.58 && later > 0.58 ? 0.17
                    : double.NaN;
                if (double.IsNaN(pivot))
                {
                    continue;
                }
                var moved = Sole(walking, distance, foot, pivot).DistanceTo(Sole(walking, distance + 0.002, foot, pivot));
                Assert.True(moved < 1e-6, $"boot {foot} slid {moved} m on its {(pivot < 0 ? "heel" : "toe")} at {distance:F3}");
                rolls++;
            }
        }
        Assert.True(rolls > 1000);
    }

    [Fact]
    public void ABootFlatIsOnItsPrint()
    {
        var walking = Pemba();
        var prints = Footfalls.Walk(Icefall.Value, 12, 18, Footfalls.Gait.Pemba).ToList();
        Assert.NotEmpty(prints);
        foreach (var print in prints)
        {
            var foot = print.Left ? 0 : 1;
            // Half way through its time on the print, or near it.
            var distance = print.Distance + (Walking.Leave - Walking.Land) / 2 * walking.Gait.Step;
            Assert.InRange(walking.OnPrint(foot, distance), 0.2, 0.55);
            var ankle = Ankle(walking, distance, foot);
            var ahead = new V3(-Math.Sin(print.Heading), 0, -Math.Cos(print.Heading));
            var sole = ankle + ahead * ClimberGait.Sole - V3.Up * ClimberGait.Ankle;
            // The print's own spot, the sole sunk into it, give or take the ground's slope.
            Assert.True(new V3(print.X, 0, print.Z).DistanceTo(new V3(sole.X, 0, sole.Z)) < 0.01, $"the boot on the print at {print.Distance}: {sole} against {print}");
            Assert.InRange(sole.Y - (print.Y - 0.03), -0.01, 0.01);
        }
    }

    [Fact]
    public void TheLegsReachTheBootsOnTheGroundAndNeverLock()
    {
        var walking = Pemba();
        var rig = new ClimberRig();
        var bent = new double[2];
        for (var pace = 0.25; pace <= 1; pace += 0.25)
        {
            // From the flat up the steep stretch to the foot of the first wall.
            for (var distance = 12.0; distance < 33; distance += 0.01)
            {
                var stance = walking.At(distance, pace);
                rig.Pose(stance);
                for (var foot = 0; foot < 2; foot++)
                {
                    var bone = foot == 0 ? ClimberRig.FootL : ClimberRig.FootR;
                    if (OnPrint(walking, distance, foot) >= 0)
                    {
                        Assert.True(rig.Places[bone].DistanceTo(stance.Ankles[foot]) < 0.002, $"boot {foot} short of its print by {rig.Places[bone].DistanceTo(stance.Ankles[foot]):F4} m at {distance:F2}, pace {pace}");
                    }
                    var thigh = foot == 0 ? ClimberRig.ThighL : ClimberRig.ThighR;
                    var shin = foot == 0 ? ClimberRig.ShinL : ClimberRig.ShinR;
                    var knee = Math.PI - (rig.Places[thigh] - rig.Places[shin]).AngleTo(rig.Places[bone] - rig.Places[shin]);
                    bent[foot] = Math.Max(bent[foot], knee);
                    Assert.True(knee > 0.08, $"knee {foot} locked straight ({knee:F3} rad) at {distance:F2}");
                }
            }
        }
        // Each knee bends well through its swing, as a walking knee does (60° or so), and more
        // stepping up the steep stretch, never as far as a crouch.
        Assert.True(bent.All(knee => knee is > 0.9 and < 1.75), $"the knees bend at most {bent[0]:F2} and {bent[1]:F2} rad");
    }

    [Fact]
    public void AWalkGoesOnSmoothly()
    {
        var walking = Pemba();
        var before = walking.At(12, 1);
        var root = walking.Root(12);
        for (var distance = 12.001; distance < 22; distance += 0.001)
        {
            var stance = walking.At(distance, 1);
            var next = walking.Root(distance);
            for (var foot = 0; foot < 2; foot++)
            {
                var moved = root.Point(before.Ankles[foot]).DistanceTo(next.Point(stance.Ankles[foot]));
                Assert.True(moved < 0.006, $"boot {foot} jumped {moved:F4} m at {distance:F3}");
                Assert.True(Math.Abs(stance.Toes[foot] - before.Toes[foot]) < 0.02, $"boot {foot} tipped at once at {distance:F3}");
                var hand = root.Point(before.Wrists[foot].At).DistanceTo(next.Point(stance.Wrists[foot].At));
                Assert.True(hand < 0.004, $"hand {foot} jumped {hand:F4} m at {distance:F3}");
            }
            var hips = root.Point(before.Hips).DistanceTo(next.Point(stance.Hips));
            Assert.True(hips < 0.003, $"hips jumped {hips:F4} m at {distance:F3}");
            (before, root) = (stance, next);
        }
    }

    [Fact]
    public void ASwingingBootClearsTheSnow()
    {
        var walking = Pemba();
        var route = Icefall.Value;
        for (var distance = 12.0; distance < 20; distance += 0.005)
        {
            for (var foot = 0; foot < 2; foot++)
            {
                if (OnPrint(walking, distance, foot) >= 0)
                {
                    continue;
                }
                var root = walking.Root(distance);
                foreach (var along in new[] { -0.104, 0.0, 0.17 })
                {
                    var point = Sole(walking, distance, foot, along);
                    var under = route.At(distance + (point - root.Origin).Dot(new V3(-Math.Sin(walking.Heading(distance)), 0, -Math.Cos(walking.Heading(distance))))).Y;
                    Assert.True(point.Y > under - 0.045, $"boot {foot} through the snow at {distance:F3}: {point.Y:F3} against {under:F3}");
                }
            }
        }
    }

    [Fact]
    public void TheHipsSwayAndDropAsABodysDo()
    {
        var walking = Pemba();
        var step = walking.Gait.Step;
        var rig = new ClimberRig();
        // Over a left print the body stands on its left boot: the hips over it, the right side lower.
        var overLeft = 20 * step;
        var stance = walking.At(overLeft, 1);
        Assert.True(stance.Hips.X < Footfalls.Gait.Pemba.Aside - 0.02, $"hips {stance.Hips.X:F3} not over the left boot");
        rig.Pose(stance);
        var left = rig.From(ClimberRig.Pelvis, -ClimberGait.HipWidth, -0.04, 0);
        var right = rig.From(ClimberRig.Pelvis, ClimberGait.HipWidth, -0.04, 0);
        Assert.True(right.Y < left.Y, "the hip that swings drops");
        // Highest over a boot, lowest with both down.
        var both = walking.At(overLeft + (1 - Walking.Land + Walking.Leave) / 2 * step, 1);
        Assert.True(stance.Hips.Y - both.Hips.Y > 0.02, $"the hips ride {stance.Hips.Y - both.Hips.Y:F3} m between steps");
    }

    [Fact]
    public void EachArmSwingsWithTheOtherLeg()
    {
        var walking = Pemba();
        var step = walking.Gait.Step;
        // The right heel coming down: the right leg forward, so the left arm.
        var rightDown = (21 - Walking.Land) * step;
        var stance = walking.At(rightDown, 1);
        Assert.True(stance.Ankles.Right.Z < stance.Ankles.Left.Z, "the right boot is ahead");
        Assert.True(stance.Wrists.Left.At.Z < stance.Wrists.Right.At.Z - 0.15, "the left hand is ahead");
        Assert.True(stance.Twist > 0.05, "the hips turn the right hip forward");
    }

    [Fact]
    public void StoppingWellIsOnOneBootTheOtherBesideIt()
    {
        var walking = Pemba();
        var rest = walking.RestBefore(17.3);
        Assert.InRange(17.3 - rest, 0, walking.Gait.Step);
        var stance = walking.At(rest, 0);
        Assert.True(Math.Abs(stance.Ankles.Left.Z - stance.Ankles.Right.Z) < 0.12, $"the boots are {Math.Abs(stance.Ankles.Left.Z - stance.Ankles.Right.Z):F3} m apart");
        // Both boots flat on the snow, sunk into it, and the hips over them, the knees a little bent.
        var root = walking.Root(rest);
        foreach (var foot in new[] { 0, 1 })
        {
            var sole = Sole(walking, rest, foot, ClimberGait.Sole, 0);
            var ground = Icefall.Value.At(rest + (root.Origin - sole).Dot(new V3(Math.Sin(walking.Heading(rest)), 0, Math.Cos(walking.Heading(rest))))).Y;
            Assert.InRange(sole.Y - ground, -0.045, -0.015);
            Assert.InRange(stance.Toes[foot], -0.4, 0.1);
        }
        Assert.InRange(stance.Hips.Y, ClimberGait.Hips - 0.07, ClimberGait.Hips - 0.02);
        Assert.InRange(stance.Hips.Z - (stance.Ankles.Left.Z + stance.Ankles.Right.Z) / 2, -0.1, 0);
    }

    [Fact]
    public void ABodyThatStopsAnywhereSettlesOnItsFeet()
    {
        var walking = Pemba();
        for (var distance = 12.0; distance < 14; distance += 0.05)
        {
            var stance = walking.At(distance, 0, 0, 1);
            Assert.True(Math.Abs(stance.Ankles.Left.Z) < 1e-9 && Math.Abs(stance.Ankles.Right.Z) < 1e-9);
            Assert.InRange(stance.Hips.Y, ClimberGait.Hips - 0.03 - 0.03, ClimberGait.Hips - 0.03 + 0.005);
        }
    }

    [Fact]
    public void BootsGoOnWhereThereAreNoPrints()
    {
        var walking = Pemba();
        var route = Icefall.Value;
        // The first ladder, laid over a crevasse: no prints on it, the boots on along its line.
        var onLadder = Enumerable.Range(0, 4000).Select(at => at * 0.1).First(distance => route.At(distance).Ladder is not null && Math.Abs(route.Steepness(distance)) < 0.3);
        var stance = walking.At(onLadder + 0.5, 1);
        foreach (var ankle in new[] { stance.Ankles.Left, stance.Ankles.Right })
        {
            Assert.True(double.IsFinite(ankle.X) && double.IsFinite(ankle.Y) && double.IsFinite(ankle.Z));
            Assert.True(ankle.Length < 1.2, $"a boot {ankle} far from the body on the ladder");
        }
    }
}
