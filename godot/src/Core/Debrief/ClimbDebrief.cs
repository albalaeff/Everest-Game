using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Debrief;

using Kit = Everest.Physics.Kit;

/// <summary>How a line of the debrief reads: well, a warning, a mistake, or plainly.</summary>
public enum Tone { Good, Warn, Bad, Plain }

/// <summary>
/// What the debrief reads of a climb (#194): the player's page of the logbook, their falls, what came
/// down on the route, what they checked of their kit before setting off (#196), who their Sherpa is,
/// if they have one (#212), what their hard landings left them (#241) and what the cold did to them
/// (#272).
/// </summary>
public sealed record DebriefFacts(
    LogPage Page,
    IReadOnlyList<Fall> Falls,
    IReadOnlyList<Strike> Strikes,
    string Player,
    Kit Kit,
    string? Sherpa = null,
    IReadOnlyList<Injury>? Injuries = null,
    ColdView? Cold = null,
    double? LethalLanding = null);

/// <summary>A line of the debrief: what it counts (its name in content/debrief.json, which the
/// screen draws a glyph for), its label and its value in words, and how it went; its value short, a
/// while, a count or an hour, where it has one; and the things it names, by their names: the kit
/// skipped (crampons, lamp, water), the parts frozen (face, fingers), the injuries
/// (<c>fracture.leg</c>).</summary>
public sealed record DebriefLine(
    string Key,
    string Label,
    string Value,
    Tone Tone,
    string? Short = null,
    IReadOnlyList<string>? Items = null);

/// <summary>What the climb comes to, by its name in content/debrief.json (<c>verdict.clean</c>,
/// <c>died.serac</c>), in words, with what would have prevented it, and how it went.</summary>
public sealed record DebriefVerdict(string Key, string Text, Tone Tone);

/// <summary>The debrief said: whether the climber died, the verdict, and its lines.</summary>
public sealed record DebriefSaid(bool Dead, DebriefVerdict Verdict, IReadOnlyList<DebriefLine> Lines);

/// <summary>
/// The debrief (#194), today's <c>Debrief</c> in C#, after a climb: how long the climber was
/// unclipped on the route, and how long where a slip was a fall; how many times the rope caught them,
/// and how many falls had no rope to hold them; how long they were under the seracs and how long they
/// stood still there; what came down near them; and when they got out of the Icefall, before the sun
/// or after it, or when they died or were carried down; the checks they skipped at Base Camp (#196);
/// and how the training events went (#209, #256). Even a climber who made it sees how lucky they
/// were, and a death is traced back to the mistake it came from (docs/guidelines/usability.md → A
/// consequence that comes late is traced back): this is the expert's review the Godot debrief shows.
/// Its words are content/debrief.json's.
/// </summary>
/// <param name="texts">content/debrief.json in the language spoken.</param>
/// <param name="sunFrom">The hour the sun starts to warm the ice, from the hazards' warmth.</param>
public sealed class ClimbDebrief(Texts texts, double sunFrom)
{
    private const double Hour = 3600;

    /// <summary>The kit a climber checks, in the gear check's order, and its name in the debrief.</summary>
    private static readonly (Func<Kit, bool> Checked, string Item, string Name)[] KitChecked =
    [
        (kit => kit.Crampons, "crampons", "gear.crampons"),
        (kit => kit.Lamp, "lamp", "gear.lamp"),
        (kit => kit.Water, "water", "gear.water"),
    ];

