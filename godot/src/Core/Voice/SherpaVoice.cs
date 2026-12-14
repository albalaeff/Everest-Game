using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Agents;
using Everest.Core.Coach;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Voice;

/// <summary>
/// Pemba's voice (#212, today's `SherpaVoice` in src/interface/sherpa-voice.ts, ported line for line):
/// a line at a time, two short sentences at most, up as long as it takes to read. A warning he says at
/// once, cutting in: careless steps, unclipped by a crevasse, stopped under the seracs, a serac
/// cracking, a ladder creaking, a gust coming and a ladder twisting (#197), a slip the rope held, the
/// player hanging, his haul and his going past them on the rope, the coach's warnings his cues too,
/// though he never names a key: the coach does. What he does himself he says as soon as the line up is
/// read: the first ladder he crosses, the line he holds, a rest, a client who goes ahead. A fallen
/// ladder lashed again stays so, and he says it once the line up is read, however long that takes
/// (#244). Each part of the route, and the sun on the ice, gets a line once a climb in a quiet moment,
/// and a fact or a story with it, every number from the knowledge base (`SherpaFacts`); a joke comes
/// in a quiet moment too, at most one a minute and never twice. A quiet moment has nothing said and
/// nothing on his hands: none while he goes to a client hanging on the rope or hauls them out, raises
/// a fallen ladder or backs out from under a hazard (#244). A cue's lines take turns. A client who lies
/// hurt he tells he's coming, and then what he does as he does it (#241): the anchor, the tourniquet
/// that will hurt, the splint, the haul up his rope, the carry on his back, and Base Camp; nothing else
/// while that lasts. The climb's seed picks which of a part's facts and stories he tells, the jokes'
/// order and which of a cue's lines comes first, so no two climbs sound alike, by the same draws as
/// today's game.
/// </summary>
public sealed class SherpaVoice
{
    /// <summary>A line's least and longest time up, in seconds of play, and its reading pace in words
    /// a second over a second's glance.</summary>
    private const double Least = 2.5;
    private const double Longest = 7;
    private const double WordsASecond = 2.6;
    private const double Glance = 1.2;

    /// <summary>The quiet before a place's line, a fact or a story, and between jokes, in seconds.</summary>
    private const double Gap = 6;
    private const double JokeEvery = 60;

    /// <summary>How long a warning, or what he does, still fits once it's due; how long before the same
    /// one again; and how long the player stands on a ladder before he says slow is fine.</summary>
    private const double Fresh = 4;
    private const double Again = 20;
    private const double SlowOnALadder = 10;

    /// <summary>How many of the first holds he speaks at, and then one hold in how many.</summary>
    private const int FirstHolds = 3;
    private const int EveryHold = 4;

    /// <summary>How near the player Pemba is, in metres along the ground, to say he has them.</summary>
    private const double Near = 6;

    /// <summary>How many good crossings he says so of, at most.</summary>
    private const int GoodCrossings = 2;

    /// <summary>What he does for a client who lies hurt (#241), from going to them to setting them down.</summary>
    private static readonly SherpaDoing[] WithACasualty =
    [
        SherpaDoing.Reaching,
        SherpaDoing.Anchoring,
        SherpaDoing.Treating,
        SherpaDoing.HaulingOut,
        SherpaDoing.Carrying,
        SherpaDoing.Evacuated,
    ];

    /// <summary>What leaves him no breath for small talk (#244).</summary>
    private static readonly HashSet<SherpaDoing> Busy = [SherpaDoing.Rescuing, SherpaDoing.Raising, SherpaDoing.Retreating, .. WithACasualty];

    /// <summary>The coach's warnings, as his cues.</summary>
    private static readonly Dictionary<CoachTip, string> Warnings = new()
    {
        [CoachTip.Unclipped] = "unclipped",
        [CoachTip.Careless] = "careless",
        [CoachTip.StoppedUnderSeracs] = "stopped-under-seracs",
        [CoachTip.SeracCrack] = "crack",
        [CoachTip.LadderCreak] = "creak",
        [CoachTip.LadderBroken] = "broken",
        [CoachTip.CramponLoose] = "crampon",
        [CoachTip.Lamp] = "lamp",
        [CoachTip.CrevasseFloor] = "floor",
        [CoachTip.Gust] = "gust",
        [CoachTip.LadderTwist] = "twist",
    };

