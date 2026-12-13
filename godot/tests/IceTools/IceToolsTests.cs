using System.Runtime.CompilerServices;
using System.Text.Json;
using Everest.Core.Climbers;
using Everest.Core.IceTools;
using Everest.Physics;
using Everest.Simulation;
using Xunit;
using PhysicsPair = Everest.Physics.Pair;

namespace Everest.Tests.IceTools;

/// <summary>The ice tools checked against what today's 3D game makes of them (<c>icetools.json</c>,
/// recorded by <c>godot/tools/icetools-fixtures.ts</c>): the same moves, holds, strikes, aims, reaches
/// and jolts, to a millionth.</summary>
public class IceToolsTests
{
    private const double Within = 1e-6;
    private const double Frame = 1 / 60.0;

    private static readonly Lazy<JsonElement> Recorded = new(() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Here(), "icetools.json"))).RootElement);

    private static JsonElement Json => Recorded.Value;

    private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    private static V3 V(JsonElement element) => new(element[0].GetDouble(), element[1].GetDouble(), element[2].GetDouble());

    private static Quat Q(JsonElement element) =>
        new(element[0].GetDouble(), element[1].GetDouble(), element[2].GetDouble(), element[3].GetDouble());

    private static void Near(double expected, double actual, string what) =>
        Assert.True(Math.Abs(expected - actual) <= Within * Math.Max(1, Math.Abs(expected)), $"{what}: today {expected}, here {actual}");

    private static void Near(V3 expected, V3 actual, string what) =>
        Assert.True(expected.DistanceTo(actual) <= Within * 2, $"{what}: today {expected}, here {actual}");

    /// <summary>Two turns the same, either sign of the quaternion.</summary>
    private static void Near(Quat expected, Quat actual, string what) =>
        Assert.True(Math.Abs(Math.Abs(expected.Dot(actual)) - 1) <= Within * 4, $"{what}: today {expected}, here {actual}");

    private static Terrain Ground() =>
        new([.. Json.GetProperty("ground").EnumerateArray().Select(point => new PhysicsPair(point[0].GetDouble(), point[1].GetDouble()))]);

    private static PickSeen PickOf(JsonElement pick) =>
        new(V(pick.GetProperty("at")), pick.GetProperty("poor").GetBoolean(),
            pick.TryGetProperty("into", out var into) ? V(into) : null);

    [Fact]
    public void Each_tools_moves_go_as_todays()
    {
        foreach (var run in Json.GetProperty("tools").EnumerateArray())
        {
            var kind = run.GetProperty("kind").GetString() == "axe" ? ToolOf.Axe : ToolOf.Tool;
            var tool = new HandTool(kind, run.GetProperty("side").GetInt32(), ClimberTools.ShapeOf(kind));
            var acts = run.GetProperty("acts").EnumerateArray().ToList();
            var states = run.GetProperty("states").EnumerateArray().ToList();
            for (var frame = 0; frame < run.GetProperty("frames").GetInt32(); frame++)
            {
                foreach (var act in acts.Where(one => one.GetProperty("at").GetInt32() == frame))
                {
                    switch (act.GetProperty("do").GetString())
                    {
                        case "draw": tool.Draw(); break;
                        case "stow": tool.Stow(); break;
                        case "release": tool.Release(); break;
                        case "swing": tool.SwingTo(PickOf(act.GetProperty("pick"))); break;
                        case "stay": tool.StayIn(PickOf(act.GetProperty("pick"))); break;
                        case "leave":
                            tool.LeaveFrom(V(act.GetProperty("to")), act.TryGetProperty("into", out var into) ? V(into) : null);
                            break;
                    }
                }
                tool.Advance(Frame);
                var want = states[frame];
                var what = $"{kind} frame {frame}";
                Assert.Equal(want.GetProperty("where").GetString(), tool.Where.ToString().ToLowerInvariant());
                Assert.Equal(want.GetProperty("shown").GetBoolean(), tool.Shown);
                Assert.Equal(want.GetProperty("moving").GetBoolean(), tool.Moving);
                Assert.Equal(want.GetProperty("hit").GetBoolean(), tool.Hit);
                var pulled = want.GetProperty("out");
                Assert.Equal(pulled.ValueKind == JsonValueKind.Null, tool.PulledOut is null);
                if (tool.PulledOut is { } leaving)
                {
                    Near(V(pulled), leaving.At, $"{what}: pulled out of");
                }
                Near(want.GetProperty("holding").GetDouble(), tool.Holding, $"{what}: holding");
                Near(want.GetProperty("pinned").GetDouble(), tool.Pinned, $"{what}: pinned");
                Near(want.GetProperty("swinging").GetDouble(), tool.Swinging, $"{what}: swinging");
                var pose = tool.Pose(ClimberTools.Wall);
                Near(want.GetProperty("loading").GetDouble(), tool.Loading, $"{what}: loading");
                var grip = want.GetProperty("grip");
                Assert.Equal(grip.ValueKind == JsonValueKind.Null, pose is null);
                if (pose is { } posed)
                {
                    Near(V(grip), posed.Grip, $"{what}: grip");
                    Near(Q(want.GetProperty("turn")), posed.Turn, $"{what}: turn");
                }
                var settled = want.GetProperty("settled");
                var rest = tool.Settled(ClimberTools.Wall);
                Assert.Equal(settled.ValueKind == JsonValueKind.Null, rest is null);
                if (rest is { } bedded)
                {
                    var numbers = settled.EnumerateArray().Select(number => number.GetDouble()).ToArray();
                    Near(new V3(numbers[0], numbers[1], numbers[2]), bedded.Grip, $"{what}: settled grip");
                    Near(new Quat(numbers[3], numbers[4], numbers[5], numbers[6]), bedded.Turn, $"{what}: settled turn");
                }
            }
        }
    }

    /// <summary>The fixture's body: its hands, forearms and shoulders where the recorder put them.</summary>
    private sealed class Body(V3[] hands) : IToolBody
    {
        public V3 Hand(int side) => hands[side];

        public (V3 Elbow, V3 Wrist) Forearm(int side)
        {
            var sign = side == 0 ? -1 : 1;
            return (new V3(0.3 * sign, 1.35, -0.1), new V3(0.27 * sign, 1.56, -0.22));
        }

        public V3 Shoulder(int side) => new((side == 0 ? -1 : 1) * 0.19, 1.43, 0.03);
    }

    private static GloveGrip[] Gloves(JsonElement glove)
    {
        var wrist = V(glove.GetProperty("wrist"));
        var forearm = V(glove.GetProperty("forearm")).Normalized();
        return [new GloveGrip(wrist with { Z = -wrist.Z }, (forearm with { Z = -forearm.Z }).Normalized()), new GloveGrip(wrist, forearm)];
    }

    [Fact]
    public void A_climbers_tools_hold_draw_and_strike_as_todays()
    {
        foreach (var run in Json.GetProperty("climbers").EnumerateArray())
        {
            var own = run.GetProperty("own").GetBoolean();
            var gloves = run.GetProperty("gloves");
            var tools = new ClimberTools(own, Gloves(gloves.GetProperty("axe")), Gloves(gloves.GetProperty("tool")));
            var root = Affine.Compose(V(run.GetProperty("root").GetProperty("at")), Q(run.GetProperty("root").GetProperty("turn")), V3.One);
            var body = new Body([.. run.GetProperty("body").GetProperty("hands").EnumerateArray().Select(V)]);
            var script = run.GetProperty("script").EnumerateArray().ToList();
            var frames = run.GetProperty("frames").EnumerateArray().ToList();
            for (var frame = 0; frame < frames.Count; frame++)
            {
                var step = script.Last(one => one.GetProperty("from").GetInt32() <= frame);
                var aim = step.GetProperty("aim");
                if (step.GetProperty("from").GetInt32() == frame && aim.ValueKind != JsonValueKind.Null)
                {
                    tools.AimFor(aim[0].GetString() == "left" ? Hand.Left : Hand.Right, aim[1].GetDouble());
                }
                var picks = step.GetProperty("picks").EnumerateArray().Select(pick => new ToolPick(
                    new Point(pick.GetProperty("plane")[0].GetDouble(), pick.GetProperty("plane")[1].GetDouble()),
                    V(pick.GetProperty("at")),
                    V(pick.GetProperty("across")),
                    V(pick.GetProperty("into")),
                    pick.GetProperty("hand").GetString() == "left" ? Hand.Left : Hand.Right)).ToList();
                var holds = tools.Update(Frame, new ToolsFrame(picks, step.GetProperty("poor").GetBoolean(), 2, step.GetProperty("ready").GetBoolean()), root);
                var drawn = tools.Place(body, out var hidden);
                var want = frames[frame];
                var what = $"{(own ? "own" : "Pemba's")} frame {frame}";
                for (var side = 0; side < 2; side++)
                {
                    var hold = want.GetProperty("holds")[side];
                    Assert.Equal(hold.ValueKind == JsonValueKind.Null, holds[side] is null);
                    if (holds[side] is { } held)
                    {
                        Near(V(hold.GetProperty("at")), held.At, $"{what}: hold {side}");
                        var elbow = hold.GetProperty("elbow");
                        Assert.Equal(elbow.ValueKind == JsonValueKind.Null, held.Elbow is null);
                        if (held.Elbow is { } way)
                        {
                            Near(V(elbow), way, $"{what}: elbow {side}");
                        }
                        Near(hold.GetProperty("share").GetDouble(), held.Share ?? 1, $"{what}: share {side}");
                    }
                    Assert.Equal(want.GetProperty("hidden")[side].GetBoolean(), hidden[side]);
                    var mesh = want.GetProperty("meshes")[side];
                    Assert.Equal(mesh.GetProperty("shown").GetBoolean(), drawn[side].Shown);
                    if (drawn[side].Shown)
                    {
                        Near(V(mesh.GetProperty("at")), drawn[side].At, $"{what}: tool {side} at");
                        Near(Q(mesh.GetProperty("turn")), drawn[side].Turn, $"{what}: tool {side} turn");
                    }
                }
                Near(want.GetProperty("swinging").GetDouble(), tools.Swinging, $"{what}: swinging");
                Assert.Equal(want.GetProperty("axeOut").GetBoolean(), tools.AxeOut);
                var strikes = want.GetProperty("strikes").EnumerateArray().ToList();
                Assert.Equal(strikes.Count, tools.Strikes.Count);
                for (var index = 0; index < strikes.Count; index++)
                {
                    var (expected, actual) = (strikes[index], tools.Strikes[index]);
                    Assert.Equal(expected.GetProperty("struck").GetBoolean(), actual.Struck);
                    Assert.Equal(expected.GetProperty("poor").GetBoolean(), actual.Poor);
                    Near(V(expected.GetProperty("from")), actual.Blade.From, $"{what}: blade from");
                    Near(V(expected.GetProperty("point")), actual.Blade.Point, $"{what}: blade point");
                    Near(V(expected.GetProperty("flat")), actual.Blade.Flat, $"{what}: blade flat");
                }
            }
        }
    }

    [Fact]
    public void A_look_meets_the_ground_where_todays_does()
    {
        var aim = new IceAim(new TerrainGround(Ground()));
        var terrain = Ground();
        foreach (var case_ in Json.GetProperty("aims").EnumerateArray())
        {
            var eye = new Point(case_.GetProperty("eye")[0].GetDouble(), case_.GetProperty("eye")[1].GetDouble());
            var look = new Point(case_.GetProperty("look")[0].GetDouble(), case_.GetProperty("look")[1].GetDouble());
            var gazed = aim.Gaze(case_.GetProperty("near").GetDouble(), eye, look);
            var want = case_.GetProperty("gazed");
            Assert.Equal(want.ValueKind == JsonValueKind.Null, gazed is null);
            if (gazed is { } met)
            {
                // The look's numbers are kept to nine figures, so the point is to a few millionths.
                Assert.True(Math.Abs(want[0].GetDouble() - met.X) < 1e-5 && Math.Abs(want[1].GetDouble() - met.Y) < 1e-5, $"gaze {met} vs {want}");
                Assert.True(Math.Abs(want[2].GetDouble() - met.Along) < 1e-5 && Math.Abs(want[3].GetDouble() - met.Distance) < 1e-5, $"gaze {met} vs {want}");
            }
            Assert.Equal(case_.GetProperty("over").GetBoolean(), aim.Over(eye, look, terrain.Point(terrain.Corners[3])));
        }
    }

    /// <summary>The fixture's bites: sound up to 2.4 m over the feet, poor above (full stretch) and
    /// in a brittle band 1.9 to 2.1 m high, sound over the lip.</summary>
    private sealed class Ice(Terrain terrain, double feet) : IReachedIce
    {
        public Point Point(double along) => terrain.Point(along);

        public Bite? Bite(Point at)
        {
            var rise = at.Y - feet;
            if (rise < 0.85 || rise > 2.65)
            {
                return null;
            }
            if (at.Y > 3.55)
            {
                return Physics.Bite.Sound;
            }
            return rise > 2.4 || (at.Y > 1.9 && at.Y < 2.1) ? Physics.Bite.Poor : Physics.Bite.Sound;
        }
    }

    [Fact]
    public void A_pick_goes_as_high_up_the_face_as_todays_for_the_look()
    {
        var terrain = Ground();
        var face = Json.GetProperty("face");
        var reached = new ReachedFace(face.GetProperty("foot").GetDouble(), face.GetProperty("top").GetDouble());
        foreach (var case_ in Json.GetProperty("reaches").EnumerateArray())
        {
            var feet = case_.GetProperty("feet").GetDouble();
            var spot = new IceReach(new Ice(terrain, feet)).Spot(reached, feet, case_.GetProperty("pitch").GetDouble());
            var want = case_.GetProperty("spot");
            var what = $"feet {feet}, pitch {case_.GetProperty("pitch").GetDouble()}";
            Assert.Equal(want.ValueKind == JsonValueKind.Null, spot is null);
            if (spot is { } found)
            {
                Near(want.GetProperty("at")[0].GetDouble(), found.At.X, $"{what}: x");
                Near(want.GetProperty("at")[1].GetDouble(), found.At.Y, $"{what}: y");
                Near(want.GetProperty("along").GetDouble(), found.Along, $"{what}: along");
                Assert.Equal(want.GetProperty("bite").GetString(), found.Bite.ToString().ToLowerInvariant());
                Assert.Equal(want.GetProperty("over").GetBoolean(), found.Over);
            }
        }
    }

    [Fact]
    public void A_strike_jolts_the_eyes_as_todays()
    {
        var kick = new StrikeKick();
        var frames = Json.GetProperty("kicks").EnumerateArray().ToList();
        for (var frame = 0; frame < frames.Count; frame++)
        {
            if (frame == 0)
            {
                kick.Strike(false);
            }
            if (frame == 20)
            {
                kick.Strike(true);
            }
            kick.Advance(Frame);
            Near(frames[frame][0].GetDouble(), kick.Pitch, $"frame {frame}: pitch");
            Near(frames[frame][1].GetDouble(), kick.Roll, $"frame {frame}: roll");
            Near(frames[frame][2].GetDouble(), kick.Pushed, $"frame {frame}: push");
        }
    }

    [Fact]
    public void The_way_into_the_ice_and_each_hands_reach_are_todays()
    {
        var terrain = Ground();
        foreach (var case_ in Json.GetProperty("intos").EnumerateArray())
        {
            var x = case_.GetProperty("x").GetDouble();
            foreach (var point in case_.GetProperty("points").EnumerateArray())
            {
                var way = ClimberTools.IntoIce(terrain.Height, new Point(x, point[0].GetDouble()));
                // The point's height is kept to nine figures: near the ground's own it can fall either side.
                Near(point[1].GetDouble(), way.X, $"into at {x}: x");
                Near(point[2].GetDouble(), way.Y, $"into at {x}: y");
            }
        }
        foreach (var case_ in Json.GetProperty("handReach").EnumerateArray())
        {
            var aside = case_[0].GetDouble();
            Near(case_[1].GetDouble(), ClimberTools.Reach(Hand.Left, aside), $"left at {aside}");
            Near(case_[2].GetDouble(), ClimberTools.Reach(Hand.Right, aside), $"right at {aside}");
            Near(case_[3].GetDouble(), ClimberTools.Reach(null, aside), $"either at {aside}");
        }
    }

    [Fact]
    public void The_axe_in_the_hand_and_each_shaft_are_todays()
    {
        var models = Json.GetProperty("models");
        var axe = ToolModels.Axe(Climbers.Today.Gear);
        var recorded = models.GetProperty("axe");
        Assert.Equal(recorded.GetProperty("points").GetInt32(), axe.Count);
        Assert.Equal(recorded.GetProperty("triangles").GetInt32(), axe.Triangles);
        foreach (var name in new[] { "position", "normal", "aColor" })
        {
            var channel = axe[name == "position" ? Geometry.Position : name == "normal" ? Geometry.Normal : name];
            for (var item = 0; item < 3; item++)
            {
                var sum = 0.0;
                for (var point = 0; point < channel.Count; point++)
                {
                    sum += channel[point, item];
                }
                Assert.True(Math.Abs(recorded.GetProperty(name)[item].GetDouble() - sum) <= 1e-4, $"{name} {item}: today {recorded.GetProperty(name)[item]}, here {sum}");
            }
        }
        void Shaft(Shaft shaft, JsonElement today, string what)
        {
            Near(today[0].GetDouble(), shaft.Middle, $"{what}'s middle");
            Near(today[1].GetDouble(), shaft.Width, $"{what}'s width");
            Near(today[2].GetDouble(), shaft.Depth, $"{what}'s depth");
        }
        Shaft(ToolModels.ShaftOf(axe, ClimberTools.ShapeOf(ToolOf.Axe).Grip), models.GetProperty("axeShaft"), "the axe");
        var tool = Glb(Climbers.Today.Bytes("gear/ice-tool.glb"));
        Assert.Equal(models.GetProperty("toolPoints").GetInt32(), tool.Count);
        Shaft(ToolModels.ShaftOf(tool, ClimberTools.ShapeOf(ToolOf.Tool).Grip), models.GetProperty("toolShaft"), "the technical tool");
    }

    /// <summary>A GLB's first mesh: its places and its corners.</summary>
    private static Geometry Glb(byte[] file)
    {
        var length = BitConverter.ToInt32(file, 12);
        using var json = JsonDocument.Parse(file.AsMemory(20, length));
        var root = json.RootElement;
        var bin = 20 + length + 8;
        (int Offset, int Count) Read(int accessor)
        {
            var found = root.GetProperty("accessors")[accessor];
            var view = root.GetProperty("bufferViews")[found.GetProperty("bufferView").GetInt32()];
            var offset = view.TryGetProperty("byteOffset", out var at) ? at.GetInt32() : 0;
            offset += found.TryGetProperty("byteOffset", out var own) ? own.GetInt32() : 0;
            return (bin + offset, found.GetProperty("count").GetInt32());
        }
        var primitive = root.GetProperty("meshes")[0].GetProperty("primitives")[0];
        var (places, count) = Read(primitive.GetProperty("attributes").GetProperty("POSITION").GetInt32());
        var (corners, cornerCount) = Read(primitive.GetProperty("indices").GetInt32());
        var position = new float[count * 3];
        for (var at = 0; at < position.Length; at++)
        {
            position[at] = BitConverter.ToSingle(file, places + 4 * at);
        }
        var index = new int[cornerCount];
        for (var at = 0; at < index.Length; at++)
        {
            index[at] = BitConverter.ToUInt16(file, corners + 2 * at);
        }
        return new Geometry { Index = index }.Set(Geometry.Position, position, 3);
    }
}
