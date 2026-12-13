using System.Text.Json;
using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Climbers;

public class ClimberGaitTests
{
    private static readonly Dictionary<string, Func<double, double>> Grounds = new()
    {
        ["flat"] = _ => 0,
        ["slope"] = ahead => 0.12 * ahead + 0.03 * Math.Sin(3 * ahead),
        ["steps"] = ahead => ahead > 0.2 ? 0.25 : ahead < -0.3 ? -0.1 : 0,
    };

    private static readonly Dictionary<string, Func<double, double>> Sinks = new()
    {
        ["none"] = _ => 0,
        ["soft"] = ahead => 0.04 + 0.015 * Math.Sin(5 * ahead),
    };

    private static GaitMode Mode(string name) => Enum.Parse<GaitMode>(name, ignoreCase: true);

    private static Hold? Held(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }
        var elbow = element.GetProperty("elbow");
        return new Hold(Today.V(element.GetProperty("at")), elbow.ValueKind == JsonValueKind.Null ? null : Today.V(elbow), Today.Number(element.GetProperty("share")));
    }

    private static void Same(Stance expected, Stance actual, string what)
    {
        const double Within = 1e-6;
        Today.Near(expected.Hips, actual.Hips, Within, $"{what}: hips");
        Today.Near(expected.Lean, actual.Lean, Within, $"{what}: lean");
        Today.Near(expected.Twist, actual.Twist, Within, $"{what}: twist");
        for (var side = 0; side < 2; side++)
        {
            Today.Near(expected.Ankles[side], actual.Ankles[side], Within, $"{what}: ankle {side}");
            Today.Near(expected.Toes[side], actual.Toes[side], Within, $"{what}: toe {side}");
            Today.Near(expected.Wrists[side].At, actual.Wrists[side].At, Within, $"{what}: wrist {side}");
            Assert.Equal(expected.Wrists[side].Elbow is null, actual.Wrists[side].Elbow is null);
            if (expected.Wrists[side].Elbow is { } elbow)
            {
                Today.Near(elbow, actual.Wrists[side].Elbow!.Value, Within, $"{what}: elbow {side}");
            }
            Assert.Equal(expected.Wrists[side].Share is null, actual.Wrists[side].Share is null);
        }
        var phase = Math.Abs(expected.Phase - actual.Phase);
        Today.Near(0, Math.Min(phase, 1 - phase), Within, $"{what}: phase");
        Today.Near(expected.Pace, actual.Pace, Within, $"{what}: pace");
        Assert.Equal(expected.Knees is null, actual.Knees is null);
        if (expected.Knees is { } knees)
        {
            Today.Near(knees.Left, actual.Knees!.Value.Left, Within, $"{what}: left knee");
            Today.Near(knees.Right, actual.Knees!.Value.Right, Within, $"{what}: right knee");
        }
    }

    [Fact]
    public void EveryWayOfMovingStepsAsToday()
    {
        var scenarios = 0;
        foreach (var scenario in Today.Json.GetProperty("gait").EnumerateArray())
        {
            var name = scenario.GetProperty("name").GetString();
            var recorded = scenario.GetProperty("frames").EnumerateArray().ToDictionary(frame => frame.GetProperty("frame").GetInt32());
            var gait = new ClimberGait();
            var count = 0;
            var checkedFrames = 0;
            foreach (var leg in scenario.GetProperty("legs").EnumerateArray())
            {
                var mode = Mode(leg.GetProperty("mode").GetString()!);
                var speed = leg.GetProperty("speed").GetDouble();
                var ground = Grounds[leg.GetProperty("ground").GetString()!];
                var sink = leg.TryGetProperty("sink", out var sinkName) ? Sinks[sinkName.GetString()!] : null;
                var holdsJson = leg.GetProperty("holds");
                Pair<Hold?>? holds = holdsJson.ValueKind == JsonValueKind.Null ? null : new Pair<Hold?>(Held(holdsJson[0]), Held(holdsJson[1]));
                double? standing = leg.TryGetProperty("standing", out var stand) ? stand.GetDouble() : null;
                for (var frame = 0; frame < leg.GetProperty("frames").GetInt32(); frame++)
                {
                    var seconds = 1.0 / 60 + 0.004 * Math.Sin(count * 0.7);
                    var made = gait.Next(new GaitFrame(speed * seconds, seconds, mode, ground, sink, holds, standing));
                    if (recorded.TryGetValue(count, out var expected))
                    {
                        Same(ClimberRigTests.StanceOf(expected.GetProperty("stance")), made, $"{name}, frame {count}");
                        Assert.Equal(expected.GetProperty("landed").EnumerateArray().Select(foot => foot.GetInt32()), gait.Landed);
                        checkedFrames++;
                    }
                    else
                    {
                        Assert.Empty(gait.Landed);
                    }
                    count++;
                }
            }
            Assert.Equal(recorded.Count, checkedFrames);
            scenarios++;
        }
        Assert.Equal(5, scenarios);
    }
}
