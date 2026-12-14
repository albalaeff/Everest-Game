using System;
using System.Collections.Generic;
using Everest.Physics;

namespace Everest.Core.IceTools;

/// <summary>What the reach reads of the physics: the ground's line by how far along it, and how a
/// pick swung now at a point of it would bite (<see cref="SlopePhysics.PickBite"/>).</summary>
public interface IReachedIce
{
    Point Point(double along);

    Bite? Bite(Point at);
}

/// <summary>A face of ice, by its ends along the ground: its foot and its top, the lip.</summary>
public readonly record struct ReachedFace(double Foot, double Top);

/// <summary>Where a pick goes into a face, and how it bites there; whether it's planted over the
/// face's lip, into the ground at its top.</summary>
public readonly record struct Reached(Point At, double Along, Bite Bite, bool Over);

/// <summary>
/// How high up a face of ice a climber's pick goes, by how far up they look (#372, today's
/// <c>IceReach</c>): no aim at a point, as on a climb in a film. Looking down at the ice, the pick goes
/// in as low as their arm swings it; looking at the ice in front of them, higher; looking up it, as
/// high as it bites soundly, which is over the face's lip once the lip is that near, and over a band
/// of brittle ice where one is in reach; craned right up, at full stretch, where it bites poorly.
/// Where a pick bites at all, and how, is the physics' to say: the reach finds the band it says a pick
/// bites in, a couple of centimetres at a time up the face from the feet, and picks the place in it
/// the look asks for. Pure.
/// </summary>
public sealed class IceReach(IReachedIce ice)
{
    /// <summary>How far the look is tipped, in radians, where the pick goes as low as it bites; where
    /// it goes as high as it bites soundly, and up to where it stays there; and where it goes at full
    /// stretch.</summary>
    public const double LookLow = -0.35;
    public const double LookSound = 0.3;
    public const double LookOver = 0.8;
    public const double LookStretch = 1.1;

    /// <summary>How high over the feet the face is looked over for where a pick bites, in metres, and
    /// in steps of how much.</summary>
    private const double From = 1;
    private const double To = 2.6;
    private const double StepUp = 0.02;

    /// <summary>How far past a face's lip a pick is planted to top out over it, along the ground.</summary>
    public const double OverLip = 0.3;

    /// <summary>Where a pick goes into <paramref name="face"/> for a climber whose feet are
    /// <paramref name="feet"/> high, looking <paramref name="pitch"/> up from level, and how it bites:
    /// none where it bites nowhere in their reach.</summary>
    public Reached? Spot(ReachedFace face, double feet, double pitch)
    {
        var foot = ice.Point(face.Foot);
        var lip = ice.Point(face.Top);
        var rises = lip.Y >= foot.Y;
        var bottom = Math.Min(foot.Y, lip.Y);
        var topY = Math.Max(foot.Y, lip.Y);
        // Up the face from the feet, where a pick bites at all and where soundly.
        var tried = new List<Reached>();
        var steps = (int)Math.Round((To - From) / StepUp);
        for (var step = 0; step <= steps; step++)
        {
            var height = feet + From + step * StepUp;
            if (height < bottom || height > topY)
            {
                continue;
            }
            var along = AlongAt(face, height);
            var at = ice.Point(along);
            if (ice.Bite(at) is { } bite)
            {
                tried.Add(new Reached(at, along, bite, false));
            }
        }
        // Over the lip, into the ground at the top, where that's in reach.
        var way = Math.Sign(face.Top - face.Foot) is var sign && sign != 0 ? sign : 1;
        var pastLip = face.Top + way * OverLip;
        var overAt = ice.Point(pastLip);
        var overBite = rises ? ice.Bite(overAt) : null;
        if (tried.Count == 0)
        {
            return overBite is { } only ? new Reached(overAt, pastLip, only, true) : null;
        }
        var lowest = tried[0];
        var highest = tried[^1];
        Reached? sound = null;
        foreach (var one in tried)
        {
            if (one.Bite == Bite.Sound)
            {
                sound = one;
            }
        }
        // Over the lip once its sound reach comes up to the lip, or it's craned up for.
        var reachesLip = (sound ?? highest).At.Y >= topY - 2 * StepUp;
        if (overBite is { } over && reachesLip && pitch >= LookSound)
        {
            return new Reached(overAt, pastLip, over, true);
        }
        var best = sound ?? highest;
        var wanted = pitch <= LookLow
            ? lowest.At.Y
            : pitch < LookSound
                ? Between(lowest.At.Y, best.At.Y, (pitch - LookLow) / (LookSound - LookLow))
                : pitch <= LookOver
                    ? best.At.Y
                    : Between(best.At.Y, highest.At.Y, (pitch - LookOver) / (LookStretch - LookOver));
        var chosen = lowest;
        foreach (var one in tried)
        {
            if (Math.Abs(one.At.Y - wanted) < Math.Abs(chosen.At.Y - wanted))
            {
                chosen = one;
            }
        }
        return chosen;
    }

    /// <summary>How far along the ground <paramref name="face"/> is <paramref name="height"/> high:
    /// its line rises, or falls, the whole way from its foot to its top.</summary>
    private double AlongAt(ReachedFace face, double height)
    {
        var low = Math.Min(face.Foot, face.Top);
        var high = Math.Max(face.Foot, face.Top);
        var upwards = ice.Point(high).Y >= ice.Point(low).Y;
        for (var halving = 0; halving < 40; halving++)
        {
            var middle = (low + high) / 2;
            var below = ice.Point(middle).Y < height;
            if (below == upwards)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }
        return (low + high) / 2;
    }

    /// <summary>From <paramref name="from"/> to <paramref name="to"/>, <paramref name="share"/> of the
    /// way, the share kept within 0 and 1.</summary>
    private static double Between(double from, double to, double share) => from + (to - from) * Math.Min(Math.Max(share, 0), 1);
}
