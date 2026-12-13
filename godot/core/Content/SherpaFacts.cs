using System.Globalization;
using Everest.Simulation;

namespace Everest.Content;

/// <summary>
/// The numbers Pemba says (#212), from the knowledge base (docs/conventions.md → Data, not
/// literals), each by the name his lines in content/sherpa.json fill it in under: how far the
/// Icefall's ice flows a day (<c>route.icefall-flow</c>), how many ladders the Icefall Doctors fix
/// the route with (<c>route.icefall-ladders</c>, the range its sources give), the years of the
/// ladder fall of 2012 and the avalanche of 2014 (<c>accidents.*</c>), and the altitudes of the
/// Football Field and Camp 1. And what he knows as a Sherpa (#218): how many times a client and a
/// Sherpa cross the Icefall in a season (<c>sherpas.*</c>), the year and the hour of the first
/// ascent, and the records of Kami Rita, Lhakpa and Babu Chiri (<c>history.*</c>); the years of the
/// storm of 1996 and the earthquake's avalanche of 2015, Camp 2's altitude, and the water a climber
/// loses a day up here (<c>body.water-loss</c>). A year is written as it is, not as a number with
/// its thousands marked, and an hour as a clock writes it.
/// </summary>
public sealed class SherpaFacts(KnowledgeBase knowledge)
{
    /// <summary>Each number by the name his lines fill it in under, in today's order: a word
    /// (<see cref="string"/>), a year or an hour as it's written, or a number (<see cref="double"/>),
    /// which the texts write as the language does.</summary>
    public IReadOnlyDictionary<string, object> Fills
    {
        get
        {
            var ladders = knowledge.Range("route.icefall-ladders");
            var sherpas = knowledge.Range("sherpas.icefall-crossings");
            var clients = knowledge.Range("sherpas.client-crossings");
            return new OrderedDictionary<string, object>(StringComparer.Ordinal)
            {
                ["flow"] = Tenths(knowledge.Number("route.icefall-flow")),
                ["least"] = ladders.Min,
                ["most"] = ladders.Max,
                ["fallYear"] = Written(knowledge.Year("accidents.2012-ladder-fall")),
                ["avalancheYear"] = Written(knowledge.Year("accidents.2014-icefall-avalanche")),
                ["stormYear"] = Written(knowledge.Year("accidents.1996-storm")),
                ["quakeYear"] = Written(knowledge.Year("accidents.2015-earthquake-avalanche")),
                ["fieldAltitude"] = Tens(knowledge.Number("route.football-field-altitude")),
                ["campAltitude"] = Tens(knowledge.Number("route.camp-1-altitude")),
                ["camp2Altitude"] = Tens(knowledge.Number("route.camp-2-altitude")),
                ["water"] = Tenths(knowledge.Number("body.water-loss")),
                ["clientLeast"] = clients.Min,
                ["clientMost"] = clients.Max,
                ["crossLeast"] = sherpas.Min,
                ["crossMost"] = sherpas.Max,
                ["firstYear"] = Written(knowledge.Number("history.first-ascent")),
                ["firstTime"] = OnTheClock(knowledge.Number("history.first-ascent-time")),
                ["kamiRita"] = knowledge.Number("history.most-ascents"),
                ["lhakpa"] = knowledge.Number("history.most-ascents-woman"),
                ["babuHours"] = knowledge.Number("history.longest-on-top"),
            };
        }
    }

    private static double Tenths(double value) => JsMath.Round(value * 10) / 10;

    private static double Tens(double value) => JsMath.Round(value / 10) * 10;

    /// <summary>An hour as a clock writes it: 11.5 is 11:30.</summary>
    private static string OnTheClock(double hours)
    {
        var minutes = JsMath.Round(hours * 60);
        return $"{Written(Math.Floor(minutes / 60))}:{Written(minutes % 60).PadLeft(2, '0')}";
    }

    /// <summary>A number as JavaScript's <c>String</c> writes a year or a clock's figures: its
    /// digits alone.</summary>
    private static string Written(double number) => number.ToString(CultureInfo.InvariantCulture);
}
