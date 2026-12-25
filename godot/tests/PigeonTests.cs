using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;
using Xunit;

namespace Everest.Tests;

/// <summary>The bazaar's pigeons on a small square with houses, a temple, a stall and wires.</summary>
public class PigeonTests
{
    private const float Frame = 1 / 60f;

    private static readonly (Vector3 Low, Vector3 High)[] Boxes =
    [
        (new(-20, 0, -19), new(20, 10, -11)), (new(-20, 0, 16), new(20, 11, 19.5f)), (new(-19, 0, -11), new(-14, 9, 16)), (new(14, 0, -11), new(19, 12, 16)),
        (new(-1, 0, 6.4f), new(4.2f, .5f, 11.6f)), (new(.2f, .5f, 7.6f), new(3, 9, 10.4f)), (new(-2, 3.2f, 5.4f), new(5.2f, 3.4f, 12.6f)),
        (new(5, 0, -1), new(7, .9f, 1)), (new(4.6f, 2, -1.4f), new(7.4f, 2.05f, 1.4f)), (new(-14, 7, 0), new(14, 7.01f, .01f))
    ];

    private static PigeonPlace Square()
    {
        var place = new PigeonPlace((x, _) => .01f * x);
        foreach (var (low, high) in Boxes)
        {
            Vector3 V(int i) => new((i & 1) == 0 ? low.X : high.X, (i & 2) == 0 ? low.Y : high.Y, (i & 4) == 0 ? low.Z : high.Z);
            foreach (var (a, b, c, d) in new[] { (0, 1, 3, 2), (4, 5, 7, 6), (0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5) })
            {
                place.Add(V(a), V(b), V(c), true);
                place.Add(V(a), V(c), V(d), true);
            }
        }
        place.Finish([new(-1.2f, 0, -1.6f), new(3.4f, 0, .6f)], (x, z) => MathF.Abs(x) < 14 && z is > -11 and < 16, new Random(3));
        return place;
    }

    private static readonly Lazy<PigeonPlace> Shared = new(Square);

    [Fact]
    public void Houses_known_by_their_height_are_in_the_way_and_nobody_sits_on_them()
    {
        var place = new PigeonPlace((_, _) => 0, 1.8f);
        for (int j = 0; j < PigeonPlace.Squares; j++)
            for (int i = 0; i < PigeonPlace.Squares; i++)
                if (PigeonPlace.Square(i) > 8) place.Raise(i, j, 9);
        // A wall just out of reach across the square.
        foreach (var (a, b, c) in new[] { (new Vector3(-9, 2, -8), new Vector3(-9, 2, 8), new Vector3(-8, 2, 8)), (new(-9, 2, -8), new(-8, 2, 8), new(-8, 2, -8)) })
            place.Add(a, b, c, true);
        place.Finish([new(0, 0, 0)], (x, _) => x < 8, new Random(3));
        Assert.True(place.Wheel > 9);
        Assert.NotEmpty(place.Perches);
        Assert.All(place.Perches, p => Assert.InRange(p.At.X, -9.1f, -7.9f));
        var flock = new PigeonFlock(place, 24, 4);
        for (int i = 0; i < 60 * 60; i++)
        {
            flock.Step(Frame);
            foreach (var bird in flock.Birds) Assert.False(bird.At.X > 8.6f && bird.At.Y < 8.4f, $"a bird in a house at {bird.At}");
        }
    }

    private static PigeonFlock Flock(int count = 40)
    {
        var flock = new PigeonFlock(Shared.Value, count, 4);
        flock.People.Add(new(-11, 0, 12));
        return flock;
    }

    private static bool Inside(Vector3 p) => Boxes.Any(b => p.X > b.Low.X && p.Y > b.Low.Y && p.Z > b.Low.Z && p.X < b.High.X && p.Y < b.High.Y && p.Z < b.High.Z);

