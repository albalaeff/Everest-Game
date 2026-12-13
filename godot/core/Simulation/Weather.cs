using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Everest.Simulation;

/// <summary>
/// The weather, as a rule of the core (#272, spec.md → Simulation systems): it changes through the
/// days from the climb's seed, by a chance of its own, so the expedition's draws aren't touched and
/// the days ahead are there to forecast. Good days and bad come in spells (<see cref="DayKind"/>),
/// and each day goes as the Khumbu's spring days do: clear nights and mornings, cloud building
/// toward noon and snow from the afternoon on a bad day (weather.precipitation-daily-cycle). The
/// hazards and the jolts read the weather of the hour from it (<see cref="ISky"/>), and the sky
/// takes <c>turn</c> seconds to turn from one to the next, the air and the wind with it, so nothing
/// changes at a cut. A scenario, the god mode and the stories can hold one weather instead.
/// </summary>
public sealed class Weather : IRule, IWeatherTruth, ISky, ITurningSky, IOutdoors
{
    /// <summary>Its key in scenarios and saves: never change it once saves exist.</summary>
    public const string RuleName = "weather";

    /// <summary>The weather's own chance, apart from the expedition's: a seed's days are its
    /// own.</summary>
    private const int Chance = 0x5e77;
    private const double Day = 24 * 60 * 60;
    private const double Hour = 60 * 60;

    private readonly WeatherNumbers _numbers;
    private readonly MountainClock _clock;
    private readonly AirTemperature _airs;
    private readonly Wind _winds;

    private WeatherSave? _state;

    /// <summary>The days drawn so far from the seed, the first day's first: they're drawn in order,
    /// since a day's kind depends on the day before. Not state: the seed draws them again.</summary>
    private List<DrawnDay> _drawn = [];

    private SeededRandom? _random;

    /// <summary>Each day's changes of the weather, with the day before's and after's, and the last
    /// turn worked out: not state either, but asked for many times a step.</summary>
    private readonly Dictionary<double, IReadOnlyList<Spell>> _changed = [];

    private (double Seconds, SkyTurn Turn)? _turned;

    /// <summary><paramref name="clock"/> is the expedition's, which runs before this in its
    /// rules.</summary>
    public Weather(WeatherNumbers numbers, MountainClock clock, AirTemperature airs, Wind winds)
    {
        var (afterGood, afterBad) = numbers.Bad;
        double[] shares = [afterGood, afterBad, numbers.Windy, numbers.Stormy];
        var hours = numbers.Hours;
        HourRange[] ranges = [hours.Cloud, hours.Snow, hours.Clearing, hours.Wind, hours.Calm, hours.Storm, hours.Easing];
        var inADay = ranges.All(range => range.Min >= 0 && range.Min <= range.Max && range.Max < 24);
        if (!(shares.All(share => share >= 0 && share <= 1) && inADay && numbers.Turn >= 0))
        {
            throw new ArgumentException("The weather's chances are shares, and its hours within a day");
        }
        _numbers = numbers;
        _clock = clock;
        _airs = airs;
        _winds = winds;
    }

    public string Name => RuleName;

    /// <summary>A scenario's start state: the seed's weather, or the one it holds.</summary>
    public static JsonElement StartState(WeatherStart start)
    {
        if (start.Held is { } held && !Knows(held))
        {
            throw new ArgumentException($"The weather can't hold {held}");
        }
        return JsonState.From(new WeatherSave(start.Seed, start.Held));
    }

    /// <summary>A save from before the weather (#272) goes on in the route's weather, clear, held:
    /// the god mode's climb alone could have had another.</summary>
    public JsonElement? Missing() => JsonState.From(new WeatherSave(0, HazardWeather.Clear));

    /// <summary>The weather held all climb long, by a scenario or the god mode, or none: the
    /// seed's.</summary>
    public HazardWeather? Held => Loaded.Held;

    /// <summary>Holds a weather from now on between steps, or with none goes back to the seed's: the
    /// god mode's (#245), never a rule's.</summary>
    public void Hold(HazardWeather? weather)
    {
        if (weather is { } held && !Knows(held))
        {
            throw new ArgumentException($"The weather can't hold {held}");
        }
        _state = new WeatherSave(Loaded.Seed, weather);
        _turned = null;
    }

    /// <summary>The weather of the hour now.</summary>
    public HazardWeather Now => At(Seconds);

    /// <summary>How the sky is turning now, from one weather to the next, or steady.</summary>
    public SkyTurn Turn => TurnAt(Seconds);

