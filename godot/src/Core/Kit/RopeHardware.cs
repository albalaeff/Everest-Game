using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;
using Everest.Core.Ropes;

namespace Everest.Core.Kit;

/// <summary>
/// The metal of the fixed ropes and of a climber's rope work, built in code to the millimetre
/// (#329; today's <c>RopeHardware</c>, #453), each in its own frame: a handled ascender (the
/// jumar), a screwgate carabiner, a figure-8 descender, a snow picket, an ice screw, a sling and
/// the line of a figure-8 knot. Each is a <see cref="Solid"/> for the kit's metal, its cast parts
/// cut from their outlines and bevelled as they're cast; the knot is a line for a rope's strand.
/// None is any maker's: each is as such a thing is made.
/// </summary>
public static class RopeHardware
{
    /// <summary>The jumar, the rope running along its +y through its channel at the origin and its
    /// grip out to +x: where a fist closes on its grip, and where its cowstail is tied, at the foot
    /// of the carabiner through its bottom hole.</summary>
    public static readonly V3 JumarGrip = new(0.058, -0.098, 0);
    public static readonly V3 JumarTie = new(0.03, -0.252, 0);

    /// <summary>A carabiner hanging from its top bend at the origin, its long way down −y: where
    /// what hangs on it sits, its cowstail tied there.</summary>
    public static readonly V3 CarabinerTie = new(0.001, -0.071, 0);

    /// <summary>A figure-8 hanging from its small ring at the origin, its big one up +y: the middle
    /// of the big ring, where the rope runs through it.</summary>
    public static readonly V3 EightBig = new(0, 0.075, 0);

    /// <summary>What they weigh, in kilograms: a jumar with its carabiner, and a carabiner.</summary>
    public const double JumarKilos = 0.27;
    public const double CarabinerKilos = 0.08;

    /// <summary>Where the carabiner's gate is hinged, at the foot of its gate side, in its frame: it
    /// swings in about its z, the nose into the loop, to open; and how far it opens, in radians.</summary>
    public static readonly V3 GateHinge = new(0.0135, -0.0695, 0);
    public const double GateOpen = 0.38;

    /// <summary>The anodised frame of the jumar, its rubber grip and the grip's top, its steel cam
    /// and the red catch on it.</summary>
    private const int Frame = 0xb9c2cf;
    private const int Rubber = 0x202327;
    private const int GripTop = 0x1f4f9c;
    private const int Steel = 0x8d96a3;
    private const int Catch = 0xc8362d;

    /// <summary>The carabiner's sleeve, screwed over its gate.</summary>
    private const int Sleeve = 0xc9a43a;

