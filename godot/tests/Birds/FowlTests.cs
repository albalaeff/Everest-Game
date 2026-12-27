using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Everest.Core.Kathmandu.Birds;
using Everest.Core.Kathmandu.Pigeons;
using Xunit;

namespace Everest.Tests.Birds;

public class FowlTests
{
    public static IEnumerable<object[]> Kinds => [[true], [false]];
    private static Fowl Of(bool duck) => duck ? Fowl.Shelduck : Fowl.Kite;

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Its_meshes_are_whole_and_lighter_with_distance(bool duck)
    {
        var kind = Of(duck);
        int last = int.MaxValue;
        for (int level = 0; level < 3; level++)
        {
            var mesh = new FowlMesh(kind, level);
            int n = mesh.Points.Count;
            Assert.All(new[] { mesh.Normals.Count, mesh.Pattern.Count, mesh.Kind.Count, mesh.Zone.Count, mesh.Bones.Count, mesh.Share.Count }, c => Assert.Equal(n, c));
            Assert.All(mesh.Index, i => Assert.InRange(i, 0, n - 1));
            Assert.All(mesh.Normals, v => Assert.InRange(v.Length(), .98f, 1.02f));
            Assert.All(mesh.Bones, b => Assert.True(b.A < Limb.Count && b.B < Limb.Count));
            Assert.True(mesh.Triangles < last / 3 && mesh.Triangles < 40000, $"{mesh.Triangles} triangles at level {level}");
            last = mesh.Triangles;
        }
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Both_sides_are_alike_and_its_joints_hold_in_a_beat(bool duck)
    {
        var kind = Of(duck);
        var bones = new Skeleton(kind);
        var row = new Frame[Limb.Count];
        for (float beat = 0; beat < 1; beat += .05f)
        {
            float up = MathF.Cos(MathF.Tau * beat);
            var wing = new WingPose { Raise = .1f + .8f * up, Reach = -.1f * up, Fold = .3f * (1 - MathF.Abs(up)), Twist = .2f * up };
            var foot = new FootPose { At = new(.03f, -.1f, 0), Up = Vector3.UnitY, Way = Vector3.UnitZ };
            var pose = new FowlPose
            {
                Body = Quaternion.Identity, Head = Quaternion.Identity, HeadAt = kind.HeadPivot, Puff = 1, Left = wing, Right = wing, TailFan = .5f,
                LeftFoot = foot, RightFoot = foot with { At = foot.At with { X = -foot.At.X } }
            };
            bones.Bones(pose, row);
            for (int i = 0; i < Limb.Side; i++)
            {
                Assert.InRange(Vector3.Distance(row[Limb.Near + i].At with { X = -row[Limb.Near + i].At.X }, row[Limb.Near + Limb.Side + i].At), 0, 1e-4f);
            }
            // The wing stays as long as its bones and feathers are.
            Assert.All(row[Limb.Near..], b => Assert.True(b.At.Length() < kind.Span, $"{b.At}"));
        }
    }

    [Fact]
    public void A_flock_keeps_together_over_its_quarter()
    {
        var flock = new Flock(new(100, 35, -50), 8, 2);
        var was = flock.Birds.Select(b => b.At).ToArray();
        float near = 99;
        for (int i = 0; i < 60 * 120; i++)
        {
            flock.Step(1 / 60f);
            for (int k = 0; k < 8; k++)
            {
                var at = flock.Birds[k].At;
                Assert.True(Vector3.Distance(at, was[k]) < .32f);
                Assert.True(Vector3.Distance(at, new(100, 35, -50)) < 90 && at.Y > 26);
                was[k] = at;
                for (int j = 0; j < k; j++) near = Math.Min(near, Vector3.Distance(at, flock.Birds[j].At));
            }
        }
        Assert.True(near > .5f, $"{near:F2} m between two birds");
        Assert.True(flock.Birds.Max(b => Vector3.Distance(b.At, flock.Birds[0].At)) < 20);
    }
}
