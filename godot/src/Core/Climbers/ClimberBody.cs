using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using B = Everest.Core.Climbers.ClimberRig;

namespace Everest.Core.Climbers;

/// <summary>What a climber wears and carries, as colours (sRGB): the suit or the jacket and its dark
/// panels, the trousers, the pack and its trim, the helmet, the boots' gaiters, the gloves, the buff,
/// the skin and the hair; whether it's a one-piece down suit or a jacket over softshell trousers;
/// ski goggles or a Sherpa's glacier glasses; and whether the pack is a load carrier's, tall, a rope
/// coiled on top.</summary>
public sealed record Outfit(
    int Suit,
    int Panels,
    int Legs,
    bool OnePiece,
    int Pack,
    int PackTrim,
    int Helmet,
    int Boots,
    int Gloves,
    int Buff,
    int Skin,
    int Hair,
    Eyewear Eyewear,
    bool Load);

public enum Eyewear
{
    Goggles,
    Glasses,
}

/// <summary>How fine a figure is made: near, or far off.</summary>
public enum Detail
{
    Near,
    Far,
}

/// <summary>A climber made into meshes: the body; for the player's own eyes the head apart, drawn
/// only into the shadow; and the axe on the pack apart, which goes when it's in the hand.</summary>
public sealed record Built(Geometry Body, Geometry? Head, Geometry? Axe, int Triangles);

/// <summary>
/// A climber as people on Everest look, sculpted in code (<see cref="Sculpt"/>) on the rest pose of
/// their skeleton (<see cref="ClimberRig.Rest"/>), as today's game makes them (<c>climber-body.ts</c>):
/// a body 1.78 m tall in a down jacket over softshell trousers, its baffles quilted; gloves with
/// their fingers; double boots with gaiters and crampons; a harness, its carabiners hanging; a pack
/// on shoulder straps, a Sherpa's a tall load with a rope coiled on top; a helmet with its lamp,
/// goggles or glacier glasses, and a buff. Given real gear (<see cref="GearModels"/>), it wears that
/// instead of the sculpt's: the helmet and the goggles fitted to its head, crampons under its boots,
/// the pack and the axe on it. Dressed in real garments (<see cref="GarmentModels"/>), near it leaves
/// out its own suit and the pack's straps, which the garments draw; far off it keeps them.
/// </summary>
public sealed class ClimberBody
{
    /// <summary>The cells the near figure is made of, in metres: the body; the pack, plainer; the
    /// hands and the face, finer, and the player's own hands finer still; and the far figure's.</summary>
    public const double NearCell = 0.018;
    public const double PackCell = 0.022;
    public const double HandsCell = 0.013;
    public const double OwnHandsCell = 0.008;
    public const double FaceCell = 0.012;
    public const double FarCell = 0.034;

    /// <summary>The player: a red down jacket over charcoal softshell trousers, a dark pack.</summary>
    public static readonly Outfit Player = new(
        Suit: 0xc8321f, Panels: 0x1b1c21, Legs: 0x2e3036, OnePiece: false, Pack: 0x3b2f4a, PackTrim: 0x1d1a24,
        Helmet: 0xe6e3dc, Boots: 0xd8a01f, Gloves: 0x4f525a, Buff: 0x1f2026, Skin: 0xc4977a, Hair: 0x2a221c,
        Eyewear: Eyewear.Goggles, Load: false);

    /// <summary>Pemba: a blue down jacket over black trousers, a tall orange load pack, glacier
    /// glasses.</summary>
    public static readonly Outfit Sherpa = new(
        Suit: 0x2c6fcf, Panels: 0x15171d, Legs: 0x1c1e25, OnePiece: false, Pack: 0xd0761c, PackTrim: 0x2b241f,
        Helmet: 0x2c2f38, Boots: 0x34363e, Gloves: 0x23242a, Buff: 0x6e2232, Skin: 0x8a583a, Hair: 0x15110e,
        Eyewear: Eyewear.Glasses, Load: true);

    /// <summary>Another climber: a yellow down jacket over navy trousers, a dark green pack.</summary>
    public static readonly Outfit Other = new(
        Suit: 0xe9b917, Panels: 0x1b1c21, Legs: 0x232c3e, OnePiece: false, Pack: 0x34463a, PackTrim: 0x1a1d1b,
        Helmet: 0xd9441f, Boots: 0xc23b24, Gloves: 0x1c1d22, Buff: 0x22324d, Skin: 0xc4977a, Hair: 0x2a221c,
        Eyewear: Eyewear.Goggles, Load: false);

    /// <summary>The parts made apart from the body near, each at its own cell: the face, the gloves
    /// and the pack with what's strapped to it.</summary>
    private static readonly string[] Face = ["head", "helmet", "goggles", "buff"];
    private static readonly string[] Gloves = ["gloveL", "gloveR"];
    private static readonly string[] Packed = ["pack", "packStraps"];
    private static readonly string[][] Apart = [Face, Gloves, Packed];
    /// <summary>What the player's own eyes don't see of their body: the head and the neck, drawn only
    /// into the shadow.</summary>
    private static readonly string[] HeadParts = ["neck", .. Face];
    private static readonly V3 Up = new(0, 1, 0);
    /// <summary>The sculpted boots, drawn far off only when real ones are worn near.</summary>
    private static readonly string[] Boots = ["bootL", "bootR"];
    /// <summary>The sculpted jacket and trousers, drawn far off only when real ones are worn near,
    /// and the pack's shoulder straps, chest strap and hip belt, which the garments draw pressed
    /// into the jacket.</summary>
    private static readonly string[] Suit = ["carry", "trunk", "hem", "collar", "hood", "armL", "armR", "yokeL", "yokeR", "legL", "legR", "kneeL", "kneeR"];

    /// <summary>How the real pack is carried: its size, a Sherpa's load bigger; its foot's height,
    /// and where its back panel lies, in the pack bone's frame, on the jacket's back; its top drawn in
    /// this much towards the shoulders; and how far in from its front's furthest the axe lies on it.</summary>
    private static class Carry
    {
        public const double Size = 0.8;
        public const double Load = 0.92;
        public const double Foot = -0.27;
        public const double Back = 0.155;
        public const double Lift = 0.07;
        public const double Axe = 0.04;
    }

