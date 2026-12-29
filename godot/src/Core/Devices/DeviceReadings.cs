using System.Collections.Generic;
using System.Linq;
using Everest.Content;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Core.Devices;

/// <summary>
/// What the player's devices read off the climb this frame (#486, today's <c>DeviceReadings</c>,
/// #260): the GPS watch's fix, the wind and the air where they stand, their radio and their tracker,
/// their own calls, and the mountain as Base Camp knows it when a call comes in. It keeps nothing:
/// every reading is the rules' own state.
/// </summary>
public sealed class DeviceReadings
{
    private readonly ExpeditionRules _rules;
    private readonly IReadOnlyDictionary<string, double> _ladderEnds;
    private readonly GpsWatch _watch;
    private readonly Wind _wind;
    private readonly WindChill _chill;
    private readonly double _station;
    private readonly Forecast _baseCamp;
    private readonly Forecast _general;

    /// <summary>The readings of <paramref name="player"/>'s devices on a climb of
    /// <paramref name="mountain"/> run by <paramref name="rules"/> from <paramref name="seed"/>.</summary>
    public DeviceReadings(Mountain mountain, ExpeditionRules rules, string player, double seed)
    {
        _rules = rules;
        _ladderEnds = mountain.Route.Layout.Ladders.ToDictionary(ladder => ladder.Id, ladder => ladder.To);
        Player = player;
        _watch = new GpsWatch(GpsRoute.Of(mountain.Route));
        _wind = new Wind(mountain.WindSpeeds(), mountain.DayWarmth());
        _chill = new WindChill(mountain.WindChill());
        _station = mountain.AirSettings().Station;
        Sun = new SunClock(mountain.HazardSettings().Warmth);
        _baseCamp = mountain.Forecast(Forecaster.BaseCamp, rules.Weather, seed);
        _general = mountain.Forecast(Forecaster.General, rules.Weather, seed);
        Ground = rules.Physics.Terrain.Length;
        Profile = [.. rules.Physics.Terrain.Points.Select(point => (point.X, point.Y))];
        Interval = mountain.DeviceNumbers().Interval;
    }

    public string Player { get; }

    public SunClock Sun { get; }

    /// <summary>The length of the drawn ground, as far along as a climber can be, and its line: the
    /// route on the watch's map.</summary>
    public double Ground { get; }

    public IReadOnlyList<(double X, double Y)> Profile { get; }

    /// <summary>A tracker's seconds between two points.</summary>
    public double Interval { get; }

    /// <summary>The GPS watch's reading where the player is: no fix where they hang under the ice.</summary>
    public GpsFix Gps
    {
        get
        {
            var climber = _rules.Physics.Climber(Player);
            return _watch.Reading(new GpsPlace(_rules.Physics.Along(Player), climber.Altitude, !climber.Hanging, Elapsed, ClockSeconds));
        }
    }

    /// <summary>The watch's fix now, with where it was taken.</summary>
    public LastFix Fix
    {
        get
        {
            var climber = _rules.Physics.Climber(Player);
            return new LastFix(Gps, climber.Altitude, climber.X, climber.Y, _rules.Physics.Along(Player));
        }
    }

    public double Altitude => _rules.Physics.Climber(Player).Altitude;

    public double TimeOfDay => _rules.Clock.TimeOfDay;

    /// <summary>The mountain's seconds since the climb set off: the watch's activity.</summary>
    public double Elapsed => _rules.Clock.Elapsed;

    public SunReading SunNow => Sun.At(TimeOfDay);

    /// <summary>How many seconds after the next sunrise the fix predicts arrival. A negative value
    /// means early. A retained fix and sunrise use the same timeline even across midnight.</summary>
    public double? ArrivalAfterSunrise(GpsFix? fix)
    {
        if (fix?.Arrival is not { } arrival || SunNow.State != SunState.Cold)
        {
            return null;
        }
        var untilSunrise = DeviceReadouts.Day(Sun.Sunrise - TimeOfDay);
        return arrival - (ClockSeconds + untilSunrise);
    }

    private double ClockSeconds => _rules.Clock.Day * MountainClock.SecondsADay + TimeOfDay;

    /// <summary>The wind where the player stands, as the sky turns (#272).</summary>
    public WindNow Wind
    {
        get
        {
            var steady = _rules.Weather.WindNow();
            return new WindNow(
                steady,
                System.Math.Max(steady, _wind.Gust(TimeOfDay, _rules.Weather.Now)),
                _rules.Jolts.ComingTo(Player) == JoltKind.Gust,
                _rules.Jolts.Came.Count(jolt => jolt.Kind == JoltKind.Gust && jolt.Caught.Contains(Player)));
        }
    }

    /// <summary>What the meter calls a wind of <paramref name="speed"/> km/h.</summary>
    public WindName Named(double speed) => _wind.Named(speed);

    /// <summary>The air where the player stands, in °C.</summary>
    public double Air => _rules.Weather.AirNow(Altitude);

    /// <summary>The wind chill the meter works out from the air where the player stands and a wind it
    /// reads at <paramref name="speed"/> km/h, with its risk of frostbite.</summary>
    public ChillReading Chill(double speed) => _chill.Of(Air, speed);

    public RadioView Radio => _rules.Devices.Radio(Player);

    public TrackerView Tracker => _rules.Devices.Tracker(Player);

    /// <summary>The player's own calls on the radio, in order.</summary>
    public IReadOnlyList<RadioCall> Calls => [.. _rules.Devices.Calls.Where(call => call.Climber == Player)];

    /// <summary>The mountain as Base Camp knows it now: where the player is, the weather, what its
    /// weather station reads, the sun, the broken ladders ahead, how far they have left, and its
    /// forecaster's forecast for where they are, as issued now (#272).</summary>
    public CallScene Scene
    {
        get
        {
            var gps = Gps;
            var physics = _rules.Physics;
            var along = physics.Along(Player);
            return new CallScene(
                gps.Part,
                Altitude,
                _rules.Weather.Now,
                _rules.Weather.AirNow(_station),
                SunNow,
                physics.Ladders.Count(id => _ladderEnds.GetValueOrDefault(id, double.PositiveInfinity) > along
                    && physics.LadderCondition(id) == LadderCondition.Broken),
                gps.Left,
                _baseCamp.Issued(_rules.Weather.Seconds, Altitude));
        }
    }

    /// <summary>The general model's forecast the tracker fetched (#272), as it was issued when its
    /// request reached the service, for where the player was then; none until one has come back.</summary>
    public IReadOnlyList<ForecastDay>? Fetched => Tracker.Weather.Arrived is { } arrived ? _general.Issued(arrived.Issued, arrived.Altitude) : null;
}
