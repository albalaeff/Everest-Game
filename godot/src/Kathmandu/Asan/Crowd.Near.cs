using System.Collections.Generic;
using Everest.Core.Kathmandu.Crowds;
using Everest.Kathmandu.Crowds;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>What the bazaar's people are to somebody who comes through among them: how much room they take, how busy they
/// are, and what they do about it.</summary>
internal sealed partial class Crowd : IThrong
{
    /// <summary>The player on foot, with everybody who is near.</summary>
    internal Passage? Among;

    public void Near(Vector3 at, float within, List<Passer> into)
    {
        if (!_awake) return;
        foreach (var s in _souls)
        {
            if (s.Away || s.Ride is not null) continue;
            var off = s.At - at;
            bool near = off.X * off.X + off.Z * off.Z < within * within && Abs(off.Y) < 2;
            // Whoever is still on the way back to what they did is seen to it.
            if (near || s.Passer is { Settled: false }) into.Add(Tell(s));
        }
    }

    private static Passer Tell(Soul s)
    {
        if (s.Passer is not { } p)
        {
            p = s.Passer = new Passer { Open = !s.Look.Rig.Woman, Temper = .8f + .4f * Mathf.PosMod(s.Seed * 7.31f, 1) };
            Mouths.Give(p, s.Look, s.Seed % 1);
        }
        (p.At, p.Yaw, p.Busy, p.Build) = (Passage.Plan(s.At), s.Yaw, Doing(s), Girth(s));
        p.Going = p.Busy == Busy.Walking ? Passage.Plan(s.Way) : default;
        return p;
    }

    private static Busy Doing(Soul s)
    {
        if (s.Haul is not null) return Acting.Gait(s.Clip) && s.Clip != Clip.Pull ? Busy.Walking : Busy.Fixed;
        // A seller who only waits for custom, or talks, can turn a shoulder.
        if (s.Keeper) return s.Clip is Clip.Wait or Clip.Call or Clip.Greet or Clip.Tell or Clip.Explain ? Busy.Browsing : Busy.Fixed;
        if (!s.There) return Busy.Walking;
        return s.Clip is Clip.Stand or Clip.Shuffle ? Busy.Idle : Busy.Browsing;
    }

    private static Build Girth(Soul s)
    {
        if (Squats(s.Clip) || s.Clip == Clip.Rest) return new(.13f * s.Size, .21f * s.Size);
        // With a crate before the belly.
        if (s.Haul is { Hands: not null }) return new(.15f, .2f);
        float pack = !s.Laden ? 0 : s.Look.Load == Prop.Doko ? .24f : .16f;
        return s.Look.Rig.Woman ? new(.095f * s.Size, .135f * s.Size, pack) : new(.105f * s.Size, .145f * s.Size, pack);
    }

    // Somebody on their way goes on from where they have been pushed to.
    private static void Carried(Soul s)
    {
        if (s.Passer is not { } p || p.Off == default) return;
        var by = p.Absorb();
        s.At += new Vector3(by.X, 0, by.Y);
    }

    // Whoever comes the other way costs them a little to one side and a little of their pace.
    private static void Mind(Soul s, Vector3 want, ref Vector3 push, ref float pace)
    {
        if (s.Passer is not { About: true } p) return;
        p.Errand = Passage.Plan(want * pace);
        push += new Vector3(p.Drift.X, 0, p.Drift.Y);
        pace *= p.Pace;
    }

    // Beside the player nobody walks into anybody.
    private Vector3 Past(Soul s, Vector3 next)
    {
        if (Among is not { } among || s.Passer is not { About: true } p) return next;
        (p.At, p.Yaw) = (Passage.Plan(s.At), s.Yaw);
        var by = among.Press.Past(p, Passage.Plan(next - s.At), among.People);
        p.At += by;
        return new(s.At.X + by.X, next.Y, s.At.Z + by.Y);
    }
}
