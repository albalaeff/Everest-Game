using System;

namespace Everest.Core;

/// <summary>
/// The weather of the hour, as today's game names it (`HazardWeather`, #272): clear, cloud, snow,
/// a strong wind under a clear sky, or a storm, snow in a gale. The snow (#407) follows it until the
/// core's own weather comes over (#399).
/// </summary>
public enum WeatherKind
{
    Clear,
    Cloud,
    Snow,
    Wind,
    Storm,
}

public static class WeatherKinds
{
    /// <summary>A weather by its name in today's game (`clear`, `cloud`, `snow`, `wind`, `storm`).</summary>
    public static WeatherKind Parse(string name) => name.Trim().ToLowerInvariant() switch
    {
        "clear" => WeatherKind.Clear,
        "cloud" => WeatherKind.Cloud,
        "snow" => WeatherKind.Snow,
        "wind" => WeatherKind.Wind,
        "storm" => WeatherKind.Storm,
        _ => throw new ArgumentException($"No weather is called {name}: clear, cloud, snow, wind or storm"),
    };

    /// <summary>The weather's name in today's game.</summary>
    public static string Name(this WeatherKind weather) => weather.ToString().ToLowerInvariant();
}
