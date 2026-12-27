using System;
using System.Numerics;
using Everest.Core.Kathmandu.Pigeons;

namespace Everest.Core.Kathmandu.Birds;

/// <summary>The bones that bend a large bird. Those from <see cref="Near"/> on come twice, one side's after the other's.</summary>
public static class Limb
{
    public const int Body = 0, Neck = 1, Necks = 8, Head = Neck + Necks, Jaw = Head + 1, Tail = Jaw + 1, Rectrix = Tail + 1, Rectrices = 12, Near = Rectrix + Rectrices;
    // One side's, counted from Near.
    public const int Folded = 0, Arm = 1, Forearm = 2, Hand = 3, Primary = 4, Primaries = 10, Secondary = Primary + Primaries, Secondaries = 16,
        Tibia = Secondary + Secondaries, Tarsus = Tibia + 1, Toes = Tarsus + 1, Hallux = Toes + 1, Side = Hallux + 1;
    public const int Count = Near + 2 * Side;
}

/// <summary>The measures of one kind of bird, in metres. Its own axes: x to its left, y up, z forward, from the
/// middle of a level body.</summary>
public sealed class Fowl
{
    private readonly float[][] _columns = new float[6][];
    /// <summary>The line from the rump through the neck to the bill, and how far the plumage stands off it: forward, up,
    /// the ring's tilt in degrees, half the width, up to the back, down to the breast.</summary>
    private float[,] Trunk
    {
        init
        {
            Rows = value.GetLength(0);
            for (int c = 0; c < 6; c++)
            {
                _columns[c] = new float[Rows];
                for (int r = 0; r < Rows; r++) _columns[c][r] = value[r, c];
            }
        }
    }
    public int Rows { get; private init; }
    /// <summary>The rows between which the neck bends. Behind them all is body, and ahead head.</summary>
    public const float NeckFrom = 7, NeckTo = 14;

    /// <summary>The eye's middle and radius, and which way it looks.</summary>
    public Vector3 Eye { get; private init; }
    public float EyeSize { get; private init; }
    public Vector3 EyeWay { get; private init; }
    /// <summary>The two halves of the bill along their length: the middle, half the width, half the height.</summary>
    public (Vector3 At, float Wide, float High)[] Upper { get; private init; } = [];
    public (Vector3 At, float Wide, float High)[] Lower { get; private init; } = [];
    public Vector3 Hinge { get; private init; }
    public bool Hooked { get; private init; }

    public Vector3 TailRoot { get; private init; }
    /// <summary>The tail feathers of one side from the middle out, and how wide one is.</summary>
    public float[] Tail { get; private init; } = [];
    public float TailWide { get; private init; }

    public Vector3 Shoulder { get; private init; }
    public float Arm { get; private init; }
    public float Forearm { get; private init; }
    public float Hand { get; private init; }
    /// <summary>The flight feathers of the hand, from the wrist out, and those of the arm, from the wrist in.</summary>
    public float[] Primary { get; private init; } = [];
    public float Secondary { get; private init; }
    public float PrimaryWide { get; private init; }
    public float SecondaryWide { get; private init; }
    /// <summary>How much narrower the ends of the outer primaries are, so that they stand apart like fingers.</summary>
    public float Fingers { get; private init; }
    /// <summary>Degrees the innermost and the outermost primary point back from the spread hand.</summary>
    public float FanIn { get; private init; } = 74;
    public float FanOut { get; private init; } = 9;
    /// <summary>The tilt of the plane in which the wings beat.</summary>
    public float Plane { get; private init; }
    /// <summary>How thick the arm is at the shoulder.</summary>
    public float Flesh { get; private init; }

    /// <summary>The shut wing in side view: how far back, its lower and upper edge, how far out.</summary>
    public float[] Back { get; private init; } = [];
    public float[] Low { get; private init; } = [];
    public float[] High { get; private init; } = [];
    public float[] Off { get; private init; } = [];

    public Vector3 Knee { get; private init; }
    public float Tibia { get; private init; }
    public float Tarsus { get; private init; }
    /// <summary>How stout the feathered thigh and the bare shank are.</summary>
    public float Thigh { get; private init; }
    public float Shank { get; private init; }
    public float Toe { get; private init; }
    public bool Webbed { get; private init; }
    /// <summary>From the ground to the foot's joint, the toes flat.</summary>
    public float Sole { get; private init; }
    /// <summary>From the ground to the middle of the body, standing.</summary>
    public float Stand { get; private init; }

    /// <summary>The middle of the ring at a row, its tilt, and its three radii.</summary>
    public (Vector3 At, float Tilt, float Wide, float Back, float Front) Ring(float row) =>
        (new(0, Ease.Through(_columns[1], row), Ease.Through(_columns[0], row)), Ease.Through(_columns[2], row) * MathF.PI / 180,
            Math.Max(0, Ease.Through(_columns[3], row)), Math.Max(0, Ease.Through(_columns[4], row)), Math.Max(0, Ease.Through(_columns[5], row)));

