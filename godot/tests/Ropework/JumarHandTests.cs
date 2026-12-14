using Everest.Core.Climbers;
using Everest.Core.Kit;
using Everest.Core.Level;
using Everest.Core.Ropes;
using Everest.Core.Ropework;
using Everest.Physics;
using Everest.Tests.Ropes;
using Xunit;
using Xunit.Abstractions;
using static Everest.Tests.Ropework.Today;

namespace Everest.Tests.Ropework;

/// <summary>
/// The right hand on the jumar where its rope can't come up to the stroke, which the port does
/// better than today's game (#455): near an anchor, where the line is taut, the hand holds the jumar
/// where the rope comes, rather than an empty fist a hand's breadth or more off it; past the end of
/// the line, it lets the jumar go, rather than hold an empty fist at the hip while the jumar stays
/// at the anchor behind; and takes it again once back in reach.
/// </summary>
public class JumarHandTests(ITestOutputHelper output)
{
    private static readonly V3 Wind = new(0.45, 0, -0.9);

    private static readonly Lazy<SlopePhysics> Icefall = new(IcefallPhysics.Physics);

    /// <summary>How far the fist is from the jumar's grip, at the most, while it slides the jumar up
    /// the line from its lower anchor, as the twin check's first climb does it.</summary>
    [Fact]
    public void TheJumarIsInTheHandWhereTheRopeIsTautByItsAnchor()
    {
        var today = Gap(today: true);
        var mine = Gap(today: false);
        output.WriteLine($"fist to jumar: today's {today:F3} m, the port's {mine:F3} m");
        Assert.True(today > 0.2, $"today's {today}");
        Assert.True(mine < 0.06, $"the port's {mine}");
    }

    /// <summary>Walking on past the top of the line, clipped to it, the jumar held: once the rope can't
    /// come within <c>LetGo</c> of the stroke, the hand lets it go, holding nothing, and the jumar
    /// rides its rope; walking back, the hand takes it again.</summary>
    [Fact]
    public void PastTheLinesEndTheHandLetsTheJumarGo()
    {
        var climb = new Climb(today: false);
        var top = climb.Chain[^1];
        Assert.True(top.Y > climb.Chain[0].Y);
        var x = top.X - 3;
        var heldBefore = true;
        var letPast = false;
        var x0 = x;
        for (var frame = 0; frame < 600; frame += 1)
        {
            var seconds = SecondsOf(frame);
            var way = frame < 300 ? 1 : -1;
            x += way * 0.8 * seconds;
            var hands = climb.Step(x, seconds, way: 1, jumar: true);
            if (x < top.X - 1.5 && frame > 60)
            {
                heldBefore &= hands.Holds[1] is not null && hands.Grips[1] > 0.5;
            }
            if (frame is > 250 and < 300)
            {
                letPast |= hands.Holds[1] is null && hands.Grips[1] == 0;
                Assert.Equal(climb.Id, climb.Ropes.DeviceOn(1).Rope);
            }
        }
        output.WriteLine($"walked from {x0 - top.X:F2} to {x0 + 300 * 0.8 / 60 - top.X:F2} m past the top and back");
        Assert.True(heldBefore, "held below the top");
        Assert.True(letPast, "let go past the top");
        var back = climb.Step(x, SecondsOf(600), way: 1, jumar: true);
        Assert.NotNull(back.Holds[1]);
    }

    private static double Gap(bool today)
    {
        var climb = new Climb(today);
        var recorded = Json.GetProperty("on-bare");
        var script = new Script(recorded.GetProperty("script"));
        var x = climb.Chain[0].X + script.Past;
        var t = 0.0;
        var worst = 0.0;
        var held = 0;
        for (var frame = 0; t < script.Seconds; frame += 1)
        {
            var seconds = SecondsOf(frame);
            t += seconds;
            var s = script.At(t);
            x += s.Speed * seconds;
            climb.Step(x, seconds, s.Way, s.JumarHeld, s);
            var holding = climb.Ropes.Places.Jumar == DeviceAt.Held && climb.Ropes.Jobs.Right == HandJob.Jumar;
            held = holding ? held + 1 : 0;
            // Once lifted to the stroke.
            if (held > 30)
            {
                var fist = climb.Body.Root.Point(climb.Body.Fist(1));
                worst = Math.Max(worst, fist.DistanceTo(climb.Ropes.JumarPlace.Point(RopeHardware.JumarGrip)));
            }
        }
        return worst;
    }

