using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Simulation;

namespace Everest.Core.Devices;

/// <summary>The mountain as Base Camp knows it when a call comes in: the part of the route the caller
/// is on and their altitude, the weather, what Base Camp's weather station reads, in °C, where the sun
/// is on the ice, how many ladders are down, the metres of route the caller has left, and its
/// forecaster's forecast as issued then (#272).</summary>
public sealed record CallScene(
    string Part,
    double Altitude,
    HazardWeather Weather,
    double Air,
    SunReading Sun,
    int LaddersDown,
    double Left,
    IReadOnlyList<ForecastDay> Forecast);

/// <summary>
/// Base Camp on the radio (#486, today's <c>BaseCamp</c>, #260): whoever listens on the team's channel
/// there (gear.radio-limits) and answers a climber's ready phrase from what the mountain is doing, as a
/// base camp manager does: a radio check, a position logged with its time, the conditions with what its
/// weather station reads and the sun's hour, the forecast, the route above, a call for help. A call
/// that didn't get out gets static. The words are content/devices.json's; nothing here is a number of
/// the mountain's.
/// </summary>
public sealed class BaseCampCalls(Texts texts)
{
    /// <summary>The ready phrases the radio says, in the order it offers them.</summary>
    public static readonly IReadOnlyList<string> Phrases = ["radio-check", "position", "conditions", "forecast", "route", "help"];

    private const double SixHours = 6 * 60 * 60;
    /// <summary>The forecaster gives the wind to the nearest 5 km/h.</summary>
    private const double WindStep = 5;

    public Texts Texts { get; } = texts;

    /// <summary>What the climber says into the radio for a phrase, where they stand.</summary>
    public string Said(string phrase, CallScene scene) => Texts.Say($"said.{phrase}", Place(scene));

    /// <summary>Base Camp's answer to a call, a line or two.</summary>
    public IReadOnlyList<string> Answer(RadioCall call, CallScene scene)
    {
        if (!call.Heard)
        {
            return [Texts.Say("reply.no-contact")];
        }
        return call.Phrase switch
        {
            "radio-check" => [Texts.Say("reply.radio-check")],
            "position" => [Texts.Say("reply.position", [.. Place(scene), ("time", DeviceReadouts.Clock(call.At))])],
            "conditions" =>
            [
                Texts.Say($"reply.conditions.{Readouts.Word(scene.Weather)}"),
                Texts.Say("reply.air", ("air", DeviceReadouts.Temperature(Texts.Language, scene.Air, 1))),
                Sun(scene.Sun),
            ],
            "forecast" => [.. scene.Forecast.Select(ForecastOf)],
            "route" =>
            [
                scene.LaddersDown > 0
                    ? Texts.Say("reply.route.ladder")
                    : Texts.Say("reply.route.open", ("left", DeviceReadouts.Distance(Texts, scene.Left))),
            ],
            "help" => [Texts.Say("reply.help", Place(scene))],
            _ => [Texts.Say("reply.unknown")],
        };
    }

    /// <summary>A day of the forecaster's forecast in a line (#272): its skies in the order they come,
    /// from the six hours they come by, the strongest wind to the nearest 5 km/h, and how sure they are.</summary>
    public string ForecastOf(ForecastDay day)
    {
        var wind = Math.Max(0, day.Periods.Count == 0 ? 0 : day.Periods.Max(period => period.Wind));
        var skies = new List<string>();
        HazardWeather? last = null;
        foreach (var period in day.Periods)
        {
            if (period.Sky == last)
            {
                continue;
            }
            var words = Texts.Say($"forecast.sky.{Readouts.Word(period.Sky)}");
            var part = (int)(Math.Floor(period.From / SixHours) % 4);
            skies.Add(last is null ? words : Texts.Say($"forecast.by.{part}", ("sky", words)));
            last = period.Sky;
        }
        var steady = skies.Count == 1;
        // Today's forecast starts at its current six-hour period, unlike future days.
        var remaining = steady && day.Day == 0 && DeviceReadouts.Day(day.Periods[0].From) > 0;
        var coverage = remaining ? "forecast.rest-of-day" : "forecast.all-day";
        return Texts.Say(
            "reply.forecast",
            ("day", Texts.Say($"forecast.day.{Math.Min(day.Day, 2)}")),
            ("skies", steady ? Texts.Say(coverage, ("sky", skies[0])) : string.Join(", ", skies)),
            ("wind", (int)(DeviceReadouts.Round(wind / WindStep) * WindStep)),
            ("confidence", Texts.Say($"forecast.confidence.{Readouts.Word(day.Confidence ?? Confidence.Low)}")));
    }

    private (string, object)[] Place(CallScene scene) =>
        [("part", Texts.Say($"part.{scene.Part}")), ("altitude", DeviceReadouts.Altitude(Texts, scene.Altitude))];

    private string Sun(SunReading sun) => sun.State == SunState.Cold
        ? Texts.Say("reply.sun.cold", ("hours", sun.Hours), ("minutes", sun.Minutes.ToString("00", System.Globalization.CultureInfo.InvariantCulture)))
        : Texts.Say($"reply.sun.{Readouts.Word(sun.State)}");
}