    /// <summary>The real pack's own measures, in its own metres from its middle: its back panel and
    /// its front at their furthest, its width at its foot and under its lid, and its height.</summary>
    private static class PackModel
    {
        public const double Back = -0.1;
        public const double Front = 0.25;
        public const double Foot = 0.34;
        public const double Lid = 0.27;
        public const double Height = 0.78;
    }

    /// <summary>How much lower than its model a real helmet is made, to sit on a head as worn, and how
    /// much smaller all round.</summary>
    private const double HelmetLow = 0.78;
    private const double HelmetSnug = 0.93;
    /// <summary>How much wider the goggles' band is made, to go round the helmet rather than the head.</summary>
    private const double BandWider = 1.07;
    /// <summary>Steel as a crampon's and an axe's head are made.</summary>
    private const int Steel = 0x9a9ea5;

    private static readonly Dictionary<string, Built> Made = [];
    private static readonly Lock Making = new();

    private readonly Outfit _outfit;
    private readonly HeadFit? _fit;
    private readonly GearModels? _gear;
    private readonly bool _dressed;

    /// <summary><paramref name="fit"/>: the measures of the real head it wears, or none: a sculpted
    /// one. <paramref name="gear"/>: the real gear it wears, or none: the sculpt's.
    /// <paramref name="dressed"/>: whether it wears the real jacket and trousers near, drawn apart;
    /// if not, the sculpt's suit.</summary>
    public ClimberBody(Outfit outfit, HeadFit? fit = null, GearModels? gear = null, bool dressed = false)
    {
        _outfit = outfit;
        _fit = fit;
        _gear = gear;
        _dressed = dressed;
    }

    /// <summary>The climber, near or far; for the player's own eyes, its head apart.</summary>
    public Built Build(Detail detail, bool own = false)
    {
        var real = _gear is not null;
        var dressed = _dressed && detail == Detail.Near;
        var key = $"{_outfit}|{_fit}|{real}|{dressed}|{detail}|{own}";
        lock (Making)
        {
            if (Made.TryGetValue(key, out var known))
            {
                return known;
            }
        }
        var (sculpt, gear) = Sculpted(_outfit, _fit, _gear);
        var names = sculpt.Names;
        var hidden = new HashSet<string>([
            .. own ? HeadParts : [],
            .. real && detail == Detail.Near ? [.. Boots, .. Packed] : Array.Empty<string>(),
            .. dressed ? Suit : [],
        ]);
        string[] Shown(IEnumerable<string> parts) => parts.Where(name => names.Contains(name) && !hidden.Contains(name)).ToArray();
        var groups = detail == Detail.Far
            ? new[] { (Cell: FarCell, Parts: Shown(names), Soft: 0.016) }
            :
            [
                (NearCell, Shown(names.Where(name => !Apart.Any(apart => apart.Contains(name)))), 0.012),
                (PackCell, Shown(Packed), 0.012),
                (own ? OwnHandsCell : HandsCell, Shown(Gloves), 0.008),
                (FaceCell, Shown(Face), 0.008),
            ];
        var pieces = groups
            .Where(group => group.Parts.Length > 0)
            .Select(group => sculpt.Mesh(group.Cell, group.Parts, group.Soft).Geometry)
            .ToList();
        var axes = new List<Geometry>();
        foreach (var piece in gear)
        {
            if (piece.Axe)
            {
                axes.Add(piece.Geometry);
            }
            else if ((!own || !piece.Head) && (detail == Detail.Near || !piece.Small))
            {
                pieces.Add(piece.Geometry);
            }
        }
        var body = Geometry.Merge(pieces);
        Geometry? head = null;
        if (own)
        {
            head = Geometry.Merge([
                sculpt.Mesh(NearCell * 1.5, HeadParts.Where(names.Contains).ToArray()).Geometry,
                .. gear.Where(piece => piece.Head).Select(piece => piece.Geometry),
            ]);
        }
        var axe = axes.Count == 0 ? null : Geometry.Merge(axes);
        var built = new Built(body, head, axe, body.Triangles + (axe?.Triangles ?? 0));
        lock (Making)
        {
            Made[key] = built;
        }
        return built;
    }

    /// <summary>A rigid piece of gear for the body: its mesh, whether it's on the head, whether it's
    /// small enough to leave off far off, and whether it's the axe on the pack.</summary>
    private sealed record Piece(Geometry Geometry, bool Head, bool Small, bool Axe);

    /// <summary>How a piece of real gear is worn: mirrored side to side; with a turn of a part's own
    /// before it's placed, by role; its points shared with a second bone by their height in the
    /// frame; whether it's the axe on the pack, drawn apart; and the roles whose points' own colours
    /// are a brightness the look's colour is dyed by.</summary>
    private sealed record Wearing(
        bool Mirror = false,
        IReadOnlyDictionary<string, Affine>? Extra = null,
        (int Bone, Func<double, double> Share)? Blend = null,
        bool Axe = false,
        string[]? Dyed = null);