    /// <summary>A climber on the Icefall's first fixed line, as the twin check plays it.</summary>
    private sealed class Climb
    {
        private readonly SlopePhysics _physics = Icefall.Value;
        private readonly Trail _trail;
        private readonly RopeWorld _world = new();
        private readonly FixedLines _lines;
        private readonly ClimberView _still;

        public Climb(bool today)
        {
            _trail = new Trail(_physics.Terrain.Points[^1].X);
            _lines = new FixedLines(new RouteSlope(_physics), _trail, _world);
            Ropes = new ClimberRopes(_world, _lines, ClimberRopes.SherpaColour, null, today);
            Id = _physics.Ropes[0];
            Chain = _physics.Rope(Id);
            _still = _physics.Climber(_physics.Climbers[0]);
        }

        public ClimberRopes Ropes { get; }

        public RigBody Body { get; } = new();

        public string Id { get; }

        public IReadOnlyList<Point> Chain { get; }

        /// <summary>A frame <paramref name="x"/> metres along, clipped on with both, or as
        /// <paramref name="scripted"/> has it.</summary>
        public RopeHands Step(double x, double seconds, int way, bool jumar, Scripted? scripted = null)
        {
            var s = scripted ?? new Scripted(true, true, null, jumar, false, false, false, false, false, way, 0);
            var y = _physics.Terrain.Height(x);
            var device = OnChain(Chain, x);
            var view = _still with
            {
                X = x,
                Y = y,
                First = s.First ? Id : null,
                Second = s.Second ? Id : null,
                FirstAt = s.First ? device : null,
                SecondAt = s.Second ? device : null,
                Clipping = s.Clipping,
                JumarHeld = s.JumarHeld,
                Lowering = s.Lowering,
                Hanging = s.Hanging,
                Falling = s.Falling,
                Hauling = s.Hauling,
                HaulHeld = s.Hauling,
                Ladder = null,
                HeldBack = s.HeldBack ? HeldBack.Jumar : null,
                Dead = false,
                Down = false,
                OnIce = false,
                CarriedBy = null,
                Carrying = null,
            };
            var spot = _trail.Place(new Point(x, y));
            var heading = _trail.Heading(x) + (s.Way > 0 ? 0 : Math.PI);
            var at = new V3(spot.X, spot.Y, spot.Z);
            Body.Place(at, heading + Ropes.Turn);
            var bending = !s.Hanging && !s.Lowering;
            var hands = Ropes.Reach(view, Body, seconds, s.Way, default, new Pair<Point?>(view.SecondAt, view.FirstAt), bending);
            var rest = ClimberRig.RestStance;
            double Share(Hold? hold) => hold is { } held ? held.Share ?? 1 : 0;
            var posed = ClimberRopes.Stooped(
                rest with { Wrists = new Pair<Hold>(RigBody.Held(hands.Holds[0], rest.Wrists[0]), RigBody.Held(hands.Holds[1], rest.Wrists[1])) },
                hands.Stoop,
                new Pair<double>(Share(hands.Holds[0]), Share(hands.Holds[1])));
            Body.Rig.Pose(posed, new Bearing(0, null, 0, hands.Grips));
            Ropes.Hold(view, Body);
            _lines.Live(at);
            _world.Step(seconds, Wind, 0.3, Ropes.Tie);
            Ropes.Draw();
            return hands;
        }

        private static Point OnChain(IReadOnlyList<Point> chain, double x)
        {
            for (var index = 0; index + 1 < chain.Count; index += 1)
            {
                var a = chain[index];
                var b = chain[index + 1];
                if ((x >= a.X && x <= b.X) || (x <= a.X && x >= b.X))
                {
                    var share = Math.Abs(b.X - a.X) < 1e-9 ? 0 : (x - a.X) / (b.X - a.X);
                    return new Point(x, a.Y + (b.Y - a.Y) * share);
                }
            }
            return x < chain[0].X ? chain[0] : chain[^1];
        }
    }
}
