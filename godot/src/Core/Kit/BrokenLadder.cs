using System;
using Everest.Core.Ropes;

namespace Everest.Core.Kit;

/// <summary>
/// A ladder <c>length</c> metres long staged to break (#209), as today's pictures draw it: broken,
/// it swings down into its crevasse from the end that holds over so many seconds, knocks against
/// the wall and settles; hanging there, it sways this far, in radians, so many times a second, more
/// while it's hauled back up, catching up with the haul over so many seconds (#228, #375).
/// </summary>
public sealed class BrokenLadder(double length)
{
    /// <summary>How long it falls, how long a knock against the wall lasts, how far back it
    /// rebounds, and by when it has settled, in seconds.</summary>
    public const double Fall = 0.55;
    public const double Knock = 0.35;
    public const double Back = 0.18;
    public const double Settle = 3;

    /// <summary>How far it sways hanging, in radians, and how often; how far more each pull of a
    /// haul swings it, and how often they come; and how many seconds the picture takes to catch up
    /// with a haul.</summary>
    public const double Sway = 0.02;
    public const double Hz = 0.3;
    public const double Hauled = 0.035;
    public const double Pulls = 0.9;
    public const double Catches = 0.3;

    /// <summary>How it hangs, <paramref name="since"/> seconds after it broke,
    /// <paramref name="raised"/> of the way hauled back up as the picture has caught up with the
    /// haul, <paramref name="elapsed"/> seconds into the picture: how far round it has swung, 0 laid
    /// and 1 hanging straight down; and how far it sways off that, in radians, the way it swung.</summary>
    public (double Round, double Sway) Hanging(double since, double raised, double elapsed)
    {
        var pull = raised > 0 ? Hauled * Math.Max(JsTrig.Sin(2 * Math.PI * Pulls * elapsed), 0) : 0;
        var sway = Sway * JsTrig.Sin(2 * Math.PI * Hz * elapsed + length);
        return (Swung(since) * (1 - raised * raised * (3 - 2 * raised)), (sway - pull) * (1 - raised));
    }

    /// <summary>How far round a broken ladder has swung, <paramref name="seconds"/> after it broke:
    /// 0 laid, 1 hanging. It falls faster and faster, knocks against the wall, rebounds a little
    /// and settles.</summary>
    private static double Swung(double seconds)
    {
        if (seconds < Fall)
        {
            var share = seconds / Fall;
            return share * share;
        }
        var after = seconds - Fall;
        return 1 - Back * Math.Abs(JsTrig.Sin(Math.PI * after / Knock)) * JsTrig.Exp(-3 * after);
    }
}
