using System.Text.Json;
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
/// A climber's rope work on a real fixed line of the Icefall (#455, today's <c>ClimberRopes</c>),
/// through short scripted climbs, each from fresh: clipping on and the jumar slid up; the carabiner
/// off and on again, a tug and a hang; a lower and a haul; sliding down; both off, facing down. Each
/// for Pemba (no gloves of his own drawn) and for the player (gloved).
/// <para>Where each hand goes for the rope, how hard it grips, how far the body stoops and turns,
/// where each device is and on what, the gate, the figure of eight, the gloves on the devices and
/// the cowstails' points are today's to a micrometre for as long as today's game keeps to itself
/// within a nanometre when nudged by 1e-15 of a radian (the fixtures' <c>steady</c>): past that, a
/// carabiner sliding on the line swings chaotically, in today's game as in the port. Each hand's job,
/// where each device is kept and on which rope, and every sound are today's to the end.</para>
/// </summary>
public class ClimberRopesTests(ITestOutputHelper output)
{
    private static readonly V3 Wind = new(0.45, 0, -0.9);

    private static readonly Lazy<SlopePhysics> Icefall = new(IcefallPhysics.Physics);

    /// <summary>How close the numbers are to today's while steady: the hands and devices to a
    /// micrometre; the cowstails' 32-bit points to ten, a last bit flipped here and there.</summary>
    private static double Within(string what) => what == "cowstails" ? 1e-5 : 1e-6;