    /// <summary>The outfit's sculpt, and its rigid gear: steel and hardware, each piece on one bone;
    /// real gear's, if there is any.</summary>
    private static (Sculpt Sculpt, List<Piece> Gear) Sculpted(Outfit outfit, HeadFit? fit, GearModels? worn)
    {
        var rig = B.Rest();
        var real = fit is not null;
        // A point given in a bone's own frame, in the rest pose.
        V3 P(int bone, double x, double y, double z) => rig.From(bone, x, y, z);
        // A direction given in a bone's own frame, in the rest pose.
        V3 Dir(int bone, double x, double y, double z) => new V3(x, y, z).Rotated(rig.Turns[bone]);
        Quat Turned(int bone, double pitch = 0, double yaw = 0, double roll = 0) => rig.Turns[bone] * Quat.FromEuler(pitch, yaw, roll);
        static V3 V(double x, double y, double z) => new(x, y, z);
        var sculpt = new Sculpt();

        var suit = new Look(outfit.Suit, Kind.Nylon);
        var panels = new Look(outfit.Panels, Kind.Softshell);
        var legs = new Look(outfit.Legs, outfit.OnePiece ? Kind.Nylon : Kind.Softshell);
        var strap = new Look(0x16171c, Kind.Webbing);
        var down = new Quilt(0.085, 0.0038);
        var sleeve = new Quilt(0.068, 0.0034);
        var legQuilt = outfit.OnePiece ? new Quilt(0.075, 0.0034) : null;
        static Setting Quilted(Quilt? quilt) => quilt is null ? Setting.Plain : new Setting(Quilt: quilt);

        // The trunk: hips and seat, belly, ribs, and the shoulders' tops, each moving with its bones.
        var seat = outfit.OnePiece ? suit : legs;
        sculpt
            .Part("trunk", 0.045)
            .Ellipsoid(P(B.Pelvis, 0, -0.035, 0.012), V(0.178, 0.125, 0.145), seat, B.Pelvis, Quilted(legQuilt))
            .Ellipsoid(P(B.Pelvis, -0.068, -0.075, 0.062), V(0.088, 0.095, 0.085), seat, [(B.Pelvis, 0.7), (B.ThighL, 0.3)])
            .Ellipsoid(P(B.Pelvis, 0.068, -0.075, 0.062), V(0.088, 0.095, 0.085), seat, [(B.Pelvis, 0.7), (B.ThighR, 0.3)])
            .Ellipsoid(P(B.Spine, 0, 0, -0.004), V(0.172, 0.125, 0.14), suit, [(B.Spine, 0.8), (B.Pelvis, 0.2)], new Setting(Quilt: down))
            .Ellipsoid(P(B.Chest, 0, 0, 0), V(0.19, 0.155, 0.143), suit, B.Chest, new Setting(Quilt: down))
            .Ellipsoid(P(B.Chest, -0.085, 0.112, 0.012), V(0.125, 0.085, 0.122), suit, [(B.Chest, 0.55), (B.ClavicleL, 0.45)], new Setting(Quilt: down))
            .Ellipsoid(P(B.Chest, 0.085, 0.112, 0.012), V(0.125, 0.085, 0.122), suit, [(B.Chest, 0.55), (B.ClavicleR, 0.45)], new Setting(Quilt: down));
        if (!outfit.OnePiece)
        {
            // The jacket over the hips, its hem just under the harness: below it, the trousers.
            sculpt.Part("hem").Band("trunk", 0.005, [new Slab(P(B.Pelvis, 0, 0.0975, 0), Up, 0.1025)], suit, B.Pelvis);
        }

        // The neck in its buff, the suit's collar standing round it and its hood rolled behind.
        var buff = new Look(outfit.Buff, Kind.Softshell);
        sculpt
            .Part("neck", 0.02)
            .Cone(P(B.Neck, 0, -0.04, 0.004), P(B.Neck, 0, 0.095, -0.012), real ? 0.066 : 0.058, real ? 0.06 : 0.052, buff, [(B.Neck, 0.75), (B.Head, 0.25)]);
        sculpt.Join("neck", "trunk", P(B.Neck, 0, -0.02, 0), 0.1, 0.05);
        sculpt
            .Part("collar", 0.01)
            .Cylinder(P(B.Neck, 0, -0.05, 0.006), P(B.Neck, 0, 0.05, -0.002), 0.09, 0.082, 0.014, suit, [(B.Chest, 0.5), (B.Neck, 0.5)])
            .Cylinder(P(B.Neck, 0, -0.03, 0.004), P(B.Neck, 0, 0.2, -0.006), 0.066, 0.066, 0.004, suit, B.Neck, new Setting(Carve: true));
        sculpt.Part("hood").Ellipsoid(
            P(B.Neck, 0, 0.025, 0.088), V(0.112, 0.062, 0.058), suit, [(B.Chest, 0.6), (B.Neck, 0.4)],
            new Setting(Turn: Turned(B.Neck, -0.35), Quilt: new Quilt(0.05, 0.003)));

        foreach (var left in new[] { true, false })
        {
            var out_ = left ? -1 : 1;
            var clavicle = left ? B.ClavicleL : B.ClavicleR;
            var upper = left ? B.UpperArmL : B.UpperArmR;
            var fore = left ? B.ForearmL : B.ForearmR;
            var hand = left ? B.HandL : B.HandR;
            var thigh = left ? B.ThighL : B.ThighR;
            var shin = left ? B.ShinL : B.ShinR;
            var foot = left ? B.FootL : B.FootR;
            var arm = left ? "armL" : "armR";
            var leg = left ? "legL" : "legR";

            // The sleeve, quilted, from the shoulder down to the cuff.
            sculpt
                .Part(arm, 0.03)
                .Ball(P(upper, 0, 0.012, 0), 0.083, suit, [(upper, 0.6), (clavicle, 0.4)])
                .Cone(P(upper, 0, 0, 0), P(upper, 0, -0.29, 0), 0.077, 0.066, suit, upper, new Setting(Quilt: sleeve))
                .Ball(P(fore, 0, 0, 0), 0.064, suit, [(upper, 0.5), (fore, 0.5)])
                .Cone(P(fore, 0, 0, 0), P(fore, 0, -0.2, 0), 0.064, 0.057, suit, fore, new Setting(Quilt: sleeve));
            sculpt.Join(arm, "trunk", P(clavicle, out_ * 0.13, -0.015, 0.02), 0.13, 0.075);
            if (outfit.OnePiece)
            {
                sculpt
                    .Part(left ? "yokeL" : "yokeR")
                    .Band(arm, 0.003, [new Slab(P(upper, 0, 0.01, 0), Dir(upper, 0, 1, 0), 0.055)], panels, [(upper, 0.6), (clavicle, 0.4)]);
            }

            // The glove: its gauntlet over the cuff, the hand, four fingers bent to grip and the
            // thumb, the palm's leather. The palm faces the body.
            var glove = new Look(outfit.Gloves, Kind.Softshell);
            var palm = new Look(0x3a2b22, Kind.Leather);
            var handTurn = new Setting(Turn: rig.Turns[hand]);
            var gloved = sculpt
                .Part(left ? "gloveL" : "gloveR", 0.012)
                .Cylinder(P(fore, 0, -0.19, 0), P(hand, 0, -0.008, 0), 0.054, 0.047, 0.01, glove, [(fore, 0.6), (hand, 0.4)])
                .Box(P(hand, 0, -0.06, -0.004), V(0.022, 0.044, 0.041), 0.018, glove, hand, handTurn)
                .Box(P(hand, -out_ * 0.018, -0.062, -0.002), V(0.006, 0.037, 0.035), 0.005, palm, hand, handTurn);
            double[] acrosses = [-0.031, -0.0105, 0.0105, 0.031];
            double[] lengths = [0.95, 1, 0.97, 0.84];
            for (var finger = 0; finger < 4; finger++)
            {
                var across = acrosses[finger];
                var length = lengths[finger];
                var knuckle = P(hand, -out_ * 0.004, -0.094, across * 0.9);
                var middle = P(hand, -out_ * 0.017, -0.094 - 0.034 * length, across * 0.9);
                var fingertip = P(hand, -out_ * 0.033, -0.094 - 0.054 * length, across * 0.85);
                gloved.Cone(knuckle, middle, 0.0112, 0.0105, glove, hand).Cone(middle, fingertip, 0.0105, 0.0098, glove, hand);
            }
            gloved
                .Cone(P(hand, -out_ * 0.011, -0.034, -0.032), P(hand, -out_ * 0.027, -0.066, -0.05), 0.0135, 0.012, glove, hand)
                .Cone(P(hand, -out_ * 0.027, -0.066, -0.05), P(hand, -out_ * 0.038, -0.088, -0.045), 0.012, 0.011, glove, hand);

            // The leg, quilted in a down suit, plain in softshell trousers, with its knee.
            sculpt
                .Part(leg, 0.03)
                .Cone(P(thigh, 0, 0.07, 0), P(thigh, 0, -B.Thigh, 0), 0.099, 0.073, legs, thigh, Quilted(legQuilt))
                .Ball(P(shin, 0, 0, 0), 0.072, legs, [(thigh, 0.5), (shin, 0.5)])
                .Cone(P(shin, 0, 0, 0), P(shin, 0, worn is null ? -0.25 : -0.36, 0), 0.07, 0.064, legs, shin, Quilted(legQuilt));
            sculpt.Join(leg, "trunk", P(B.Pelvis, out_ * 0.1, -0.07, 0.01), 0.16, 0.06);
            if (outfit.OnePiece)
            {
                sculpt.Part(left ? "kneeL" : "kneeR").Band(
                    leg,
                    0.0035,
                    [new Slab(P(shin, 0, 0, 0), Dir(shin, 0, 1, 0), 0.08), new Slab(P(shin, 0, 0, 0.07), Dir(shin, 0, 0, 1), 0.07)],
                    panels,
                    [(thigh, 0.5), (shin, 0.5)]);
            }

            // The double boot: its gaiter to mid-shin, the shell, the rubber rand and the sole. With
            // real boots it is the far figure's only.
            var gaiter = new Look(outfit.Boots, Kind.Softshell);
            var rubber = new Look(0x17171b, Kind.Rubber);
            var trim = new Look(0x1c1d22, Kind.Softshell);
            var flat = new Setting(Turn: rig.Turns[foot]);
            sculpt
                .Part(left ? "bootL" : "bootR", 0.016)
                .Cylinder(P(shin, 0, -0.21, 0.003), P(shin, 0, -0.4, 0.002), 0.071, 0.068, 0.012, gaiter, shin)
                .Cylinder(P(shin, 0, -0.2, 0.003), P(shin, 0, -0.224, 0.003), 0.075, 0.075, 0.006, trim, shin)
                .Ball(P(foot, 0, 0.012, 0.006), 0.07, gaiter, [(foot, 0.5), (shin, 0.5)])
                .Box(P(foot, 0, -0.028, -0.043), V(0.058, 0.055, 0.148), 0.05, gaiter, foot, flat)
                .Box(P(foot, 0, -0.068, -0.044), V(0.0605, 0.022, 0.1535), 0.02, rubber, foot, flat)
                .Box(P(foot, 0, -0.088, -0.044), V(0.062, 0.012, 0.158), 0.008, rubber, foot, flat);
        }

        // The harness: its waist belt and leg loops.
        var webbing = new Look(0x4b5568, Kind.Webbing);
        var harness = sculpt.Part("harness").Band("trunk", 0.011, [new Slab(P(B.Pelvis, 0, 0.008, 0), Up, 0.024)], webbing, B.Pelvis);
        foreach (var left in new[] { true, false })
        {
            var thigh = left ? B.ThighL : B.ThighR;
            harness.Band(left ? "legL" : "legR", 0.01, [new Slab(P(thigh, 0, -0.095, 0), Dir(thigh, 0, 1, 0), 0.017)], webbing, thigh);
        }

        // The pack, its lid and pocket, the padded back, the straps round it; a Sherpa's is a tall
        // load with a rope coiled on top. With real gear, a real pack is worn near and this is its
        // likeness far off, its size, a little inside it, so it shades the real one only from within.
        const int Pk = B.Pack;
        var packLook = new Look(outfit.Pack, Kind.Cordura);
        var trimLook = new Look(outfit.PackTrim, Kind.Cordura);
        var pocket = new Look(Darker(outfit.Pack, 0.78), Kind.Cordura);
        var pack = sculpt.Part("pack", 0.02);
        var packSize = outfit.Load ? Carry.Load : Carry.Size;
        var depth = (PackModel.Front - PackModel.Back) * packSize;
        var tall = PackModel.Height * packSize;
        // The outside of its front, where the axe is strapped.
        var back = worn is null ? (outfit.Load ? 0.43 : 0.39) : Carry.Back + depth - Carry.Axe;
        if (worn is not null)
        {
            const double Inset = 0.045;
            pack
                .Box(P(Pk, 0, Carry.Foot + tall * 0.42, Carry.Back + depth / 2), V(PackModel.Foot / 2 * packSize - Inset, tall * 0.42 - Inset, depth / 2 - Inset), 0.06, packLook, Pk)
                .Ellipsoid(P(Pk, 0, Carry.Foot + tall * 0.86, Carry.Back + depth * 0.42), V(PackModel.Lid / 2 * packSize - Inset, tall * 0.1, depth * 0.38), trimLook, Pk);
        }
        else if (outfit.Load)
        {
            pack
                .Box(P(Pk, 0, 0.05, 0.305), V(0.17, 0.33, 0.125), 0.08, packLook, Pk)
                .Ellipsoid(P(Pk, 0, 0.385, 0.31), V(0.165, 0.06, 0.135), trimLook, Pk)
                .Box(P(Pk, 0, -0.07, 0.43), V(0.12, 0.15, 0.022), 0.02, pocket, Pk);
        }
        else
        {
            pack
                .Box(P(Pk, 0, -0.01, 0.285), V(0.15, 0.26, 0.105), 0.07, packLook, Pk)
                .Ellipsoid(P(Pk, 0, 0.245, 0.29), V(0.152, 0.058, 0.122), trimLook, Pk)
                .Box(P(Pk, 0, -0.08, 0.385), V(0.105, 0.13, 0.02), 0.02, pocket, Pk);
        }
        pack.Box(P(Pk, 0, -0.02, 0.172), V(0.12, 0.22, 0.022), 0.02, strap, Pk);
        sculpt
            .Part("packStraps")
            .Band("pack", 0.006, [new Slab(P(Pk, 0, 0.09, 0), Up, 0.011)], strap, Pk)
            .Band("pack", 0.006, [new Slab(P(Pk, 0, -0.12, 0), Up, 0.011)], strap, Pk);
        // Its shoulder straps over the suit, the strap across the chest and the hip belt.
        var carry = sculpt.Part("carry");
        foreach (var out_ in new[] { -1, 1 })
        {
            carry.Band(
                "trunk",
                0.016,
                [new Slab(P(B.Chest, out_ * 0.098, 0, 0), V(1, 0, 0), 0.027), new Slab(P(B.Chest, 0, 0.06, 0), Up, 0.18)],
                strap,
                [(B.Chest, 0.75), (out_ < 0 ? B.ClavicleL : B.ClavicleR, 0.25)]);
        }
        carry
            .Band(
                "trunk",
                0.012,
                [new Slab(P(B.Chest, 0, 0.085, 0), Up, 0.009), new Slab(P(B.Chest, 0, 0, -0.2), V(0, 0, 1), 0.12), new Slab(P(B.Chest, 0, 0, 0), V(1, 0, 0), 0.1)],
                strap,
                B.Chest)
            .Band("trunk", 0.018, [new Slab(P(B.Pelvis, 0, 0.082, 0), Up, 0.022)], trimLook, B.Pelvis);

        // The head: a real one, drawn apart, or else sculpted: the skull under its cap or hair, the
        // face, the ears. Over it the helmet with its vents, goggles or glacier glasses, and the buff,
        // over the mouth or pulled down round the neck when the face is a real one.
        const int H = B.Head;
        var skin = new Look(outfit.Skin, Kind.Skin);
        var hair = new Look(outfit.Hair, Kind.Softshell);
        if (!real)
        {
            sculpt
                .Part("head", 0.02)
                .Ellipsoid(P(H, 0, 0.1, 0.004), V(0.077, 0.104, 0.096), hair, H)
                .Ellipsoid(P(H, 0, 0.042, -0.048), V(0.061, 0.058, 0.06), skin, H)
                .Ellipsoid(P(H, 0, 0.122, -0.079), V(0.066, 0.024, 0.026), skin, H)
                .Ball(P(H, -0.042, 0.078, -0.07), 0.028, skin, H)
                .Ball(P(H, 0.042, 0.078, -0.07), 0.028, skin, H)
                .Cone(P(H, 0, 0.112, -0.093), P(H, 0, 0.078, -0.115), 0.0105, 0.0135, skin, H)
                .Ellipsoid(P(H, -0.078, 0.092, 0.004), V(0.012, 0.03, 0.02), skin, H)
                .Ellipsoid(P(H, 0.078, 0.092, 0.004), V(0.012, 0.03, 0.02), skin, H);
        }
        var (eyeX, eyeY, eyeZ) = fit?.Eyes ?? V(-0.032, 0.114, -0.088);
        var crown = eyeY + 0.03;
        var brow = eyeZ - 0.03;
        var shell = new Look(outfit.Helmet, Kind.Plastic);
        // The helmet: a smooth shell over the head cut off at its rim, which is rounded and runs
        // higher over the brow than at the nape.
        var dome = fit is null ? V(0, 0.143, -0.004) : V(0, crown, (fit.Max.Z + brow) / 2);
        var domeRadii = fit is null
            ? V(0.106, 0.092, 0.128)
            : V(0.112, Math.Max(fit.Max.Y - crown + 0.022, 0.1), (fit.Max.Z - brow) / 2 + 0.02);
        if (worn is null)
        {
            sculpt.Part("helmetForm", 0, true).Ellipsoid(P(H, dome.X, dome.Y, dome.Z), domeRadii, shell, H);
            var helmet = sculpt
                .Part("helmet", 0.01)
                .Band("helmetForm", 0, [new Slab(P(H, 0, 0.2121, 0.0573), Dir(H, 0, 0.9654, 0.2607), 0.1183)], shell, H, 0.03);
            foreach (var across in new[] { -0.034, 0, 0.034 })
            {
                helmet.Box(P(H, across, fit is null ? 0.236 : fit.Max.Y + 0.028, 0), V(0.0065, 0.015, 0.05), 0.004, shell, H, new Setting(Carve: true));
            }
        }
        // Goggles' strap round the helmet; the goggles and the glasses themselves are rigid gear.
        var goggles = outfit.Eyewear == Eyewear.Goggles;
        if (goggles && worn is null)
        {
            sculpt
                .Part("goggles", 0.004)
                .Band("helmet", 0.004, [new Slab(P(H, 0, eyeY + 0.008, 0), Up, 0.013)], new Look(0x2a2c34, Kind.Webbing), H);
        }
        if (real)
        {
            sculpt
                .Part("buff", 0.006)
                .Band("neck", 0.011, [new Slab(P(B.Neck, 0, 0.03, 0), Up, 0.065)], buff, [(B.Neck, 0.75), (B.Head, 0.25)]);
        }
        else
        {
            sculpt
                .Part("buff", 0.006)
                .Band("head", 0.007, [new Slab(P(H, 0, goggles ? 0.045 : 0.032, 0), Up, goggles ? 0.055 : 0.045)], buff, H);
        }

        // The rigid gear: crampons, the harness's hardware, the axe on the pack, the headlamp.
        var gear = new List<Piece>();
        void Rigid(Solid solid, int bone, Kind kind, bool head = false, bool small = true, bool axe = false) =>
            gear.Add(new Piece(RigidPiece(solid.Build(), bone, kind, rig, sculpt), head, small, axe));
        var looks = GearLooks(outfit);
        // A piece of real gear, put in its bone's frame by `place`, each part with its look: mirrored
        // side to side if asked, a part's own turn first if it has one (`Extra`), and its points
        // shared with a second bone by their height in the frame (`Blend`).
        void Wear(IReadOnlyList<GearPart> parts, Affine place, int bone, bool head, bool small, Wearing? options = null)
        {
            options ??= new Wearing();
            foreach (var (role, geometry) in parts)
            {
                var look = looks.TryGetValue(role, out var found) ? found : looks["steel"];
                var whole = options.Extra is not null && options.Extra.TryGetValue(role, out var own) ? place * own : place;
                var placed = Placed(geometry, whole, look.Colour, options.Mirror, options.Dyed?.Contains(role) ?? false);
                (int Bone, float[] Shares)? other = null;
                if (options.Blend is { } blend)
                {
                    var position = placed[Geometry.Position];
                    var shares = new float[position.Count];
                    for (var point = 0; point < position.Count; point++)
                    {
                        shares[point] = (float)blend.Share(position[point, 1]);
                    }
                    other = (blend.Bone, shares);
                }
                gear.Add(new Piece(RigidPiece(placed, bone, look.Kind, rig, sculpt, other), head, small, options.Axe));
            }
        }
        foreach (var foot in worn is null ? [] : new[] { B.FootL, B.FootR })
        {
            // Real boots and crampons, the right ones the left's mirror; a boot's shaft bends with the
            // shin above the ankle.
            var right = foot == B.FootR;
            Wear(worn!.Piece("boot"), Affine.Identity, foot, false, true, new Wearing(
                Mirror: right,
                Blend: (right ? B.ShinR : B.ShinL, y => 0.85 * Smoothstep(y, 0, 0.11))));
            // The crampons sized to the boot: a little narrower and shorter than the model came.
            Wear(worn.Piece("crampon"), Affine.Scale(0.86, 1, 0.96), foot, false, true, new Wearing(Mirror: right));
        }
        foreach (var foot in worn is null ? new[] { B.FootL, B.FootR } : [])
        {
            var crampon = new Solid()
                .Box(Steel, new Placing(V(-0.046, -0.104, -0.045), V(0.008, 0.007, 0.27)))
                .Box(Steel, new Placing(V(0.046, -0.104, -0.045), V(0.008, 0.007, 0.27)))
                .Box(Steel, new Placing(V(0, -0.104, -0.02), V(0.1, 0.005, 0.012)))
                .Box(Steel, new Placing(V(0, -0.072, -0.196), V(0.11, 0.006, 0.008), V(0.6, 0, 0)))
                .Box(Steel, new Placing(V(0, -0.07, 0.1), V(0.075, 0.032, 0.006)));
            foreach (var along in new[] { -0.175, -0.125, -0.05, 0.035, 0.085 })
            {
                foreach (var across in new[] { -0.046, 0.046 })
                {
                    crampon.Tube(Steel, new Placing(V(across, -0.119, along), V(0.009, 0.03, 0.006), V(Math.PI, 0, 0)), 0.15, 4);
                }
            }
            foreach (var across in new[] { -0.02, 0.02 })
            {
                crampon.Tube(Steel, new Placing(V(across, -0.108, -0.214), V(0.008, 0.045, 0.006), V(-Math.PI / 2 - 0.35, 0, 0)), 0.15, 4);
            }
            Rigid(crampon, foot, Kind.Metal);
            Rigid(new Solid().Ring(0x1d1e24, new Placing(V(0, 0.03, -0.004), V(0.152, 1, 0.162)), 0.016), foot, Kind.Webbing);
        }
        var hardware = new Solid().Ring(0xb3261e, new Placing(V(0, -0.058, -0.168), V(0.064, 0.06, 0.064), V(0, 0, Math.PI / 2)), 0.25);
        Rigid(hardware, B.Pelvis, Kind.Webbing);
        var carabiners = new Solid().Ring(0xc9a43a, new Placing(V(0, -0.1, -0.172), V(0.034, 0.034, 0.062), V(Math.PI / 2, 0, 0)), 0.3);
        int[] colours = [0xc9a43a, 0x3a6fc9, 0xb83a3a, 0x8a8f99, 0x3ab06a, 0x8a8f99];
        (double Across, double Along)[] loops = [(-0.19, -0.075), (-0.2, -0.015), (-0.192, 0.05), (0.19, -0.075), (0.2, -0.015), (0.192, 0.05)];
        for (var index = 0; index < loops.Length; index++)
        {
            var (across, along) = loops[index];
            carabiners.Ring(colours[index], new Placing(V(across, -0.045, along), V(0.034, 0.034, 0.06), V(Math.PI / 2, 0, 0)), 0.3);
        }
        Rigid(carabiners, B.Pelvis, Kind.Metal);
        if (worn is null)
        {
            var axe = new Solid()
                .Tube(0x2f4f86, new Placing(V(-0.09, 0.03, back), V(0.022, 0.52, 0.026)))
                .Box(0x5d6470, new Placing(V(-0.09, -0.24, back), V(0.2, 0.024, 0.016)))
                .Box(0x5d6470, new Placing(V(-0.18, -0.252, back), V(0.03, 0.026, 0.016), V(0, 0, 0.5)))
                .Tube(Steel, new Placing(V(-0.09, 0.31, back), V(0.018, 0.05, 0.018)), 0.2, 6);
            Rigid(axe, Pk, Kind.Metal, false, false, true);
        }
        else
        {
            // The real pack: its back panel on the back, its foot at the small of the back; its bag in
            // the outfit's colour, as bright or dark as the model's own, its buckles and webbing as
            // they are. The real axe over its front, head down.
            Wear(
                worn.Piece("pack"),
                Affine.Compose(V(0, Carry.Foot, Carry.Back - PackModel.Back * packSize), Quat.FromEuler(-Carry.Lift, 0, 0), V(packSize, packSize, packSize)),
                Pk,
                false,
                true,
                new Wearing(Dyed: ["bag", "trim"]));
            Wear(worn.Piece("axe"), Affine.Translation(0, 0, back), Pk, false, false, new Wearing(Axe: true));
        }
        if (outfit.Load)
        {
            // The rope coiled on the load: its loops stacked, two turns of it round them.
            var coil = new Solid();
            for (var layer = 0; layer < 6; layer++)
            {
                var across = 0.255 - 0.008 * layer;
                coil.Ring(0xb8352a, new Placing(V(0.004 * (layer % 2), 0.447 + 0.017 * layer, 0.31 - 0.003 * layer), V(across, across, across * 0.96)), 0.1, 32);
            }
            foreach (var across in new[] { -0.08, 0.08 })
            {
                coil.Ring(0x9e2c23, new Placing(V(across, 0.49, 0.31), V(0.08, 0.08, 0.12), V(0, 0, Math.PI / 2)), 0.2, 20);
            }
            Rigid(coil, Pk, Kind.Rope, false, false);
        }
        // Over the eyes: ski goggles, a curved lens in its black foam frame; or glacier glasses, two
        // dark round lenses in their frames with leather shields at the sides and arms to the ears.
        var frames = new Solid();
        var lenses = new Solid();
        // A real helmet's and goggles' size, for the head they're on.
        var width = fit is null ? 0.19 : fit.Max.X - fit.Min.X;
        var size = Math.Min(Math.Max(width / 0.2, 0.9), 1.12);
        var framed = false;
        if (goggles && worn is not null)
        {
            // Real goggles, their lens five centimetres in front of the eyes, clear of the brow and
            // the bridge of the nose, their top tucked under the helmet's rim; the band rises from them
            // round the helmet's back, wide enough to go round it.
            var wide = size * 1.05;
            Wear(
                worn.Piece("goggles"),
                Affine.Compose(V(0, eyeY + 0.004, eyeZ - 0.05), Quat.Identity, V(wide, wide, wide)),
                H,
                true,
                true,
                new Wearing(Extra: new Dictionary<string, Affine> { ["band"] = Affine.RotationX(-0.24) * Affine.Scale(BandWider, 1, 1.08) }));
        }
        else if (goggles)
        {
            frames.Ball(0x1b1c20, new Placing(V(0, eyeY + 0.006, eyeZ - 0.004), V(0.079, 0.026, 0.026)), 32);
            lenses.Ball(0x5a3f22, new Placing(V(0, eyeY + 0.006, eyeZ - 0.01), V(0.073, 0.021, 0.027)), 32);
            framed = true;
        }
        else
        {
            var across = Math.Abs(eyeX);
            foreach (var out_ in new[] { -1, 1 })
            {
                var at = V(out_ * across, eyeY + 0.001, eyeZ - 0.025);
                var yaw = -out_ * 0.28;
                frames.Ball(0x17181c, new Placing(V(at.X, at.Y, at.Z + 0.002), V(0.0285, 0.0205, 0.006), V(0, yaw, 0)), 24);
                lenses.Ball(0x101216, new Placing(at, V(0.026, 0.0185, 0.0065), V(0, yaw, 0)), 24);
                // The arm back to the ear, and the side shield.
                var from = V(out_ * (across + 0.026), eyeY + 0.004, eyeZ - 0.016);
                var to = V(out_ * (across + 0.044), eyeY - 0.002, eyeZ + 0.085);
                var length = from.DistanceTo(to);
                frames
                    .Box(0x17181c, new Placing((from + to) / 2, V(0.003, 0.0045, length), V(0, Math.Atan2(to.X - from.X, to.Z - from.Z), 0)))
                    .Box(0x2a2420, new Placing(V(out_ * (across + 0.03), eyeY + 0.001, eyeZ - 0.003), V(0.003, 0.022, 0.024), V(0, out_ * 0.35, 0)));
            }
            frames.Box(0x17181c, new Placing(V(0, eyeY + 0.006, eyeZ - 0.029), V(0.014, 0.004, 0.004)));
            framed = true;
        }
        if (framed)
        {
            Rigid(frames, H, Kind.Plastic, true);
            Rigid(lenses, H, Kind.Lens, true);
        }
        // The headlamp on the helmet's front, tipped with its slope.
        const double Rise = 0.045;
        var lampY = dome.Y + Rise;
        var lampZ = dome.Z - domeRadii.Z * Math.Sqrt(1 - Math.Pow(Rise / domeRadii.Y, 2)) - 0.012;
        var tip = Math.Atan2(Rise * domeRadii.Z, domeRadii.Y * domeRadii.Y);
        if (worn is not null)
        {
            // The real helmet sits as climbers wear one: its rim's front on the brow, just above the
            // glasses, or on the goggles' top; its sides down to the temples, over the ears' tops; its
            // back over the back of the head. Its model is taller for its width than a head is deep
            // from crown to brow, so it is made lower; its cradle then sits a few centimetres over the
            // crown, as a helmet's harness holds it.
            var parts = worn.Piece("helmet");
            var shellGeometry = parts.FirstOrDefault(part => part.Role == "shell")?.Geometry;
            var rim = shellGeometry is null ? ((double Rim, double LampY, double LampZ, double Tip)?)null : Front(shellGeometry);
            var middle = fit is null ? 0.004 : (fit.Min.Z + fit.Max.Z) / 2;
            var top = fit is null ? 0.204 : fit.Max.Y;
            var snug = size * HelmetSnug;
            var low = snug * HelmetLow;
            var browAt = eyeY + (goggles ? 0.03 : 0.022);
            var crownAt = Math.Max(browAt - (rim?.Rim ?? -0.12) * low, top + 0.004);
            Wear(parts, Affine.Compose(V(0, crownAt, middle), Quat.Identity, V(snug, low, snug)), H, true, false);
            lampY = crownAt + (rim?.LampY ?? -0.07) * low;
            lampZ = middle + (rim?.LampZ ?? -0.14) * snug - 0.012;
            tip = Math.Atan(Math.Tan(rim?.Tip ?? 0.3) * HelmetLow);
        }
        var lamp = new Solid().Box(0x24262c, new Placing(V(0, lampY, lampZ), V(0.05, 0.032, 0.024), V(tip, 0, 0)));
        Rigid(lamp, H, Kind.Plastic, true);
        Rigid(new Solid().Tube(0x2c3138, new Placing(V(0, lampY, lampZ - 0.0125), V(0.019, 0.004, 0.019), V(Math.PI / 2 + tip, 0, 0)), 1, 16), H, Kind.Lens, true);
        return (sculpt, gear);
    }

