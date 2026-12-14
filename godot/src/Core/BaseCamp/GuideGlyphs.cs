using System;

namespace Everest.Core.BaseCamp;

/// <summary>
/// The glyph (icons/ui/) beside each of the guide's lines on Your climber (#489), and whether it's
/// a caution: what the line is about at a glance, the climber's fitness by a bolt, their age by an
/// hourglass, the ladders and ropes by a carabiner, the peak asked for by a mountain, and each
/// illness and condition by its own; those, and a weight doctors advise against, are cautions, drawn
/// in the rope's orange.
/// </summary>
public static class GuideGlyphs
{
    /// <summary>The glyph of an answer of "Up high before, I had" or "More about you", by its id in
    /// content/questionnaire.json.</summary>
    public static string OfAnswer(string id) => id switch
    {
        "ams" => "headache",
        "hape-hace" => "lungs",
        "asthma" => "inhaler",
        "copd" => "lungs",
        "heart" => "heart",
        "sleep-apnoea" => "sleepy",
        "diabetes" => "glucose",
        "heart-attack-or-stroke" => "brain",
        _ => throw new ArgumentException($"{id} isn't an answer the screen draws"),
    };

    /// <summary>The glyph of a guide's line, by its name in content/climber.json, and whether it's a caution.</summary>
    public static (string Glyph, bool Caution) Of(string line) => line switch
    {
        "guide-fitter" or "guide-as-fit" or "guide-less-fit" or "guide-much-less-fit" => ("energy", false),
        "guide-summits-by-age" or "guide-older" => ("hourglass", false),
        "guide-severe-obesity" => ("weight", true),
        "guide-novice" or "guide-veteran" => ("rope", false),
        "guide-peak" => ("altitude", false),
        _ when line.StartsWith("guide-", StringComparison.Ordinal) => (OfAnswer(line["guide-".Length..]), true),
        _ => throw new ArgumentException($"{line} isn't one of the guide's lines"),
    };
}
