using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Content;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Climb;

/// <summary>Where the god mode's player is, and their Sherpa, for its sheet.</summary>
public readonly record struct GodWhere(double Along, double Altitude, double? Sherpa);

/// <summary>How the god mode has set the climb: whether the player is immortal, how many times faster
/// than real time it runs, the weather it holds, or the seed's (#272), and the mountain's time of day,
/// <c>HH:MM</c>.</summary>
public readonly record struct GodState(bool Immortal, double Speed, ClimbWeather Weather, string Time);

/// <summary>
/// The god mode (#245), today's `GodMode` in C#: a tester's powers over the climb alone, so a check, a
/// film or the benchmark goes to any place on the route and sets a scenario up there rather than walk
/// from Base Camp. It stages the climb between steps, as a scenario's start state does, through the
/// powers each rule has for it: it puts a climber on their feet anywhere, clipped to the rope there,
/// their Sherpa with them; sets the clock on to a time of day, the weather and the speed, and calms the
/// gusts; stages a serac collapse over the player, the next ladder breaking, a gust or a twist, a slip,
/// an injury to rescue a climber from (#241); and, immortal, stands the player up again where their
/// body comes to rest. Each power saves the climb. The sheet that offers them is the game's.
/// </summary>
public sealed class GodMode
{
    /// <summary>The speeds its sheet offers, times real time.</summary>
    public static readonly IReadOnlyList<double> Speeds = [1, 5, 20];

    /// <summary>The weathers its sheet holds, and the seed's, which turns through the days (#272).</summary>
    public static readonly IReadOnlyList<ClimbWeather> Weathers =
        [ClimbWeather.Clear, ClimbWeather.Cloud, ClimbWeather.Snow, ClimbWeather.Wind, ClimbWeather.Storm, ClimbWeather.Drawn];

    /// <summary>The ids of the collapses it stages, before their count.</summary>
    private const string CollapseId = "god-serac-";

    /// <summary>How long an immortal player lies dead at the most, still falling, before they stand up:
    /// less than the game waits to say they died.</summary>
    private const double ReviveSeconds = 2;

    private readonly SoloClimb _climb;
    private readonly ExpeditionRules _rules;
    private readonly Section _route;
    private readonly string _player;
    private readonly string? _sherpa;
    private readonly GodPlaces _lookup;
    private double _deadFor;

    public GodMode(SoloClimb climb, ExpeditionRules rules, Section route, string player, string? sherpa, double seed)
    {
        _climb = climb;
        _rules = rules;
        _route = route;
        _player = player;
        _sherpa = sherpa;
        _lookup = new GodPlaces(route, rules.Physics.BareFaces, seed);
    }

    public IReadOnlyList<GodPlace> Places => _lookup.All;

    /// <summary>Hears each time the player is put somewhere, in metres along the ground: the picture
    /// turns their head up the route there, which winds, so the push forward that follows walks along
    /// it and not off the trail's side.</summary>
    public event Action<double>? Put;

    public bool Immortal { get; set; }

    /// <summary>How far ahead of the player their Sherpa is put with them, in metres along the ground:
    /// none puts him at their side, as today's god mode does; the climb puts him his lead ahead, so the
    /// eyes don't stand in him. Where that's under a ladder's span he stands at its far end, and on a
    /// step of ice at its top, as he'd wait there.</summary>
    public double SherpaAhead { get; init; }

    public GodState State => new(
        Immortal,
        _climb.Times,
        _rules.Weather.Held is { } held ? Climbing(held) : ClimbWeather.Drawn,
        MountainClock.Text(_rules.Clock.TimeOfDay));

    /// <summary>Where the player is, and their Sherpa.</summary>
    public GodWhere Where
    {
        get
        {
            var physics = _rules.Physics;
            return new GodWhere(
                physics.Along(_player),
                physics.Climber(_player).Altitude,
                _sherpa is null ? null : physics.Along(_sherpa));
        }
    }

    /// <summary>Puts the player, or <paramref name="who"/>, on their feet at the place <paramref name="id"/>.</summary>
    public double Teleport(string id, string? who = null) => Teleport(_lookup.Along(id), who);