    /// <summary>The frame of a ring: z along the line, y to the bird's back.</summary>
    public Frame RingFrame(float row)
    {
        var (at, tilt, _, _, _) = Ring(row);
        float c = MathF.Cos(tilt), s = MathF.Sin(tilt);
        return new(Vector3.UnitX, new(0, c, -s), new(0, s, c), at);
    }

    /// <summary>Where the head turns on the neck, level as in the table, and the bill's tip from there.</summary>
    public Vector3 HeadPivot => RingFrame(NeckTo).At;
    public Vector3 BillTip => Upper[^1].At - HeadPivot;
    /// <summary>From wing tip to wing tip.</summary>
    public float Span
    {
        get
        {
            float hand = Joints(0).Tip.X;
            float far = 0;
            for (int i = 0; i < Limb.Primaries; i++) far = Math.Max(far, hand * .9f + Primary[i] * MathF.Cos((11 + FanAt(i)) * MathF.PI / 180));
            return 2 * (Shoulder.X + far);
        }
    }

    /// <summary>How far primary i points back from the spread hand, in degrees.</summary>
    public float FanAt(int i) => Ease.Lerp(FanIn, FanOut, MathF.Pow(i / (Limb.Primaries - 1f), .86f));

    /// <summary>The wing's joints in its own plane, x out and z forward, at a fold from 0 (spread) to 1 (shut).</summary>
    public (Vector3 Elbow, Vector3 Wrist, Vector3 Tip, float Arm, float Fore, float Hand) Joints(float fold)
    {
        // Degrees the bones point back from straight out.
        float arm = Ease.Lerp(24, 80, fold), fore = Ease.Lerp(-20, -66, fold), hand = Ease.Lerp(11, 84, fold);
        var elbow = Anatomy.Out(arm) * Arm;
        var wrist = elbow + Anatomy.Out(fore) * Forearm;
        return (elbow, wrist, wrist + Anatomy.Out(hand) * Hand, arm, fore, hand);
    }

    /// <summary>A ruddy shelduck, as big as a small goose: 65 cm long, 1.2 m across the wings, 1.3 kg.</summary>
    public static readonly Fowl Shelduck = new()
    {
        Trunk = new[,]
        {
            { -.208f, .030f, -9, .006f, .005f, .006f }, { -.194f, .028f, -9, .025f, .014f, .020f }, { -.166f, .021f, -7, .045f, .028f, .038f }, { -.126f, .012f, -4, .062f, .046f, .057f },
            { -.075f, .004f, -2, .0745f, .060f, .071f }, { -.020f, 0, 0, .0795f, .066f, .077f }, { .035f, .001f, 4, .078f, .065f, .078f }, { .080f, .009f, 14, .070f, .059f, .073f },
            { .112f, .026f, 32, .0575f, .050f, .063f }, { .131f, .048f, 50, .0455f, .041f, .051f }, { .1425f, .071f, 64, .0372f, .0350f, .0415f }, { .1490f, .093f, 72, .0322f, .0310f, .0355f },
            { .1530f, .113f, 73, .0290f, .0285f, .0315f }, { .1580f, .131f, 66, .0272f, .0275f, .0285f }, { .1655f, .1465f, 50, .0268f, .0282f, .0262f }, { .1765f, .1590f, 28, .0272f, .0290f, .0252f },
            { .1895f, .1655f, 8, .0268f, .0272f, .0246f }, { .2030f, .1668f, -6, .0250f, .0232f, .0230f }, { .2155f, .1645f, -16, .0212f, .0182f, .0200f }, { .2255f, .1612f, -20, .0160f, .0136f, .0158f },
            { .2325f, .1585f, -20, .0122f, .0100f, .0122f }
        },
        Eye = new(.0232f, .1712f, .2090f), EyeSize = .0052f, EyeWay = new(1, .05f, .24f),
        Upper =
        [
            (new(0, .1592f, .2290f), .0125f, .0112f), (new(0, .1562f, .2380f), .0112f, .0086f), (new(0, .1518f, .2480f), .0102f, .0060f), (new(0, .1480f, .2570f), .0102f, .0043f),
            (new(0, .1452f, .2645f), .0098f, .0033f), (new(0, .1434f, .2700f), .0075f, .0028f), (new(0, .1418f, .2730f), .0032f, .0023f), (new(0, .1408f, .2740f), .0008f, .0008f)
        ],
        Lower =
        [
            (new(0, .1512f, .2215f), .0096f, .0040f), (new(0, .1486f, .2350f), .0092f, .0032f), (new(0, .1460f, .2480f), .0088f, .0024f), (new(0, .1433f, .2610f), .0084f, .0018f),
            (new(0, .1417f, .2680f), .0058f, .0014f), (new(0, .1411f, .2705f), .0010f, .0006f)
        ],
        Hinge = new(0, .1500f, .2200f),
        TailRoot = new(0, .026f, -.182f), Tail = [.124f, .124f, .122f, .118f, .112f, .104f], TailWide = .031f,
        Shoulder = new(.046f, .038f, .070f), Arm = .115f, Forearm = .106f, Hand = .078f,
        Primary = [.150f, .156f, .165f, .177f, .191f, .206f, .219f, .228f, .231f, .222f], Secondary = .138f, PrimaryWide = .037f, SecondaryWide = .038f, Fingers = .16f,
        Plane = .42f, Flesh = .0165f,
        Back = [.104f, .084f, .046f, -.008f, -.064f, -.120f, -.176f, -.228f, -.266f], Low = [.018f, .002f, -.007f, -.007f, .000f, .011f, .023f, .034f, .040f],
        High = [.030f, .050f, .064f, .070f, .068f, .062f, .056f, .051f, .048f], Off = [.060f, .076f, .0855f, .0870f, .0790f, .0630f, .0425f, .0245f, .0165f],
        Knee = new(.040f, -.046f, -.004f), Tibia = .078f, Tarsus = .058f, Thigh = 1.55f, Shank = 1.7f, Toe = .056f, Webbed = true, Sole = .0055f, Stand = .168f
    };

