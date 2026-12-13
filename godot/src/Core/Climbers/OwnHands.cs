using System;

namespace Everest.Core.Climbers;

/// <summary>A hand of the player's own: its glove and the suit's cuff, in a frame of their own, and
/// how that frame sits in the figure's hand's (<see cref="FigurePose.HandFrame"/>).</summary>
public sealed record WornHand(Geometry Glove, Geometry Cuff, Affine Fit);

/// <summary>How a hand of the player's own is drawn this frame: at all (the figure's own hand isn't
/// hidden for another glove's), closed or open, and where its frame is in the figure's.</summary>
public readonly record struct HandShown(bool Shown, bool Closed, Affine Frame);

/// <summary>
/// The player's own hands as they see them, looking down at their work (#365, today's
/// <c>OwnHands</c>): the scanned hand in its liner glove (<see cref="HandScan"/>), the suit's cuff on
/// its wrist, wherever a hand of the figure's own would be drawn. Open as a hand hangs or reaches,
/// its fingers curled a little, more towards the little finger, and drawn together; closed, as the
/// figure's hand grips, round a bar across the palm where the figure's fist has a rung or the rope
/// go through it (<see cref="FigurePose.Fist"/>), as round a tool's shaft (<see cref="ToolHands"/>),
/// the forearm straight back from it. Each worked out once, the left mirrored from the right, and
/// set each frame in the figure's hand's frame, the figure's own hand hidden.
/// </summary>
public sealed class OwnHands
{
    /// <summary>How far the figure's hand grips before ours is drawn closed.</summary>
    public const double ClosedFrom = 0.85;

    /// <summary>How bent each finger's joints are in a hand that hangs, radians from straight: its
    /// knuckle, its middle joint and its last, more towards the little finger.</summary>
    private static readonly (string Finger, double Knuckle, double Joint, double Last)[] Curl =
    [
        ("index", 0.3, 0.75, 0.25),
        ("middle", 0.35, 0.85, 0.3),
        ("ring", 0.45, 0.9, 0.32),
        ("pinky", 0.55, 0.95, 0.35),
    ];

    /// <summary>How bent the thumb's two outer joints are in a hand that hangs, radians from straight.</summary>
    private static readonly (double Second, double Third) ThumbCurl = (0.15, 0.3);

    /// <summary>How far the fingers are drawn together from their spread as the scan rests.</summary>
    private const double Gather = 0.5;

    /// <summary>What a closed hand closes round, in metres: a rung, or the rope with the glove's
    /// fingers round it, across the palm.</summary>
    private static readonly Shaft Bar = new(0, 0.026, 0.026);

    /// <summary>How a hand closes round a bar across its palm: as round a tool's shaft, but the
    /// knuckles along it and the forearm straight back from it.</summary>
    private static readonly ShaftHold Round = ToolHands.Hold with { Slant = 0.12, Elbow = new(1, 0.05, 0.12) };

    /// <summary>The way along a bar in its own frame (<see cref="ToolHands"/>').</summary>
    private static readonly V3 AlongBar = new(0, 1, 0);

    /// <summary>How far down the hand from the figure's wrist an open glove's is: the figure's
    /// sleeve reaches over its wrist.</summary>
    private const double Tuck = 0.035;

    /// <summary>How much of the suit's sleeve goes up the forearm from an open glove's cuff.</summary>
    private const double Sleeve = 0.07;

    /// <summary>The hands as the scan makes them: open, the left and the right, then closed.</summary>
    public OwnHands(HandScan scan)
    {
        // Open: the scan's hand, curled a little more as a hand hangs, in its own frame, its wrist
        // at the middle; the left mirrored across its thumb's way.
        var rig = new HandRig(scan.Geometry, scan.Bones);
        var middle = rig.Splay("middle");
        foreach (var (finger, knuckle, joint, last) in Curl)
        {
            var spread = -(rig.Splay(finger) - middle) * Gather;
            rig.Bend($"{finger}1", knuckle - rig.RestBend($"{finger}1"), spread);
            rig.Bend($"{finger}2", joint - rig.RestBend($"{finger}2"));
            rig.Bend($"{finger}3", last - rig.RestBend($"{finger}3"));
        }
        rig.Bend("thumb2", ThumbCurl.Second - rig.RestBend("thumb2"));
        rig.Bend("thumb3", ThumbCurl.Third - rig.RestBend("thumb3"));
        rig.Update();
        var glove = scan.Geometry.Clone();
        rig.Skin(glove);
        var cuff = GloveHand.Sleeve(rig, Sleeve);
        static V3 Mirror(V3 way) => way with { X = -way.X };
        var wristAt = new V3(0, -Tuck, 0);
        Open =
        [
            new WornHand(GloveHand.Mirrored(glove, 0), GloveHand.Mirrored(cuff, 0), Fit(0, V3.Zero, Mirror(rig.Along), Mirror(rig.Palmar), wristAt)),
            new WornHand(glove, cuff, Fit(1, V3.Zero, rig.Along, rig.Palmar, wristAt)),
        ];
        // Closed: round a bar, in the bar's frame (ToolHands'), its middle in the figure's fist.
        var round = new ToolHands(scan, 0, Bar, Round);
        WornHand Closing(int side)
        {
            var held = round.Gloves[side];
            // The palm faces the bar, across it and the forearm, from the wrist's side.
            var palm = AlongBar.Cross(held.Forearm);
            if (palm.Dot(held.Wrist) > 0)
            {
                palm = -palm;
            }
            var fist = new V3(side == 0 ? FigurePose.FistPalm : -FigurePose.FistPalm, -FigurePose.FistDown, 0);
            return new WornHand(held.Glove, held.Cuff, Fit(side, V3.Zero, -held.Forearm, palm, fist));
        }
        Closed = [Closing(0), Closing(1)];
        Each = round.Triangles;
    }

    /// <summary>The open hands, the left and the right.</summary>
    public WornHand[] Open { get; }

    /// <summary>The hands closed round a bar, the left and the right.</summary>
    public WornHand[] Closed { get; }

    /// <summary>How many triangles one hand is drawn with, its cuff with it.</summary>
    public int Each { get; }

    /// <summary>Once the figure is posed and every other glove placed: how each hand of the
    /// figure's own that's drawn has ours in its place, open or closed as it grips (0 to 1), the
    /// figure's own hidden for it, or shown again where another glove isn't drawn.</summary>
    public HandShown Place(FigurePose pose, int side, double grip)
    {
        var free = !pose.HandHidden(side);
        pose.SwapHand(side, free);
        var closed = grip >= ClosedFrom;
        var worn = closed ? Closed[side] : Open[side];
        return new HandShown(free, closed, free ? pose.HandFrame(side) * worn.Fit : Affine.Identity);
    }

    /// <summary>How a glove's frame sits in the figure's hand's: the glove's way towards its fingers
    /// down the hand's −y, its palm's way towards the body's middle (the left hand's +x, the right's
    /// −x), and its point <paramref name="from"/> at <paramref name="to"/>.</summary>
    private static Affine Fit(int side, V3 from, V3 fingers, V3 palm, V3 to)
    {
        static Affine Basis(V3 along, V3 facing)
        {
            var x = along.Normalized();
            var y = (facing + x * -facing.Dot(x)).Normalized();
            return Affine.Basis(x, y, x.Cross(y));
        }
        var glove = Basis(fingers, palm);
        var hand = Basis(new V3(0, -1, 0), new V3(side == 0 ? 1 : -1, 0, 0));
        var turn = hand * glove.Transposed();
        var moved = turn.Point(from);
        return turn with { Origin = to - moved };
    }
}
