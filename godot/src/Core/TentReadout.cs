using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Everest.Simulation;

namespace Everest.Core;

/// <summary>What the tent's screen reads, each time it's drawn: the climber's tent, as the core has
/// it; how they feel; the mountain's seconds since midnight and the altimeter's metres; the litres in
/// their bottles and how many the bottles hold; the bars and the oxygen bottles in their pack.</summary>
public sealed record TentState(TentView Tent, BodyView Body, double TimeOfDay, double Altitude, double Water, double Bottles, double Bars, double Oxygen);

/// <summary>What a climber can do in a tent besides the chores: drink, eat a bar, open the pack,
/// take out the devices, and go out.</summary>
public enum TentAct
{
    Drink,
    Eat,
    Pack,
    Devices,
    Leave,
}

/// <summary>A glyph (icons/ui/) with a word or a number beside it: what a chore takes or gives, how
/// one feels. <paramref name="Lacking"/>, it's crossed out in red: what keeps a chore from beginning;
/// <paramref name="Danger"/>, it's red: an injury of the cold's.</summary>
public sealed record TentMark(string Glyph, string Text, bool Lacking = false, bool Danger = false);

/// <summary>A thing the tent has, as its square shows it: its key (water, gas, meals, bars,
/// oxygen), its picture (icons/), its name, its amount, short, and how full its meter is, 0 to 1,
/// or none for what isn't measured against anything; whether there's none of it.</summary>
public sealed record TentStore(string Key, string Picture, string Name, string Amount, double? Share, bool None);

/// <summary>A chore as its square shows it: its glyph and its name; what it takes and gives, as
/// marks, or in hand the time it has left and its stop; whether it's the one in hand, how far
/// through it is, and the time it has left, short; whether it can begin, and the glyph of what it
/// lacks, for the square's corner.</summary>
public sealed record TentChoreView(Chore Chore, string Glyph, string Name, IReadOnlyList<TentMark> Marks, bool Doing, double Progress, string? Left, bool Able, string? Lacks);

/// <summary>A thing to do now, as its square shows it: its glyph and its name, how many there are
/// of what it uses (the water's litres, the bars), and whether it can be done.</summary>
public sealed record TentDoing(TentAct Act, string Glyph, string Name, string? Count, bool Able);

/// <summary>A glyph and a few words under the squares: the stove's warning, in red, or that the
/// night waits for the others; or above them, the sleep slept.</summary>
public sealed record TentNote(string Glyph, string Text, bool Danger);

/// <summary>The tent's screen: where the tent is, the mountain's clock, how the climber feels, the
/// sleep they slept, the stores, the chores and what can be done now, the note under them, and
/// whether they're asleep (every square but the sleep's is faint then).</summary>
public sealed record TentPanel(
    string Where,
    string Clock,
    IReadOnlyList<TentMark> Feel,
    TentNote? Slept,
    IReadOnlyList<TentStore> Stores,
    IReadOnlyList<TentChoreView> Chores,
    IReadOnlyList<TentDoing> Doings,
    TentNote? Note,
    bool Asleep);

/// <summary>
/// The tent's screen (#487, today's <c>TentReadout</c>, #258, #264), in pictures more than words,
/// from the core's tent, the body, the pack and the clock: where the tent is and what time it is;
/// how the climber feels, the self-check's glyph and word for each; the water, gas, meals, bars and
/// oxygen there are, each by the gear's picture with its amount, the water and the gas on meters;
/// each chore by its glyph, with what it takes and gives by the tent's numbers as glyphs with
/// numbers, the glyph of what it lacks crossed out, or in hand how long it has left and its stop;
/// and what can be done now: drink, eat, the pack, the devices, the way out. It holds nothing: the
/// same state reads the same.
/// </summary>
public sealed class TentReadout
{
    private const double SecondsAMinute = 60;
    private const double SecondsAnHour = 3600;
    private const double SecondsADay = 24 * SecondsAnHour;

