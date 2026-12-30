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
/// over. The camp's banner has time to be read before the report can appear. An unshown arrival is
/// cancelled if the player leaves camp. A death or evacuation takes priority over an arrival, and
/// its report stays ready until presented.
/// </summary>
/// <param name="campFrom">How far along the ground the camp's stretch begins.</param>
public sealed class ClimbEnd(double campFrom)
{
    /// <summary>How long after a death the debrief waits for the body to come to rest, at the most.</summary>
    public const double SettleSeconds = 3;

    private const double ArrivalAfter = 2.6;

    private bool _looked;
    private bool _inside;
    private double _deadFor;
    private bool _mourned;
    private bool _evacuated;
    private Ending? _pending;
    private double _arrivalIn;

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
            if (_pending == Ending.Arrived)
            {
                _pending = null;
            }
            _deadFor += seconds;
            if (!_mourned && (!falling || _deadFor >= SettleSeconds))
            {
                _mourned = true;
                _pending ??= Ending.Died;
            }
            return _pending;
        }
        if (!_evacuated && evacuated)
        {
            _evacuated = true;
            _inside = arrived;
            if (_pending is null or Ending.Arrived)
            {
                _pending = Ending.Evacuated;
            }
            return _pending;
        }
        if (!arrived && _pending == Ending.Arrived)
        {
            _pending = null;
        }
        var entered = arrived && !_inside;
        _inside = arrived;
        if (entered && _pending is null)
        {
            // Start the delay after the frame that first reaches camp.
            _pending = Ending.Arrived;
            _arrivalIn = ArrivalAfter;
            return null;
        }
        if (_pending == Ending.Arrived)
        {
            _arrivalIn -= seconds;
            return _arrivalIn > 0 ? null : Ending.Arrived;
        }
        return _pending;
    }

    /// <summary>The screen showed the ready report.</summary>
    public void Presented() => _pending = null;

    /// <summary>A new climb: nothing said of it yet.</summary>
    public void Reset()
    {
        _looked = false;
        _inside = false;
        _deadFor = 0;
        _mourned = false;
        _evacuated = false;
        _pending = null;
        _arrivalIn = 0;
    }
}