    /// <summary>The kind of day it is now: the seed's, or none while a weather is held.</summary>
    public DayKind? Today => Loaded.Held is null ? DayOf(_clock.Day).Kind : null;

    /// <summary>The seconds since the first day's midnight now, on the mountain's clock.</summary>
    public double Seconds => _clock.Day * Day + _clock.TimeOfDay;

    /// <summary>The day <paramref name="day"/> days after the first, as the seed draws it.</summary>
    public DrawnDay DayOf(double day)
    {
        if (!(double.IsInteger(day) && day >= 0))
        {
            throw new ArgumentException(string.Create(
                CultureInfo.InvariantCulture,
                $"The weather draws whole days from the first, not day {day}"));
        }
        while (_drawn.Count <= day)
        {
            _drawn.Add(Draw(_drawn.Count > 0 ? _drawn[^1] : null));
        }
        return _drawn[(int)day];
    }

    public HazardWeather At(double seconds)
    {
        if (Loaded.Held is { } held)
        {
            return held;
        }
        var day = Math.Floor(Math.Max(0, seconds) / Day);
        var spells = DayOf(day).Spells;
        var weather = spells.Count > 0 ? spells[0].Weather : HazardWeather.Clear;
        foreach (var spell in spells)
        {
            if (spell.From <= seconds)
            {
                weather = spell.Weather;
            }
        }
        return weather;
    }

    /// <summary>How the sky turns at <paramref name="seconds"/>: across <c>turn</c> seconds round
    /// each change of the weather, from the one before to the one after; steady between
    /// them.</summary>
    public SkyTurn TurnAt(double seconds)
    {
        if (_turned is { } turned && turned.Seconds == seconds)
        {
            return turned.Turn;
        }
        var turn = Turning(seconds);
        _turned = (seconds, turn);
        return turn;
    }

    public double Air(double seconds, double altitude)
    {
        var timeOfDay = TimeOfDay(seconds);
        return Blended(seconds, weather => _airs.At(timeOfDay, weather, altitude));
    }

    public double Wind(double seconds)
    {
        var timeOfDay = TimeOfDay(seconds);
        return Blended(seconds, weather => _winds.Steady(timeOfDay, weather));
    }

    /// <summary>The air, in °C, <paramref name="altitude"/> metres up now, as the sky has turned:
    /// what a climber feels, and the weather meter reads.</summary>
    public double AirNow(double altitude) => Air(Seconds, altitude);

    /// <summary>The steady wind, in km/h, now, as the sky has turned: what a climber feels, and the
    /// weather meter reads.</summary>
    public double WindNow() => Wind(Seconds);

    public void Load(JsonElement state)
    {
        var save = JsonState.To<WeatherSave>(state);
        if (_state?.Seed != save.Seed)
        {
            _drawn = [];
            _random = null;
            _changed.Clear();
        }
        _state = save;
        _turned = null;
    }

    public JsonElement Save() => JsonState.From(Loaded);

    public void Advance()
    {
        // The weather draws nothing from the expedition's chance, and its days come from the clock: a
        // step changes nothing of its state.
    }

    void IRule.Advance(Moment moment) => Advance();

    private SkyTurn Turning(double seconds)
    {
        var now = At(seconds);
        var half = _numbers.Turn / 2;
        if (Loaded.Held is not null || half <= 0)
        {
            return new SkyTurn(now, now, 1);
        }
        var day = Math.Floor(Math.Max(0, seconds) / Day);
        foreach (var change in Changes(day))
        {
            if (Math.Abs(seconds - change.From) < half)
            {
                var share = (seconds - change.From + half) / (2 * half);
                return new SkyTurn(At(change.From - 1), change.Weather, share);
            }
        }
        return new SkyTurn(now, now, 1);
    }

    /// <summary>A value of the weather's, <paramref name="of"/> it, as the sky has turned at
    /// <paramref name="seconds"/>: between the two weathers' in a turn, by how far it has
    /// turned.</summary>
    private double Blended(double seconds, Func<HazardWeather, double> of)
    {
        var (from, to, share) = TurnAt(seconds);
        var before = of(from);
        return from == to ? before : before + (of(to) - before) * share;
    }

    /// <summary>Every change of the weather on the day before <paramref name="day"/>, on it and on
    /// the day after: the spells whose weather isn't the one before them.</summary>
    private IReadOnlyList<Spell> Changes(double day)
    {
        if (_changed.TryGetValue(day, out var known))
        {
            return known;
        }
        double[] around = [day - 1, day, day + 1];
        List<Spell> spells = [.. around.Where(each => each >= 0).SelectMany(each => DayOf(each).Spells)];
        List<Spell> changes = [.. spells.Where((spell, index) => index > 0 && spell.Weather != spells[index - 1].Weather)];
        _changed[day] = changes;
        return changes;
    }

