using System;
using System.Numerics;

namespace Everest.Core.Kathmandu.Pigeons;

/// <summary>The bones that bend a pigeon. Those from <see cref="Near"/> on come twice, one side's
/// after the other's.</summary>
public static class Bone
{
    public const int Body = 0, Neck = 1, Necks = 6, Head = Neck + Necks, Tail = Head + 1, Rectrix = Tail + 1, Rectrices = 12, Near = Rectrix + Rectrices;
    // One side's, counted from Near.
    public const int Folded = 0, Arm = 1, Forearm = 2, Hand = 3, Primary = 4, Primaries = 10, Secondary = Primary + Primaries, Secondaries = 11,
        Tibia = Secondary + Secondaries, Tarsus = Tibia + 1, Toes = Tarsus + 1, Hallux = Toes + 1, Side = Hallux + 1;
    public const int Count = Near + 2 * Side;
}

/// <summary>The measures of a rock pigeon, in metres. Its own axes: x to its left, y up, z forward,
/// from the middle of a level body. A third of a metre from bill to tail, two thirds across the wings.</summary>
public static class Anatomy
{
    // The line from the rump through the neck to the bill, and how far the plumage stands off it:
    // forward, up, the ring's tilt in degrees, half the width, up to the back, down to the breast.
    private static readonly float[,] Trunk =
    {
        { -.112f, .0185f, -6, .0035f, .0025f, .003f }, { -.106f, .0175f, -6, .0125f, .0068f, .0095f }, { -.092f, .015f, -5, .0225f, .0135f, .018f }, { -.07f, .0095f, -4, .0345f, .0255f, .029f },
        { -.042f, .0035f, -3, .0445f, .0365f, .0395f }, { -.012f, 0, -1, .0495f, .042f, .0465f }, { .018f, .0005f, 3, .05f, .0425f, .0485f }, { .042f, .0045f, 12, .0475f, .04f, .0465f },
        { .061f, .0135f, 27, .042f, .0355f, .0415f }, { .076f, .0275f, 43, .035f, .0305f, .035f }, { .0865f, .0435f, 57, .0285f, .0255f, .029f }, { .0935f, .06f, 66, .0232f, .0212f, .024f },
        { .0985f, .076f, 71, .0193f, .018f, .0202f }, { .1025f, .0905f, 72, .0172f, .0164f, .018f }, { .106f, .1035f, 68, .0155f, .0154f, .0158f }, { .1098f, .1135f, 58, .0147f, .0152f, .0141f },
        { .1152f, .1215f, 38, .0145f, .015f, .0132f }, { .122f, .1262f, 17, .0141f, .0143f, .0128f }, { .129f, .1278f, 2, .0127f, .0125f, .012f }, { .1355f, .1272f, -9, .0104f, .0098f, .0099f },
        { .141f, .1257f, -14, .0072f, .0062f, .0068f }, { .1445f, .1246f, -15, .0052f, .0045f, .0049f }
    };
    public const int Rows = 22;
    /// <summary>The rows between which the neck bends. Behind them all is body, and ahead head.</summary>
    public const float NeckFrom = 7, NeckTo = 14;

    private static readonly float[][] Columns = Split();

    private static float[][] Split()
    {
        var columns = new float[6][];
        for (int c = 0; c < 6; c++)
        {
            columns[c] = new float[Rows];
            for (int r = 0; r < Rows; r++) columns[c][r] = Trunk[r, c];
        }
        return columns;
    }

    /// <summary>The middle of the ring at a row, its tilt, and its three radii.</summary>
    public static (Vector3 At, float Tilt, float Wide, float Back, float Front) Ring(float row) =>
        (new(0, Ease.Through(Columns[1], row), Ease.Through(Columns[0], row)), Ease.Through(Columns[2], row) * MathF.PI / 180,
            Ease.Through(Columns[3], row), Ease.Through(Columns[4], row), Ease.Through(Columns[5], row));

    /// <summary>The frame of a ring: z along the line, y to the bird's back.</summary>
    public static Frame RingFrame(float row)
    {
        var (at, tilt, _, _, _) = Ring(row);
        float c = MathF.Cos(tilt), s = MathF.Sin(tilt);
        return new(Vector3.UnitX, new(0, c, -s), new(0, s, c), at);
    }

    /// <summary>Where the head turns on the neck, level as in the table.</summary>
    public static readonly Vector3 HeadPivot = RingFrame(NeckTo).At;
    public static readonly Vector3 Eye = new(.0124f, .1292f, .1262f);
    public static readonly Vector3 BillRoot = new(0, .1243f, .1435f);
    /// <summary>The bill's tip, from the head's pivot.</summary>
    public static readonly Vector3 BillTip = new Vector3(0, .1205f, .1603f) - HeadPivot;

    public static readonly Vector3 TailRoot = new(0, .0172f, -.098f);
    public const float TailLength = .117f;

    public static readonly Vector3 Shoulder = new(.029f, .024f, .044f);
    public const float ArmLength = .045f, ForearmLength = .056f, HandLength = .058f;

    /// <summary>The knee is inside the plumage, so a leg shows two parts: drumstick and shank.</summary>
    public static readonly Vector3 Knee = new(.0225f, -.026f, .0085f);
    public const float TibiaLength = .057f, TarsusLength = .034f;
    /// <summary>From the ground to the foot's joint, the toes flat.</summary>
    public const float Sole = .0036f;
    /// <summary>From the ground to the middle of the body, standing.</summary>
    public const float Stand = .106f;

    /// <summary>How long a flight feather is, and how wide at its widest. Primaries count from the wrist out.</summary>
    public static (float Long, float Wide) Primary(int i)
    {
        ReadOnlySpan<float> reach = [.099f, .102f, .106f, .112f, .119f, .128f, .138f, .147f, .152f, .149f];
        return (reach[i], .0245f - .00085f * i);
    }

    public static (float Long, float Wide) Secondary(int i) => (i < 8 ? .097f - .0006f * i : .094f - .0095f * (i - 7), .0255f);

    /// <summary>The wing's joints in its own plane, x out and z forward, at a fold from 0 (spread) to 1 (shut).</summary>
    public static (Vector3 Elbow, Vector3 Wrist, Vector3 Tip, float Arm, float Fore, float Hand) Joints(float fold)
    {
        // Degrees the bones point back from straight out.
        float arm = Ease.Lerp(24, 80, fold), fore = Ease.Lerp(-20, -66, fold), hand = Ease.Lerp(11, 84, fold);
        var elbow = Out(arm) * ArmLength;
        var wrist = elbow + Out(fore) * ForearmLength;
        return (elbow, wrist, wrist + Out(hand) * HandLength, arm, fore, hand);
    }

    /// <summary>A way in the wing's plane, so many degrees back from straight out.</summary>
    public static Vector3 Out(float degrees)
    {
        float a = degrees * MathF.PI / 180;
        return new(MathF.Cos(a), 0, -MathF.Sin(a));
    }
}
