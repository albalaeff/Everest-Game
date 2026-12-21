using System.Collections.Generic;
using System.Linq;
using Everest.Physics;

namespace Everest.Core.Coach;

/// <summary>A step on the coach's card: its words, keys in braces ("{R} Unclip the carabiner"), and
/// whether it's done.</summary>
public sealed record CardStep(string Words, bool Done);

/// <summary>The coach's card as it reads now: the tip, whether it's a warning (on the warning's red),
/// what it's about and its glyph (icons/ui/), what to do, keys in braces, and its steps.</summary>
public sealed record CardView(CoachTip Tip, bool Warning, string Topic, string Glyph, string Words, IReadOnlyList<CardStep> Steps);

/// <summary>A thing the coach marks in the world: where on the slope, how far to the side of the trail's
/// line, its words, and the key they name, if they open with one ("{R} Carabiner on, here").</summary>
public sealed record WorldMark(Point At, double Side, string Words, string? Key);

/// <summary>
/// What the coach shows for its tip (today's coach-card.ts, coach-steps.ts, coach-gear.ts and
/// coach-mark.ts, in the Godot game's way): the card, its words today's for a keyboard
/// (content/coach.json) but where the first-person game's keys differ (content/hud.json's
/// coach.say.*), what it's about and its glyph; under a changeover the steps ticked off as they're done,
/// and under the clip the carabiner's and the jumar's lines, each ticked once it's on the rope; and the
/// things it marks in the world: the anchor of a changeover by its name, and the place a step or a tip is
/// about with the control to use there (the pointer's places, #233). Where today's arrow only showed
/// the way to go, the card says it: first person, the way is ahead.
/// </summary>
public static class CoachCard
{
    /// <summary>What each tip is about (its words in content/hud.json) and its glyph (icons/ui/).</summary>
    private static readonly Dictionary<CoachTip, (string Topic, string Glyph)> Topics = new()
    {
        [CoachTip.Walk] = ("coach.walk", "walk"),
        [CoachTip.Clip] = ("coach.fixed-rope", "rope"),
        [CoachTip.Anchor] = ("coach.anchor", "rope"),
        [CoachTip.RopeEnd] = ("coach.rope-end", "rope"),
        [CoachTip.Jumar] = ("coach.jumar", "rope"),
        [CoachTip.Unclipped] = ("coach.unclipped", "unclipped"),
        [CoachTip.LadderUp] = ("coach.ladder", "ladder"),
        [CoachTip.LadderDown] = ("coach.ladder", "ladder"),
        [CoachTip.LadderCreak] = ("coach.ladder", "ladder"),
        [CoachTip.LadderShared] = ("coach.ladder", "ladder"),
        [CoachTip.LadderBounced] = ("coach.ladder", "ladder"),
        [CoachTip.LadderWait] = ("coach.ladder", "ladder"),
        [CoachTip.LadderTwist] = ("coach.ladder", "twist"),
        [CoachTip.Crossing] = ("coach.crossing", "crossing"),
        [CoachTip.LadderBroken] = ("coach.ladder-broken", "ladder-break"),
        [CoachTip.Ice] = ("coach.blue-ice", "slip"),
        [CoachTip.Careless] = ("coach.blue-ice", "slip"),
        [CoachTip.Seracs] = ("coach.seracs", "seracs"),
        [CoachTip.StoppedUnderSeracs] = ("coach.seracs", "stopped"),
        [CoachTip.SeracCrack] = ("coach.serac-crack", "serac"),
        [CoachTip.Hanging] = ("coach.hanging", "fall"),
        [CoachTip.HangingCarabiner] = ("coach.hanging", "fall"),
        [CoachTip.HangingNoJumar] = ("coach.hanging", "fall"),
        [CoachTip.CrevasseFloor] = ("coach.crevasse", "crevasse"),
        [CoachTip.IceWall] = ("coach.ice", "ice-wall"),
        [CoachTip.OnIce] = ("coach.ice", "ice-climb"),
        [CoachTip.PickPoor] = ("coach.ice", "ice-climb"),
        [CoachTip.IceDown] = ("coach.ice-down", "ice-wall"),
        [CoachTip.Rappel] = ("coach.rappel", "rope"),
        [CoachTip.CramponLoose] = ("coach.crampon", "steps"),
        [CoachTip.Lamp] = ("coach.lamp", "alert"),
        [CoachTip.Gust] = ("coach.gust", "gust"),
        [CoachTip.Passing] = ("coach.passing", "person"),
        [CoachTip.FrontPoints] = ("coach.front-points", "ice-climb"),
        [CoachTip.Haul] = ("coach.rescue", "hand"),
        [CoachTip.Carried] = ("coach.rescue", "person"),
        [CoachTip.HauledUp] = ("coach.rescue", "rope"),
        [CoachTip.Carrying] = ("coach.rescue", "person"),
        [CoachTip.CasualtyAid] = ("coach.rescue", "injury"),
        [CoachTip.CasualtyNoFirstAid] = ("coach.rescue", "injury"),
        [CoachTip.CasualtyAnchor] = ("coach.rescue", "rope"),
        [CoachTip.CasualtyNoRescueKit] = ("coach.rescue", "rope"),
        [CoachTip.CasualtyRopeDown] = ("coach.rescue", "rope"),
        [CoachTip.CasualtyRopeUp] = ("coach.rescue", "rope"),
        [CoachTip.CasualtyHaul] = ("coach.rescue", "hand"),
        [CoachTip.CasualtyCarry] = ("coach.rescue", "person"),
        [CoachTip.BrokenLeg] = ("coach.injury", "bone"),
        [CoachTip.BrokenArm] = ("coach.injury", "bone"),
        [CoachTip.Sprained] = ("coach.injury", "injury"),
    };