    private static double TimeOfDay(double seconds) => seconds - Math.Floor(seconds / Day) * Day;

    /// <summary>The next day from the seed, after <paramref name="before"/>, or the first: its kind,
    /// then the hour each of its parts begins, every range drawn each day so a day's draws don't
    /// depend on its kind. The first day is fine and clear all day long, whatever the seed: a new
    /// climber sees the mountain at its most beautiful first, and the cloud, the snow and the storms
    /// come in the days after.</summary>
    private DrawnDay Draw(DrawnDay? before)
    {
        var random = OwnChance();
        var (bad, windy, stormy, hours) = (_numbers.Bad, _numbers.Windy, _numbers.Stormy, _numbers.Hours);
        var wasBad = before is { Kind: DayKind.Unsettled or DayKind.Stormy };
        // The first day draws as any day does, so the seed's chances run on in step after it, but
        // it's fine and clear whatever they say, and the second day follows a good one.
        var settled = bad.AfterGood / (1 - bad.AfterBad + bad.AfterGood);
        var isBad = random.Chance(before is null ? settled : wasBad ? bad.AfterBad : bad.AfterGood);
        var worse = random.Chance(isBad ? stormy : windy);
        var day = _drawn.Count * Day;
        double HourOf(HourRange range) => day + (range.Min + (range.Max - range.Min) * random.Fraction()) * Hour;
        var cloud = HourOf(hours.Cloud);
        var snow = HourOf(hours.Snow);
        var clearing = HourOf(hours.Clearing);
        var wind = HourOf(hours.Wind);
        var calm = HourOf(hours.Calm);
        var storm = HourOf(hours.Storm);
        var easing = HourOf(hours.Easing);
        if (before is null)
        {
            return new DrawnDay(DayKind.Fine, [new Spell(day, HazardWeather.Clear)]);
        }
        var kind = isBad ? (worse ? DayKind.Stormy : DayKind.Unsettled) : worse ? DayKind.Windy : DayKind.Fine;
        IReadOnlyList<Spell> spells = kind switch
        {
            DayKind.Fine =>
            [
                new(day, HazardWeather.Clear),
                new(snow, HazardWeather.Cloud),
                new(clearing, HazardWeather.Clear),
            ],
            DayKind.Windy =>
            [
                new(day, HazardWeather.Clear),
                new(wind, HazardWeather.Wind),
                new(calm, HazardWeather.Clear),
            ],
            DayKind.Unsettled =>
            [
                new(day, HazardWeather.Clear),
                new(cloud, HazardWeather.Cloud),
                new(snow, HazardWeather.Snow),
                new(clearing, HazardWeather.Cloud),
            ],
            _ =>
            [
                new(day, HazardWeather.Cloud),
                new(storm, HazardWeather.Storm),
                new(easing, HazardWeather.Snow),
            ],
        };
        return new DrawnDay(kind, Ordered(spells));
    }

    /// <summary>The spells in the order they come: a part the draw put no later than the one before
    /// it takes that one's place, which never comes. The knowledge base's hours don't overlap, so
    /// this is only a guard.</summary>
    private static IReadOnlyList<Spell> Ordered(IReadOnlyList<Spell> spells)
    {
        List<Spell> kept = [];
        foreach (var spell in spells)
        {
            if (kept.Count > 0 && spell.From <= kept[^1].From)
            {
                kept[^1] = kept[^1] with { Weather = spell.Weather };
            }
            else
            {
                kept.Add(spell);
            }
        }
        return kept;
    }

    /// <summary>The weather's own generator, from the seed: TypeScript's <c>chance()</c>, whose name
    /// C# gives its constant.</summary>
    private SeededRandom OwnChance() => _random ??= SeededRandom.FromSeed(JsMath.ToInt32(Loaded.Seed) ^ Chance);

    /// <summary>Whether the hazards know a weather (<see cref="HazardChance.Knows"/>): a
    /// <see cref="HazardWeather"/> cast from a number they have no name for is none of
    /// theirs.</summary>
    private static bool Knows(HazardWeather weather) => Enum.IsDefined(weather);

    private WeatherSave Loaded => _state ?? throw new InvalidOperationException("The weather has no seed: load a state first");

    /// <summary>The weather as saves keep it: the seed its days are drawn from, and the weather a
    /// scenario or the god mode holds, if one does: <c>null</c> for none, written as
    /// such.</summary>
    private sealed record WeatherSave(
        double Seed,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] HazardWeather? Held);
}
