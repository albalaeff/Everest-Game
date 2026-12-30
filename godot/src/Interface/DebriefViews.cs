using Everest.Core;
using Everest.Core.Debrief;
using Godot;

namespace Everest.Interface;

/// <summary>
/// What the debrief shows of a climb that came to its end (#488): how it ended, what the debrief
/// reads of it (<see cref="DebriefFacts"/>), the hour the sun warms the ice, the hour it ended at and
/// the altitude, where on the route, the time the climb took and the hours the sources give the
/// section the first time, Pemba's words at the end by their name in content/sherpa.json (none where
/// he says none), and whether a new climb can be started from it. The screen says it all in the words
/// of the moment, so it reads the same in another language.
/// </summary>
public sealed record DebriefView(
    Ending Ending,
    DebriefFacts Facts,
    double SunFrom,
    double Hour,
    double Altitude,
    double Along,
    RoutePlaces Places,
    double Took,
    double FirstHoursMin,
    double FirstHoursMax,
    string? SherpaLine = null);

/// <summary>A place reached, for its banner: the place, the altitude there, and where on the route.</summary>
public sealed record PlaceView(RoutePlace Place, double Altitude, double Along, RoutePlaces Places);

/// <summary>The debrief's colours for how a line went: ice blue for well, the sun's gold for a warning,
/// red for danger, the snow's for what's said plainly.</summary>
public static class Tones
{
    public static Color Paint(Tone tone) => tone switch
    {
        Tone.Good => Palette.Ice.Paint(),
        Tone.Warn => Palette.Sun.Paint(),
        Tone.Bad => Palette.Danger.Paint(),
        _ => Palette.Mist.Paint(),
    };

    /// <summary>The glyph (icons/ui/) a line of the debrief is drawn with, by its name.</summary>
    public static string Glyph(string line) => line switch
    {
        "out" => "sun",
        "unclipped" => "unclipped",
        "exposed" => "alert",
        "caught" => "rope",
        "unroped-falls" => "fall",
        "injuries" => "injury",
        "frostbite" => "cold",
        "under-seracs" => "seracs",
        "stopped" => "stopped",
        "near" => "debris",
        "training-serac" => "serac",
        "training-ladder" or "two-on-ladder" => "crossing",
        "died-at" or "evacuated-at" => "clock",
        _ => "check",
    };

    /// <summary>The glyph a verdict's badge is drawn with, by its name in content/debrief.json.</summary>
    public static string VerdictGlyph(string verdict) => verdict switch
    {
        "verdict.clean" => "check",
        "verdict.saved" => "rope",
        "verdict.lucky" or "died.unknown" => "alert",
        "verdict.late" => "sun",
        "verdict.hurt" or "verdict.evacuated" => "injury",
        "verdict.frostbite" or "died.cold" => "cold",
        "died.serac" => "serac",
        "died.avalanche" => "avalanche",
        "died.crevasse" or "died.cornice" => "crevasse",
        "died.ladder" or "died.ladder-two-on" => "crossing",
        _ => "fall",
    };
}