    /// <summary>What each part of the route makes him say, and the facts and stories he may tell there:
    /// so many a climb, picked by its seed (#218), in today's order, which the draws go by.</summary>
    private static readonly Place[] Places =
    [
        new("popcorn", "popcorn", ["fact-ladders", "story-name", "story-puja", "story-juniper", "fact-crossings", "fact-2015"], 2),
        new("maze", "maze", ["fact-flow", "story-goddess", "story-chomolungma", "story-dream", "fact-water"], 2),
        new("football-field", "football-field", [], 0),
        new("upper-icefall", "upper-icefall", ["fact-2014"], 1),
        new("western-cwm", "western-cwm", ["fact-camp-1", "fact-camp-2", "fact-2012", "fact-1953", "fact-1996", "fact-kami-rita", "fact-lhakpa", "fact-babu-chiri", "story-thanks"], 2),
    ];

    private static readonly string[] Jokes =
    [
        "joke-tea", "joke-pack", "joke-crampons", "joke-uncle", "joke-yak", "joke-dal-bhat",
        "joke-phone", "joke-kids", "joke-oxygen", "joke-gloves", "joke-namche", "joke-dance",
    ];

    /// <summary>The cues said once a climb.</summary>
    private static readonly HashSet<string> Once =
    [
        "set-off", "first-ladder", "slow-ladder", "overtaken", "seracs", "sun",
        .. Places.SelectMany(place => place.Stories.Prepend(place.Line)),
        .. Jokes,
    ];

    private Texts _texts;
    private readonly (string Fill, object Value)[] _fills;

    /// <summary>Each cue's lines, in their file's order, and the one that comes first this climb.</summary>
    private readonly Dictionary<string, List<string>> _lines = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _firsts = new(StringComparer.Ordinal);

    /// <summary>The facts and stories he tells at each part of the route this climb, and the jokes' order.</summary>
    private readonly Dictionary<string, string[]> _told = new(StringComparer.Ordinal);
    private readonly string[] _jokes;

    /// <summary>How many times each cue has been said, and when it last was, on the voice's seconds.</summary>
    private readonly Dictionary<string, int> _said = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _saidAt = new(StringComparer.Ordinal);
    private readonly List<Due> _waiting = [];
    private SherpaLine? _shown;
    private double _shownFor;
    private double _seconds;

    /// <summary>The seconds of quiet since the last line went, and since the last joke.</summary>
    private double _quiet;
    private double _sinceJoke;
    private bool _started;

    /// <summary>What the last frame showed of the climb, to see what changed.</summary>
    private Seen? _before;
    private int _holds;
    private double _onALadderFor;

    /// <summary>Whether the player slipped on the ladder Pemba holds, which spoils a good crossing.</summary>
    private bool _slippedOnIt;

    /// <summary>His voice in <paramref name="texts"/> (content/sherpa.json), the numbers his lines say
    /// (<c>SherpaFacts.Fills</c>), and the climb's <paramref name="seed"/>: which stories he tells, the
    /// jokes' order, each cue's first line.</summary>
    public SherpaVoice(Texts texts, IReadOnlyDictionary<string, object> fills, double seed)
    {
        _texts = texts;
        _fills = [.. fills.Select(fill => (fill.Key, fill.Value))];
        var order = new List<string>();
        foreach (var name in texts.Names)
        {
            var dot = name.LastIndexOf('.');
            if (dot < 0)
            {
                continue;
            }
            var cue = name[..dot];
            if (!_lines.TryGetValue(cue, out var names))
            {
                names = [];
                _lines[cue] = names;
                order.Add(cue);
            }
            names.Add(name);
        }
        var random = SeededRandom.FromSeed(seed);
        foreach (var cue in order)
        {
            _firsts[cue] = (int)random.Between(0, _lines[cue].Count - 1);
        }
        foreach (var place in Places)
        {
            _told[place.Part] = [.. Shuffled(place.Stories, random).Take(place.Tell)];
        }
        _jokes = Shuffled(Jokes, random);
    }

    /// <summary>His name, for the subtitles.</summary>
    public string Name => _texts.Say("name");

    /// <summary>Speaks <paramref name="texts"/> from now on: the same lines in another language, its
    /// names the same as the first's (content/sherpa.json has every line in both). The line up, if
    /// any, is said again in it, at the <paramref name="clock"/>'s time, and returned.</summary>
    public SherpaLine? Speak(Texts texts, string clock)
    {
        _texts = texts;
        if (_shown is { } shown)
        {
            _shown = shown with { Words = _texts.Say(shown.Name, [.. _fills, ("time", clock)]) };
        }
        return _shown;
    }

