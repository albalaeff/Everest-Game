using Godot;
using static System.MathF;

namespace Everest.Kathmandu.Police;

/// <summary>What a traffic policeman's arms do, as he would describe it: out from his side, up and ahead.
/// One description serves both arms. An arm that speaks to a street goes round him by ``round``: 0 is straight
/// ahead, a quarter turn is out to the side.</summary>
internal static class Poses
{
    private static Vector3 To(int side, Vector3 v) => new(side == PoliceBody.Right ? -v.X : v.X, v.Y, v.Z);

    private static Vector3 Round(float round, float up = 0) => new(Sin(round), up, Cos(round));

    /// <summary>An arm by where it points, where the elbow would shut to and which way the palm looks before the wrist bends.</summary>
    internal static ArmPose Arm(int side, Vector3 along, Vector3 shut, float elbow, Vector3 palm, float back = 0, float across = 0, float curl = .12f, float first = 0, float spread = .03f, float thumb = .1f)
    {
        var upper = PoliceBody.Aim(To(side, along), To(side, shut));
        return new() { Upper = upper, Elbow = elbow, Turn = PoliceBody.Facing(side, upper, elbow, To(side, palm)), Back = back, Side = across, Curl = curl, First = first, Spread = spread, Thumb = thumb };
    }

    /// <summary>Hanging, the hand half shut as a hand is when nobody thinks of it.</summary>
    internal static ArmPose Hang(int side) => Arm(side, new(.12f, -1, -.05f), new(-.16f, 0, 1), .26f, new(-1, 0, -.42f), .05f, -.05f, .38f, -.08f, .01f, .34f);

    /// <summary>The flat of the hand to the drivers of a street. ``push`` is how far the arm is pushed out at them.</summary>
    internal static ArmPose Halt(int side, float round, float push = 1) => Arm(side, Round(round, .10f), Round(round - PI / 2) * .6f + Vector3.Up * Mathf.Lerp(1, .5f, Min(1, Abs(round) / 1.5f)),
        Mathf.Lerp(.62f, .09f, push), new(-.10f, -1, 0), Mathf.Lerp(1.12f, 1.30f, push), .03f, .05f, 0, .05f, .14f);

    /// <summary>At one driver, with the arm and the first finger.</summary>
    internal static ArmPose Point(int side, float round) => Arm(side, Round(round, .03f), Round(round - PI / 2) * .6f + Vector3.Up,
        .20f, Round(round - PI / 2) * .8f + Vector3.Down, .04f, 0, 1.25f, -1.20f, 0, .95f);

    /// <summary>Come: the arm stays out, and the forearm goes up and over with the palm to himself. ``wrist`` and
    /// ``fingers`` follow the forearm, a little later than it.</summary>
    internal static ArmPose Come(int side, float round, float over, float wrist, float fingers)
    {
        var inward = Round(round - PI / 2);
        float wide = round + .22f * Cos(round);
        return Arm(side, Round(wide, -.14f + .10f * over), Vector3.Up + inward * .30f, Mathf.Lerp(.30f, 1.86f, over),
            (inward * .7f + Vector3.Up * .75f).Lerp(inward * .35f - Round(round), over), Mathf.Lerp(.34f, -.52f, wrist), 0, Mathf.Lerp(.08f, .46f, fingers), -.04f, .03f, .22f);
    }

    /// <summary>Behind the back, the left hand round the right wrist.</summary>
    internal static ArmPose Behind(int side) => side == PoliceBody.Right
        ? Arm(side, new(.30f, -1, -.50f), new(-1, -.15f, -.16f), 1.22f, new(0, .1f, -1), .05f, 0, .85f, 0, 0, .7f)
        : Arm(side, new(.30f, -1, -.56f), new(-1, -.05f, -.22f), 1.30f, new(0, -.2f, 1), .02f, 0, 1.0f, 0, 0, .8f);

    /// <summary>A thumb behind the belt.</summary>
    internal static ArmPose Belt(int side) => Arm(side, new(.44f, -1, -.30f), new(-.80f, .12f, 1), 1.42f, new(-1, -.25f, -.3f), -.32f, -.22f, .75f, -.05f, .02f, .02f);

    /// <summary>Both hands before him, one over the other.</summary>
    internal static ArmPose Folded(int side) => side == PoliceBody.Right
        ? Arm(side, new(.15f, -1, .06f), new(-.92f, .05f, .60f), .98f, new(-.25f, .1f, -1), -.05f, -.12f, .60f, 0, .01f, .40f)
        : Arm(side, new(.15f, -1, .20f), new(-.90f, .05f, .62f), 1.02f, new(-.2f, 0, -1), .02f, -.12f, .72f, 0, .01f, .40f);
}