    /// <summary>
    /// A handled ascender for the right hand: a frame cast in one piece, its head round the hole
    /// at its top, its channel curled round the rope, which runs along +y through it at the
    /// origin, and below it the handle, out to +x, a window for the fingers inside it; the steel
    /// cam on its axle beside the rope, its teeth to it and its red catch on top; the grip moulded
    /// round the handle's outer bar, a ridge between each finger; and in the hole at its foot the
    /// carabiner its cowstail hangs from.
    /// </summary>
    public static Solid Jumar()
    {
        var frame = new Outline()
            .MoveTo(0.0085, 0.074)
            .AbsArc(0.004, 0.081, 0.016, -0.55, Math.PI + 0.75, false)
            .LineTo(-0.0085, 0.06)
            .LineTo(-0.0085, -0.034)
            .QuadraticCurveTo(-0.008, -0.052, 0.004, -0.066)
            .LineTo(0.018, -0.152)
            .AbsArc(0.03, -0.172, 0.0155, Math.PI * 0.85, Math.PI * 2.1, false)
            .QuadraticCurveTo(0.07, -0.13, 0.069, -0.06)
            .QuadraticCurveTo(0.068, -0.03, 0.05, -0.022)
            .QuadraticCurveTo(0.03, -0.016, 0.022, 0.0)
            .LineTo(0.0215, 0.05)
            .QuadraticCurveTo(0.021, 0.07, 0.0085, 0.074);
        frame.Holes.AddRange([Round(0.004, 0.083, 0.0066), Round(0.03, -0.172, 0.0068), Window()]);
        var solid = new Solid()
            .Piece(Extruded(frame, 0.0042, 0.0011), Frame)
            // The channel, curled round the rope on the side away from the handle.
            .Piece(Tubes.OpenCylinder(0.0078, 0.0078, 0.094, 14, 1, Math.PI * 0.45, Math.PI * 1.25), Frame, new Placing(At: new V3(0, 0.013, 0)))
            .Piece(Tubes.OpenCylinder(0.0062, 0.0062, 0.094, 14, 1, Math.PI * 0.45, Math.PI * 1.25), Frame, new Placing(At: new V3(0, 0.013, 0), Turn: V3.Zero));
        // The cam: a toothed wedge on its axle, beside the rope, its catch on top.
        var cam = new Outline().MoveTo(0.0055, 0.052);
        for (var tooth = 0; tooth < 7; tooth += 1)
        {
            var y = 0.052 - tooth * 0.0045;
            cam.LineTo(0.0042, y - 0.0015);
            cam.LineTo(0.0058, y - 0.0045);
        }
        cam.LineTo(0.0075, 0.016)
            .QuadraticCurveTo(0.017, 0.012, 0.0245, 0.026)
            .QuadraticCurveTo(0.031, 0.044, 0.026, 0.058)
            .QuadraticCurveTo(0.016, 0.066, 0.0055, 0.052);
        solid
            .Piece(Extruded(cam, 0.011, 0.0009), Steel)
            .Tube(Steel, new Placing(new V3(0.017, 0.04, 0), new V3(0.0062, 0.017, 0.0062), new V3(Math.PI / 2, 0, 0)))
            .Box(Catch, new Placing(new V3(0.028, 0.057, 0), new V3(0.017, 0.0065, 0.009), new V3(0, 0, 0.55)))
            .Box(Catch, new Placing(new V3(0.0335, 0.0625, 0), new V3(0.007, 0.0035, 0.012), new V3(0, 0, 0.55)));
        // The grip: moulded rubber round the outer bar, a ridge between each finger, its top blue.
        var profile = new List<(double X, double Y)> { (0, 0) };
        for (var step = 0; step <= 28; step += 1)
        {
            var share = step / 28.0;
            var ridge = 1 - 0.13 * JsTrig.Pow(Math.Abs(JsTrig.Cos(Math.PI * 4 * share)), 6);
            var ends = JsTrig.Sin(Math.PI * Math.Min(share * 6, 1) * 0.5) * Math.Min((1 - share) * 9, 1);
            profile.Add((0.0118 * ridge * (0.45 + 0.55 * ends), -0.108 * share));
        }
        profile.Add((0, -0.108));
        profile.Reverse();
        solid
            .Piece(Primitives.Lathe(profile, 10), Rubber, new Placing(new V3(0.0605, -0.034, 0), new V3(1, 1, 1.15), new V3(0, 0, 0.09)))
            .Ball(GripTop, new Placing(new V3(0.057, -0.031, 0), new V3(0.0105, 0.009, 0.0125)), 8);
        // The carabiner its cowstail hangs from, through the hole at its foot, square to the frame.
        var hanging = Carabiner(true, 0.6, Steel, 0x9aa3ae);
        solid.Merged(hanging, Placed(new V3(0.03, -0.172 - 0.0068, 0), new V3(0, 0, 1)));
        return solid;
    }

    /// <summary>A screwgate carabiner, pear-shaped, hanging from the inside of its top bend at the
    /// origin, its long way down −y, its spine to −x and its gate to +x, the sleeve screwed down
    /// over the gate's nose: <paramref name="fine"/> in a climber's hand, coarser on an anchor seen
    /// from a step or two away; <paramref name="scale"/> its size, an ordinary one at 1.</summary>
    public static Solid Carabiner(bool fine = true, double scale = 1, int alloy = KitColours.Jumar, int sleeve = Sleeve)
    {
        var solid = new Solid().Piece(Tubes.Tube(CarabinerLoop(scale), fine ? 32 : 12, 0.0052 * Math.Sqrt(scale), fine ? 6 : 4, true), alloy);
        return Sleeved(solid, sleeve, scale, fine ? 12 : 5);
    }

