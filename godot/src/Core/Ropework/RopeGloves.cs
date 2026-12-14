using Everest.Core.Climbers;

namespace Everest.Core.Ropework;

/// <summary>What a gloved hand closes on in the rope work: the jumar's grip or the carabiner's spine.</summary>
public enum RopeGrip { Carabiner, Jumar }

/// <summary>
/// The player's hands on their rope work (#365, today's <c>RopeGloves</c>): the scanned hand in its
/// liner glove (<see cref="HandScan"/>), closed round what it holds as round an ice tool's shaft
/// (<see cref="ToolHands"/>), each bone stopping where it touches: the jumar's moulded grip in the
/// right hand, the fingers through its window towards the rope, the index finger under its blue top;
/// the carabiner's spine low in the left, the fingers round it into its loop and the gate free above
/// them. Each worked out once in a shaft's frame (up <c>y</c>, the fingers closing round its
/// <c>+x</c> side, the grip's middle at the origin), which <see cref="Shaft"/> sets in the device's
/// own frame (<c>RopeHardware</c>'s).
/// </summary>
public sealed class RopeGloves
{
    /// <summary>The jumar's shaft in its own frame: the rubber grip, as it's moulded on the handle's
    /// outer bar, tilted a little.</summary>
    public static readonly Affine JumarShaft = Shafted(new V3(0.0654, -0.0878, 0), new V3(-0.0899, 0.996, 0), new V3(-1, 0, 0));

    /// <summary>The carabiner's: the spine below its middle, the bottom bend and the cowstail's knot in
    /// the little fingers.</summary>
    public static readonly Affine CarabinerShaft = Shafted(new V3(-0.0205, -0.052, 0), new V3(-0.088, 0.996, 0), new V3(1, 0, 0));

    /// <summary>How thick each is where the hand closes on it, in metres: across in the fingers' way,
    /// and the other way; the jumar's grip, and the carabiner's 10 mm spine with the cowstail's knot
    /// against it, which the fingers close round together.</summary>
    private static readonly (double Width, double Depth) JumarSize = (0.023, 0.027);
    private static readonly (double Width, double Depth) CarabinerSize = (0.02, 0.012);

    /// <summary>The hands closed on each, worked out from <paramref name="scan"/>: a few tenths of a
    /// second, so made off the main thread.</summary>
    public RopeGloves(HandScan scan)
    {
        Jumar = new ToolHands(scan, 0, new Shaft(0, JumarSize.Width, JumarSize.Depth));
        Carabiner = new ToolHands(scan, 0, new Shaft(0, CarabinerSize.Width, CarabinerSize.Depth));
    }

    /// <summary>The hands on the jumar's grip and on the carabiner's spine, the left and the right,
    /// in their shaft's frame.</summary>
    public ToolHands Jumar { get; }

    public ToolHands Carabiner { get; }

    /// <summary>A device's shaft in its own frame.</summary>
    public static Affine Shaft(RopeGrip grip) => grip == RopeGrip.Jumar ? JumarShaft : CarabinerShaft;

    /// <summary>The hands on a device.</summary>
    public ToolHands Hands(RopeGrip grip) => grip == RopeGrip.Jumar ? Jumar : Carabiner;

    /// <summary>The glove on a device, 0 the left hand, 1 the right, in its shaft's frame.</summary>
    public ToolGlove Glove(RopeGrip grip, int side) => Hands(grip).Gloves[side];

    /// <summary>A shaft's frame in a device's: at <paramref name="at"/>, going <paramref name="up"/>,
    /// the fingers closing round towards <paramref name="fingers"/>.</summary>
    private static Affine Shafted(V3 at, V3 up, V3 fingers)
    {
        var y = up.Normalized();
        var x = (fingers + y * -fingers.Dot(y)).Normalized();
        return new Affine(x, y, x.Cross(y), at);
    }
}