    /// <summary>The tips whose words the first-person game says its own way, by whether the body climbs
    /// for the player: the walk's keys, the lamp's careful steps (the body's while it climbs), and the
    /// crampon refitted by a click at the boots.</summary>
    private static readonly Dictionary<(CoachTip Tip, bool Assisted), string> OwnWords = new()
    {
        [(CoachTip.Walk, false)] = "coach.say.walk",
        [(CoachTip.Walk, true)] = "coach.say.walk-assisted",
        [(CoachTip.Lamp, true)] = "coach.say.lamp-assisted",
        [(CoachTip.CramponLoose, false)] = "coach.say.crampon-loose",
        [(CoachTip.CramponLoose, true)] = "coach.say.crampon-loose",
    };

    /// <summary>The cowstails' ends the clip's card says what they are, the carabiner's first, as the
    /// tip has them clipped.</summary>
    private static readonly (string Name, bool Second)[] Ends = [("carabiner", true), ("jumar", false)];

    /// <summary>The pointer's words whose place is on the rope, beside the trail's line; a ladder's end
    /// is on the line, and the rest where the player is.</summary>
    private static readonly HashSet<PointerSays> OnTheRope =
        [PointerSays.ClipSecond, PointerSays.ClipFirst, PointerSays.OffSecond, PointerSays.OffFirst, PointerSays.JumarOn];

    /// <summary>What each tip is about, and its glyph.</summary>
    public static (string Topic, string Glyph) Topic(CoachTip tip) => Topics[tip];

    /// <summary>The name of a tip's words: the first-person game's own where they differ, else today's
    /// for a keyboard.</summary>
    public static (bool Own, string Name) WordsOf(CoachTip tip, bool assisted) =>
        OwnWords.TryGetValue((tip, assisted), out var own) ? (true, own) : (false, $"{Coach.Name(tip)}.pc");

    // Footwork defers a stop or reversal while the body is climbing the ice.
    internal static (bool Own, string Name) WordsOf(CoachTip tip, bool assisted, bool onIce) =>
        (tip, assisted, onIce) switch
        {
            (CoachTip.SeracCrack, true, true) => (true, "coach.say.serac-crack-assisted-ice"),
            (CoachTip.Gust, true, true) => (true, "coach.say.gust-assisted-ice"),
            _ => WordsOf(tip, assisted),
        };

    /// <summary>The card for the coach's tip now, or none: <paramref name="coach"/>'s words from
    /// <paramref name="said"/> (content/coach.json) and <paramref name="hud"/> (content/hud.json).</summary>
    public static CardView? Of(Coach coach, ICoachWorld world, Texts said, Texts hud)
    {
        if (coach.CardTip is not { } tip)
        {
            return null;
        }
        var view = world.Player();
        var (topic, glyph) = Topic(tip);
        var (own, name) = WordsOf(tip, world.Assisted, view.OnIce);
        // Right of the trail, forward stops short of the first ladder. A clip still takes the approach rope.
        if (tip == CoachTip.LadderUp && !world.Assisted && view is { OnTrail: false, Side: > 0, Ladder: null, Falling: false }
            && (view.First == "approach" || view.Second == "approach") && world.RopeWithin() == "approach")
        {
            (own, name) = (true, "coach.say.ladder-approach");
        }
        IReadOnlyList<CardStep> steps = [];
        if (coach.Changeover is { } change)
        {
            steps = [.. change.Steps.Select(step => new CardStep(said.Say($"step.{Readouts.Word(step)}.pc"), change.Done(step, view)))];
        }
        else if (tip == CoachTip.Clip)
        {
            steps = [.. Ends.Select(end => new CardStep(said.Say($"gear.{end.Name}.pc"), (end.Second ? view.Second : view.First) is not null))];
        }
        return new CardView(tip, Coach.IsWarning(tip), hud.Say(topic), glyph, own ? hud.Say(name) : said.Say(name), steps);
    }

    /// <summary>The things the coach marks in the world now: a changeover's anchor by its name, and the
    /// place the tip is about with its control, where the pointer has one at the place itself.</summary>
    public static IReadOnlyList<WorldMark> Marks(Coach coach, IPointerWorld world, Texts said)
    {
        var marks = new List<WorldMark>();
        var view = world.Player();
        var change = coach.Changeover;
        if (change is not null)
        {
            marks.Add(new WorldMark(change.Anchor, Slope.RopeSide, said.Say(change.Next is null ? "mark.rope-end" : "mark.anchor"), null));
        }
        if (CoachPointer.Point(coach.CardTip, world, change) is { AtThePlace: true } pointing)
        {
            var side = OnTheRope.Contains(pointing.Says) ? Slope.RopeSide : pointing.Says == PointerSays.Raise ? 0 : view.Side;
            var (key, words) = Key(said.Say($"point.{Readouts.Word(pointing.Says)}.pc"));
            marks.Add(new WorldMark(pointing.At, side, words, key));
        }
        return marks;
    }

    /// <summary>A key the words open with, in braces, and the words after it; the words whole with
    /// their braces taken off where they open with none.</summary>
    public static (string? Key, string Words) Key(string words)
    {
        if (words.StartsWith('{') && words.IndexOf('}') is var close and > 1)
        {
            return (words[1..close], words[(close + 1)..].TrimStart());
        }
        return (null, words.Replace("{", "").Replace("}", ""));
    }
}