    /// <summary>The line to show after <paramref name="seconds"/> more of the climb, or none.</summary>
    public SherpaLine? Line(ISherpaWorld world, double seconds)
    {
        _seconds += seconds;
        _shownFor += seconds;
        _sinceJoke += seconds;
        if (_shown is null)
        {
            _quiet = Busy.Contains(world.Sherpa.Doing) ? 0 : _quiet + seconds;
        }
        if (world.Pemba.Dead)
        {
            _shown = null;
            _waiting.Clear();
            return null;
        }
        Notice(world, seconds);
        _waiting.RemoveAll(due => due.Until < _seconds);
        var urgent = _waiting.Find(due => due.When == When.Now);
        if (_shown is not null)
        {
            var read = _shownFor >= ReadingTime(_shown.Words);
            if ((urgent is null || _shown.Urgent) && !read)
            {
                return _shown;
            }
            if (read)
            {
                _shown = null;
                _quiet = 0;
            }
        }
        if ((urgent ?? Next()) is { } next)
        {
            Say(next, world);
        }
        return _shown;
    }

    /// <summary>The line he says when the player reaches the camp the climb was bound for.</summary>
    public string Arrival() => _texts.Say(Variant("camp-1"));

    /// <summary>What changed since the last frame, and the cues it brings.</summary>
    private void Notice(ISherpaWorld world, double seconds)
    {
        var view = world.Sherpa;
        var player = world.Player;
        var pemba = world.Pemba;
        var now = new Seen(
            world.Tip,
            view,
            player.Hanging,
            pemba.Hauling,
            player.Falls.Count,
            world.Part,
            world.UnderSeracs,
            world.FirstLight,
            world.Sky,
            player.Ladder,
            pemba.Ladder is not null,
            pemba.Helping?.Kind,
            pemba.Helping is { Kind: RescueKind.Aid } helping ? world.AidDue(helping.Whom) : null,
            pemba.Carrying is not null);
        var before = _before ?? now;
        if (!_started)
        {
            _started = true;
            Wait("set-off", When.Soon);
        }
        if (now.Tip is { } tip && Warnings.TryGetValue(tip, out var warning) && (now.Tip != before.Tip || _before is null))
        {
            Wait(warning, warning == "broken" ? When.Soon : When.Now);
        }
        if (now.Seracs && !before.Seracs)
        {
            Wait("seracs", When.Soon);
        }
        if (now.Hanging && !before.Hanging)
        {
            var near = Math.Abs(world.PembaAlong - world.Along) <= Near;
            Wait(near ? "rescue-coming" : "climb-yourself", When.Now);
        }
        if (now.Hauling && !before.Hauling && now.Helping != RescueKind.LineHaul)
        {
            // Hauling a fallen ladder back up with the player, or the player out (#228).
            Wait(now.Sherpa.Doing == SherpaDoing.Raising ? "raising" : "pulling", When.Now);
        }
        NoticeCasualty(now, before);
        if (player.Falling && before.OnLadder is not null)
        {
            _slippedOnIt = true;
        }
        var fall = player.Falls.Count > 0 ? player.Falls[^1] : null;
        if (now.Falls > before.Falls && fall?.Held == true && fall.Pulled != true)
        {
            Wait("slip-held", When.Now);
        }
        if (now.PembaOnLadder && !before.PembaOnLadder)
        {
            Wait("first-ladder", When.Soon);
        }
        NoticeDoing(now.Sherpa, before.Sherpa, before.Hauling);
        NoticeCrossing(now.OnLadder, before.OnLadder, before.Sherpa.Ladder, player, seconds);
        if (now.Part != before.Part || _before is null)
        {
            if (Array.Find(Places, place => place.Part == now.Part) is { } place)
            {
                foreach (var cue in _told[place.Part].Prepend(place.Line))
                {
                    Wait(cue, When.Quiet, double.PositiveInfinity);
                }
            }
            // A place's lines fit while the player is there.
            _waiting.RemoveAll(due => Places.Any(place => place.Part != now.Part && (place.Line == due.Cue || place.Stories.Contains(due.Cue))));
        }
        if (now.Sun && !before.Sun)
        {
            Wait("sun", When.Quiet, double.PositiveInfinity);
        }
        NoticeSky(now.Sky, before.Sky);
        _before = now;
    }

