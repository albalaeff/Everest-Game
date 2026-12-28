using System;
using System.Linq;
using System.Numerics;
using static System.MathF;

namespace Everest.Core.Kathmandu.Crowds;

// A word with the player. They turn to them, say it, and go back to what they were at.
internal sealed partial class Kora
{
    /// <summary>How long a word with the player takes.</summary>
    internal const float Word = 6.5f;
    // So far the head and the shoulders turn by themselves.
    private const float Glance = .42f;

    /// <summary>Where the player stands.</summary>
    internal Vector2 You { get; set; }

    /// <summary>Whether somebody has time for a word, and something to say: about every second one of those who have stopped by
    /// themselves or before the others, and all the old people on the benches. Not in the middle of a prayer or of a talk.</summary>
    internal static bool Hosts(Soul s) => s is { There: true, Engaged: false, Place: 0, Hears: <= 0, Halt.Reason: not (Reason.Wheel or Reason.GreatWheel or Reason.Talk) } && s.Party is { Stage: Stage.Stop, Stay: > 2 }
        && (s.Deed == Deed.Sit ? s.Sat >= 1 : s.Deed != Deed.Stand) && (s.Id * 7 % 5 < 3 || s.Party.Caller is Caller.Elder && s.Halt.Reason == Reason.Bench);

    /// <summary>The player has greeted them.</summary>
    internal static void Hail(Soul s) => (s.Hears, s.Party.Stay) = (Word, Max(s.Party.Stay, 5));

    // Nobody goes on talking to one who has gone.
    private void Hear(Soul s, float dt)
    {
        if (s.Hears <= 0) return;
        s.Hears = Max(0, ((You - s.At).LengthSquared() > 3.6f * 3.6f ? Min(s.Hears, .4f) : s.Hears) - dt);
    }

    // Which way the hips go while they talk to the player: no further round than they have to.
    private float Facing(Soul s, float home)
    {
        float off = Body.Between(home, Body.Heading(You - s.At));
        return home + CopySign(Max(0, Abs(off) - Glance), off);
    }
}
