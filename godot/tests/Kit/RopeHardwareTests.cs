using Everest.Core.Climbers;
using Everest.Core.Kit;
using Xunit;
using static Everest.Tests.Kit.KitRecorded;

namespace Everest.Tests.Kit;

/// <summary>The rope's hardware as today's game builds it, point for point.</summary>
public class RopeHardwareTests
{
    private static System.Text.Json.JsonElement Hardware(string name) => Json.GetProperty("hardware").GetProperty(name);

    [Fact]
    public void The_picket_and_the_ice_screw_are_today_s() 
    {
        Same(Hardware("picket"), RopeHardware.Picket().Build(), "picket");
        Same(Hardware("screw"), RopeHardware.IceScrew().Build(), "screw");
    }

    [Fact]
    public void A_sling_is_today_s()
    {
        Same(Hardware("sling"), RopeHardware.Sling(new V3(0.1, 0.2, -0.3), new V3(0.14, 0.21, -0.34)), "sling");
        Same(Hardware("upright"), RopeHardware.Sling(V3.Zero, new V3(0, 0.1, 0)), "upright");
    }

    [Fact]
    public void The_carabiners_are_today_s()
    {
        Same(Hardware("carabiner"), RopeHardware.Carabiner().Build(), "carabiner");
        Same(Hardware("coarse"), RopeHardware.Carabiner(false).Build(), "coarse");
        Same(Hardware("hanging"), RopeHardware.Carabiner(true, 0.6, 0xb9c2cf, 0x9aa3ae).Build(), "hanging");
        var (body, gate) = RopeHardware.CarabinerParts();
        Same(Hardware("body"), body.Build(), "body");
        Same(Hardware("gate"), gate.Build(), "gate");
    }

    [Fact]
    public void The_cast_parts_are_today_s()
    {
        Same(Hardware("eight"), RopeHardware.FigureEight().Build(), "eight");
        Same(Hardware("jumar"), RopeHardware.Jumar().Build(), "jumar");
    }

    [Fact]
    public void The_knot_s_line_is_today_s()
    {
        foreach (var (name, line) in new[] { ("knot", RopeHardware.EightKnot(0.05, 30)), ("knotFine", RopeHardware.EightKnot(0.07)) })
        {
            var expected = Hardware(name).EnumerateArray().Select(V).ToList();
            Assert.Equal(expected.Count, line.Count);
            for (var at = 0; at < line.Count; at += 1)
            {
                Assert.True(expected[at].DistanceTo(line[at]) < 1e-15, $"{name} {at}: today {expected[at]}, here {line[at]}");
            }
        }
    }

    [Fact]
    public void A_frame_is_today_s()
    {
        foreach (var frame in Hardware("frames").EnumerateArray())
        {
            var made = RopeHardware.Framed(V(frame.GetProperty("at")), V(frame.GetProperty("up")), V(frame.GetProperty("toward")));
            var m = frame.GetProperty("matrix").EnumerateArray().Select(value => value.GetDouble()).ToArray();
            double[] here = [made.Ax.X, made.Ax.Y, made.Ax.Z, 0, made.Ay.X, made.Ay.Y, made.Ay.Z, 0, made.Az.X, made.Az.Y, made.Az.Z, 0, made.Origin.X, made.Origin.Y, made.Origin.Z, 1];
            for (var at = 0; at < 16; at += 1)
            {
                Assert.True(Math.Abs(m[at] - here[at]) < 1e-15, $"frame element {at}: today {m[at]:R}, here {here[at]:R}");
            }
        }
    }
}
