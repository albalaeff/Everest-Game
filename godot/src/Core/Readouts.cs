using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core;

/// <summary>
/// The numbers the climb's own screen shows (#406), written as a climber reads them: the mountain's
/// clock to the minute, as a watch shows it, the altitude to the metre, as the language writes a
/// number, a while as hours and minutes, the sun on the ice as today's sun clock reads it, and the
/// core's names as content/'s words name them.
/// </summary>
public static class Readouts
{
    /// <summary>The self-check names a landing's injuries even when the body reports no symptoms.
    /// Only the limb and injury belong here, so first-aid progress doesn't redraw the sheet.</summary>
    public static IReadOnlyList<string> SelfCheck(IReadOnlyList<Symptom> symptoms, IReadOnlyList<Injury> injuries) =>
    [
        .. injuries.Select(injury => $"injury.{Word(injury.Kind)}.{Word(injury.Part)}"),
        .. symptoms.Select(symptom => Word(symptom)),
    ];

    /// <summary>The clock at <paramref name="hour"/>, "06:24": the minute it is, not the one it nears.</summary>
    public static string Clock(double hour)
    {
        var minutes = (int)Math.Floor((hour % 24 + 24) % 24 * 60 + 1e-6) % (24 * 60);
        return $"{minutes / 60:00}:{minutes % 60:00}";
    }

    /// <summary>An altitude to the metre in <paramref name="language"/>, rounding halves up as on the GPS watch.</summary>
    public static string Altitude(Language language, double metres) => language.Write(JsMath.Round(metres));

    /// <summary>A while of <paramref name="hours"/> as whole hours and minutes, to the nearest minute.</summary>
    public static (int Hours, int Minutes) Span(double hours)
    {
        var minutes = (int)Math.Round(Math.Max(0, hours) * 60);
        return (minutes / 60, minutes % 60);
    }

    /// <summary>A share of a whole as a whole percentage, 0 to 100.</summary>
    public static int Percent(double share) => (int)Math.Round(Math.Clamp(share, 0, 1) * 100);

    /// <summary>The sun on the Icefall's ice at <paramref name="hour"/> (today's `SunClock`, #194),
    /// by the hazards' warm hours, from <paramref name="from"/> until <paramref name="until"/>: while
    /// it's on the ice, how many hours it has been; otherwise how many until it comes, tomorrow's if
    /// today's has gone.</summary>
    public static (double Hours, bool On) Sun(double hour, double from, double until)
    {
        hour = (hour % 24 + 24) % 24;
        if (hour >= from && hour < until)
        {
            return (hour - from, true);
        }
        return (hour < from ? from - hour : 24 - hour + from, false);
    }

    /// <summary>Whether one of an item can be left in a camp's store, and taken from it, as today's
    /// inventory card has it: left if the pack has any, taken if the pack has room for one more
    /// (<paramref name="most"/>) and the store holds one, or never runs out (<paramref name="held"/>
    /// null). Neither away from a camp.</summary>
    public static (bool Less, bool More) LeaveTake(double count, double most, bool atCamp, double? held) =>
        atCamp ? (count > 0, count + 1 <= most && (held is null || held >= 1)) : (false, false);

    /// <summary>A name of the core's as content/ writes it: <c>ProfoundlyTired</c> as
    /// "profoundly-tired", <c>IceTool</c> as "ice-tool", as the saves write them.</summary>
    public static string Word(Enum name) => JsonNamingPolicy.KebabCaseLower.ConvertName(name.ToString());
}
