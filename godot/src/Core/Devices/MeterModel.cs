using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Simulation;

namespace Everest.Core.Devices;

/// <summary>
/// The pocket weather meter in 3D (#486, today's <c>MeterModel</c>), to the millimetre of today's
/// drawing: the gold case 42 mm wide and 122 long, round at its top round the hole the impeller turns
/// in, 18 mm deep; the impeller's eight white vanes on their hub, turned by the wind
/// (<see cref="Vanes"/>, about <see cref="Hub"/>); the thermometer's bead in its window at the case's
/// left; the black frame round the screen; the three buttons under it, ◄ ◐ ►, each going into the
/// case as it's pressed; the lanyard's hole.
/// </summary>
public sealed class MeterModel : DeviceModel
{
    private const double CaseDepth = 18;
    private static readonly DrawnBox Case = new(3, 3, 42, 122);
    private const double ImpellerX = 24, ImpellerY = 24, HoleRadius = 15, Rim = 1.4, VaneSpan = 12.5;
    private static readonly DrawnBox Frame = new(5, 46, 38, 28);
    private const double ButtonY = 80, ButtonWidth = 10, ButtonHeight = 9;

    public static readonly IReadOnlyList<(string Name, double X)> Buttons = [("left", 8), ("power", 19), ("right", 30)];

    private const int CaseColour = 0xdcab2e, RimColour = 0xc8971f, HoleColour = 0x0b0c0e, FrameColour = 0x121417,
        Key = 0x2b2e34, Mark = 0xdfe3e8, Vane = 0xe9edf1, HubColour = 0x2c3037, Window = 0x14161a, Bead = 0x3b2a14;

    public MeterModel()
        : base(HandDevice.Wind, (Case.X + Case.Width / 2, Case.Y + Case.Height / 2), CaseDepth,
            new DrawnBox(6.5, 47.5, 35, 25), new DrawnBox(0, 0, 48, 128),
            new Dictionary<string, double> { ["left"] = 0.5, ["power"] = 0.5, ["right"] = 0.5 })
    {
        const double front = CaseDepth / 2;
        var face = new V3(Math.PI / 2, 0, 0);
        var rim = (HoleRadius + Rim / 2) * 2;
        var fixedParts = new Solid()
            .Piece(CaseShape(), CaseColour)
            // The rim round the hole on both faces: the hole itself goes through the case.
            .Ring(RimColour, new Placing(At(ImpellerX, ImpellerY, front), Size(rim, rim, rim), face), 0.06)
            .Ring(RimColour, new Placing(At(ImpellerX, ImpellerY, -front), Size(rim, rim, rim), face), 0.06)
            // The bar across the hole the impeller's axle rides in.
            .Box(RimColour, new Placing(At(ImpellerX, ImpellerY, front - 1), Size(HoleRadius * 2, 1.2, 1.2)))
            // The thermometer's window at the left, open to the air, and its bead.
            .Box(Window, new Placing(At(5.6, 42, 0), Size(5.8, 7, CaseDepth - 6)))
            .Ball(Bead, new Placing(At(6.4, 42, 2), Size(0.9, 0.9, 0.9)))
            // The screen's black frame, a little proud of the case.
            .Piece(Rounded(Frame, 1.2, 2.6), FrameColour, new Placing(MiddleOf(Frame, front + 0.2)))
            // The lanyard's hole at the foot.
            .Tube(HoleColour, new Placing(At(24, Case.Y + Case.Height - 8, 0), Size(5.2, CaseDepth + 0.6, 5.2), face), 1, 16);
        Build(fixedParts);
        // The vanes: eight blades pitched round a hub, inside the hole, on an axle across the case.
        var blades = new Solid().Tube(HubColour, new Placing(Size: Size(5.2, CaseDepth - 3, 5.2), Turn: face), 1, 14);
        for (var blade = 0; blade < 8; blade++)
        {
            var turn = blade * Math.PI / 4;
            var @out = (VaneSpan / 2 + 1.3) * Mm;
            // Pitched about its own length to the wind along the axle, then turned to its place.
            var vane = new Solid().Box(Vane, new Placing(Size: Size(4.2, VaneSpan - 2.6, 0.6), Turn: new V3(0, 0.55, 0)));
            blades.Merged(vane, Affine.Compose(new V3(Math.Sin(turn) * @out, Math.Cos(turn) * @out, 0), Quat.FromEuler(0, 0, -turn), V3.One));
        }
        Vanes = blades.Build();
        Hub = At(ImpellerX, ImpellerY, 0);
        foreach (var (name, x) in Buttons)
        {
            var box = new DrawnBox(x, ButtonY, ButtonWidth, ButtonHeight);
            var parts = new Solid().Piece(Rounded(box with { X = 0, Y = 0 }, 2.4, 2.6), Key);
            if (name == "power")
            {
                parts.Ring(Mark, new Placing(new V3(0, 0, 0.0012), Size(4.2, 4.2, 4.2), face), 0.14);
            }
            else
            {
                // A triangle, pointing the way the button steps.
                parts.Tube(Mark, new Placing(new V3(0, 0, 0.0012), Size(4.2, 0.2, 4.2), new V3(Math.PI / 2, name == "left" ? -Math.PI / 2 : Math.PI / 2, 0)), 1, 3);
            }
            Cap(name, parts, MiddleOf(box, front + 1.2), new V3(0, 0, -1));
        }
    }

