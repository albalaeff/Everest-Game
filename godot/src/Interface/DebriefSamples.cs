using System.Linq;
using Everest.Climbing;
using Everest.Content;
using Everest.Core.Debrief;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Interface;

using Kit = Everest.Physics.Kit;

/// <summary>
/// The debriefs and the banners in their pictures (#488, `EVEREST_SCREENS` open=debrief,
/// debrief-clean, debrief-died, debrief-evacuated, banner or banner-camp): climbs made up to show every
/// part, a late arrival with a catch and a skipped check, a clean one, a serac's death in the Football
/// Field, and a fall with no rope that ended on Pemba's back, frozen fingers with it; the Football
/// Field's banner and Camp 1's. The places, the hours and the altitudes are the route's own.
/// </summary>
internal static class DebriefSamples
{
    private const double Hour = 3600;

    public static DebriefView View(string open, Climb? climb)
    {
        var mountain = climb?.Mountain ?? new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        var places = Places(mountain);
        var hours = mountain.Route.Hours;
        var sun = mountain.HazardSettings().Warmth.From;
        var kit = new Kit(true, true, true);
        DebriefView Made(Ending ending, LogPage page, double along, double hour, double took, Fall[]? falls = null, Strike[]? strikes = null,
            Kit? checkedKit = null, Injury[]? injuries = null, ColdView? cold = null, string? sherpa = null) =>
            new(ending, new DebriefFacts(page, falls ?? [], strikes ?? [], "player", checkedKit ?? kit, "pemba", injuries, cold),
                sun, hour, Altitude(climb, along), along, places, took, hours.Min, hours.Max, sherpa);
        return open switch
        {
            "debrief-clean" => Made(
                Ending.Arrived,
                new LogPage("player", 0, 0, 34 * 60, 0, (5 * 60 + 54) * 60, null),
                places.Destination.From + 1, 5.9, (2 * 60 + 54) * 60,
                sherpa: "camp-1.2"),
            "debrief-died" => Made(
                Ending.Died,
                new LogPage("player", 4 * 60, 0, 51 * 60, 6 * 60, null, (8 * 60 + 24) * 60),
                398, 8.4, (5 * 60 + 24) * 60,
                falls: [new Fall(9000, 1.4, 2.2, 1.1, true)],
                strikes: [
                    new Strike("maze-towers", HazardKind.Serac, 7000, 7.3 * Hour, ["player"], []),
                    new Strike("football-field", HazardKind.Serac, 9900, 8.4 * Hour, ["player", "pemba"], ["player"]),
                ]),
            "debrief-evacuated" => Made(
                Ending.Evacuated,
                new LogPage("player", 23 * 60, 3 * 60, 12 * 60, 0, null, null, (10 * 60 + 36) * 60),
                4, 10.6, (7 * 60 + 36) * 60,
                falls: [new Fall(4000, 4.2, 9, 9, false)],
                checkedKit: kit with { Crampons = false },
                injuries: [new Injury(InjuryPart.Leg, InjuryKind.Fracture, 4000, false, true, 0)],
                cold: new ColdView(36.1, [FrostPart.Fingers], false),
                sherpa: "base-camp.1"),
            _ => Made(
                Ending.Arrived,
                new LogPage("player", 17 * 60, 0, 48 * 60, 2 * 60 + 30, (8 * 60 + 12) * 60, null),
                places.Destination.From + 1, 8.2, (5 * 60 + 12) * 60,
                falls: [new Fall(5000, 2.1, 3.4, 1.6, true)],
                strikes: [new Strike("hanging-glacier", HazardKind.Serac, 6000, 7.1 * Hour, ["player"], [])],
                checkedKit: kit with { Lamp = false },
                sherpa: "camp-1.1"),
        };
    }

    public static PlaceView Place(string open, Climb? climb)
    {
        var mountain = climb?.Mountain ?? new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        var places = Places(mountain);
        var along = open == "banner-camp" ? places.Destination.From + 0.5 : 386;
        return new PlaceView(places.At(along), Altitude(climb, along), along, places);
    }

    private static RoutePlaces Places(Mountain mountain) => new(
        mountain.Route.Parts.Select(part => new RoutePlace(part.Id, false, part.From, part.To)),
        mountain.Route.Camps.Select(camp => new RoutePlace(camp.Id, true, camp.From, camp.To)));

    /// <summary>The altimeter's reading <paramref name="along"/> the ground, as the climb's is.</summary>
    private static double Altitude(Climb? climb, double along)
    {
        var mountain = climb?.Mountain ?? new Mountain(new KnowledgeBase(KnowledgeFiles.All));
        var camps = mountain.Route.Camps;
        if (climb is null)
        {
            return camps[0].Altitude + (camps[^1].Altitude - camps[0].Altitude) * along / camps[^1].To;
        }
        var terrain = climb.Physics.Terrain;
        var scale = new SectionScale(terrain, new SectionAltitude(camps[0].Altitude, camps[^1].Altitude));
        return scale.AltitudeAt(terrain.Point(along));
    }
}
