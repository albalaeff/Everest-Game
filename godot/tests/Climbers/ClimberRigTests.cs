using System.Text.Json;
using Everest.Core.Climbers;
using Xunit;

namespace Everest.Tests.Climbers;

public class ClimberRigTests
{
    private static void Same(JsonElement recorded, ClimberRig rig, string what)
    {
        var places = recorded.GetProperty("places");
        var turns = recorded.GetProperty("turns");
        Assert.Equal(ClimberRig.Count, places.GetArrayLength());
        for (var bone = 0; bone < ClimberRig.Count; bone++)
        {
            Today.Near(Today.V(places[bone]), rig.Places[bone], 1e-6, $"{what}, {ClimberRig.Names[bone]}'s place");
            Today.Near(Today.Q(turns[bone]), rig.Turns[bone], 1e-9, $"{what}, {ClimberRig.Names[bone]}'s turn");
        }
    }

    private static V3 Reach(JsonElement element) => Today.V(element);

    private static Hold Held(JsonElement element) => new(
        Today.V(element.GetProperty("at")),
        element.GetProperty("elbow").ValueKind == JsonValueKind.Null ? null : Today.V(element.GetProperty("elbow")),
        Today.Number(element.GetProperty("share")));

    internal static Stance StanceOf(JsonElement element)
    {
        var knees = element.GetProperty("knees");
        return new Stance(
            Reach(element.GetProperty("hips")),
            element.GetProperty("lean").GetDouble(),
            element.GetProperty("twist").GetDouble(),
            new Pair<V3>(Reach(element.GetProperty("ankles")[0]), Reach(element.GetProperty("ankles")[1])),
            new Pair<double>(element.GetProperty("toes")[0].GetDouble(), element.GetProperty("toes")[1].GetDouble()),
            new Pair<Hold>(Held(element.GetProperty("wrists")[0]), Held(element.GetProperty("wrists")[1])),
            element.GetProperty("phase").GetDouble(),
            element.GetProperty("pace").GetDouble(),
            knees.ValueKind == JsonValueKind.Null ? null : new Pair<V3>(Reach(knees[0]), Reach(knees[1])));
    }

    [Fact]
    public void TheRestPoseIsTodays()
    {
        var rig = Today.Json.GetProperty("rig");
        Same(rig.GetProperty("rest"), ClimberRig.Rest(), "rest");
        var still = new ClimberRig();
        still.Pose(ClimberRig.RestStance);
        Same(rig.GetProperty("still"), still, "the rest stance posed");
    }

    [Fact]
    public void EveryPoseIsTodays()
    {
        var index = 0;
        foreach (var pose in Today.Json.GetProperty("rig").GetProperty("poses").EnumerateArray())
        {
            var bearing = pose.GetProperty("bearing");
            var look = bearing.GetProperty("look");
            var rig = new ClimberRig();
            rig.Pose(
                StanceOf(pose.GetProperty("stance")),
                new Bearing(
                    bearing.GetProperty("breath").GetDouble(),
                    look.ValueKind == JsonValueKind.Null
                        ? null
                        : new Gaze(look.GetProperty("yaw").GetDouble(), look.GetProperty("pitch").GetDouble(), look.GetProperty("roll").GetDouble()),
                    bearing.GetProperty("sag").GetDouble(),
                    new Pair<double>(bearing.GetProperty("grips")[0].GetDouble(), bearing.GetProperty("grips")[1].GetDouble())));
            Same(pose, rig, $"pose {index}");
            foreach (var eyes in pose.GetProperty("eyes").EnumerateArray())
            {
                var yaw = eyes.GetProperty("yaw").GetDouble();
                var pitch = eyes.GetProperty("pitch").GetDouble();
                Today.Near(Today.V(eyes.GetProperty("at")), rig.Eyes(yaw, pitch), 1e-6, $"pose {index}'s eyes at {yaw}, {pitch}");
            }
            index++;
        }
        Assert.Equal(14, index);
    }

    [Fact]
    public void LeftAndRightMirrorEachOtherAtRest()
    {
        var rest = ClimberRig.Rest();
        foreach (var (left, right) in new[] { (ClimberRig.UpperArmL, ClimberRig.UpperArmR), (ClimberRig.HandL, ClimberRig.HandR), (ClimberRig.FootL, ClimberRig.FootR) })
        {
            var a = rest.Places[left];
            var b = rest.Places[right];
            Today.Near(new V3(-a.X, a.Y, a.Z), b, 1e-9, $"{ClimberRig.Names[left]} and {ClimberRig.Names[right]}");
        }
    }
}