    [Fact]
    public void They_live_two_minutes_without_a_jump_or_going_through_a_wall()
    {
        var flock = Flock();
        var walker = new Vector3(-10, 0, -2);
        flock.People.Add(walker);
        var last = flock.Birds.Select(b => b.At).ToArray();
        var seen = new HashSet<Doing>();
        Span<float> bones = new float[Bone.Count * 12];
        for (int f = 0; f < 60 * 120; f++)
        {
            float t = f * Frame % 18;
            flock.People[1] = walker with { X = -10 + 1.2f * (t < 9 ? t : 18 - t) };
            if (f == 60 * 70) flock.People[0] = new(-3, 0, -1.5f);
            if (f == 60 * 75) flock.People[0] = new(-11, 0, 12);
            flock.Step(Frame);
            for (int i = 0; i < last.Length; i++)
            {
                var bird = flock.Birds[i];
                seen.Add(bird.Doing);
                Assert.False(Inside(bird.At), $"{bird.Doing} inside something at {bird.At}");
                Assert.True(bird.At.Y > flock.Place.Floor(bird.At.X, bird.At.Z) + .03f, $"{bird.Doing} sank to {bird.At}");
                float moved = Vector3.Distance(bird.At, last[i]);
                Assert.True(moved < .2f, $"{bird.Doing} jumped {moved:F2} m");
                last[i] = bird.At;
                if ((f + i) % 20 != 0) continue;
                bird.Pose.Write(bones);
                foreach (float x in bones) Assert.True(float.IsFinite(x) && MathF.Abs(x) < 3, $"{bird.Doing} has a bone at {x}");
            }
        }
        foreach (var doing in Enum.GetValues<Doing>()) Assert.Contains(doing, seen);
    }

    [Fact]
    public void A_standing_foot_stays_where_it_was_put()
    {
        var flock = Flock();
        var last = flock.Birds.Select(b => b.Feet).ToArray();
        for (int f = 0; f < 60 * 30; f++)
        {
            flock.Step(Frame);
            for (int i = 0; i < last.Length; i++)
            {
                var (was, now) = (last[i], flock.Birds[i].Feet);
                if (was.Left.Stands && now.Left.Stands) Assert.Equal(was.Left.At, now.Left.At);
                if (was.Right.Stands && now.Right.Stands) Assert.Equal(was.Right.At, now.Right.At);
                if (!flock.Birds[i].Flying) Assert.True(now.Left.Stands || now.Right.Stands, "both feet off the ground in a walk");
                last[i] = now;
            }
        }
    }

    [Fact]
    public void The_bill_reaches_the_ground_in_a_peck()
    {
        var flock = Flock();
        var least = new Dictionary<Pigeon, float>();
        var depths = new List<float>();
        for (int f = 0; f < 60 * 40; f++)
        {
            flock.Step(Frame);
            foreach (var bird in flock.Birds)
            {
                if (bird.Doing == Doing.Peck)
                {
                    var tip = bird.At + (bird.Pose.HeadAt + Vector3.Transform(Anatomy.BillTip, bird.Pose.Head)) * bird.Size;
                    least[bird] = MathF.Min(bird.Since < .03f ? 9 : least.GetValueOrDefault(bird, 9), tip.Y - flock.Place.Floor(tip.X, tip.Z));
                }
                else if (least.Remove(bird, out float low) && !bird.Flying && bird.Doing != Doing.Crouch) depths.Add(low);
            }
        }
        Assert.True(depths.Count > 50, $"{depths.Count} pecks");
        depths.Sort();
        Assert.InRange(depths[depths.Count / 20], -.008f, .02f);
        Assert.InRange(depths[depths.Count * 9 / 10], -.008f, .02f);
    }

    [Fact]
    public void A_rush_sends_the_flock_up_and_it_comes_back()
    {
        var flock = Flock();
        for (int f = 0; f < 60 * 8; f++) flock.Step(Frame);
        int Down() => flock.Birds.Count(b => !b.Flying && b.At.Y < 1);
        int before = Down();
        Assert.True(before > 15, $"{before} on the ground");
        for (int f = 0; f < 60 * 2; f++)
        {
            flock.People[0] = new(-11 + 6 * f * Frame, 0, 4 - 3.5f * f * Frame);
            flock.Step(Frame);
        }
        Assert.True(Down() < before * 2 / 3, $"{Down()} of {before} stayed");
        Assert.True(flock.Startled > 0);
        flock.People[0] = new(-11, 0, 12);
        for (int f = 0; f < 60 * 45; f++) flock.Step(Frame);
        Assert.True(Down() > before / 2, $"{Down()} of {before} came back");
    }

    [Fact]
    public void Each_level_of_detail_is_a_whole_bird()
    {
        int[] most = [24000, 6000, 1200];
        for (int level = 0; level < 3; level++)
        {
            var mesh = new PigeonMesh(level);
            Assert.InRange(mesh.Triangles, 300, most[level]);
            Assert.All(mesh.Index, i => Assert.InRange(i, 0, mesh.Points.Count - 1));
            Assert.All(mesh.Bones, b => Assert.True(b.A < Bone.Count && b.B < Bone.Count));
            Assert.All(mesh.Normals, n => Assert.InRange(n.Length(), .9f, 1.1f));
        }
    }
}