    /// <summary>The sky turning to another weather (#272): he says it as it comes, a storm at once;
    /// the sky clearing after snow, wind or a storm too.</summary>
    private void NoticeSky(HazardWeather now, HazardWeather before)
    {
        if (now == before)
        {
            return;
        }
        var bad = before is HazardWeather.Snow or HazardWeather.Storm or HazardWeather.Wind;
        var cue = now == HazardWeather.Clear ? (bad ? "weather-clearing" : null) : $"weather-{Readouts.Word(now)}";
        if (cue is not null)
        {
            Wait(cue, now == HazardWeather.Storm ? When.Now : When.Soon);
        }
    }

    /// <summary>A client who lies hurt (#241): that he's coming, as he sets off to them; and each thing
    /// he does for them as he begins it, the anchor, each piece of first aid, the haul up his rope, the
    /// carry, and Base Camp, which he says however long the line up takes to read.</summary>
    private void NoticeCasualty(Seen now, Seen before)
    {
        var doing = now.Sherpa.Doing;
        if (doing == SherpaDoing.Reaching && !WithACasualty.Contains(before.Sherpa.Doing))
        {
            Wait("hurt-coming", When.Now);
        }
        if (now.Helping == RescueKind.Anchor && before.Helping != RescueKind.Anchor)
        {
            Wait("anchor", When.Now);
        }
        if (now.Aid is { } aid && now.Aid != before.Aid)
        {
            Wait(Readouts.Word(aid), When.Now);
        }
        if (now.Helping == RescueKind.LineHaul && before.Helping != RescueKind.LineHaul)
        {
            Wait("haul-out", When.Now);
        }
        if (now.Carrying && !before.Carrying)
        {
            Wait("on-my-back", When.Now);
        }
        if (doing == SherpaDoing.Evacuated && before.Sherpa.Doing != SherpaDoing.Evacuated)
        {
            Wait("base-camp", When.Soon, Longest + Fresh);
        }
    }

    /// <summary>What he does now, against the last frame: a rest begun and over, a client who went
    /// ahead, one far behind he waits for, a ladder's line he holds, and a fallen ladder set back while
    /// he hauled it (#228), which he says once the line up is read, however long it takes (#244).</summary>
    private void NoticeDoing(SherpaView now, SherpaView was, bool hauled)
    {
        var doing = now.Doing;
        if (was.Doing == SherpaDoing.Raising && doing != SherpaDoing.Raising && hauled)
        {
            Wait("set-back", When.Soon, Longest + Fresh);
        }
        if (doing == SherpaDoing.Resting && was.Doing != SherpaDoing.Resting)
        {
            Wait("safe", When.Soon);
        }
        if (was.Doing == SherpaDoing.Resting && doing != SherpaDoing.Resting && doing != SherpaDoing.Rescuing)
        {
            Wait("going-on", When.Soon);
        }
        if (doing == SherpaDoing.Following && was.Doing == SherpaDoing.Leading)
        {
            Wait("overtaken", When.Soon);
        }
        if (doing == SherpaDoing.Passing && was.Doing != SherpaDoing.Passing)
        {
            Wait("passing", When.Now);
        }
        if (doing == SherpaDoing.Waiting && now.Client is not null && was.Client is null)
        {
            Wait("waiting", When.Soon);
        }
        if (now.Ladder is not null && now.Ladder != was.Ladder)
        {
            _holds += 1;
            _slippedOnIt = false;
            if (_holds <= FirstHolds || (_holds - FirstHolds) % EveryHold == 0)
            {
                Wait("holding", When.Soon);
            }
        }
    }

    /// <summary>The player on a ladder: slow on it a while; and off one Pemba held the line of, with no
    /// slip on it.</summary>
    private void NoticeCrossing(string? on, string? was, string? held, VoiceClimber player, double seconds)
    {
        _onALadderFor = on is null ? 0 : _onALadderFor + seconds;
        if (_onALadderFor >= SlowOnALadder && !player.Falling)
        {
            Wait("slow-ladder", When.Soon);
        }
        var crossed = was is not null && on is null && !player.Falling && was == held;
        if (crossed && !_slippedOnIt)
        {
            Wait("good-crossing", When.Soon);
        }
    }

