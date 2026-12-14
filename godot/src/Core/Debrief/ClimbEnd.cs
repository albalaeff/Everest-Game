namespace Everest.Core.Debrief;

/// <summary>How a climb came to its debrief: at the camp it was bound for, dead, or carried down to
/// the camp it set off from (#241).</summary>
public enum Ending { Arrived, Died, Evacuated }

/// <summary>
/// When the climb's debrief is due (#194, today's <c>CampNotice</c>): as the player comes into the
/// camp's stretch, once each time it's reached; once they die, when their body has come to rest, or
/// after <see cref="SettleSeconds"/> at the most; and once they're set down in the camp they set off
/// from, carried down hurt. A climb resumed in the camp says nothing of the arrival it already had; a
/// climb resumed dead or carried down has its debrief again, since there's nothing left but to start
/// over.
/// </summary>
/// <param name="campFrom">How far along the ground the camp's stretch begins.</param>
public sealed class ClimbEnd(double campFrom)
{
    /// <summary>How long after a death the debrief waits for the body to come to rest, at the most.</summary>
    public const double SettleSeconds = 3;

    private bool _looked;
    private bool _inside;
    private double _deadFor;
    private bool _mourned;
    private bool _evacuated;

    /// <summary>A frame, <paramref name="seconds"/> after the last, with the player as it finds them:
    /// the ending whose debrief is due now, if any.</summary>
    public Ending? Frame(double seconds, bool dead, bool falling, double along, bool evacuated)
    {
        var arrived = along >= campFrom;
        if (!_looked)
        {
            _looked = true;
            _inside = arrived;
        }
        if (dead)
        {
            _deadFor += seconds;
            var settled = !falling || _deadFor >= SettleSeconds;
            if (!_mourned && settled)
            {
                _mourned = true;
                return Ending.Died;
            }
            return null;
        }
        if (!_evacuated && evacuated)
        {
            _evacuated = true;
            _inside = arrived;
            return Ending.Evacuated;
        }
        var came = arrived && !_inside;
        _inside = arrived;
        return came ? Ending.Arrived : null;
    }

    /// <summary>A new climb: nothing said of it yet.</summary>
    public void Reset()
    {
        _looked = false;
        _inside = false;
        _deadFor = 0;
        _mourned = false;
        _evacuated = false;
    }
}