    /// <summary>The climber's screwgate carabiner of <see cref="Carabiner"/>, in two: its body, the
    /// spine and its two bends, from the nose round to the hinge (<see cref="GateHinge"/>); and its
    /// gate, from the hinge up to the nose, the sleeve on it, which swings in about the hinge to
    /// open.</summary>
    public static (Solid Body, Solid Gate) CarabinerParts()
    {
        var loop = CarabinerLoop(1);
        // The loop's points are a tenth of the way round it each: the hinge the seventh, the nose
        // the tenth.
        Geometry Part(double from, double to, int segments)
        {
            var points = Enumerable.Range(0, segments + 1)
                .Select(index => loop.Point((from + (to - from) * index / segments) % 1))
                .ToList();
            return Tubes.Tube(new CatmullRom(points, false), segments, 0.0052, 6, false);
        }
        Solid End(Solid solid, double at)
        {
            var point = loop.Point(at % 1);
            return solid.Ball(KitColours.Jumar, new Placing(point, new V3(0.0052, 0.0052, 0.0052)), 6);
        }
        var body = End(End(new Solid().Piece(Part(0.9, 1.6, 22), KitColours.Jumar), 0.9), 0.6);
        var gate = End(new Solid().Piece(Part(0.6, 0.9, 10), KitColours.Jumar), 0.9);
        return (body, Sleeved(gate, Sleeve, 1, 12));
    }

    /// <summary>A figure-8 descender, cast flat in its own xy plane, bevelled: its big ring up +y,
    /// the rope runs through it, and its small ring, clipped to the harness, at the origin.</summary>
    public static Solid FigureEight()
    {
        var eight = new Outline()
            .AbsArc(0, EightBig.Y, 0.037, -Math.PI * 0.32, Math.PI * 1.32, false)
            .AbsArc(0, 0.004, 0.0215, Math.PI * 0.72, Math.PI * 2.28, false);
        eight.Holes.AddRange([Round(0, EightBig.Y, 0.0215), Round(0, 0.004, 0.0105)]);
        return new Solid().Piece(Extruded(eight, 0.0085, 0.0018), 0xd7dce3);
    }

    /// <summary>A snow picket: an aluminium angle 60 cm long, its top at the origin and down −y,
    /// the hole near its top that its sling goes through.</summary>
    public static Solid Picket() => new Solid()
        .Box(KitColours.Picket, new Placing(new V3(0.0, -0.3, 0.0), new V3(0.042, 0.6, 0.004)))
        .Box(KitColours.Picket, new Placing(new V3(-0.019, -0.3, 0.019), new V3(0.004, 0.6, 0.042)))
        .Box(0x6f7783, new Placing(new V3(0.0, -0.035, -0.004), new V3(0.014, 0.014, 0.006)));

    /// <summary>An ice screw: its tube 18 cm long down −y into the ice, its red hanger and its
    /// crank at the origin, where it comes out of the ice.</summary>
    public static Solid IceScrew() => new Solid()
        .Tube(KitColours.Screw, new Placing(new V3(0, -0.09, 0), new V3(0.017, 0.18, 0.017)), 0.9, 9)
        .Box(KitColours.ScrewHanger, new Placing(new V3(0.018, 0.004, 0), new V3(0.045, 0.006, 0.026)))
        .Ring(KitColours.ScrewHanger, new Placing(new V3(0.03, 0.004, 0), new V3(0.018, 1, 0.018)), 0.006, 10)
        .Box(KitColours.Screw, new Placing(new V3(-0.014, 0.012, 0), new V3(0.006, 0.02, 0.006)));

    /// <summary>A sling from <paramref name="from"/> to <paramref name="to"/>, a loop of tape round
    /// both, as a flat tube, to be coloured.</summary>
    public static Geometry Sling(V3 from, V3 to)
    {
        var along = to - from;
        var across = new V3(-along.Z, 0, along.X);
        if (across.LengthSquared < 1e-10)
        {
            across = new V3(1, 0, 0);
        }
        across = across.Normalized() * 0.008;
        V3[] points = [from + across, to + across, to - across, from - across];
        return Tubes.Tube(new CatmullRom(points, true), 10, 0.0045, 4, true);
    }

    /// <summary>The line of a figure-8 knot on a bight, <paramref name="size"/> metres across,
    /// centred on the origin, its loop up +y: the figure-eight knot's own curve, the doubled rope
    /// round it, closed.</summary>
    public static List<V3> EightKnot(double size, int points = 72)
    {
        var scale = size / 6;
        return [.. Enumerable.Range(0, points + 1).Select(index =>
        {
            var turn = (double)index / points * 2 * Math.PI;
            var round = 2 + JsTrig.Cos(2 * turn);
            return new V3(round * JsTrig.Cos(3 * turn) * scale, round * JsTrig.Sin(3 * turn) * scale * 1.35, JsTrig.Sin(4 * turn) * scale);
        })];
    }