    /// <summary>The camp whose kitchen has the guitar.</summary>
    private const string BaseCamp = "base-camp";

    /// <summary>Each chore's glyph (icons/ui/).</summary>
    public static readonly IReadOnlyDictionary<Chore, string> ChoreGlyphs = new Dictionary<Chore, string>
    {
        [Chore.Melt] = "melt",
        [Chore.Cook] = "cook",
        [Chore.Nap] = "nap",
        [Chore.Sleep] = "sleep",
        [Chore.Guitar] = "guitar",
    };

    /// <summary>The glyph of what a chore lacks: the flame of the gas, a meal, the water a meal
    /// takes, the bottles' room, the camp the guitar stays at.</summary>
    public static readonly IReadOnlyDictionary<Lack, string> LackGlyphs = new Dictionary<Lack, string>
    {
        [Lack.Gas] = "flame",
        [Lack.Meals] = "food",
        [Lack.Water] = "drop",
        [Lack.Room] = "drop",
        [Lack.Guitar] = "tent",
    };

    /// <summary>Each feeling's glyph, as the self-check draws it; how tired, by the bolt.</summary>
    public static readonly IReadOnlyDictionary<Symptom, string> SymptomGlyphs = new Dictionary<Symptom, string>
    {
        [Symptom.OutOfBreath] = "lungs",
        [Symptom.Thirsty] = "drop",
        [Symptom.Hungry] = "food",
        [Symptom.Sleepy] = "sleepy",
        [Symptom.Cold] = "cold",
        [Symptom.Shivering] = "shiver",
        [Symptom.Confused] = "alert",
        [Symptom.Unconscious] = "alert",
        [Symptom.NumbFingers] = "hand",
        [Symptom.NumbFace] = "face",
        [Symptom.Frostnip] = "hand",
        [Symptom.Frostbite] = "hand",
    };

    /// <summary>The feelings that are the cold's injuries, drawn in the danger's red.</summary>
    private static readonly HashSet<Symptom> Injuries = [Symptom.Frostnip, Symptom.Frostbite, Symptom.NumbFingers, Symptom.NumbFace, Symptom.Shivering, Symptom.Confused, Symptom.Unconscious];

    private readonly Texts _tent;
    private readonly TentNumbers _numbers;
    private readonly double _canister;
    private readonly Func<string, string> _camps;
    private readonly string _metres;

    /// <param name="tent">The tent's words (content/tent.json).</param>
    /// <param name="numbers">The tents' numbers, from the knowledge base.</param>
    /// <param name="canister">The grams of gas a full canister holds.</param>
    /// <param name="camps">Each camp's name, by its id.</param>
    /// <param name="metres">The altimeter's unit, "m".</param>
    public TentReadout(Texts tent, TentNumbers numbers, double canister, Func<string, string> camps, string metres)
    {
        _tent = tent;
        _numbers = numbers;
        _canister = canister;
        _camps = camps;
        _metres = metres;
    }

    public TentPanel Of(TentState state)
    {
        var tent = state.Tent;
        var slept = tent.Slept is { } sleep ? sleep.To - sleep.From : 0;
        var asleep = tent.Chore is Chore.Nap or Chore.Sleep;
        var burning = tent.Chore is Chore.Melt or Chore.Cook;
        return new TentPanel(
            _tent.Say("where", ("camp", _camps(tent.Camp)), ("altitude", $"{Readouts.Altitude(_tent.Language, state.Altitude)} {_metres}")),
            Readouts.Clock(state.TimeOfDay / SecondsAnHour),
            Feel(state.Body),
            slept >= SecondsAMinute && tent.Chore is null ? new TentNote("nap", _tent.Say("slept", ("time", Time(slept))), false) : null,
            Stores(state),
            [.. Tents.Chores.Select(chore => ChoreOf(chore, state))],
            Doings(state, asleep),
            // Asleep with the clock still running, others are awake: the night waits for them.
            asleep ? new TentNote("sleepy", _tent.Say("asleep"), false)
                : burning ? new TentNote("alert", _tent.Say("stove"), true)
                : null,
            asleep);
    }

