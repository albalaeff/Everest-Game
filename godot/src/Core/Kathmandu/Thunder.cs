namespace Everest.Core.Kathmandu;

/// <summary>One delayed roll per lightning pulse. CityDay spaces strikes farther
/// apart than the longest trip across the valley. Use elapsed play time here,
/// independent of the accelerated clock and its hour skips.</summary>
internal sealed class Thunder
{
    private bool _lit;
    private double _remaining;
    internal float Distance { get; private set; }

    internal bool Advance(float dt, float flash, float metres)
    {
        bool heard = _remaining > 0 && (_remaining -= dt) <= 0;
        if (flash > 0 && !_lit && _remaining <= 0 && !heard)
        {
            Distance = metres;
            _remaining = metres / 343.0;
        }
        _lit = flash > 0;
        return heard;
    }
}
