using System;
using System.Linq;
using System.Numerics;
using Everest.Core.Swayambhu.Monkeys;
using Xunit;

namespace Everest.Tests.Swayambhu;

public class MacaqueTests
{
    private static readonly Macaque Kind = Yard.Kind;

    [Fact]
    public void Its_skin_grows_simpler_with_distance_and_hangs_on_its_bones()
    {
        for (int i = 1; i < Kind.Levels.Length; i++) Assert.True(Kind.Levels[i].Faces.Length < Kind.Levels[i - 1].Faces.Length * .5f);
        foreach (var hide in Kind.Levels.Append(Kind.Locks))
            for (int i = 0; i < hide.Count; i++)
            {
                Assert.Equal(255, hide.Weights[i * 4] + hide.Weights[i * 4 + 1] + hide.Weights[i * 4 + 2] + hide.Weights[i * 4 + 3]);
                Assert.True(hide.Bones[i * 4] < Macaque.Joints && hide.Uv[i * 2] is >= 0 and <= 1 && hide.Uv[i * 2 + 1] is >= 0 and <= 1);
            }
    }

    [Fact]
    public void Its_right_side_is_its_left_seen_in_a_mirror()
    {
        foreach (var j in Enum.GetValues<Joint>().Where(j => j.ToString().EndsWith('R')))
        {
            var other = Enum.Parse<Joint>(j.ToString()[..^1] + 'L');
            Vector3 a = Kind.Bind[(int)j], b = Kind.Bind[(int)other];
            Assert.True(Vector3.Distance(a, b with { X = -b.X }) < 1e-4f && a.X > 0, j.ToString());
        }
    }

    private static Rig Held(Action<Pose> how)
    {
        var pose = new Pose();
        pose.Stand();
        how(pose);
        var rig = new Rig(Kind, 1);
        Span<Vector3> paws = stackalloc Vector3[4];
        Span<Quaternion> turns = stackalloc Quaternion[4];
        (paws[0], paws[1], paws[2], paws[3]) = (new(-.064f, 0, -.18f), new(.064f, 0, -.18f), new(-.06f, 0, .1f), new(.06f, 0, .1f));
        turns.Fill(Quaternion.Identity);
        rig.Solve(pose, default, Quaternion.Identity, paws, turns, new(0, .4f, -5), 0);
        return rig;
    }

    // How far a joint of the face has moved over the skull: out to the right, up and ahead, in millimetres.
    private static Vector3 Moved(Rig rig, Joint j)
    {
        var head = rig.Turn[(int)Joint.Head];
        var at = Vector3.Transform(rig.At[(int)j] - rig.At[(int)Joint.Head], Quaternion.Conjugate(head)) - (Kind.Bind[(int)j] - Kind.Bind[(int)Joint.Head]);
        return new Vector3(at.X, at.Y, -at.Z) * 1000;
    }

    [Fact]
    public void Fear_bares_its_teeth_and_a_threat_hides_them()
    {
        Rig rest = Held(p => p.Jaw = .1f), fear = Held(p => (p.Jaw, p.Grin) = (.1f, 1)), threat = Held(p => (p.Jaw, p.Pout) = (.6f, 1)), gape = Held(p => p.Jaw = .6f);
        float Between(Rig r) => Moved(r, Joint.UpperLip).Y - Moved(r, Joint.LowerLip).Y;
        Assert.True(Between(fear) > Between(rest) + 8, $"{Between(fear)} against {Between(rest)}");
        Assert.True(Between(threat) < Between(gape) - 3, $"{Between(threat)} against {Between(gape)}");
        // The corners go back in fear and come forward in a threat, the same on both sides.
        Assert.True(Moved(fear, Joint.CornerR).Z < -5 && Moved(threat, Joint.CornerR).Z > Moved(gape, Joint.CornerR).Z + 3);
        Assert.Equal(Moved(fear, Joint.CornerR).X, -Moved(fear, Joint.CornerL).X, 2);
    }

    [Fact]
    public void Every_mood_shows_on_its_face()
    {
        Pose Of(Action<Pose, Manner> act)
        {
            var pose = new Pose();
            act(pose, new Manner(3.7f, .5f, .5f, 1, 0, false));
            return pose;
        }
        Pose threat = Of((p, m) => Stances.Threaten(p, 1, m)), fear = Of((p, m) => Stances.Cower(p, 1, m)), yawn = Of((p, m) => Stances.Yawn(p, 1, m)), calm = Of((p, m) => Stances.Sit(p, 1, m));
        Assert.True(threat.Pout > .6f && threat.Grin == 0 && threat.Ears > .6f && threat.Brow > .8f);
        Assert.True(fear.Grin > .8f && fear.Pout == 0 && fear.Ears > .8f && fear.Jaw < .2f);
        Assert.True(yawn.Jaw > .9f && yawn.Grin > .6f && yawn.Lids > .6f);
        Assert.True(calm is { Pout: 0, Grin: 0, Jaw: < .05f });
    }
}