    /// <summary>How the climber feels: how tired, by the bolt, unless they're fresh beside a symptom
    /// ("thirsty", not "fresh, thirsty"), and each symptom by its glyph, the cold's injuries red.</summary>
    private List<TentMark> Feel(BodyView body)
    {
        var feel = new List<TentMark>();
        if (body.Tiredness != Tiredness.Fresh || body.Symptoms.Count == 0)
        {
            feel.Add(new TentMark("energy", Capital(_tent.Say($"feel.{Kebab(body.Tiredness)}")), Danger: body.Tiredness == Tiredness.Exhausted));
        }
        feel.AddRange(body.Symptoms.Select(symptom => new TentMark(
            SymptomGlyphs.GetValueOrDefault(symptom, "alert"),
            Capital(_tent.Say($"symptom.{Kebab(symptom)}")),
            Danger: Injuries.Contains(symptom))));
        return feel;
    }

    private List<TentStore> Stores(TentState state)
    {
        var tent = state.Tent;
        var water = Rounded(state.Water);
        return
        [
            new TentStore("water", "water", _tent.Say("stock.water"), _tent.Say("water.short", ("have", water), ("room", Rounded(state.Bottles))), state.Bottles > 0 ? Math.Min(1, state.Water / state.Bottles) : 0, state.Water <= 0),
            tent.Gas is { } gas
                ? new TentStore("gas", "gas", _tent.Say("stock.gas"), _tent.Say("gas", ("grams", Whole(gas))), GasShare(gas), gas <= 0)
                : new TentStore("gas", "gas", _tent.Say("stock.gas"), _tent.Say("plenty.short"), 1, false),
            Count("meals", "meal", tent.Meals),
            Count("bars", "food", state.Bars),
            Count("oxygen", "oxygen", state.Oxygen),
        ];
    }

    /// <summary>How full the canister on the stove is: the gas past the last whole canister, or a
    /// whole one.</summary>
    private double GasShare(double gas)
    {
        if (gas <= 0 || _canister <= 0)
        {
            return 0;
        }
        var part = gas / _canister % 1;
        return part > 1e-9 ? part : 1;
    }

    private TentStore Count(string key, string picture, double? count) => count is { } value
        ? new TentStore(key, picture, _tent.Say($"stock.{key}"), _tent.Say("count", ("count", Rounded(value))), null, value <= 0)
        : new TentStore(key, picture, _tent.Say($"stock.{key}"), _tent.Say("plenty.short"), null, false);

    private TentChoreView ChoreOf(Chore chore, TentState state)
    {
        var tent = state.Tent;
        var name = _tent.Say($"name.{Kebab(chore)}");
        var glyph = ChoreGlyphs[chore];
        if (tent.Chore == chore)
        {
            var asleep = chore is Chore.Nap or Chore.Sleep;
            var stop = new TentMark("stop", _tent.Say(asleep ? "wake" : "stop"));
            if (chore == Chore.Guitar)
            {
                return new TentChoreView(chore, glyph, name, [stop], true, 0, null, true, null);
            }
            var left = Time(Left(chore, tent.Progress, state.TimeOfDay));
            return new TentChoreView(chore, glyph, name, [new TentMark("clock", left), stop], true, tent.Progress, left, true, null);
        }
        var lack = tent.Lacks.GetValueOrDefault(chore);
        return new TentChoreView(chore, glyph, name, Costs(chore, lack), false, 0, null, lack is null, lack is { } lacking ? LackGlyphs[lacking] : null);
    }

