using Everest.Climbing;
using Everest.Content;
using Everest.Core;
using Everest.Core.Climb;
using Everest.Core.God;
using Everest.Simulation;
using Everest.Walking;
using Everest.World;

namespace Everest.Interface;

/// <summary>What the god mode's sheet stages on the spot (#485): a serac collapse over the player, the
/// ladder ahead breaking, a gust, a twist, a slip, a broken leg.</summary>
public enum GodStage { Serac, Ladder, Gust, Twist, Slip, Injure }

/// <summary>
/// What the god mode's sheet reads and does (#485): the route and its places, how the god mode has
/// set the climb, where the player and their Sherpa are, and its powers. The game's is
/// <see cref="GodPowers"/>, the C# core's god mode; pictures without hands have their own
/// (<see cref="InterfaceSamples"/>).
/// </summary>
public interface IGodPowers
{
    GodRoute Route { get; }

    GodState State { get; }

    GodWhere Where { get; }

    /// <summary>Puts the player at <paramref name="place"/>, their Sherpa with them.</summary>
    void Teleport(GodPlace place);

    /// <summary>Puts the player <paramref name="along"/> metres along the ground, where they can stand nearest.</summary>
    void Teleport(double along);

    /// <summary>Sets the mountain's clock on to <paramref name="hours"/> o'clock.</summary>
    void Hour(double hours);

    void Speed(double times);

    void Weather(ClimbWeather weather);

    /// <summary>Stages <paramref name="stage"/> on the spot: false if there's nothing of it to stage here.</summary>
    bool Stage(GodStage stage);

    void Immortal(bool immortal);
}

/// <summary>
/// The game's god mode for its sheet (#485): the C# core's <see cref="GodMode"/> on the climb, the eyes
/// taken where it puts the player, with the prints they'd have left (<see cref="Walker.Arrive"/>), and
/// the sky turned to the weather it holds.
/// </summary>
public sealed class GodPowers : IGodPowers
{
    private readonly Climb _climb;
    private readonly Walker _walker;
    private readonly Daylight _daylight;

    public GodPowers(Climb climb, Walker walker, Daylight daylight)
    {
        _climb = climb;
        _walker = walker;
        _daylight = daylight;
        Route = new GodRoute(climb.Physics.Terrain, climb.Mountain.Route.Layout.Altitude, climb.God.Places);
    }

    public GodRoute Route { get; }

    public GodState State => _climb.God.State;

    public GodWhere Where => _climb.God.Where;

    public void Teleport(GodPlace place)
    {
        _climb.God.Teleport(place.Id);
        _walker.Arrive();
    }

    public void Teleport(double along)
    {
        _climb.God.Teleport(along);
        _walker.Arrive();
    }

    public void Hour(double hours) => _climb.God.Hour(Readouts.Clock(hours));

    public void Speed(double times) => _climb.God.Speed(times);

    public void Weather(ClimbWeather weather)
    {
        _climb.God.Weather(weather);
        // The sky turns to the weather the rules now have: the one held, or the seed's.
        _daylight.TurnTo(_climb.Rules.Weather.Now);
    }

    public bool Stage(GodStage stage)
    {
        var god = _climb.God;
        switch (stage)
        {
            case GodStage.Serac:
                god.Serac();
                return true;
            case GodStage.Ladder:
                return god.Ladder() is not null;
            case GodStage.Gust:
                return god.Jolt(JoltKind.Gust);
            case GodStage.Twist:
                return god.Jolt(JoltKind.Twist);
            case GodStage.Slip:
                god.Slip();
                return true;
            default:
                god.Injure();
                return true;
        }
    }

    public void Immortal(bool immortal) => _climb.God.Immortal = immortal;
}

/// <summary>
/// The god mode's sheet in pictures without hands (#485, `EVEREST_SCREENS` open=god): the real route,
/// its places and where the climb has the player and Pemba, and how the god mode has set it made up
/// to show every part of the sheet, its powers changing only that.
/// </summary>
public sealed class SampleGodPowers : IGodPowers
{
    private GodState _state = new(true, 5, ClimbWeather.Snow, "10:01");

    public SampleGodPowers(GodRoute route, GodWhere where)
    {
        Route = route;
        Where = where;
    }

    public GodRoute Route { get; }

    public GodState State => _state;

    public GodWhere Where { get; private set; }

    public void Teleport(GodPlace place) => Teleport(place.Along);

    public void Teleport(double along) => Where = Where with { Along = along, Altitude = Route.AltitudeAt(along), Sherpa = along + 3 };

    public void Hour(double hours) => _state = _state with { Time = Readouts.Clock(hours) };

    public void Speed(double times) => _state = _state with { Speed = times };

    public void Weather(ClimbWeather weather) => _state = _state with { Weather = weather };

    public bool Stage(GodStage stage) => stage is not GodStage.Ladder;

    public void Immortal(bool immortal) => _state = _state with { Immortal = immortal };
}