    /// <summary>The looks of real gear's parts, by their roles, for an outfit.</summary>
    private static Dictionary<string, Look> GearLooks(Outfit outfit) => new()
    {
        ["shell"] = new(outfit.Helmet, Kind.Plastic),
        ["cradle"] = new(0x1c1d22, Kind.Plastic),
        ["strap"] = new(0x1b1c21, Kind.Webbing),
        ["buckle"] = new(0xd2671f, Kind.Plastic),
        ["lens"] = new(0x6b3d18, Kind.Lens),
        ["frame"] = new(0x17181c, Kind.Rubber),
        ["band"] = new(0x2a2c34, Kind.Webbing),
        ["steel"] = new(Steel, Kind.Metal),
        ["plate"] = new(0xcf8f1d, Kind.Plastic),
        ["binding"] = new(0xd8b21f, Kind.Plastic),
        // The axe's shaft: aluminium, anodised dark.
        ["shaft"] = new(0x2b3038, Kind.Metal),
        ["boot"] = new(0x4a3c30, Kind.Leather),
        ["bag"] = new(outfit.Pack, Kind.Cordura),
        // The real pack's lower and side panels, a shade of its colour as the model's navy is.
        ["trim"] = new(Darker(outfit.Pack, 0.55), Kind.Cordura),
        ["fittings"] = new(0x1b1c21, Kind.Webbing),
    };