    /// <summary>Just proud of the screen's black frame.</summary>
    public override double Glass => CaseDepth / 2 + 0.85;

    /// <summary>The impeller's hub and vanes, made about the hole's axis (z), which they turn about
    /// as the wind blows.</summary>
    public Geometry Vanes { get; }

    /// <summary>Where the impeller's middle is in the model.</summary>
    public V3 Hub { get; }

    /// <summary>Held by its foot, the fingers round it under the buttons, the thumb over them.</summary>
    public override Grip Grip { get; } = new(0.042, 0.122, 0.018, 0.006,
        new V3(-0.01, -0.034, 0), new V3(0.25, -1, 0), new V3(0.42, -0.62, 0.66), new V3(0.0185, -0.035, 0.0145));

    public override IReadOnlyList<string> Thumbed { get; } = ["left", "power", "right"];

    /// <summary>The case: round at its top, its foot's corners rounded, the hole through it, its edges
    /// eased; its middle plane at z = 0. Its straight sides are cut into short steps, so the hole,
    /// made point for point opposite the outline's, is round all the way.</summary>
    private Geometry CaseShape()
    {
        var outline = new List<(double X, double Y)>();
        void Point(double x, double y)
        {
            var at = At(x, y, 0);
            outline.Add((at.X, at.Y));
        }
        void Line(double fromX, double fromY, double toX, double toY)
        {
            var steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt((toX - fromX) * (toX - fromX) + (toY - fromY) * (toY - fromY)) / 1.5));
            for (var step = 0; step < steps; step++)
            {
                var share = (double)step / steps;
                Point(fromX + (toX - fromX) * share, fromY + (toY - fromY) * share);
            }
        }
        void Curve(double fromX, double fromY, double byX, double byY, double toX, double toY)
        {
            const int steps = 8;
            for (var step = 0; step < steps; step++)
            {
                var t = (double)step / steps;
                var u = 1 - t;
                Point(u * u * fromX + 2 * u * t * byX + t * t * toX, u * u * fromY + 2 * u * t * byY + t * t * toY);
            }
        }
        var half = Case.Width / 2;
        var foot = Case.Y + Case.Height;
        var left = Case.X;
        var right = Case.X + Case.Width;
        // Down the left side, round the foot, up the right side: anticlockwise as the model sees it.
        Line(left, Case.Y + half, left, foot - 7);
        Curve(left, foot - 7, left, foot, left + 7, foot);
        Line(left + 7, foot, right - 7, foot);
        Curve(right - 7, foot, right, foot, right, foot - 7);
        Line(right, foot - 7, right, Case.Y + half);
        // Over the top, round the hole's middle.
        const int arc = 36;
        for (var step = 0; step < arc; step++)
        {
            var angle = Math.PI * step / arc;
            Point(Case.X + half + Math.Cos(angle) * half, Case.Y + half - Math.Sin(angle) * half);
        }
        var hole = At(ImpellerX, ImpellerY, 0);
        return DeviceShapes.Holed(outline, (hole.X, hole.Y), (HoleRadius + Rim - 0.2) * Mm, CaseDepth * Mm, 1.6 * Mm);
    }
}