    /// <summary>Where a piece of hardware made upright in its own frame goes, for
    /// <see cref="Solid.Merged"/>: at <paramref name="at"/>, its +y along <paramref name="up"/>
    /// (down, if not said), and its +x as near <paramref name="toward"/> as that lets it.</summary>
    public static Affine Placed(V3 at, V3 toward, V3? up = null) => Framed(at, up ?? new V3(0, -1, 0), toward);

    /// <summary>A frame at <paramref name="at"/> with its +y along <paramref name="up"/> and its +x
    /// as near <paramref name="toward"/> as that lets it.</summary>
    public static Affine Framed(V3 at, V3 up, V3 toward)
    {
        var y = up.Normalized();
        var x = toward + y * -toward.Dot(y);
        if (x.LengthSquared < 1e-8)
        {
            x = new V3(1, 0, 0) + y * -y.X;
            if (x.LengthSquared < 1e-8)
            {
                x = new V3(0, 0, 1);
            }
        }
        x = x.Normalized();
        return new Affine(x, y, x.Cross(y), at);
    }

    /// <summary>The carabiner's loop, <paramref name="scale"/> its size: pear-shaped, its top bend
    /// round the origin.</summary>
    private static CatmullRom CarabinerLoop(double scale)
    {
        (double X, double Y)[] loop =
        [
            (0.0, 0.0062),
            (-0.0175, 0.001),
            (-0.0245, -0.016),
            (-0.0215, -0.05),
            (-0.0135, -0.0705),
            (0.001, -0.0772),
            (0.0135, -0.0695),
            (0.0205, -0.042),
            (0.0265, -0.0125),
            (0.0205, 0.003),
        ];
        return new CatmullRom([.. loop.Select(point => new V3(point.X * scale, point.Y * scale, 0))], true);
    }

    /// <summary>The sleeve on a carabiner's gate, screwed down over its nose, knurled.</summary>
    private static Solid Sleeved(Solid solid, int colour, double scale, int sides) =>
        solid.Tube(colour, new Placing(new V3(0.0235 * scale, -0.024 * scale, 0), new V3(0.0148 * scale, 0.022 * scale, 0.0148 * scale), new V3(0, 0, -0.16)), 1, sides);

    /// <summary>An outline cast <paramref name="depth"/> thick, centred on its plane, its edges
    /// bevelled <paramref name="bevel"/> round.</summary>
    private static Geometry Extruded(Outline outline, double depth, double bevel)
    {
        var geometry = Extrusion.Extrude(outline, depth - 2 * bevel, bevel, bevel, -bevel, 1, 10);
        geometry.Apply(Affine.Translation(0, 0, -(depth / 2 - bevel)));
        return Extrusion.Welded(geometry);
    }

    /// <summary>A round hole in an outline.</summary>
    private static Outline Round(double x, double y, double radius) => new Outline().AbsArc(x, y, radius, 0, Math.PI * 2, true);

    /// <summary>The window in the jumar's handle the fingers go through.</summary>
    private static Outline Window() => new Outline()
        .MoveTo(0.022, -0.04)
        .QuadraticCurveTo(0.03, -0.031, 0.045, -0.034)
        .QuadraticCurveTo(0.055, -0.04, 0.0555, -0.07)
        .LineTo(0.054, -0.128)
        .QuadraticCurveTo(0.05, -0.146, 0.038, -0.142)
        .LineTo(0.017, -0.068)
        .QuadraticCurveTo(0.014, -0.05, 0.022, -0.04);
}

/// <summary>The kit's colours, as today's palette has them (sRGB).</summary>
public static class KitColours
{
    public const int Jumar = 0xb5bdca;
    public const int Rope = 0xff6f3c;
    public const int Picket = 0xb5bdca;
    public const int Ladder = 0xc9d3dd;
    public const int Screw = 0xc3ccd9;
    public const int ScrewHanger = 0xd8452e;
    public const int AnchorSling = 0x7a3fc4;
    public const int Lashing = 0x7d6a4f;
}