    /// <summary>
    /// Puts <paramref name="who"/>, the player unless it says, on their feet <paramref name="along"/>
    /// metres along the ground. Under a ladder, they stand at its nearer end; on a step of ice, at its
    /// foot or its top, the nearer; past the ground's ends, at the end. They're alive, still and clipped
    /// to the rope there; the player's Sherpa comes with them, <see cref="SherpaAhead"/> of them, unless
    /// he lies with a bone broken (#241), and takes the climb afresh. Where they stand, in metres along
    /// the ground.
    /// </summary>
    public double Teleport(double along, string? who = null)
    {
        who ??= _player;
        var spot = Spot(along);
        var physics = _rules.Physics;
        physics.Stand(who, spot, true);
        // Their Sherpa comes with them on his feet: one who lies with a bone broken stays where he
        // lies, for the player to go to (#241).
        if (who == _player && _sherpa is not null && !physics.Climber(_sherpa).Down)
        {
            physics.Stand(_sherpa, Ahead(spot), true);
        }
        if (_sherpa is not null)
        {
            _rules.Sherpa.Afresh();
        }
        _climb.Save();
        if (who == _player)
        {
            Put?.Invoke(spot);
        }
        return spot;
    }

    /// <summary>Puts the player on the ground nearest a point of the slope, in its metres, as
    /// <see cref="Teleport(double, string?)"/> does.</summary>
    public double TeleportTo(Point point) => Teleport(_rules.Physics.Terrain.Nearest(point).Along);

    /// <summary>Sets the mountain's clock on to the next <paramref name="time"/> of day, <c>HH:MM</c>: it
    /// never runs back, so an hour gone by today is tomorrow's.</summary>
    public void Hour(string time)
    {
        var clock = _rules.Clock;
        const double day = MountainClock.SecondsADay;
        clock.Skip((MountainClock.SecondsOf(time) - clock.TimeOfDay + day) % day);
        _climb.Save();
    }

    /// <summary>Holds a weather from now on, or goes back to the seed's (#272), and tells the hazards
    /// and the jolts at once.</summary>
    public void Weather(ClimbWeather weather)
    {
        _rules.Weather.Hold(weather == ClimbWeather.Drawn ? null : Hazardous(weather));
        var now = _rules.Weather.Now;
        _rules.Hazards.ChangeWeather(now);
        _rules.Jolts.ChangeWeather(now);
        _climb.Save();
    }

    /// <summary>Calms the mountain: no gust nor twist comes from now on, and none can be staged.</summary>
    public void Calm()
    {
        _rules.Jolts.Calm();
        _climb.Save();
    }

    /// <summary>Runs the climb <paramref name="times"/> times faster than real time, from 1.</summary>
    public void Speed(double times) => _climb.Faster(times);

    /// <summary>Stages a serac collapse over the player, for them: it cracks at once, and they have its
    /// crack's time to get clear. The collapse it staged.</summary>
    public HazardEvent Serac()
    {
        var count = _rules.Hazards.Events.Count(staged => staged.Id.StartsWith(CollapseId, StringComparison.Ordinal));
        var over = _route.CollapseOver(_rules.Physics.Along(_player), $"{CollapseId}{count + 1}");
        var collapse = over with { Trainees = [_player] };
        _rules.Hazards.StageEvent(collapse);
        _climb.Save();
        return collapse;
    }

    /// <summary>Stages a ladder to break under the player, in its middle: <paramref name="id"/>, or the
    /// first ahead of them long enough to break. The ladder it staged, or none ahead.</summary>
    public string? Ladder(string? id = null)
    {
        var physics = _rules.Physics;
        var staged = id is null ? _route.BreakAhead(physics.Along(_player)) : _route.BreakOf(id);
        if (staged is null)
        {
            return null;
        }
        physics.StageBreak(staged.Id, staged.Breaks, [_player]);
        _climb.Save();
        return staged.Id;
    }

    /// <summary>Brings a jolt on its way to the player, a gust over the stretch they're on or a twist
    /// on the lashed ladder they're at: whether one is coming.</summary>
    public bool Jolt(JoltKind kind = JoltKind.Gust)
    {
        var brought = _rules.Jolts.Bring(kind, _player, _climb.Step);
        _climb.Save();
        return brought;
    }

    /// <summary>The player slips where they stand: a fall, which their rope holds if they're clipped.</summary>
    public void Slip()
    {
        _rules.Physics.Upset(_player, _climb.Step);
        _climb.Save();
    }

