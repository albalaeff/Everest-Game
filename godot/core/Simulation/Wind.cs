namespace Everest.Simulation;

/// <summary>Where each name a wind is called by starts, in km/h, by the Beaufort scale's forces
/// (weather.beaufort-*): a breeze at a light breeze, fresh at a fresh breeze, strong at a near
/// gale, and a gale at a gale. Under a breeze, it's calm.</summary>
public sealed record WindScale(double Breeze, double Fresh, double Strong, double Gale);

/// <summary>The wind's speeds in the Icefall, in km/h, from the knowledge base
/// (weather.icefall-wind-*): in the still of the night, what the sun's warmth adds at the day's
/// warmest, while snow falls, in a strong wind, in a storm (#272), and in a gust; and the scale its
/// names start on.</summary>
public sealed record WindNumbers(
    double Still,
    double Thermal,
    double Snow,
    double Strong,
    double Storm,
    double Gust,
    WindScale Scale);

/// <summary>What the Beaufort scale calls a wind, as far as a climber needs it.</summary>
public enum WindName
{
    Calm,
    Breeze,
    Fresh,
    Strong,
    Gale,
}

/// <summary>
/// The wind in the Icefall (#260, #272): its speed where a climber stands, as a pocket weather
/// meter's impeller reads it (gear.wind-meter) and as the body feels it. It blows as the mountain
/// does: the weather of the hour, the up-valley wind the sun brings as the day warms
/// (route.icefall-wind, weather.khumbu-valley-winds), and a gust, which the jolts bring (#197). Its
/// speeds are the knowledge base's coefficients, fitted to the winds measured at Camp II above and
/// to the Beaufort scale, which names them.
/// </summary>
public sealed class Wind
{
    private readonly WindNumbers _numbers;
    private readonly DayWarmth _warmth;

    public Wind(WindNumbers numbers, DayWarmth warmth)
    {
        var (still, thermal, snow, strong, storm, gust, scale) = numbers;
        var rising = snow >= still && strong >= snow && storm >= strong && gust >= strong;
        if (!(still >= 0 && thermal >= 0 && rising))
        {
            throw new ArgumentException("The wind's speeds have to rise from the still night to a storm");
        }
        var (breeze, fresh, near, gale) = scale;
        if (!(breeze > 0 && fresh > breeze && near > fresh && gale > near))
        {
            throw new ArgumentException("The wind's names have to rise from a breeze to a gale");
        }
        _numbers = numbers;
        _warmth = warmth;
    }

    /// <summary>The steady wind at <paramref name="timeOfDay"/> seconds after midnight in
    /// <paramref name="weather"/>, in km/h.</summary>
    public double Steady(double timeOfDay, HazardWeather weather)
    {
        var numbers = _numbers;
        var blowing = weather switch
        {
            HazardWeather.Snow => numbers.Snow,
            HazardWeather.Wind => numbers.Strong,
            HazardWeather.Storm => numbers.Storm,
            _ => numbers.Still,
        };
        return blowing + numbers.Thermal * _warmth.At(timeOfDay, weather);
    }

    /// <summary>A gust's speed, in km/h: never under the steady wind it comes out of.</summary>
    public double Gust(double timeOfDay, HazardWeather weather) => Math.Max(_numbers.Gust, Steady(timeOfDay, weather));

    /// <summary>What a speed in km/h is called, by the Beaufort scale's forces: calm and light air
    /// under a light breeze, a breeze up to a fresh one, fresh up to a near gale, strong up to a
    /// gale.</summary>
    public WindName Named(double speed)
    {
        var (breeze, fresh, strong, gale) = _numbers.Scale;
        return speed < breeze
            ? WindName.Calm
            : speed < fresh
                ? WindName.Breeze
                : speed < strong
                    ? WindName.Fresh
                    : speed < gale
                        ? WindName.Strong
                        : WindName.Gale;
    }
}
