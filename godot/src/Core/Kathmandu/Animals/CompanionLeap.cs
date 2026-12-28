using System;
using Everest.Core.Kathmandu.Pigeons;

namespace Everest.Core.Kathmandu.Animals;

internal enum Bound { None, Up, Across, Back, Down }

/// <summary>Seconds from the hind feet leaving the support. Each bound includes
/// the weight transfer on both sides of the flight. The return trip starts with
/// standing and turning on the cushion and ends with a longer running stride.</summary>
internal readonly record struct CompanionLeap(Bound Kind, float Time)
{
    internal const float Sweep = 1.01f;
    internal const float Approach = .55f, Gather = .16f, Rise = .54f, InBrace = .31f;
    internal const float Cross = .36f, Sit = .69f, Stand = .61f, OutBrace = .37f;
    internal const float Drop = .53f, Absorb = .17f, Run = .67f;

    internal static CompanionLeap At(bool entering, float elapsed)
    {
        if (entering)
        {
            float t = elapsed - Approach - Gather;
            return t < Rise + .15f ? new(Bound.Up, t) : new(Bound.Across, t - Rise - InBrace);
        }
        float back = elapsed - Stand;
        return back < Cross + .15f ? new(Bound.Back, back) : new(Bound.Down, back - Cross - OutBrace);
    }

    internal bool Active => Kind != Bound.None;
    internal bool OnRoad => Kind == Bound.Up && Time < 0 || Kind == Bound.Down && SinceTouch >= Absorb;
    internal bool Cabin => Kind is Bound.Across or Bound.Back;
    internal float Duration => Cabin ? Cross : Kind == Bound.Up ? Rise : Drop;
    internal float SinceTouch => Time - Duration;
    internal float Progress => Math.Clamp(Time / Duration, 0, 1);
    internal float Arch => 4.905f * Duration * Duration * Progress * (1 - Progress);
    internal float Air => Turns.Hump(0, .085f, Duration - .077f, Duration, Time);
    internal float Load => Turns.Hump(-Gather, -.074f, -.064f, .012f, Time);
    internal float Push => Turns.Hump(-.073f, .018f, .033f, .154f, Time);
    internal float Reach => Turns.Hump(Duration - .175f, Duration - .046f, Duration, Duration + .105f, Time);
    // Finish reaching underneath the shoulder before the pad bears weight.
    // The chest continues forward over the planted wrist during the catch.
    internal float PawReach => Turns.Hump(Duration - .185f, Duration - .105f, Duration - .085f, Duration, Time);
    internal float Catch => Turns.Hump(-.018f, .054f, .066f, .15f, SinceTouch);
    internal float Settle => Turns.Hump(.027f, .090f, .105f, .15f, SinceTouch);

    // Lead with one wrist. The trailing hind foot stays on the ground
    // through the spring, then stays high until the hock clears the sill.
    internal float Lift(int leg)
    {
        bool front = leg < 2;
        float delay = leg % 2 == (Kind is Bound.Back or Bound.Down ? 1 : 0) ? 0 : .016f;
        float t = Time - delay;
        if (front)
            return Turns.Hump(-.076f, .067f, Duration - .166f, Duration, t);
        return Turns.Hump(.002f, .138f, Duration - .050f, Duration + .066f, t);
    }

    // Turn by stepping under the hips on the passenger cushion. Only the
    // last part of the turn is in the air above the centre console.
    internal float Turn => Kind switch
    {
        Bound.Across => Ease.Step(.092f, .53f, SinceTouch),
        Bound.Back => Ease.Step(-.54f, -.12f, Time),
        _ => 0
    };

    internal float Seated => Kind switch
    {
        Bound.Across => Ease.Step(.28f, Sit, SinceTouch),
        Bound.Back => 1 - Ease.Step(-Stand, -.26f, Time),
        _ => 0
    };

    internal bool Done => Kind == Bound.Across && SinceTouch >= Sit ||
        Kind == Bound.Down && SinceTouch >= Absorb + Run;
}
