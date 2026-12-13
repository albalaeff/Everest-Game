using Everest.Agents.Testing;
using Everest.Physics;
using Everest.Physics.Testing;
using Everest.Replays;
using Everest.Simulation;
using Xunit;

namespace Everest.Agents.Tests;

/// <summary>
/// Pemba plays as today's game plays him, to the last digit (#416): three long climbs on a made-up
/// route, his clients moved by the footwork too, and the digest (<see cref="ReplayDigest"/>, the same
/// in both games) of his save, the slope's and the generator's every 250 steps, held to the digests
/// today's game gave for the same steps (recorded once, from <c>src/agents</c>). A check that passes
/// says the paths played agree: up the whole route with two clients, over a ladder, up a face of
/// ice on the tools and up a wall's ladder; a ladder breaking under his client, the haul, the rest
/// and the ladder raised; and a client with a broken leg treated and carried down all of it to Base
/// Camp. Then what he was doing, in the order he first did it.
/// </summary>
public class SherpaAsTodaysGameTests
{
    /// <summary>Base Camp's flat, a slope with blue ice on it, a crevasse 6 m wide and 20 m deep with a
    /// ladder across, a face of ice 10 m high with no ladder, its ice brittle 3 to 5 m up, a wall of 8 m
    /// with a ladder up it, and the camp's flat on top; seven fixed ropes from end to end, the second
    /// overlapping the first at the crevasse's lip.</summary>
    private static readonly IReadOnlyList<Pair> Ground =
    [
        new(0, 0), new(30, 0), new(50, 8), new(60, 8), new(60, -12), new(66, -12), new(66, 8), new(90, 8),
        new(90, 18), new(120, 18), new(120, 26), new(170, 26),
    ];

    private static readonly Terrain Route = new(Ground);

    private static readonly double End = At(170, 26);

    private static readonly Gear Tools = new(true, 2);

    private static readonly Gear SherpasKit = new(true, 2, true, true);

    private static readonly SlopeSettings Hurts = TestMountain.Calm with
    {
        LethalLanding = 14,
        Injury = TestMountain.Calm.Injury with { Sprain = 5, Fracture = 7.7, Open = 9.9 },
    };

    [Fact]
    public void LeadsTwoClientsUpTheWholeRoute()
    {
        var climb = new GuidedClimb(
            Layout([new ClimberLayout("anna", 12, Gear: Tools), new ClimberLayout("boris", 9, Gear: Tools), new ClimberLayout("pemba", 16, Gear: SherpasKit)]),
            Guide(["anna", "boris"]),
            new HazardStart(HazardWeather.Clear, [new HazardZone("seracs", HazardKind.Serac, At(72, 8), At(86, 8))]));

        var played = Play(climb, [("anna", true, RouteWay.Up), ("boris", false, RouteWay.Up)], 6000);

        Assert.Equal(
            [
                "4a1179f8", "4840ce95", "9a20f6ea", "a33b0dcf", "a021b05d", "64786659", "1030319d", "6dcd2f45",
                "861c5f7f", "5d60f4c9", "3780d365", "d569dab4", "d3700073", "0339b66b", "434c3469", "062574e0",
                "d8563547", "d096b2ad", "bafb1368", "e28c5cda", "fc584eed", "90a54b57", "46c9b6d7", "344d7cf5",
                "waiting,leading,holding,following,arrived",
            ],
            played);
    }

    [Fact]
    public void HaulsOutAClientALadderBrokeUnderRestsWithHerAndRaisesTheLadder()
    {
        var climb = new GuidedClimb(
            Layout([new ClimberLayout("anna", 40, Gear: Tools), new ClimberLayout("pemba", 44, Gear: SherpasKit)], breaks: 3),
            Guide(["anna"]),
            settings: Hurts with { LadderBreak = new LadderBreakSettings(1, 600, 0) },
            seed: 7);

        var played = Play(climb, [("anna", true, RouteWay.Up)], 3000);

        Assert.Equal(
            [
                "06387dde", "ded0a103", "cc36bdbc", "a3b8f0dd", "ca5f25e3", "9401344f", "b6d6a72e", "870d04b6",
                "a255b85c", "01e6015f", "6d65d489", "8763433d",
                "waiting,leading,rescuing,resting,raising,following",
            ],
            played);
    }