    /// <summary>Puts a cue up to be said, unless it's been said as often as it may, or too lately.</summary>
    private void Wait(string cue, When when, double fits = Fresh)
    {
        var times = _said.GetValueOrDefault(cue);
        if (!_lines.ContainsKey(cue) || (Once.Contains(cue) && times > 0))
        {
            return;
        }
        if (cue == "good-crossing" && times >= GoodCrossings)
        {
            return;
        }
        if (_saidAt.TryGetValue(cue, out var last) && _seconds - last < Again && when != When.Quiet)
        {
            return;
        }
        if (_waiting.Exists(due => due.Cue == cue))
        {
            return;
        }
        _waiting.Add(new Due(cue, when, _seconds + fits));
    }

    /// <summary>The next cue to say, now nothing's up: what he does, as soon as can be; a place's line,
    /// a fact or a story after a quiet moment; a joke after a quiet minute.</summary>
    private Due? Next()
    {
        if (_waiting.Find(due => due.When == When.Soon) is { } soon)
        {
            return soon;
        }
        if (_quiet < Gap)
        {
            return null;
        }
        if (_waiting.Find(due => due.When == When.Quiet) is { } quiet)
        {
            return quiet;
        }
        var joke = Array.Find(_jokes, cue => _said.GetValueOrDefault(cue) == 0);
        if (joke is null || _sinceJoke < JokeEvery)
        {
            return null;
        }
        return new Due(joke, When.Joke, _seconds);
    }

    /// <summary>Says a cue's next line now.</summary>
    private void Say(Due due, ISherpaWorld world)
    {
        var name = Variant(due.Cue);
        _said[due.Cue] = _said.GetValueOrDefault(due.Cue) + 1;
        _saidAt[due.Cue] = _seconds;
        _waiting.RemoveAll(waiting => waiting.Cue == due.Cue);
        if (due.When == When.Joke)
        {
            _sinceJoke = 0;
        }
        _shown = new SherpaLine(due.Cue, name, _texts.Say(name, [.. _fills, ("time", world.Clock)]), due.When == When.Now);
        _shownFor = 0;
    }

    /// <summary>The cue's line whose turn it is: they take turns, from the one the seed put first.</summary>
    private string Variant(string cue)
    {
        var lines = _lines.GetValueOrDefault(cue);
        if (lines is null || lines.Count == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cue), $"Pemba has no line for {cue}");
        }
        var times = _firsts.GetValueOrDefault(cue) + _said.GetValueOrDefault(cue);
        return lines[times % lines.Count];
    }

    /// <summary>The cues in the order the climb's generator draws: Fisher and Yates's shuffle.</summary>
    private static string[] Shuffled(IReadOnlyList<string> cues, SeededRandom random)
    {
        var order = cues.ToArray();
        for (var last = order.Length - 1; last > 0; last -= 1)
        {
            var drawn = (int)random.Between(0, last);
            (order[last], order[drawn]) = (order[drawn], order[last]);
        }
        return order;
    }

    /// <summary>How long a line stays up: as long as it takes to read, within its least and longest.</summary>
    private static double ReadingTime(string words)
    {
        var count = words.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        return Math.Min(Longest, Math.Max(Least, Glance + count / WordsASecond));
    }

    /// <summary>How soon a cue is said: at once, cutting in; as soon as the line up is read; in a quiet
    /// moment, a place's line, a fact or a story; or a joke, in a quiet moment, a minute apart.</summary>
    private enum When { Now, Soon, Quiet, Joke }

    /// <summary>A cue waiting to be said: how soon, and until when it still fits, on the voice's seconds.</summary>
    private sealed record Due(string Cue, When When, double Until);

    /// <summary>A part of the route as he speaks of it: his line for it, and the facts and stories he
    /// may tell there, so many a climb (#218).</summary>
    private sealed record Place(string Part, string Line, string[] Stories, int Tell);

    /// <summary>What a frame showed of the climb.</summary>
    private sealed record Seen(
        CoachTip? Tip,
        SherpaView Sherpa,
        bool Hanging,
        bool Hauling,
        int Falls,
        string? Part,
        bool Seracs,
        bool Sun,
        HazardWeather Sky,
        string? OnLadder,
        bool PembaOnLadder,
        RescueKind? Helping,
        AidKind? Aid,
        bool Carrying);
}