    [Theory]
    [InlineData("on-bare")]
    [InlineData("on-gloved")]
    [InlineData("again-bare")]
    [InlineData("again-gloved")]
    [InlineData("lowered-bare")]
    [InlineData("lowered-gloved")]
    [InlineData("down-bare")]
    [InlineData("down-gloved")]
    [InlineData("off-bare")]
    [InlineData("off-gloved")]
    public void TheClimbIsTodays(string climb)
    {
        var recorded = Json.GetProperty(climb);
        var gloved = recorded.GetProperty("gloved").GetBoolean();
        var every = recorded.GetProperty("every").GetInt32();
        var steady = recorded.GetProperty("steady").GetInt32();
        var script = new Script(recorded.GetProperty("script"));
        var physics = Icefall.Value;
        var trail = new Trail(physics.Terrain.Points[^1].X);
        var world = new RopeWorld();
        var lines = new FixedLines(new RouteSlope(physics), trail, world);
        var gloves = gloved ? new RopeGloves(HandScan.Read(Climbers.Today.Bytes("hands/hand.glb"))) : null;
        var ropes = new ClimberRopes(world, lines, ClimberRopes.PlayerColour, gloves, today: true);
        var body = new RigBody();
        var id = physics.Ropes[0];
        Assert.Equal(recorded.GetProperty("id").GetString(), id);
        var chain = physics.Rope(id);
        var still = physics.Climber(physics.Climbers[0]);
        var frames = recorded.GetProperty("frames").EnumerateArray().ToList();
        var heard = new List<string>();
        var x = chain[0].X + script.Past;
        var t = 0.0;
        var frame = 0;
        var worst = new Dictionary<string, double>();
        void Note(string what, double apart)
        {
            worst[what] = Math.Max(worst.GetValueOrDefault(what), apart);
            Assert.True(apart < Within(what), $"{climb} frame {frame}: {what} {apart:E2} from today's");
        }
        void Same<T>(string what, T expected, T actual) => Assert.True(
            EqualityComparer<T>.Default.Equals(expected, actual),
            $"{climb} frame {frame}: {what} {actual}, today's {expected}");
        for (; t < script.Seconds; frame += 1)
        {
            var seconds = SecondsOf(frame);
            t += seconds;
            var s = script.At(t);
            x += s.Speed * seconds;
            var y = physics.Terrain.Height(x);
            var device = OnChain(chain, x);
            var view = still with
            {
                X = x,
                Y = y,
                First = s.First ? id : null,
                Second = s.Second ? id : null,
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
            var spot = trail.Place(new Point(x, y));
            var heading = trail.Heading(x) + (s.Way > 0 ? 0 : Math.PI);
            var at = new V3(spot.X, spot.Y, spot.Z);
            body.Place(at, heading + ropes.Turn);
            var bending = !s.Hanging && !s.Lowering;
            var hands = ropes.Reach(view, body, seconds, s.Way, default, new Pair<Point?>(view.SecondAt, view.FirstAt), bending);
            var rest = ClimberRig.RestStance;
            double Share(Hold? hold) => hold is { } held ? held.Share ?? 1 : 0;
            var posed = ClimberRopes.Stooped(
                rest with { Wrists = new Pair<Hold>(RigBody.Held(hands.Holds[0], rest.Wrists[0]), RigBody.Held(hands.Holds[1], rest.Wrists[1])) },
                hands.Stoop,
                new Pair<double>(Share(hands.Holds[0]), Share(hands.Holds[1])));
            body.Rig.Pose(posed, new Bearing(0, null, 0, hands.Grips));
            ropes.Hold(view, body);
            lines.Live(at);
            world.Step(seconds, Wind, 0.3, ropes.Tie);
            ropes.Draw();
            heard.AddRange(ropes.Sounds.Select(sound => $"{frame} {sound.Hand}{Lower(sound.Kind)}"));
            if (frame % every != 0)
            {
                continue;
            }
            var was = frames[frame / every];
            Same("frame", was.GetProperty("frame").GetInt32(), frame);
            Assert.Equal(was.GetProperty("t").GetDouble(), t, 1e-9);
            Assert.Equal(was.GetProperty("x").GetDouble(), x, 1e-9);
            var jobs = was.GetProperty("jobs");
            Same("jobs", $"{jobs[0].GetString()} {jobs[1].GetString()}", $"{Lower(ropes.Jobs.Left)} {Lower(ropes.Jobs.Right)}");
            var places = was.GetProperty("places");
            Same("places", $"{places[0].GetString()} {places[1].GetString()}", $"{Lower(ropes.Places.Carabiner)} {Lower(ropes.Places.Jumar)}");
            for (var side = 0; side < 2; side += 1)
            {
                var on = was.GetProperty("devices")[side];
                Same($"device {side}'s rope", on[0].ValueKind == JsonValueKind.Null ? null : on[0].GetString(), ropes.DeviceOn(side).Rope);
            }
            if (frame >= steady)
            {
                continue;
            }
            Note("at", Apart(V(was.GetProperty("at")), at));
            Note("heading", Math.Abs(was.GetProperty("heading").GetDouble() - heading));
            for (var side = 0; side < 2; side += 1)
            {
                var hold = was.GetProperty("holds")[side];
                var mine = hands.Holds[side];
                Same($"hold {side}", hold.ValueKind == JsonValueKind.Null, mine is null);
                if (mine is { } held)
                {
                    Note("holds", Apart(new V3(hold[0].GetDouble(), hold[1].GetDouble(), hold[2].GetDouble()), held.At));
                    Same($"hold {side}'s share", hold[3].ValueKind == JsonValueKind.Null, held.Share is null);
                    Note("holds", Math.Abs((hold[3].ValueKind == JsonValueKind.Null ? 0 : hold[3].GetDouble()) - (held.Share ?? 0)));
                    Same($"hold {side}'s elbow", hold[4].ValueKind == JsonValueKind.Null, held.Elbow is null);
                    if (held.Elbow is { } elbow)
                    {
                        Note("holds", Apart(V(hold[4]), elbow));
                    }
                }
                Note("grips", Math.Abs(was.GetProperty("grips")[side].GetDouble() - hands.Grips[side]));
                var on = was.GetProperty("devices")[side];
                Note("params", Math.Abs(on[1].GetDouble() - ropes.DeviceOn(side).Param));
                Note("devices", Apart(M(on, 2), side == 0 ? ropes.CarabinerPlace : ropes.JumarPlace));
                Same($"glove {side}", was.GetProperty("gloved")[side].GetBoolean(), ropes.Gloved(side));
                if (gloved && ropes.Gloved(side))
                {
                    Note("gloves", Apart(M(was.GetProperty("gloves")[side]), ropes.GlovePlace(side)));
                }
            }
            Note("stoop", Math.Abs(was.GetProperty("stoop").GetDouble() - hands.Stoop));
            Note("turn", Math.Abs(was.GetProperty("turn").GetDouble() - ropes.Turn));
            Note("devices", Apart(M(was.GetProperty("gate")), ropes.GatePlace));
            var eight = was.GetProperty("eight");
            Same("eight", eight.ValueKind != JsonValueKind.Null, ropes.Eight);
            if (ropes.Eight)
            {
                Note("devices", Apart(M(eight), ropes.EightPlace));
            }
            if (was.TryGetProperty("cowstails", out var cowstails))
            {
                for (var side = 0; side < 2; side += 1)
                {
                    Note("cowstails", Recorded.Worst(cowstails[side], ropes.Ropes[side].Points));
                }
            }
        }
        Assert.Equal(frames.Count, (frame + every - 1) / every);
        Assert.Equal(
            recorded.GetProperty("heard").EnumerateArray().Select(each => $"{each[0].GetInt32()} {each[1].GetString()}"),
            heard);
        output.WriteLine($"{climb}: steady for {steady} of {frame} frames");
        foreach (var (what, apart) in worst.OrderBy(pair => pair.Key))
        {
            output.WriteLine($"  {what}: {apart:E2}");
        }
    }

    /// <summary>Where on the rope's chain the physics has a device beside a climber <paramref name="x"/>
    /// metres along: the chain at that x.</summary>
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
        return chain[^1];
    }
}
