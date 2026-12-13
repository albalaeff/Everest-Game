using Everest.Physics.Testing;
using Xunit;

namespace Everest.Physics.Tests;

/// <summary>A climber's injuries, held to today's numbers to the last digit (<see cref="Recorded"/>).</summary>
public class InjuriesTests
{
    private static readonly InjurySettings Settings = new(
        Sprain: 4,
        Fracture: 6,
        Open: 8,
        Unhurt: new UnhurtChances(Soft: 0.6, Hard: 0.1),
        Leg: new LegShares(Flat: 0.8, Steep: 0.3),
        Sore: 0.5,
        Wrapped: 0.8);

    private static readonly AidSeconds Seconds = new(Tourniquet: 3, Splint: 7.5, Wrap: 2);

    private const double Lethal = 12;

    [Fact]
    public void HurtsAndIsTreatedALandingAndAPieceOfFirstAidAtATimeAsTodaysAre()
    {
        var injuries = new Injuries();
        // Below a sprain; drawn unhurt; a leg sprained; an arm sprained, thrown onto a face; that
        // arm broken, then broken open; the lethal; a leg broken; and no worse than the arm was.
        (double Speed, bool Steep, double Drawn)[] landings =
        [
            (3.9, false, 0.99), (4, false, 0.59), (4.5, false, 0.7), (5, true, 0.95), (7, false, 0.9),
            (9, true, 0.97), (12, false, 1), (6.5, true, 0.5), (8.2, false, 0.999),
        ];
        Dictionary<string, object> With(string key, object value) => new()
        {
            [key] = value,
            ["all"] = injuries.All.ToArray(),
            ["broken"] = injuries.Broken,
            ["bleeding"] = injuries.Bleeding,
            ["movable"] = injuries.Movable,
            ["noGrip"] = injuries.NoGrip,
            ["legs"] = injuries.Legs(Settings),
            ["grip"] = injuries.Grip(Settings),
            ["due"] = (object?)injuries.Due(Seconds) ?? "none",
        };
        var trace = new List<object>();
        var step = 0;
        foreach (var (speed, steep, drawn) in landings)
        {
            step += 7;
            trace.Add(With("injury", (object?)injuries.Land(speed, steep, drawn, step, Settings, Lethal) ?? "none"));
        }
        for (var given = 0; given < 12; given++)
        {
            trace.Add(With("treated", injuries.Treat(1.3, Seconds)));
        }

        Assert.Equal("731de66f", Recorded.Digest(trace));
        Assert.Equal(
            [
                new Injury(InjuryPart.Leg, InjuryKind.Fracture, 56, Tourniquet: false, Splinted: true, Aid: 0),
                new Injury(InjuryPart.Arm, InjuryKind.OpenFracture, 42, Tourniquet: true, Splinted: false, Aid: 3.9000000000000004),
            ],
            injuries.All);
        Assert.Equal(new AidDue(AidKind.Splint, InjuryPart.Arm, 0.52), injuries.Due(Seconds));
        Assert.Equal(0.8, injuries.Legs(Settings));
        Assert.True(injuries.NoGrip);
        Assert.False(injuries.Bleeding);
        Assert.False(injuries.Movable);
    }
}