    /// <summary>A real helmet's front, as it comes: how far below its cradle's top its rim is at the
    /// front, and where on its front, and tipped how far, a headlamp sits, five centimetres above that.</summary>
    private static (double Rim, double LampY, double LampZ, double Tip) Front(Geometry shell)
    {
        var position = shell[Geometry.Position];
        var foremost = double.PositiveInfinity;
        for (var point = 0; point < position.Count; point++)
        {
            foremost = Math.Min(foremost, position[point, 2]);
        }
        var rim = double.PositiveInfinity;
        for (var point = 0; point < position.Count; point++)
        {
            if (position[point, 2] < foremost + 0.04)
            {
                rim = Math.Min(rim, position[point, 1]);
            }
        }
        // The shell's front down its middle at two heights: where the lamp goes, and how it slopes.
        double FrontAt(double height)
        {
            var front = double.PositiveInfinity;
            for (var point = 0; point < position.Count; point++)
            {
                if (Math.Abs(position[point, 0]) < 0.02 && Math.Abs(position[point, 1] - height) < 0.012)
                {
                    front = Math.Min(front, position[point, 2]);
                }
            }
            return double.IsFinite(front) ? front : foremost;
        }
        var lampY = rim + 0.05;
        var lampZ = FrontAt(lampY);
        var tip = Math.Atan2(FrontAt(lampY + 0.02) - FrontAt(lampY - 0.02), 0.04);
        return (rim, lampY, lampZ, tip);
    }

