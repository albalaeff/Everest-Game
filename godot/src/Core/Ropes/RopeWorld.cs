using System;
using System.Collections.Generic;
using Everest.Core.Climbers;

namespace Everest.Core.Ropes;

/// <summary>
/// The ropes' physics in the 3D picture (#329, #365; today's <c>RopeWorld</c>, #453): the fixed
/// lines and the climbers' cowstails (<see cref="SoftRope"/>), and the ground they lie on
/// (<see cref="RopeGround"/>), the route's snow and ice; stepped in the picture's own time, as the
/// frames go, each frame in short steps of its own, so a rope's every touch of the ground and every
/// hold on it is worked out as it moves, not after. The fixed lines go first, then the climbers put
/// their devices where the lines are (<see cref="Step"/>'s <c>between</c>), then the cowstails, tied
/// to those devices, go. It keeps nothing of the game's: the climbers and the physics' ropes say
/// where things are, and it only says how the ropes hang.
/// </summary>
public class RopeWorld
{
    /// <summary>A step's length, in seconds, at the longest; and the most steps a frame takes.</summary>
    private const double StepSeconds = 1.0 / 240;
    private const int MostSteps = 8;

    /// <summary>How long a frame can be and still be stepped through, in seconds: past it, the ropes
    /// go on from where they were, as after a pause.</summary>
    private const double LongestFrame = 1.0 / 15;

    /// <summary>How long a step is as the ropes come to rest before the climb, in seconds; and how
    /// much of its way a rope coming to rest keeps a 60th of a second: so slowed it slides and falls
    /// to where it lies, and doesn't swing past it.</summary>
    private const double RestingStep = 1.0 / 120;
    private const double Resting = 0.88;

    /// <summary>How much the wind on a rope may change, 0 to 1, before ropes lying still are woken by it.</summary>
    private const double WakingGust = 0.15;

    /// <summary>The fixed lines, stepped first, and the cowstails, tied to the devices on them, after.</summary>
    private readonly List<SoftRope> _lines = [];
    private readonly List<SoftRope> _tails = [];
    private RopeGround? _floor;
    private double _clock;
    private double _woken;

    /// <summary>Whether the ropes move by their physics: always.</summary>
    public bool Moving => true;

    /// <summary>The fixed lines in it, in the order they were made.</summary>
    public IReadOnlyList<SoftRope> Lines => _lines;

    /// <summary>The cowstails in it, tied to what's on the lines.</summary>
    public IReadOnlyList<SoftRope> Tails => _tails;

    /// <summary>A rope made as <paramref name="make"/> says, in this world: a fixed line, or
    /// <paramref name="tied"/> to what's on one, as a cowstail is to its device, stepped after the lines.</summary>
    public virtual SoftRope Rope(RopeMake make, bool tied = false)
    {
        var rope = new SoftRope(make);
        (tied ? _tails : _lines).Add(rope);
        return rope;
    }

    /// <summary>The ground the ropes lie on: the route's line, carried across the trail.</summary>
    public void Ground(RopeGround ground) => _floor = ground;

    /// <summary>Lets every rope fall from where it was laid and come to lie still,
    /// <paramref name="seconds"/> of steps on no wind, slowed each step as if through water, so it
    /// settles where it lies rather than swing past it: before the climb's first frame, so it starts
    /// with the ropes lying as they lie.</summary>
    public virtual void Rest(double seconds)
    {
        foreach (var rope in _lines)
        {
            rope.Rest(seconds, RestingStep, Resting, _floor);
        }
        foreach (var rope in _tails)
        {
            rope.Rest(seconds, RestingStep, Resting, _floor);
        }
    }

    /// <summary>A frame, <paramref name="seconds"/> long: the ropes' steps through it, on the wind
    /// (<paramref name="way"/>, level, its strength <paramref name="gust"/>, 0 to 1). Each rope's
    /// holds and its ends go in first, and its points are read after; the fixed lines first, then
    /// <paramref name="between"/>, then the cowstails.</summary>
    public void Step(double seconds, V3 way, double gust, Action? between = null)
    {
        if (!(seconds > 0))
        {
            between?.Invoke();
            return;
        }
        var frame = Math.Min(seconds, LongestFrame);
        var steps = Math.Min(Math.Max((int)Math.Ceiling(frame / StepSeconds - 1e-6), 1), MostSteps);
        _clock += frame;
        if (Math.Abs(gust - _woken) > WakingGust)
        {
            _woken = gust;
            foreach (var rope in _lines)
            {
                rope.Wake();
            }
            foreach (var rope in _tails)
            {
                rope.Wake();
            }
        }
        // A breeze's push on a metre of a 9 mm rope, in newtons, as hard as the gust.
        var wind = new V3(way.X, 0, way.Z).Normalized() * (0.25 * gust * gust);
        foreach (var rope in _lines)
        {
            rope.Frame(frame, steps, wind, _clock, _floor);
        }
        between?.Invoke();
        foreach (var rope in _tails)
        {
            rope.Frame(frame, steps, wind, _clock, _floor);
        }
    }
}
