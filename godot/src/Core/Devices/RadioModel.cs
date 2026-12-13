using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Simulation;

namespace Everest.Core.Devices;

/// <summary>
/// The handheld radio in 3D (#486, today's <c>RadioModel</c>), to the millimetre of today's drawing,
/// 36 mm deep (gear.radio-handheld): a black case with a raised face, the speaker's grille, the
/// screen in its frame, the four-way pad and its keys, the keypad; on its top the volume knob at the
/// front, the tall channel knob, the light and the orange emergency button, and the stubby antenna;
/// the push-to-talk down its left side, which goes in as a phrase is said; a clip on its back.
/// </summary>
public sealed class RadioModel : DeviceModel
{
    private const double CaseDepth = 36;
    private static readonly DrawnBox Case = new(10, 72, 55, 130);
    private static readonly DrawnBox Face = new(13, 76, 49, 122);
    private static readonly DrawnBox Grille = new(16, 79, 43, 33);
    private static readonly DrawnBox Frame = new(16, 115, 43, 25);
    private static readonly DrawnBox Keypad = new(16, 163, 43, 33);
    private const double PadX = 37.5, PadY = 151, PadAcross = 14;
    private const double AntennaX = 56, AntennaTop = 7;

    private const int CaseColour = 0x22262c, FaceColour = 0x15181c, Rubber = 0x2c3036, Key = 0x393d44,
        GrilleColour = 0x0b0c0e, Slot = 0x2f333a, FrameColour = 0x050607, Orange = 0xe8801c, Light = 0x9aa0a8;

    private static readonly V3 Upright = new(Math.PI / 2, 0, 0);

    public RadioModel()
        : base(HandDevice.Radio, (Case.X + Case.Width / 2, Case.Y + Case.Height / 2), CaseDepth,
            new DrawnBox(18, 117, 39, 21), new DrawnBox(0, 0, 70, 205), new Dictionary<string, double> { ["ptt"] = 0.9 })
    {
        const double front = CaseDepth / 2;
        var fixedParts = new Solid()
            .Piece(Rounded(Case, CaseDepth, 5), CaseColour, new Placing(MiddleOf(Case, 0)))
            .Piece(Rounded(Face, 1.2, 3), FaceColour, new Placing(MiddleOf(Face, front)))
            // The grille: a dark panel and its slots.
            .Box(GrilleColour, new Placing(MiddleOf(Grille, front + 0.5), Size(Grille.Width, Grille.Height, 0.6)));
        for (var slot = 0; slot < 9; slot++)
        {
            var y = Grille.Y + 3 + slot * 3.4;
            fixedParts.Box(Slot, new Placing(At(Grille.X + Grille.Width / 2, y, front + 0.85), Size(Grille.Width - 6, 1.2, 0.2)));
        }
        // The screen's frame, the four-way pad between it and the keypad, and the two soft keys.
        fixedParts
            .Box(FrameColour, new Placing(MiddleOf(Frame, front + 0.6), Size(Frame.Width, Frame.Height, 0.8)))
            .Tube(Key, new Placing(At(PadX, PadY, front + 1.4), Size(PadAcross, 1.8, PadAcross), Upright), 0.92, 20)
            .Tube(CaseColour, new Placing(At(PadX, PadY, front + 2.1), Size(5.5, 0.8, 5.5), Upright), 1, 16);
        foreach (var side in new[] { -1, 1 })
        {
            fixedParts.Piece(Rounded(new DrawnBox(0, 0, 9, 5), 1.6, 0.8), Key, new Placing(At(PadX + side * 15.5, PadY - 4, front + 1.1)));
        }
        // The keypad: three keys across and four down.
        var keyWidth = (Keypad.Width - 4) / 3;
        var keyHeight = (Keypad.Height - 6) / 4;
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                fixedParts.Piece(Rounded(new DrawnBox(0, 0, keyWidth - 1.6, keyHeight - 1.6), 1.8, 1), Key,
                    new Placing(At(Keypad.X + 2 + keyWidth * (column + 0.5), Keypad.Y + 3 + keyHeight * (row + 0.5), front + 1.2)));
            }
        }
        // On its top: the volume knob at the front, the channel knob, the light, the emergency button.
        var top = Case.Y;
        fixedParts
            .Tube(Rubber, new Placing(At(19, top - 4, 9), Size(12, 8, 12)), 1, 18)
            .Tube(Rubber, new Placing(At(31.5, top - 6.5, -2), Size(10, 13, 10)), 0.94, 18)
            .Ball(Light, new Placing(At(38.6, top - 1, 4), Size(3, 2, 3)))
            .Box(Orange, new Placing(At(45, top - 2.5, 2), Size(7, 5, 9)))
            // The antenna: its collar, then the rubber whip, thinning to its top.
            .Tube(Rubber, new Placing(At(AntennaX, top - 4, -5), Size(12, 8, 12)), 0.9, 14)
            .Tube(FaceColour, new Placing(At(AntennaX, (AntennaTop + top - 8) / 2, -5), Size(8, top - 8 - AntennaTop, 8)), 0.7, 12)
            .Ball(FaceColour, new Placing(At(AntennaX, AntennaTop, -5), Size(5.6, 4, 5.6)))
            // The clip on its back.
            .Box(FaceColour, new Placing(At(Case.X + Case.Width / 2, Case.Y + 40, -CaseDepth / 2 - 2.5), Size(34, 60, 4)));
        // The small buttons over and under the push-to-talk, down its left side.
        foreach (var (y, height) in new[] { (97.0, 6.0), (140.0, 6.0) })
        {
            fixedParts.Box(Rubber, new Placing(At(Case.X - 0.8, y + height / 2, 2), Size(2.2, height, 9)));
        }
        Build(fixedParts);
        Cap("ptt",
            new Solid()
                .Box(Rubber, new Placing(Size: Size(3.4, 32, 14)))
                .Box(Key, new Placing(new V3(-0.0012, 0, 0), Size(1.2, 28, 11))),
            At(Case.X - 1.2, 120, 2), new V3(1, 0, 0));
    }

    /// <summary>Just proud of the screen's black frame.</summary>
    public override double Glass => CaseDepth / 2 + 1.05;

    /// <summary>Held below its screen, the index finger round its left side on the push-to-talk, the
    /// thumb across the speaker's grille above the screen, where a relaxed thumb lies: it has no
    /// button the thumb presses.</summary>
    public override Grip Grip { get; } = new(0.055, 0.13, 0.036, 0.005,
        new V3(0.002, 0.024, 0), new V3(0.12, -1, 0), new V3(0.42, -0.62, 0.66), new V3(0.012, 0.045, 0.021));
}