    /// <summary>What a chore takes and gives, as glyphs with numbers: the glyph of what it lacks
    /// crossed out, or added crossed out where it has none (no meals, not at Base Camp).</summary>
    private List<TentMark> Costs(Chore chore, Lack? lack)
    {
        string Minutes(double seconds) => _tent.Say("minutes", ("minutes", Whole(seconds / SecondsAMinute)));
        TentMark Gas(double grams) => new("flame", _tent.Say("gas", ("grams", Whole(grams))), lack == Lack.Gas);
        switch (chore)
        {
            case Chore.Melt:
                return
                [
                    new("clock", Minutes(_numbers.Melt.Seconds)),
                    Gas(_numbers.Melt.Gas),
                    new("drop", _tent.Say("more", ("litres", Rounded(_numbers.Melt.Litres))), lack == Lack.Room),
                ];
            case Chore.Cook:
                List<TentMark> cook =
                [
                    new("clock", Minutes(_numbers.Meal.Seconds)),
                    Gas(_numbers.Meal.Gas),
                    new("drop", _tent.Say("litres", ("litres", Rounded(_numbers.Meal.Water))), lack == Lack.Water),
                    new("energy", _tent.Say("kcal", ("kcal", Whole(_numbers.Meal.Kcal)))),
                ];
                if (lack == Lack.Meals)
                {
                    cook.Add(new("food", _tent.Say("count", ("count", 0)), true));
                }
                return cook;
            case Chore.Nap:
                return [new("clock", _tent.Say("hours.whole", ("hours", Rounded(_numbers.Nap / SecondsAnHour))))];
            case Chore.Sleep:
                return [new("alarm", Readouts.Clock(_numbers.Wake / SecondsAnHour))];
            default:
                return lack == Lack.Guitar ? [new("tent", _camps(BaseCamp), true)] : [];
        }
    }

    /// <summary>What can be done now: drink and eat while there's water and a bar; the pack and the
    /// devices while awake; the way out always.</summary>
    private List<TentDoing> Doings(TentState state, bool asleep) =>
    [
        new(TentAct.Drink, "drop", _tent.Say("drink"), _tent.Say("litres", ("litres", Rounded(state.Water))), !asleep && state.Water > 0),
        new(TentAct.Eat, "food", _tent.Say("eat.label"), $"×{_tent.Language.Write(Rounded(state.Bars))}", !asleep && state.Bars >= 1),
        new(TentAct.Pack, "pack", _tent.Say("pack"), null, !asleep),
        new(TentAct.Devices, "devices", _tent.Say("devices"), null, !asleep),
        new(TentAct.Leave, "door", _tent.Say("leave.label"), null, true),
    ];

    /// <summary>The mountain's seconds a chore in hand has left.</summary>
    private double Left(Chore chore, double progress, double timeOfDay)
    {
        if (chore == Chore.Sleep)
        {
            var until = _numbers.Wake - timeOfDay;
            return until - Math.Floor(until / SecondsADay) * SecondsADay;
        }
        var whole = chore switch
        {
            Chore.Melt => _numbers.Melt.Seconds,
            Chore.Cook => _numbers.Meal.Seconds,
            _ => _numbers.Nap,
        };
        return whole * (1 - progress);
    }

    /// <summary>A length of the mountain's time in words: minutes under an hour, hours and minutes
    /// over, to the minute it reaches.</summary>
    private string Time(double seconds)
    {
        var minutes = (int)Math.Ceiling(Math.Max(0, seconds) / SecondsAMinute - 1e-9);
        var hours = minutes / 60;
        return hours > 0
            ? _tent.Say("hours", ("hours", hours), ("minutes", minutes % 60))
            : _tent.Say("minutes", ("minutes", minutes));
    }

    /// <summary>A name as content/ writes it: OutOfBreath as out-of-breath.</summary>
    public static string Kebab<T>(T value) where T : struct, Enum => JsonNamingPolicy.KebabCaseLower.ConvertName(value.ToString());

    private static string Capital(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    /// <summary>An amount as the screen writes it: to a tenth, a half up, as today's game rounds.</summary>
    private static double Rounded(double value) => Whole(value * 10) / 10;

    /// <summary>To the nearest whole, a half up (JavaScript's <c>Math.round</c>, not the banker's).</summary>
    private static double Whole(double value) => Math.Floor(value + 0.5);
}