    [Fact]
    public void CarriesAClientWithABrokenLegDownTheWholeRouteToBaseCamp()
    {
        var climb = new GuidedClimb(
            Layout([new ClimberLayout("anna", At(130, 26), Gear: Tools), new ClimberLayout("pemba", At(134, 26), Gear: SherpasKit)]),
            Guide(["anna"]),
            settings: Hurts,
            seed: 3);

        var played = Play(climb, [("anna", true, null)], 8000, step =>
        {
            if (step == 40)
            {
                climb.Physics.Injure("anna", InjuryPart.Leg, InjuryKind.Fracture, climb.Expedition.Step);
            }
        });

        Assert.Equal(
            [
                "e762f783", "8dbbcb98", "6ef165b4", "93be6e49", "7a8701e2", "d74881a0", "07e89300", "339a9cbb",
                "a336f8a6", "edce63b1", "b20320b8", "a85af716", "c214829a", "7bf2d2e7", "325bec54", "8cad2480",
                "15c946dd", "6813feb7", "ac5dc34c", "bc0145f2", "e92de49d", "0b63d326", "09bb5095", "62220bc3",
                "d6ee8e60", "503bf409", "1f46be5f", "89092803", "3fd653f2", "c515f010", "3561ab58", "40723931",
                "waiting,reaching,treating,carrying,evacuated",
            ],
            played);
    }

    private static double At(double x, double y) => Route.Nearest(new Point(x, y)).Along;

    private static RopeLayout Rope(string id, (double X, double Y) from, (double X, double Y) to, double slack) =>
        new(
            id,
            At(from.X, from.Y),
            At(to.X, to.Y),
            Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y)) + slack);

    private static SlopeLayout Layout(IReadOnlyList<ClimberLayout> climbers, double? breaks = null) =>
        new(
            Ground,
            new SectionAltitude(TestMountain.Foot, TestMountain.Foot + 26),
            [
                Rope("r1", (8, 0), (58, 8), 1),
                Rope("r2", (56, 8), (70, 8), 1),
                Rope("r3", (70, 8), (89, 8), 0.5),
                Rope("r4", (89, 8), (91, 18), 0.4),
                Rope("r5", (91, 18), (119, 18), 0.5),
                Rope("r6", (119, 18), (121, 26), 0.5),
                Rope("r7", (121, 26), (160, 26), 1),
            ],
            [
                breaks is null
                    ? new LadderLayout("across", At(60, 8), At(66, 8))
                    : new LadderLayout("across", At(60, 8), At(66, 8), Breaks: breaks, Trainees: ["anna"]),
                new LadderLayout("up", At(120, 18), At(120, 26)),
            ],
            climbers,
            Ice: [new Stretch(At(32, 1), At(40, 4))],
            Brittle: [new Stretch(At(90, 11), At(90, 13))]);

    private static SherpaStart Guide(IReadOnlyList<string> clients) =>
        new("pemba", clients, new SherpaStretch(End - 10, End), new SherpaStretch(0, 8));

    /// <summary>Plays <paramref name="steps"/> steps, each walker on a footwork of its own: the digests
    /// every 250 steps, and what Pemba was doing, each once, in the order he first did it.</summary>
    private static List<string> Play(
        GuidedClimb climb,
        IReadOnlyList<(string Id, bool Careful, RouteWay? Way)> walkers,
        int steps,
        Action<int>? each = null)
    {
        var feet = walkers.Select(walker => (Footwork: new Footwork(climb.Physics, walker.Id, walker.Careful), walker.Way)).ToList();
        var digests = new List<string>();
        var doing = new List<SherpaDoing>();
        for (var step = 1; step <= steps; step += 1)
        {
            each?.Invoke(step);
            climb.Play(1, [.. feet.SelectMany(walker => walker.Footwork.Actions(walker.Way))]);
            if (!doing.Contains(climb.Sherpa.View.Doing))
            {
                doing.Add(climb.Sherpa.View.Doing);
            }
            if (step % 250 == 0)
            {
                var state = new { Sherpa = climb.Sherpa.Save(), Physics = climb.Physics.Save(), climb.Expedition.Save().Random };
                digests.Add(ReplayDigest.Of(JsonState.From(state)));
            }
        }
        return [.. digests, string.Join(",", doing.Select(one => JsonState.From(one).GetString()))];
    }
}
