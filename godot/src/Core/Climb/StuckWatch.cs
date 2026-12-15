using System;

namespace Everest.Core.Climb;

/// <summary>What a climb through's player does about the way ahead (<see cref="StuckWatch"/>).</summary>
public enum StuckMove
{
    /// <summary>Goes on up the route.</summary>
    Go,

    /// <summary>Holds F, as a player would where the body stands and the way is barred: hauling a
    /// broken ladder back up, a rescue line, a hand to Pemba.</summary>
    Haul,

    /// <summary>Gives up on the way here and is put further along, as the god mode would.</summary>
    Skip,
}

/// <summary>
/// Whether a climb through (#400's gate) has stuck where the body alone can't go on, by how long it's
/// been since the climber was last a metre further along than ever: a minute stood, and its player
/// holds F for half a minute, as the coach would have them; two and a half minutes, and it gives up
/// on the way there and moves on. Pemba's waits on a ladder and a slow face never come near it.
/// Its seconds are the mountain's, so a clock run faster gets stuck as soon, in steps, as in play.
/// </summary>
public sealed class StuckWatch
{
    /// <summary>Metres further along than ever that count as getting on.</summary>
    public const double Progress = 1;

    /// <summary>Seconds without getting on before the player holds F, and for how long.</summary>
    public const double HaulAfter = 60;
    public const double HaulFor = 30;

    /// <summary>Seconds without getting on before the way there is given up.</summary>
    public const double SkipAfter = 150;

    private double _clock;
    private double _best = double.NegativeInfinity;
    private double _since;

    /// <summary>A frame <paramref name="seconds"/> long, the climber <paramref name="along"/> metres
    /// along: what the player does now.</summary>
    public StuckMove Frame(double seconds, double along)
    {
        _clock += Math.Max(0, seconds);
        if (along >= _best + Progress)
        {
            _best = along;
            _since = _clock;
            return StuckMove.Go;
        }
        var stood = _clock - _since;
        if (stood >= SkipAfter)
        {
            _since = _clock;
            _best = along;
            return StuckMove.Skip;
        }
        return stood >= HaulAfter && stood < HaulAfter + HaulFor ? StuckMove.Haul : StuckMove.Go;
    }
}
