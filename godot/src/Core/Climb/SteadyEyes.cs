using System;
using Everest.Core.Climbers;

namespace Everest.Core.Climb;

/// <summary>
/// The player's eyes as the camera carries them (today's `SteadyEyes`): where the body has them over
/// its feet, followed a few hundredths of a second behind, by the same share of the way each second
/// however many frames that second is cut into. A step's bob comes through, a jolt doesn't: a stance
/// that changes at once, from walking to a ladder, a rope or a face, carries the eyes there over a
/// moment, as a head is carried, and not in a frame. The feet are followed at once, so the eyes
/// never trail behind a climber who moves; a jump further than a body reaches, a climber put
/// somewhere else, is followed at once too. A body that rises takes the eyes up with it, no further
/// below where it has them than the head has room for: standing up on the ice to swing a tool in
/// (#372), the camera never sinks into the collar.
/// </summary>
public sealed class SteadyEyes
{
    /// <summary>How long the eyes take to come most of the way (1 − 1/e) to where the body has them.</summary>
    public const double Settle = 0.08;
    /// <summary>How far the eyes' place over the feet changes in a frame, in metres, and is still
    /// followed over a moment, not at once.</summary>
    public const double Jump = 0.8;
    /// <summary>How fast the eyes' place over the feet goes as a body moves it, at the most, in metres
    /// a second: faster, the stance has changed at once.</summary>
    public const double Moving = 2.5;
    /// <summary>How far below where a rising body has its eyes they're carried, at the most, in
    /// metres: within the head, over the collar.</summary>
    public const double Below = 0.04;

    private V3 _over;
    /// <summary>Where the body had the eyes over the feet the frame before.</summary>
    private V3 _before;
    /// <summary>How far the eyes are still to be carried for the stances changed at once.</summary>
    private V3 _carried;
    private bool _placed;

    /// <summary>A frame, <paramref name="seconds"/> after the last: the eyes, where the body has them
    /// at <paramref name="eyes"/> over <paramref name="feet"/>.</summary>
    public V3 Follow(double seconds, V3 feet, V3 eyes)
    {
        var wanted = eyes - feet;
        if (!_placed || wanted.DistanceTo(_over) > Jump)
        {
            _over = wanted;
            _carried = default;
            _placed = true;
        }
        else
        {
            var moved = wanted - _before;
            if (moved.Length > Moving * seconds)
            {
                _carried += moved;
            }
            if (seconds > 0)
            {
                var left = Math.Exp(-seconds / Settle);
                _over = _over.Lerp(wanted, 1 - left);
                _carried *= left;
            }
            // Up with a body that rises, as far as a stance changed at once doesn't carry them.
            _over = _over with { Y = Math.Max(_over.Y, wanted.Y - _carried.Y - Below) };
        }
        _before = wanted;
        return feet + _over;
    }
}