    /// <summary>The debrief of a climb.</summary>
    public DebriefSaid Of(DebriefFacts facts)
    {
        var (page, falls, strikes, player) = (facts.Page, facts.Falls, facts.Strikes, facts.Player);
        var injuries = facts.Injuries ?? [];
        var caught = falls.Count(fall => fall.Held == true);
        var unroped = falls.Where(fall => fall.Held == false).ToList();
        var near = strikes.Count(strike => strike.Climbers.Contains(player));
        var lines = new List<DebriefLine>();
        void Line(string key, string value, Tone tone, string? brief = null, IReadOnlyList<string>? items = null) =>
            lines.Add(new DebriefLine(key, texts.Say(key), value, tone, brief, items));

        if (page.Died is { } died)
        {
            var time = MountainClock.Text(died);
            Line("died-at", time, Tone.Bad, time);
        }
        else if (page.Evacuated is { } evacuated)
        {
            var time = MountainClock.Text(evacuated);
            Line("evacuated-at", time, Tone.Bad, time);
        }
        else if (page.Arrived is { } arrived)
        {
            var beforeSun = arrived < sunFrom * Hour;
            var time = MountainClock.Text(arrived);
            Line("out", texts.Say(beforeSun ? "out.before-sun" : "out.in-sun", ("time", time)), beforeSun ? Tone.Good : Tone.Warn, time);
        }
        Line("unclipped", Duration(page.Unclipped), page.Unclipped > 0 ? Tone.Warn : Tone.Good, Duration(page.Unclipped));
        Line("exposed", Duration(page.Exposed), page.Exposed > 0 ? Tone.Bad : Tone.Good, Duration(page.Exposed));
        Line("caught", Count(caught), caught > 0 ? Tone.Warn : Tone.Plain, Count(caught));
        Line("unroped-falls", Count(unroped.Count), unroped.Count > 0 ? Tone.Bad : Tone.Good, Count(unroped.Count));
        if (injuries.Count > 0)
        {
            Line("injuries", Hurt(injuries), Tone.Bad, items: [.. injuries.Select(Injured)]);
        }
        var bitten = facts.Cold?.Frostbitten ?? [];
        if (bitten.Count > 0)
        {
            Line("frostbite", Parts(bitten), Tone.Bad, items: [.. bitten.Select(Name)]);
        }
        Line("under-seracs", Duration(page.UnderSeracs), Tone.Plain, Duration(page.UnderSeracs));
        Line("stopped", Duration(page.Stopped), page.Stopped > 0 ? Tone.Bad : Tone.Good, Duration(page.Stopped));
        Line("near", Count(near), near > 0 ? Tone.Warn : Tone.Plain, Count(near));
        var skipped = KitChecked.Where(check => !check.Checked(facts.Kit)).ToList();
        Line(
            "gear",
            skipped.Count == 0
                ? texts.Say("gear.checked")
                : texts.Say("gear.skipped", ("items", string.Join(", ", skipped.Select(check => texts.Say(check.Name))))),
            skipped.Count == 0 ? Tone.Good : Tone.Bad,
            items: [.. skipped.Select(check => check.Item)]);
        // The training events (#209), once they've happened to the player.
        if (strikes.FirstOrDefault(strike => strike.Training == true) is { } collapse)
        {
            var caughtBy = collapse.Climbers.Contains(player);
            Line("training-serac", texts.Say(caughtBy ? "training-serac.caught" : "training-serac.clear"), caughtBy ? Tone.Bad : Tone.Good);
        }
        // And a ladder that slid off its lip under two (#256), said apart from the training's.
        foreach (var twoOn in new[] { false, true })
        {
            if (falls.FirstOrDefault(fall => fall.Broke == true && (fall.TwoOn == true) == twoOn) is not { } broke)
            {
                continue;
            }
            var bySherpa = facts.Sherpa is { } sherpa && (broke.PulledBy ?? []).Contains(sherpa);
            var said = broke.Held != true
                ? "training-ladder.fell"
                : broke.Pulled != true
                    ? "training-ladder.held"
                    : bySherpa
                        ? "training-ladder.pulled-by-sherpa"
                        : "training-ladder.pulled";
            Line(twoOn ? "two-on-ladder" : "training-ladder", texts.Say(said), broke.Held == true ? Tone.Good : Tone.Bad);
        }
        var verdict = Verdict(facts, caught, unroped, injuries);
        return new DebriefSaid(page.Died is not null, verdict, lines);
    }

    /// <summary>`seconds` of the mountain's time as the debrief writes it: "2 h 5 min", "10 min",
    /// "under a minute", "none".</summary>
    public string Duration(double seconds)
    {
        if (seconds <= 0)
        {
            return texts.Say("none");
        }
        var hours = (int)Math.Floor(seconds / Hour);
        var minutes = (int)Math.Floor((seconds - hours * Hour) / 60);
        if (hours > 0)
        {
            return texts.Say("hours", ("hours", hours), ("minutes", minutes));
        }
        return minutes > 0 ? texts.Say("minutes", ("minutes", minutes)) : texts.Say("moment");
    }

