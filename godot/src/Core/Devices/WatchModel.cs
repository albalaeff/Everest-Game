using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Simulation;

namespace Everest.Core.Devices;

/// <summary>
/// The GPS watch in 3D (#486, today's <c>WatchModel</c>), to the millimetre of today's drawing: a
/// round case 47 mm across and 14.5 mm deep, its screen 33 mm (gear.watch-buttons), under a steel
/// bezel; its five buttons round the case where the drawing has them, LIGHT, UP and DOWN on its left,
/// START and BACK on its right, each going in toward the case's middle as it's pressed; the lugs and
/// the strap's first stretch, 22 mm wide, curving down round the wrist.
/// </summary>
public sealed class WatchModel : DeviceModel
{
    /// <summary>The case's middle on the drawing, its radius and the bezel's inner edge, in
    /// millimetres; where the buttons stand out, and their angles from twelve o'clock, clockwise.</summary>
    private const double Cx = 32, Cy = 46;
    private const double CaseRadius = 23.5, BezelRadius = 18.7, Lens = 16.5;
    private const double CaseDepth = 14.5;
    private const double ButtonOut = 24.6;
    private const double Strap = 22;

    public static readonly IReadOnlyList<(string Name, double Degrees)> Buttons =
        [("light", -58), ("up", -90), ("down", -122), ("start", 58), ("back", 122)];

    private const int CaseColour = 0x262a31, Bezel = 0xa9b0b8, Button = 0x8d949c, StrapColour = 0x24272d, Lug = 0x1a1d21;

    public WatchModel()
        : base(HandDevice.Gps, (Cx, Cy), CaseDepth, new DrawnBox(Cx - Lens, Cy - Lens, 2 * Lens, 2 * Lens),
            new DrawnBox(0, 12, 64, 68), Travels())
    {
        var face = new V3(Math.PI / 2, 0, 0);
        var fixedParts = new Solid()
            .Tube(CaseColour, new Placing(At(Cx, Cy, -0.8), Size(CaseRadius * 2, CaseDepth - 1.6, CaseRadius * 2), face), 0.96, 40)
            // The steel bezel, a little proud of the case, falling to the glass.
            .Tube(Bezel, new Placing(At(Cx, Cy, CaseDepth / 2 - 0.6), Size(CaseRadius * 2, 1.6, CaseRadius * 2), face), BezelRadius / CaseRadius, 48);
        // The lugs and the strap's first stretch above and below, curving down round the wrist.
        foreach (var way in new[] { -1, 1 })
        {
            foreach (var side in new[] { -1, 1 })
            {
                fixedParts.Box(Lug, new Placing(At(Cx + side * 12, Cy + way * 22, -1.5), Size(4, 9, 8)));
            }
            for (var piece = 0; piece < 4; piece++)
            {
                var bend = (piece + 0.5) * 0.32;
                var reach = 23 + 7 * Math.Sin(bend);
                var drop = -2.5 - 7 * (1 - Math.Cos(bend));
                fixedParts.Box(StrapColour, new Placing(At(Cx, Cy + way * reach, drop), Size(Strap, 7.5, 2.8), new V3(way * bend, 0, 0)));
            }
        }
        Build(fixedParts);
        foreach (var (name, degrees) in Buttons)
        {
            var turn = degrees * Math.PI / 180;
            var @out = new V3(Math.Sin(turn), Math.Cos(turn), 0);
            var at = At(Cx + Math.Sin(turn) * ButtonOut, Cy - Math.Cos(turn) * ButtonOut, -1);
            // Its axis out from the case's middle.
            Cap(name, new Solid().Tube(Button, new Placing(Size: Size(4.5, 4.2, 4.5), Turn: new V3(0, 0, -turn)), 1, 14), at, -@out, metal: true);
        }
    }

    public override bool RoundScreen => true;

    /// <summary>On the bezel's top, inside its steel ring.</summary>
    public override double Glass => CaseDepth / 2 - 0.6 + 0.8 + 0.05;

    private static Dictionary<string, double> Travels()
    {
        var travel = new Dictionary<string, double>();
        foreach (var (name, _) in Buttons)
        {
            travel[name] = 0.7;
        }
        return travel;
    }
}
