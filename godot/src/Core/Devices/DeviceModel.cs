using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Simulation;

namespace Everest.Core.Devices;

/// <summary>A box of a device's drawing (today's <c>DrawnBox</c>), in millimetres of the real one:
/// across from its left and down from its top.</summary>
public readonly record struct DrawnBox(double X, double Y, double Width, double Height);

/// <summary>A cap of a device: its shape, made about its own middle, where that middle rests in the
/// device's frame, the way and how far it goes in while it's held, and whether it's metal.</summary>
public sealed record DeviceCap(Geometry Shape, V3 Rest, V3 Push, bool Metal);

/// <summary>The plane over a device's glass its own screen is drawn on: the top left corner of its
/// screen, a millimetre across it and down it, and the screen's size in millimetres, all in the
/// device's frame.</summary>
public sealed record DevicePlane(V3 Corner, V3 Across, V3 Down, double Width, double Height);

/// <summary>
/// One of the climber's devices in 3D (#486, today's <c>DeviceModel</c>, #326), to the millimetre of
/// today's drawing of it, with a depth the drawing hasn't: in its own frame in metres, x across to
/// the right as one looks at its face, y up, z out of its face, the middle of its case at the
/// origin. Its case and what doesn't move are one shape in the solids' colours; each button is a
/// cap of its own, which goes in as far as the drawing's cap does while it's held; its screen is a
/// pane of glass the device's own screen is drawn on (<see cref="Plane"/>). A subclass builds one
/// device.
/// </summary>
public abstract class DeviceModel
{
    /// <summary>A millimetre, in metres.</summary>
    protected const double Mm = 0.001;

    /// <summary>How far out of a cap's middle a fingertip's middle is as it presses it, a gloved
    /// finger's half-thickness and the cap's; and how far its face is, where the glove's pad presses it.</summary>
    public const double TouchOut = 0.0068;
    public const double CapFace = 0.0018;

    private readonly (double X, double Y) _middle;
    private readonly Dictionary<string, DeviceCap> _caps = [];
    private readonly Dictionary<string, double> _travel;

    protected DeviceModel(HandDevice kind, (double X, double Y) middle, double depth, DrawnBox screen, DrawnBox view, IReadOnlyDictionary<string, double> travel)
    {
        Kind = kind;
        _middle = middle;
        Depth = depth;
        Screen = screen;
        View = view;
        _travel = new Dictionary<string, double>(travel);
    }

    public HandDevice Kind { get; }

    /// <summary>How deep the case is, front to back, in millimetres.</summary>
    public double Depth { get; }

    /// <summary>Where its screen's glass is on the drawing, and the part of the drawing a picture of
    /// it shows.</summary>
    public DrawnBox Screen { get; }

    public DrawnBox View { get; }

    /// <summary>Whether its screen is round, as a watch's is.</summary>
    public virtual bool RoundScreen => false;

    /// <summary>The case and its fixed parts, in the solids' colours, and its screen's dark pane.</summary>
    public Geometry Fixed { get; private set; } = null!;

    public Geometry Pane { get; private set; } = null!;

    public IReadOnlyDictionary<string, DeviceCap> Caps => _caps;

    /// <summary>How the right hand holds it, and the caps its thumb presses; none for a device
    /// that's worn, the watch.</summary>
    public virtual Grip? Grip => null;

    public virtual IReadOnlyList<string> Thumbed => [];

    /// <summary>How far out of the case's middle its glass's face is, in millimetres: in front of
    /// the frame or bezel round it, for its screen is drawn on it.</summary>
    public virtual double Glass => Depth / 2 + 0.6;

    /// <summary>The plane over its glass its screen is drawn on.</summary>
    public DevicePlane Plane => new(At(Screen.X, Screen.Y, Glass), new V3(Mm, 0, 0), new V3(0, -Mm, 0), Screen.Width, Screen.Height);

    /// <summary>Where a finger's tip goes to press a cap: on its face, out of the case the way it goes
    /// in from, <paramref name="out"/> metres from the cap's middle; none if it has no such cap.</summary>
    public V3? Touch(string name, double @out = TouchOut) =>
        _caps.TryGetValue(name, out var cap) ? cap.Rest - cap.Push.Normalized() * @out : null;

    /// <summary>Builds the device: the case and the fixed parts, and the glass.</summary>
    protected void Build(Solid parts)
    {
        Fixed = parts.Build();
        var middle = At(Screen.X + Screen.Width / 2, Screen.Y + Screen.Height / 2, Glass - 0.15);
        // A watch's glass is a disc, under its round bezel; the others' a pane in their frames.
        Pane = (RoundScreen
            ? new Solid().Tube(0x050607, new Placing(middle, new V3(Screen.Width * Mm, 0.3 * Mm, Screen.Height * Mm), new V3(Math.PI / 2, 0, 0)), 1, 48)
            : new Solid().Box(0x050607, new Placing(middle, new V3(Screen.Width * Mm, Screen.Height * Mm, 0.3 * Mm)))).Build();
    }

    /// <summary>A cap, the button <paramref name="name"/>: its parts made about the origin, resting at
    /// <paramref name="at"/>, going in along <paramref name="inward"/> as far as the drawing's cap does.</summary>
    protected void Cap(string name, Solid parts, V3 at, V3 inward, bool metal = false)
    {
        var travel = _travel.TryGetValue(name, out var mm) && mm > 0 ? mm : 0.6;
        _caps[name] = new DeviceCap(parts.Build(), at, inward.Normalized() * (travel * Mm), metal);
    }

    /// <summary>A point of the drawing, <paramref name="x"/> millimetres across and <paramref name="y"/>
    /// down, <paramref name="z"/> millimetres out of the case's middle plane, in the model's metres.</summary>
    protected V3 At(double x, double y, double z) => new((x - _middle.X) * Mm, -(y - _middle.Y) * Mm, z * Mm);

    /// <summary>The middle of a box of the drawing, <paramref name="z"/> millimetres out.</summary>
    protected V3 MiddleOf(DrawnBox box, double z) => At(box.X + box.Width / 2, box.Y + box.Height / 2, z);

    /// <summary>A box with rounded edges over a box of the drawing, <paramref name="thick"/>
    /// millimetres deep, its edges rounded <paramref name="radius"/> millimetres.</summary>
    protected static Geometry Rounded(DrawnBox box, double thick, double radius)
    {
        var round = Math.Min(Math.Min(radius, thick / 2 - 0.01), Math.Min(box.Width / 2, box.Height / 2)) * Mm;
        // A small radius, a key's, needs fewer steps round its edge to look round.
        return DeviceShapes.RoundedBox(box.Width * Mm, box.Height * Mm, thick * Mm, round, round < 0.002 ? 2 : 4);
    }

    /// <summary>A size each way in metres from millimetres.</summary>
    protected static V3 Size(double x, double y, double z) => new(x * Mm, y * Mm, z * Mm);
}