    /// <summary>What the climb comes to: the cause of a death, or how well the climber did.</summary>
    private DebriefVerdict Verdict(DebriefFacts facts, int caught, IReadOnlyList<Fall> unroped, IReadOnlyList<Injury> injuries)
    {
        var (page, player, cold) = (facts.Page, facts.Player, facts.Cold);
        DebriefVerdict Said(string key, Tone tone, params (string Fill, object Value)[] fills) => new(key, texts.Say(key, fills), tone);
        // Older falls may lack an impact measurement. A measured zero rules out an impact.
        Fall? LongestUnropedFallWithPossibleImpact() => unroped.Where(fall => fall.Impact is not 0).MaxBy(fall => fall.Drop);
        if (page.Died is not null)
        {
            if (facts.Strikes.FirstOrDefault(strike => strike.Killed.Contains(player)) is { } struck)
            {
                return Said($"died.{Name(struck.Kind)}", Tone.Bad);
            }
            if (cold?.Froze == true)
            {
                return Said("died.cold", Tone.Bad);
            }
            // The final recorded impact identifies a fatal landing independently of the drop.
            var latest = facts.Falls.LastOrDefault();
            var lethalFall = facts.LethalLanding is { } lethal
                && latest is { Impact: { } impact }
                && impact >= lethal
                    ? latest
                    : null;
            if (lethalFall is { Held: true })
            {
                return Said("died.fall-held", Tone.Bad, ("drop", Round(lethalFall.Drop)));
            }
            var causeFall = lethalFall is { Held: false } ? lethalFall : LongestUnropedFallWithPossibleImpact();
            // A later survived clipped landing does not establish an earlier nonlethal fall as the cause.
            var survivedBoth = facts.LethalLanding is { } limit
                && latest is { Held: true, Impact: { } lastImpact } && lastImpact < limit
                && causeFall?.Impact is { } earlierImpact && earlierImpact < limit;
            if (causeFall is null || survivedBoth)
            {
                return Said("died.unknown", Tone.Bad);
            }
            var drop = Round(causeFall.Drop);
            var cause = causeFall.Broke == true
                ? causeFall.TwoOn == true ? "died.ladder-two-on" : "died.ladder"
                : causeFall.LooseCrampon == true ? "died.fall-crampon" : "died.fall";
            return Said(cause, Tone.Bad, ("drop", drop));
        }
        if (injuries.Count > 0)
        {
            var evacuated = page.Evacuated is not null;
            var fractured = injuries.Any(injury => injury.Kind != InjuryKind.Sprain);
            var arrivedWithFracture = page.Arrived is not null && !evacuated && fractured;
            var worstUnroped = LongestUnropedFallWithPossibleImpact();
            if (worstUnroped is null || arrivedWithFracture)
            {
                // Report recorded injuries when fall attribution or inferred evacuation would be misleading.
                var key = evacuated ? "verdict.evacuated" : "verdict.hurt";
                return new DebriefVerdict(
                    key,
                    texts.Say($"{key}.recorded-injuries", ("injuries", Hurt(injuries))),
                    evacuated ? Tone.Bad : Tone.Warn);
            }

            // A hard landing: carried down with a bone broken, or on to the camp on a sprain (#241).
            var fills = new (string, object)[] { ("drop", Round(Math.Max(0, worstUnroped.Drop))), ("injuries", Hurt(injuries)) };
            return evacuated || fractured
                ? Said("verdict.evacuated", Tone.Bad, fills)
                : Said("verdict.hurt", Tone.Warn, fills);
        }
        if (cold is { Frostbitten.Count: > 0 })
        {
            return Said("verdict.frostbite", Tone.Bad, ("parts", Parts(cold.Frostbitten)));
        }
        if (page.Exposed > 0)
        {
            return Said("verdict.lucky", Tone.Warn, ("time", Duration(page.Exposed)));
        }
        if (page.Arrived is { } arrived && arrived >= sunFrom * Hour)
        {
            return Said("verdict.late", Tone.Warn);
        }
        if (unroped.Count > 0)
        {
            return new DebriefVerdict("verdict.lucky", texts.Say("verdict.lucky.unroped"), Tone.Warn);
        }
        if (caught > 0)
        {
            return Said("verdict.saved", Tone.Good, ("count", caught));
        }
        return Said("verdict.clean", Tone.Good);
    }

    private string Count(int count) => texts.Say("count", ("count", count));

    /// <summary>The parts the cold froze, in words: "face and fingers".</summary>
    private string Parts(IReadOnlyList<FrostPart> parts) =>
        string.Join(texts.Say("and"), parts.Select(part => texts.Say($"frostbite.{Name(part)}")));

    /// <summary>What a climber's landings left them, in words: each injury, as they came.</summary>
    private string Hurt(IReadOnlyList<Injury> injuries) =>
        string.Join(", ", injuries.Select(injury => texts.Say($"injury.{Injured(injury)}")));

    /// <summary>An injury by its name in content/debrief.json: <c>open-fracture.leg</c>.</summary>
    private static string Injured(Injury injury) => $"{Name(injury.Kind)}.{Name(injury.Part)}";

    private static string Name(FrostPart part) => part == FrostPart.Face ? "face" : "fingers";

    private static string Name(InjuryKind kind) => kind switch
    {
        InjuryKind.Sprain => "sprain",
        InjuryKind.Fracture => "fracture",
        _ => "open-fracture",
    };

    private static string Name(InjuryPart part) => part == InjuryPart.Leg ? "leg" : "arm";

    private static string Name(HazardKind kind) => kind.ToString().ToLowerInvariant();

    /// <summary>Metres to the nearest one, halves up, as today's game rounds them.</summary>
    private static int Round(double metres) => (int)Math.Floor(metres + 0.5);
}
