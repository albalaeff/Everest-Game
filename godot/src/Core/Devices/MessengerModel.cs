using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Simulation;

namespace Everest.Core.Devices;

/// <summary>
/// The satellite messenger in 3D (#486, today's <c>MessengerModel</c>), to the millimetre of today's
/// drawing: the red case 52 mm wide and 89 high, 26.1 mm deep (gear.messenger-layout), its antenna's
/// housing raised at its top left and its power button on its top at the right; the black face with
/// the square screen in its frame; up and down on its left side, OK and back on its right, and the
/// SOS under its red cap low on the right, each going into the case as it's pressed; the charging
/// port's cap at its foot's left, and the clip's mount on its back.
/// </summary>
public sealed class MessengerModel : DeviceModel
{
    private const double CaseDepth = 26.1;
    private static readonly DrawnBox Case = new(4, 13, 52, 89);
    private static readonly DrawnBox Antenna = new(6, 3, 24, 14);
    private static readonly DrawnBox Face = new(8, 18, 44, 80);
    private static readonly DrawnBox Frame = new(15, 25, 30, 30);
    private const double KeyHeight = 10, KeyOut = 1.6;
    private static readonly DrawnBox Sos = new(55, 68, 3.4, 15);

    public static readonly IReadOnlyList<(string Name, int Side, double Y)> SideKeys =
        [("up", -1, 30), ("down", -1, 43), ("ok", 1, 30), ("back", 1, 43)];

    private const int CaseColour = 0xe2462a, FaceColour = 0x1c1e23, FrameColour = 0x0c0d0f, Key = 0x34383f,
        Mark = 0xc9ced5, CapColour = 0xff5a48, Port = 0x7a1a0a, Mount = 0x1b1d21;

    public MessengerModel()
        : base(HandDevice.Tracker, (Case.X + Case.Width / 2, Case.Y + Case.Height / 2), CaseDepth,
            new DrawnBox(18.5, 28.5, 23, 23), new DrawnBox(0, 9, 60, 81),
            new Dictionary<string, double> { ["up"] = 0.9, ["down"] = 0.9, ["ok"] = 0.9, ["back"] = 0.9, ["sos"] = 0.8 })
    {
        const double front = CaseDepth / 2;
        var fixedParts = new Solid()
            .Piece(Rounded(Case, CaseDepth, 8), CaseColour, new Placing(MiddleOf(Case, 0)))
            // The antenna's housing, a hump on the top at the left, a little thinner than the case.
            .Piece(Rounded(Antenna, CaseDepth - 6, 6), CaseColour, new Placing(MiddleOf(Antenna, -1)))
            // The power button on the top at the right.
            .Piece(Rounded(new DrawnBox(0, 0, 8, 4), 6, 1.2), Key, new Placing(At(45, Case.Y - 0.8, 0)))
            // The black face, raised a little, and the screen's frame on it.
            .Piece(Rounded(Face, 1.4, 5.5), FaceColour, new Placing(MiddleOf(Face, front)))
            .Piece(Rounded(Frame, 0.8, 2.4), FrameColour, new Placing(MiddleOf(Frame, front + 0.6)))
            // The charging port's cap at the foot's left, and the clip's mount on the back.
            .Box(Port, new Placing(At(Case.X + 0.4, Case.Y + Case.Height - 10, 0), Size(1.2, 10, 8)))
            .Piece(Rounded(new DrawnBox(0, 0, 26, 30), 2.4, 3), Mount, new Placing(At(Case.X + Case.Width / 2, Case.Y + 36, -front - 0.9)));
        // The keys' marks beside the screen: ▲ ▼ on the left, OK and back on the right.
        foreach (var (x, y, way) in new[] { (12.8, 34.4, 1), (12.8, 47.6, -1) })
        {
            fixedParts.Tube(Mark, new Placing(At(x, y, front + 0.8), Size(3.4, 0.2, 3.4), new V3(Math.PI / 2, way == 1 ? Math.PI : 0, 0)), 1, 3);
        }
        fixedParts
            .Ring(Mark, new Placing(At(47.4, 35, front + 0.8), Size(3.2, 3.2, 3.2), new V3(Math.PI / 2, 0, 0)), 0.16)
            .Box(Mark, new Placing(At(47.4, 47.8, front + 0.8), Size(3.4, 0.6, 0.2)));
        Build(fixedParts);
        foreach (var (name, side, y) in SideKeys)
        {
            var @out = side == -1 ? Case.X - KeyOut / 2 + 0.2 : Case.X + Case.Width + KeyOut / 2 - 0.2;
            Cap(name, new Solid().Piece(Rounded(new DrawnBox(0, 0, KeyOut + 1.4, KeyHeight), 9, 1.2), Key),
                At(@out, y + KeyHeight / 2, 0), new V3(-side, 0, 0));
        }
        Cap("sos", new Solid().Piece(Rounded(new DrawnBox(0, 0, Sos.Width, Sos.Height), 10, 1.6), CapColour),
            At(Sos.X + Sos.Width / 2 - 1.2, Sos.Y + Sos.Height / 2, -0.5), new V3(-1, 0, 0));
    }

    /// <summary>Just proud of the screen's black frame.</summary>
    public override double Glass => CaseDepth / 2 + 1.05;

    /// <summary>Held under its screen, the fingers round its left side below up and down, the thumb on
    /// its right side, where OK, back and the SOS are.</summary>
    public override Grip Grip { get; } = new(0.052, 0.089, 0.0261, 0.008,
        new V3(0.004, -0.004, 0), new V3(0.2, -1, 0), new V3(0.42, -0.62, 0.66), new V3(0.024, -0.004, 0.0165));

    public override IReadOnlyList<string> Thumbed { get; } = ["ok", "back", "sos"];
}
