using System;

namespace Everest.Core.Kathmandu;

internal enum CityWeather { Clear, BrokenCloud, LightRain, HeavyRain, Drying }

internal sealed partial class CityDay
{
    // The phase names describe the continuous channels. A change of phase never
    // starts or stops an emitter, changes exposure, or resets the water.
    public CityWeather Weather { get; private set; }
    public float CloudCover { get; private set; }
    public float Humidity { get; private set; }
    public float Wetness => (float)_film;
    public float Puddles => (float)_water;
    public float WindX { get; private set; }
    public float WindZ { get; private set; }
    public float Flash { get; private set; }
    public float ThunderDistance { get; private set; }

    private double _film, _water;
    private double Clock => (double)TotalMinutes * SecondsPerMinute + _seconds;
    private double FrontAt(double dt) => Math.Clamp(_front + (Monsoon ? dt : -dt) / 7.0, 0, 1);
    private static float Smooth(double t) => (float)(t * t * (3 - 2 * t));

    // One schedule for today's rain, its approach and the surface history on a
    // time skip. Keep the rain ramps used by tyres, trade and visitors unchanged.
    private static (int Start, int Full, int Ease, int End) ShowerTimes(int day) =>
        day % 2 == 0 ? (460, 470, 480, 495) : (840, 870, 900, 930);

    private static float ShowerAt(double clock)
    {
        double minutes = clock / SecondsPerMinute;
        var (start, full, ease, end) = ShowerTimes((int)(minutes / MinutesPerDay));
        double minute = minutes % MinutesPerDay;
        return (float)Math.Clamp((minute - start) / (full - start), 0, 1)
            - (float)Math.Clamp((minute - ease) / (end - ease), 0, 1);
    }

    private void AdvanceWater(double dt)
    {
        // Thin films darken within seconds. Larger hollows fill more slowly
        // and can take four minutes of play to drain. Limit skip cost to this
        // memory plus the longest rain ramp. Never route pooled water to grip.
        double start = Clock;
        double t = Math.Max(0, dt - 420);
        if (t > 0) _film = _water = 0;
        while (t < dt)
        {
            double next = Math.Min(t + .0625, dt);
            double rain = Math.Max(Smooth(FrontAt(next)), ShowerAt(start + next));
            double step = next - t;
            _film += Math.Clamp(Math.Min(1, rain * 1.3) - _film, -.012 * step, .31 * step);
            _water += Math.Clamp(Math.Clamp((rain - .15) / .76, 0, 1) - _water, -.0042 * step, .13 * step);
            t = next;
        }
    }

    private void SampleAir()
    {
        double t = Clock;
        float shower = ShowerAt(t), rain = Math.Max(shower, MonsoonCloud);
        Rain = rain;
        var (start, _, ease, end) = ShowerTimes(Day);
        float bank = Smooth(Ramp(start - 9, start)) - Smooth(Ramp(ease, end));
        CloudCover = Math.Max(Smooth(Math.Min(1, _front * 1.22)), .36f * bank + .54f * shower);
        Humidity = Math.Min(1, .42f + .17f * Haze + .38f * CloudCover + .14f * Wetness + .06f * Puddles);
        Weather = rain switch
        {
            >= .68f => CityWeather.HeavyRain,
            > 0 => CityWeather.LightRain,
            _ when CloudCover > 0 => CityWeather.BrokenCloud,
            _ when _film > 0 || _water > 0 => CityWeather.Drying,
            _ => CityWeather.Clear
        };

        float gust = .72f * Perlin(t * .31) + .28f * Perlin(t * .82 + 19);
        float heading = -.63f + .47f * Perlin(t * .097) + .11f * gust;
        float speed = (1.26f + 5.72f * CloudCover) * (1 + .46f * gust);
        (float z, float x) = MathF.SinCos(heading);
        WindX = speed * x;
        WindZ = speed * z;

        // One diffuse pulse per distant cell. Both sound and lighting sample
        // this very same event, including when time advances in unequal steps.
        int cell = (int)(t / 37);
        uint seed = Hash(cell);
        double age = (t % 37 - (9 + (seed & 7))) / .65;
        float pulse = age is > 0 and < 1 ? Smooth(Math.Min(age / .18, (1 - age) / .82)) : 0;
        Flash = pulse * Smooth(Math.Clamp((rain - .74) / .26, 0, 1));
        ThunderDistance = 1100 + ((seed >> 4) % 2501);
    }

    // Gradient noise with a quintic fade. The clock is in seconds of play.
    private static float Perlin(double t)
    {
        int i = (int)t;
        double u = t - i;
        double fade = u * u * u * (u * (u * 6 - 15) + 10);
        double a = (Hash(i) & 1) == 0 ? u : -u;
        double b = (Hash(i + 1) & 1) == 0 ? u - 1 : 1 - u;
        return (float)(2 * (a + (b - a) * fade));
    }

    private static uint Hash(int index)
    {
        uint h = unchecked((uint)index * 0x9e3779b9u);
        h = unchecked((h ^ (h >> 16)) * 0x85ebca6bu);
        return h ^ (h >> 13);
    }
}