    /// <summary>Injures <paramref name="who"/>, the player unless it says, as a hard landing would have
    /// (#241): a broken leg, unless it says otherwise. With <paramref name="at"/>, metres along the
    /// ground, they lie there first, off the rope, as a fall would have left them: a crevasse's floor,
    /// under its ladder, too. A Sherpa who isn't the one hurt takes the climb as he finds it.</summary>
    public void Injure(
        InjuryPart part = InjuryPart.Leg,
        InjuryKind kind = InjuryKind.Fracture,
        string? who = null,
        double? at = null)
    {
        who ??= _player;
        var physics = _rules.Physics;
        if (at is { } lying)
        {
            physics.Stand(who, Math.Min(Math.Max(lying, 0), physics.Terrain.Length), false);
        }
        physics.Injure(who, part, kind, _climb.Step);
        if (_sherpa is not null && who != _sherpa)
        {
            _rules.Sherpa.Afresh();
        }
        _climb.Save();
    }

    /// <summary>Each frame, <paramref name="seconds"/> after the last, before the game reads a death: an
    /// immortal player who died stands up again where their body comes to rest, the fall kept as one
    /// they lived through, or where it is after <see cref="ReviveSeconds"/>.</summary>
    public void Update(double seconds)
    {
        var physics = _rules.Physics;
        var view = physics.Climber(_player);
        _deadFor = view.Dead ? _deadFor + seconds : 0;
        if (!Immortal || !view.Dead)
        {
            return;
        }
        if (view.Falling && _deadFor < ReviveSeconds)
        {
            return;
        }
        physics.Stand(_player, Spot(physics.Along(_player)), true);
        _deadFor = 0;
        if (_sherpa is not null)
        {
            _rules.Sherpa.Afresh();
        }
        _climb.Save();
    }

    /// <summary>Where a climber can stand nearest <paramref name="along"/>: on the ground, at the nearer
    /// end of a ladder whose span it's under (nobody stands there), and at the foot or the top of a step
    /// of ice it's on.</summary>
    private double Spot(double along)
    {
        var physics = _rules.Physics;
        var on = Math.Min(Math.Max(along, 0), physics.Terrain.Length);
        double Nearer(double from, double to) => on - from <= to - on ? from : to;
        var ladder = _route.Layout.Ladders.FirstOrDefault(ladder => on > ladder.From && on < ladder.To);
        if (ladder is not null)
        {
            return Nearer(ladder.From, ladder.To);
        }
        var face = physics.BareFaces.FirstOrDefault(face => on > face.Foot && on < face.Top);
        return face is null ? on : Nearer(face.Foot, face.Top);
    }

    /// <summary>Where the Sherpa stands <see cref="SherpaAhead"/> of the player at <paramref name="spot"/>:
    /// past a ladder's span, or a step of ice, that it falls in.</summary>
    private double Ahead(double spot)
    {
        var physics = _rules.Physics;
        var on = Math.Min(spot + SherpaAhead, physics.Terrain.Length);
        var ladder = _route.Layout.Ladders.FirstOrDefault(ladder => on > ladder.From && on < ladder.To);
        if (ladder is not null)
        {
            return ladder.To;
        }
        var face = physics.BareFaces.FirstOrDefault(face => on > face.Foot && on < face.Top);
        return face is null ? on : face.Top;
    }

    private static ClimbWeather Climbing(HazardWeather weather) => weather switch
    {
        HazardWeather.Clear => ClimbWeather.Clear,
        HazardWeather.Cloud => ClimbWeather.Cloud,
        HazardWeather.Snow => ClimbWeather.Snow,
        HazardWeather.Wind => ClimbWeather.Wind,
        _ => ClimbWeather.Storm,
    };

    private static HazardWeather Hazardous(ClimbWeather weather) => weather switch
    {
        ClimbWeather.Clear => HazardWeather.Clear,
        ClimbWeather.Cloud => HazardWeather.Cloud,
        ClimbWeather.Snow => HazardWeather.Snow,
        ClimbWeather.Wind => HazardWeather.Wind,
        ClimbWeather.Storm => HazardWeather.Storm,
        _ => throw new ArgumentOutOfRangeException(nameof(weather), "The seed's weather is no weather to hold"),
    };
}