    /// <summary>A black kite: 58 cm long with its forked tail, 1.4 m across the wings, 0.8 kg.</summary>
    public static readonly Fowl Kite = new()
    {
        Trunk = new[,]
        {
            { -.137f, .018f, -6, .005f, .004f, .005f }, { -.126f, .017f, -6, .019f, .012f, .016f }, { -.104f, .013f, -5, .032f, .022f, .029f }, { -.072f, .007f, -3, .0445f, .034f, .041f },
            { -.034f, .002f, -1, .0535f, .043f, .051f }, { .004f, 0, 1, .0570f, .046f, .054f }, { .042f, .002f, 6, .0545f, .045f, .053f }, { .070f, .009f, 15, .0485f, .041f, .049f },
            { .091f, .021f, 27, .0425f, .037f, .043f }, { .107f, .035f, 38, .0370f, .033f, .0372f }, { .119f, .049f, 44, .0332f, .030f, .0325f }, { .129f, .061f, 43, .0304f, .028f, .0290f },
            { .1385f, .0710f, 37, .0284f, .0266f, .0266f }, { .1485f, .0785f, 26, .0272f, .0255f, .0250f }, { .1595f, .0830f, 13, .0266f, .0230f, .0240f }, { .1715f, .0850f, 4, .0260f, .0212f, .0230f },
            { .1835f, .0855f, -2, .0243f, .0190f, .0214f }, { .1945f, .0846f, -7, .0208f, .0163f, .0188f }, { .2035f, .0830f, -10, .0160f, .0140f, .0155f }, { .2105f, .0814f, -11, .0120f, .0110f, .0122f },
            { .2150f, .0803f, -12, .0092f, .0090f, .0096f }
        },
        Eye = new(.0214f, .0880f, .1900f), EyeSize = .0051f, EyeWay = new(1, .02f, .34f),
        Upper =
        [
            (new(0, .0812f, .2110f), .0086f, .0080f), (new(0, .0810f, .2175f), .0072f, .0072f), (new(0, .0803f, .2235f), .0060f, .0066f), (new(0, .0786f, .2293f), .0047f, .0060f),
            (new(0, .0752f, .2340f), .0033f, .0049f), (new(0, .0704f, .2364f), .0020f, .0034f), (new(0, .0656f, .2366f), .0009f, .0018f), (new(0, .0632f, .2360f), .0002f, .0003f)
        ],
        Lower = [(new(0, .0738f, .2060f), .0074f, .0032f), (new(0, .0736f, .2150f), .0062f, .0028f), (new(0, .0733f, .2240f), .0044f, .0023f), (new(0, .0732f, .2300f), .0018f, .0014f), (new(0, .0733f, .2316f), .0004f, .0004f)],
        Hinge = new(0, .0760f, .2030f), Hooked = true,
        TailRoot = new(0, .0165f, -.112f), Tail = [.262f, .264f, .268f, .275f, .285f, .298f], TailWide = .042f,
        Shoulder = new(.037f, .024f, .058f), Arm = .118f, Forearm = .142f, Hand = .088f,
        Primary = [.196f, .205f, .219f, .240f, .268f, .300f, .328f, .336f, .312f, .246f], Secondary = .180f, PrimaryWide = .046f, SecondaryWide = .045f, Fingers = .46f,
        FanIn = 76, FanOut = 0, Plane = .30f, Flesh = .0150f,
        Back = [.088f, .070f, .036f, -.012f, -.068f, -.134f, -.204f, -.272f, -.336f], Low = [.000f, -.018f, -.027f, -.025f, -.015f, -.003f, .007f, .013f, .015f],
        High = [.019f, .037f, .048f, .050f, .047f, .040f, .033f, .027f, .022f], Off = [.0420f, .0550f, .0625f, .0630f, .0565f, .0440f, .0310f, .0210f, .0160f],
        Knee = new(.030f, -.030f, .006f), Tibia = .082f, Tarsus = .050f, Thigh = 1.62f, Shank = 1.75f, Toe = .036f, Sole = .0055f, Stand = .118f
    };
}