    /// <summary>A real part put in its bone's frame, coloured all over (a scanned part in its scan's
    /// own colours; a dyed one in the colour as bright as its own are), and mirrored side to side if
    /// asked: its triangles then turned the other way round, so their fronts stay outward.</summary>
    private static Geometry Placed(Geometry part, Affine place, int colour, bool mirror, bool dyed = false)
    {
        var geometry = part.Clone();
        geometry.Apply(place);
        if (mirror)
        {
            geometry.Apply(Affine.Scale(-1, 1, 1));
            if (geometry.Index is not null)
            {
                geometry.Flip();
            }
        }
        var count = geometry.Count;
        var linear = Colours.Linear(colour);
        var colours = new float[count * 3];
        var own = geometry.Has(Geometry.Colour) ? geometry[Geometry.Colour] : null;
        for (var point = 0; point < count; point++)
        {
            var value = linear;
            if (own is not null)
            {
                var scanned = new V3(Colours.Linear(own[point, 0]), Colours.Linear(own[point, 1]), Colours.Linear(own[point, 2]));
                value = dyed ? scanned.Times(linear) : scanned;
            }
            colours[3 * point] = (float)value.X;
            colours[3 * point + 1] = (float)value.Y;
            colours[3 * point + 2] = (float)value.Z;
        }
        geometry.Remove(Geometry.Colour);
        geometry.Remove(Geometry.Uv);
        geometry.Set("aColor", colours, 3);
        return geometry;
    }

