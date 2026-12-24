using Godot;

namespace Everest.Kathmandu.Police;

/// <summary>What a traffic policeman's arms do, as he would describe it: out from his side, up and ahead.
/// One description serves both arms.</summary>
internal static class Poses
{
    private static Vector3 To(int side, Vector3 v) => new(side == PoliceBody.Right ? -v.X : v.X, v.Y, v.Z);

    /// <summary>An arm by where it points, where the elbow would shut to and which way the palm looks before the wrist bends.</summary>
    internal static ArmPose Arm(int side, Vector3 along, Vector3 shut, float elbow, Vector3 palm, float back = 0, float across = 0, float curl = .12f, float first = 0, float spread = .03f, float thumb = .1f)
    {
        var upper = PoliceBody.Aim(To(side, along), To(side, shut));
        return new() { Upper = upper, Elbow = elbow, Turn = PoliceBody.Facing(side, upper, elbow, To(side, palm)), Back = back, Side = across, Curl = curl, First = first, Spread = spread, Thumb = thumb };
    }

    /// <summary>Hanging, the hand half shut as a hand is when nobody thinks of it.</summary>
    internal static ArmPose Hang(int side) => Arm(side, new(.13f, -1, -.03f), new(-.18f, 0, 1), .24f, new(-1, 0, -.42f), .06f, -.05f, .36f, -.08f, .01f, .32f);

    /// <summary>The flat of the hand to whoever comes from the front.</summary>
    internal static ArmPose Halt(int side) => Arm(side, new(.10f, .10f, 1), new(-.45f, 1, 0), .10f, new(-.12f, -1, 0), 1.32f, .04f, .05f, 0, .05f, .12f);

    /// <summary>The same to one side, the arm straight out.</summary>
    internal static ArmPose HaltAside(int side) => Arm(side, new(1, .06f, .16f), new(0, .5f, 1), .08f, new(0, -1, .05f), 1.34f, 0, .05f, 0, .05f, .12f);

    /// <summary>High overhead for everybody.</summary>
    internal static ArmPose HaltAll(int side) => Arm(side, new(.34f, 1, .22f), new(-.5f, .1f, .5f), .22f, new(-.1f, 0, 1), .12f, 0, .04f, 0, .06f, .1f);

    /// <summary>At one driver, with the arm and the first finger.</summary>
    internal static ArmPose Point(int side, Vector3 at) => Arm(side, at, new(-.3f, 1, .1f), .10f, new(-.5f, -1, 0), .02f, 0, 1.28f, -1.25f, 0, .95f);

    /// <summary>Come: the arm is out, and the forearm goes up and over with the palm to himself.</summary>
    internal static ArmPose Come(int side, float over) => Arm(side, new(1, -.10f + .10f * over, .38f), new(-.12f, 1, .45f), Mathf.Lerp(.28f, 2.05f, over), new(-1, .55f, .1f), Mathf.Lerp(.22f, -.5f, over), 0, Mathf.Lerp(.10f, .34f, over), 0, .03f, .16f);

    /// <summary>Behind the back, one hand in the other.</summary>
    internal static ArmPose Behind(int side) => Arm(side, new(.36f, -1, -.52f), new(-1, -.2f, -.12f), side == PoliceBody.Right ? 1.02f : 1.12f, new(0, .1f, -1), -.12f, 0, side == PoliceBody.Right ? .75f : .30f, 0, 0, .4f);

    /// <summary>A thumb in the belt.</summary>
    internal static ArmPose Belt(int side) => Arm(side, new(.52f, -1, -.30f), new(-.75f, .1f, 1), 1.42f, new(-1, -.2f, -.4f), -.18f, -.2f, .62f, 0, .02f, .1f);
}
