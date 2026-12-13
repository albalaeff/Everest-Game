namespace Everest.Simulation;

/// <summary>The sky as the snow feels it: how it's turning from one weather to the next
/// (<c>Weather</c>'s).</summary>
public interface ITurningSky
{
    SkyTurn Turn { get; }
}

/// <summary>
/// How soft the snow underfoot is (#357), from 0, frozen hard in the cold of the night, to 1 at
/// its softest: softened as the sun warms the ice through the day (<see cref="DayWarmth"/>), the
/// warmth that brings the seracs down, and soft at once under new snow falling; as the sky turns
/// from one weather to the next, between the two. The slope physics sinks a boot into it, and
/// slows a walker off the trail by it. It keeps no state: the hour is the clock's and the weather
/// the sky's, which the saves keep, and it needs nothing but the four operations.
/// </summary>
public sealed class SnowSoftness(DayWarmth warmth, MountainClock clock, ITurningSky sky)
{
    /// <summary>How soft the snow is now.</summary>
    public double Now
    {
        get
        {
            var (from, to, share) = sky.Turn;
            return In(from) * (1 - share) + In(to) * share;
        }
    }

    /// <summary>How soft the snow is in <paramref name="weather"/>, at this hour: as soft as it
    /// gets while snow falls, and as the sun has warmed it otherwise.</summary>
    private double In(HazardWeather weather) => HazardChance.Snows(weather) ? 1 : warmth.At(clock.TimeOfDay, weather);
}