    /// <summary>A colour a shade darker.</summary>
    private static int Darker(int colour, double by)
    {
        static int Round(double value) => (int)Math.Floor(value + 0.5);
        var r = Round(((colour >> 16) & 255) * by);
        var g = Round(((colour >> 8) & 255) * by);
        var b = Round((colour & 255) * by);
        return (r << 16) | (g << 8) | b;
    }

    private static double Smoothstep(double x, double min, double max)
    {
        if (x <= min)
        {
            return 0;
        }
        if (x >= max)
        {
            return 1;
        }
        x = (x - min) / (max - min);
        return x * x * (3 - 2 * x);
    }

    /// <summary>A rigid piece of gear on one bone: coloured and made in the bone's frame, put in the
    /// rest pose, its points shaded by the sculpt round them; some of each point's share given to a
    /// second bone, if there is one (<paramref name="other"/>).</summary>
    private static Geometry RigidPiece(Geometry geometry, int bone, Kind kind, ClimberRig rig, Sculpt sculpt, (int Bone, float[] Shares)? other = null)
    {
        geometry.Apply(Affine.Compose(rig.Places[bone], rig.Turns[bone], V3.One));
        var position = geometry[Geometry.Position];
        var normal = geometry[Geometry.Normal];
        var count = position.Count;
        var open = new float[count];
        for (var point = 0; point < count; point++)
        {
            open[point] = (float)sculpt.Openness(position[point, 0], position[point, 1], position[point, 2], normal[point, 0], normal[point, 1], normal[point, 2]);
        }
        var bones = new float[count * 4];
        var shares = new float[count * 4];
        for (var point = 0; point < count; point++)
        {
            var given = other?.Shares[point] ?? 0f;
            bones[4 * point] = bone;
            shares[4 * point] = 1 - given;
            bones[4 * point + 1] = other?.Bone ?? 0;
            shares[4 * point + 1] = given;
        }
        var stuff = (float)kind;
        geometry.Set("aColor2", geometry["aColor"].Clone());
        geometry.Set("aKind", Channel.Filled(count, stuff));
        geometry.Set("aKind2", Channel.Filled(count, stuff));
        geometry.Set("aSide", Channel.Filled(count, (float)-Sculpt.Side));
        geometry.Set("aOcclusion", open, 1);
        geometry.Set(Geometry.Bones, bones, 4);
        geometry.Set(Geometry.Weights, shares, 4);
        return geometry;
    }
}
