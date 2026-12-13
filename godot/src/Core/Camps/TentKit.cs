using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;

namespace Everest.Core.Camps;

/// <summary>What the tent's inside shows of the climb: whether its stove burns, with the pot on
/// it, and the steam over it; whether the climber is in, their boots and crampons left in the
/// vestibule; how many meals and canisters of gas the camp has; and whether the lantern is lit.</summary>
public sealed record KitState(bool Burning, double Steam, bool Home, int Meals, int Canisters, bool Lit)
{
    /// <summary>Before the climb has said anything of a tent: nothing burning, nobody home, no
    /// meals or gas counted, the lantern out (today's scene's first).</summary>
    public static readonly KitState Before = new(false, 0, false, 0, 0, false);
}

/// <summary>
/// What's in a camp's tent (#454, today's <c>TentKit</c>, #314), the 2D tent's kit in 3D: in the
/// vestibule the boots and crampons, the stove on its board with the pot and a mug, the gas, and
/// the sack of snow; in the room the foam mat and the pad on it, the sleeping bag behind the seat
/// and the pillow in its hood, the pack against the wall with its axe, second tool and jumar (a
/// real pack's model where there is one, #334), the bottles by the seat, the meals' pouches, the
/// radio on the pad, the mesh pocket on the wall by the door with the messenger and the weather
/// meter in it, the gear loft under the roof, socks drying on a line, and the lantern hung from
/// the peak; and at Base Camp the guitar against the wall. In the tent's own frame
/// (<see cref="TentForm"/>); what changes with the climb shows or hides (<see cref="KitState"/>).
/// </summary>
public sealed class TentKit
{
    /// <summary>Where they sit, in metres from the door's end and across: in the room's middle, a
    /// metre and more from its front wall; and where they sit to cook, up at the door.</summary>
    public static readonly (double Along, double Across) Seat = (2.05, 0.32);
    public static readonly (double Along, double Across) Cook = (1.42, 0);
    /// <summary>Where the lantern hangs from the inner tent's peak, metres in, and how far under it.</summary>
    public static readonly (double Along, double Under) Lantern = (2.25, 0.2);
    /// <summary>The mats under the seat: their top, how wide, how long and where they begin.</summary>
    public static readonly (double Top, double Wide, double Long, double From) Mats = (0.1, 0.52, 1.83, 1.24);
    /// <summary>Where the pack stands by the wall behind the seat, metres across and in: its front
    /// turned this much towards the door, its top leant this much onto the sloping wall, on the edge
    /// of its foot this far out from its middle.</summary>
    public static readonly (double Across, double Along, double Turn, double Lean, double Foot) Pack = (-0.44, 2.45, 0.2, 0.18, 0.2);
    /// <summary>Where the boxes drawn for the pack where there's no model of it stand, across.</summary>
    private const double PackBoxes = -0.66;
    /// <summary>How far in front of the pack's middle its axe and second tool stand: its front face,
    /// as the model has it and as the boxes have it.</summary>
    private static readonly (double Model, double Boxes) PackFront = (0.26, 0.125);
    /// <summary>How far the axe and tool lean back onto the model's front, which slopes back to its lid.</summary>
    private const double OntoFront = 0.19;
    /// <summary>Where the stove stands in the vestibule, and the pot on it.</summary>
    public static readonly (double Along, double Across) Stove = (0.84, -0.02);
    private const int Wood = 0xa8865a;
    private const int Foam = 0xd6b23e;
    private const int Pad = 0x2f5a86;
    private const int Bag = 0xb1281f;
    private const int BagInside = 0x2a1d1c;
    private const int Gas = 0x2d64b3;
    private const int Pot = 0x99a2ac;
    private const int Mug = 0xd8682a;
    private const int Pouch = 0xd5762c;
    private const int Foil = 0xc9cdd2;
    private const int Sack = 0x3a6fb0;
    private const int Wool = 0x7d8490;
    private static readonly (int Heel, int Cuff) Sock = (0x9a2f2a, 0xd9d6cf);
    private static readonly (int Back, int Mesh, int Trim) Pocket = (0x2b2f36, 0x1c1f24, 0x111317);
    private static readonly int[] Nalgene = [0x3e7cc4, 0xe27a2b];
    private static readonly (int Body, int Neck, int Top) Guitar = (0xa7743c, 0x5a3a1e, 0xcf9b5c);
    private static readonly (int Shell, int Cuff) Boot = (0xe0b52a, 0x1d1f24);

    private readonly TentForm _form;

    /// <param name="form">The tent's shape.</param>
    /// <param name="guitar">Whether it's Base Camp's, with the guitar.</param>
    /// <param name="modelled">Whether the pack is drawn from its model (<see cref="PackStanding"/>);
    /// boxes stand for it if not.</param>
    public TentKit(TentForm form, bool guitar, bool modelled)
    {
        _form = form;
        var cloth = new CampSolid();
        var metal = new CampSolid();
        FloorKit(cloth, metal, modelled);
        VestibuleKit(cloth, metal);
        Walls(cloth, metal);
        if (guitar)
        {
            GuitarKit(cloth, metal);
        }
        Cloth = cloth.Build();
        Metal = metal.Build();
        Flame = FlameShape().Build();
        Steam = new Steam(Stove.Across, 0.275, -Stove.Along, 0.065);
        Globe = GlobeShape().Build();
        Boots = BootsShape().Build();
        Pouches = Enumerable.Range(0, 6).Select(index => PouchShape(index).Build()).ToArray();
        Canisters = Enumerable.Range(0, 2).Select(index => CanisterShape(index).Build()).ToArray();
        Triangles = new[] { Cloth, Metal, Flame, Globe, Boots }.Concat(Pouches).Concat(Canisters).Sum(geometry => geometry.Triangles);
    }

    /// <summary>What's always there, in cloth and plastic, and in metal.</summary>
    public Geometry Cloth { get; }
    public Geometry Metal { get; }

    /// <summary>What glows by its own light: the stove's flame, while it burns, and the lantern's globe, lit.</summary>
    public Geometry Flame { get; }
    public Geometry Globe { get; }

    /// <summary>The steam off the pot.</summary>
    public Steam Steam { get; }

    /// <summary>The climber's boots and crampons in the vestibule, while they're in (cloth).</summary>
    public Geometry Boots { get; }

    /// <summary>The meals' pouches (cloth) and the gas's canisters (metal), as many shown as the camp has.</summary>
    public IReadOnlyList<Geometry> Pouches { get; }
    public IReadOnlyList<Geometry> Canisters { get; }

    /// <summary>How many triangles it has, the pack's model left out.</summary>
    public int Triangles { get; }

    /// <summary>How tall the stove's flame stands, a share of its own height, <paramref name="seconds"/>
    /// into the picture: it flickers.</summary>
    public static double Flicker(double seconds) => 0.85 + 0.15 * Math.Sin(seconds * 23) * Math.Sin(seconds * 7.3);

    /// <summary>How the pack's model stands in the tent: turned to the door, its top leant onto the
    /// wall on its left, resting on its foot's edge by the wall.</summary>
    public static Affine PackStanding() =>
        Affine.Compose(new V3(Pack.Across, Math.Sin(Pack.Lean) * Pack.Foot, -Pack.Along), Quat.FromEuler(0, Pack.Turn, Pack.Lean), V3.One);

    /// <summary>Where a point on the inner tent's wall is on one side, <paramref name="side"/> −1
    /// or 1, <paramref name="along"/> in and <paramref name="up"/> metres over the floor.</summary>
    private V3 OnWall(int side, double along, double up)
    {
        var low = OutTo(side, along, up);
        var at = _form.Inner(new OnFly(along, side * low));
        return new V3(at.X - side * 0.02, at.Y, at.Z);
    }

    /// <summary>How far out across the inner tent its wall is <paramref name="up"/> metres over the
    /// floor, found by halves.</summary>
    private double OutTo(int side, double along, double up)
    {
        var low = 0.0;
        var high = 1.0;
        for (var step = 0; step < 30; step++)
        {
            var middle = (low + high) / 2;
            if (_form.Inner(new OnFly(along, side * middle)).Y > up)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }
        return low;
    }

    /// <summary>Where a thing lies flat on the inner tent's wall on one side, <paramref name="along"/>
    /// in and its middle <paramref name="up"/> metres over the floor: its own <c>x</c> out from the
    /// wall into the tent, its <c>y</c> up the wall, its <c>z</c> along the tent toward the door.</summary>
    private Affine OnWallFacing(int side, double along, double up)
    {
        var low = OutTo(side, along, up);
        V3 At(double a, double share) => _form.Inner(new OnFly(a, side * share));
        var point = At(along, low);
        // Up the wall toward its crest, and along it toward the door.
        var upWall = (At(along, low - 0.01) - At(along, low + 0.01)).Normalized();
        var toDoor = new V3(0, 0, 1);
        var inward = upWall.Cross(toDoor).Normalized();
        if (inward.X * side > 0)
        {
            inward = -inward;
        }
        var alongWall = inward.Cross(upWall).Normalized();
        return new Affine(inward, upWall, alongWall, point + inward * 0.006);
    }

    /// <summary>On the floor of the room: the mats, the sleeping bag and its pillow, the pack
    /// (boxes unless it is <paramref name="modelled"/>), its axe, tool and jumar, the bottles, the radio.</summary>
    private static void FloorKit(CampSolid cloth, CampSolid metal, bool modelled)
    {
        var middle = -(Mats.From + Mats.Long / 2);
        var x = Seat.Across;
        // The foam mat, folded flat, its dimples in rows, and the pad on it, in its baffles.
        cloth.Box(Foam, new Placing(new V3(x, 0.012, middle), new V3(Mats.Wide, 0.02, Mats.Long)));
        for (var row = 0; row < 14; row++)
        {
            var z = -(Mats.From + 0.07 + row * 0.13);
            cloth.Box(0xb18d2a, new Placing(new V3(x, 0.021, z), new V3(Mats.Wide - 0.01, 0.004, 0.012)));
        }
        for (var baffle = 0; baffle < 11; baffle++)
        {
            var z = -(Mats.From + 0.09 + baffle * 0.165);
            cloth.Tube(Pad, new Placing(new V3(x, 0.062, z), new V3(0.085, Mats.Wide - 0.04, 0.085), new V3(0, 0, Math.PI / 2)), 1, 10);
        }
        cloth.Box(0x264a70, new Placing(new V3(x, 0.055, middle), new V3(Mats.Wide - 0.02, 0.06, Mats.Long - 0.02)));
        // The sleeping bag pushed back behind the seat, its foot bunched up, its hood at the back,
        // a stuff sack for a pillow in it.
        const double bagFrom = 2.36;
        const double bagTo = 3.42;
        const double bag = bagTo - bagFrom;
        cloth.Limb(Bag, bag, 0.25, 0.19, 9, new Placing(new V3(x, 0.17, -bagTo), new V3(1, 1, 0.5), new V3(-Math.PI / 2, 0, 0)));
        cloth.Ball(Bag, new Placing(new V3(x, 0.17, -(bagTo - 0.04)), new V3(0.25, 0.12, 0.16)))
            .Ball(BagInside, new Placing(new V3(x, 0.215, -(bagTo - 0.16)), new V3(0.13, 0.05, 0.12)))
            .Ball(0x4f6377, new Placing(new V3(x, 0.23, -(bagTo - 0.17)), new V3(0.14, 0.055, 0.1)))
            .Box(BagInside, new Placing(new V3(x + 0.2, 0.17, -(bagFrom + bag * 0.45)), new V3(0.01, 0.02, bag * 0.8)));
        // The pack against the wall, drawn as boxes where there's no model of it; its axe and
        // second tool strapped on, the jumar on a loop.
        var pack = (X: modelled ? Pack.Across : PackBoxes, Along: Pack.Along);
        var lean = Pack.Lean;
        var front = modelled ? PackFront.Model : PackFront.Boxes;
        if (!modelled)
        {
            var turn = new V3(0, Pack.Turn, -lean);
            cloth.Box(CampColours.Pack, new Placing(new V3(pack.X, 0.33, -pack.Along), new V3(0.3, 0.62, 0.24), turn))
                .Ball(CampColours.Pack, new Placing(new V3(pack.X + 0.055, 0.64, -pack.Along), new V3(0.16, 0.08, 0.13), turn))
                .Box(CampColours.PackLid, new Placing(new V3(pack.X + 0.06, 0.66, -pack.Along), new V3(0.27, 0.06, 0.22), turn))
                .Box(CampColours.Strap, new Placing(new V3(pack.X + 0.02, 0.45, -pack.Along + 0.125), new V3(0.3, 0.025, 0.012), turn))
                .Box(CampColours.Strap, new Placing(new V3(pack.X - 0.01, 0.22, -pack.Along + 0.125), new V3(0.3, 0.025, 0.012), turn));
        }
        // The axe and the second tool strapped on its front, heads up, the tool's pick the other
        // way, and the jumar on a loop at its side. On the model they are placed in its own frame,
        // as it stands and leans, against its front face.
        static Affine Strapped(double x, double z, V3 turn) => Affine.Compose(new V3(x, 0.11, z), Quat.FromEuler(turn.X, turn.Y, turn.Z), V3.One);
        var standing = PackStanding();
        Affine OnPack(double x, double y, double z, V3 turn) => standing * Affine.Compose(new V3(x, y, z), Quat.FromEuler(turn.X, turn.Y, turn.Z), V3.One);
        var back = -OntoFront;
        var axe = modelled
            ? OnPack(-0.06, 0.11, front, new V3(back, 0, 0))
            : Strapped(pack.X - 0.01, -pack.Along + front + 0.01, new V3(0, 0, -lean));
        var tool = modelled
            ? OnPack(0.06, 0.11, front + 0.02, new V3(back, Math.PI, 0.06))
            : Strapped(pack.X - 0.12, -pack.Along + front + 0.025, new V3(0, Math.PI, lean + 0.06));
        var walking = new IceAxe(IceAxe.Long.Axe, CampColours.AxeShaft);
        var technical = new IceAxe(IceAxe.Long.Tool, CampColours.ToolShaft, true);
        metal.Merged(walking.Metal(), axe).Merged(technical.Metal(), tool);
        cloth.Merged(walking.Grip(), axe).Merged(technical.Grip(), tool);
        var jumar = modelled
            ? Posed(OnPack(0.2, 0.32, 0.1, new V3(0, 0, -0.1)))
            : (At: new V3(pack.X + 0.17, 0.3, -pack.Along + 0.06), Turn: new V3(0, 0, -0.1));
        var grip = modelled
            ? Posed(OnPack(0.202, 0.27, 0.125, new V3(0, 0, -0.1)))
            : (At: new V3(pack.X + 0.172, 0.25, -pack.Along + 0.085), Turn: new V3(0, 0, -0.1));
        metal.Box(CampColours.Jumar, new Placing(jumar.At, new V3(0.035, 0.16, 0.05), jumar.Turn));
        cloth.Box(CampColours.Grip, new Placing(grip.At, new V3(0.03, 0.08, 0.025), grip.Turn));
        // The bottles by the seat, Nalgenes with their loop caps.
        for (var index = 0; index < Nalgene.Length; index++)
        {
            var at = (X: -0.36 - index * 0.12, Z: -(1.2 + index * 0.06));
            cloth.Tube(Nalgene[index], new Placing(new V3(at.X, 0.105, at.Z), new V3(0.09, 0.2, 0.09)), 1, 14)
                .Tube(0x111317, new Placing(new V3(at.X, 0.22, at.Z), new V3(0.07, 0.035, 0.07)), 1, 12)
                .Ring(0x111317, new Placing(new V3(at.X + 0.035, 0.235, at.Z), new V3(0.03, 1, 0.02), new V3(0, 0, Math.PI / 2)), 0.006);
        }
        // The radio on the floor beside the mat, in front of the seat, its antenna to the wall.
        cloth.Box(0x15161a, new Placing(new V3(x + 0.36, 0.022, -1.72), new V3(0.055, 0.036, 0.13), new V3(0, 0.3, 0)))
            .Tube(0x15161a, new Placing(new V3(x + 0.4, 0.022, -1.86), new V3(0.012, 0.16, 0.012), new V3(Math.PI / 2, 0.3, 0)));
    }

    /// <summary>A place and a turn as an Euler's (in three.js's XYZ order), as three.js reads them
    /// back out of a matrix.</summary>
    private static (V3 At, V3 Turn) Posed(Affine local)
    {
        double m11 = local.Ax.X, m12 = local.Ay.X, m13 = local.Az.X;
        double m22 = local.Ay.Y, m23 = local.Az.Y;
        double m32 = local.Ay.Z, m33 = local.Az.Z;
        var y = Math.Asin(Math.Clamp(m13, -1, 1));
        var (x, z) = Math.Abs(m13) < 0.9999999 ? (Math.Atan2(-m23, m33), Math.Atan2(-m12, m11)) : (Math.Atan2(m32, m22), 0);
        return (local.Origin, new V3(x, y, z));
    }

    /// <summary>In the vestibule: the stove on its board with the pot and the mug, the sack of snow.</summary>
    private static void VestibuleKit(CampSolid cloth, CampSolid metal)
    {
        var z = -Stove.Along;
        var x = Stove.Across;
        cloth.Box(Wood, new Placing(new V3(x, 0.008, z), new V3(0.3, 0.014, 0.3)));
        metal.Tube(Gas, new Placing(new V3(x, 0.06, z), new V3(0.11, 0.09, 0.11)), 0.92, 16)
            .Tube(CampColours.Steel, new Placing(new V3(x, 0.112, z), new V3(0.05, 0.025, 0.05)), 0.8, 12)
            .Tube(0x2a2d33, new Placing(new V3(x, 0.135, z), new V3(0.075, 0.016, 0.075)), 1, 14);
        for (var arm = 0; arm < 3; arm++)
        {
            var turn = arm * 2 * Math.PI / 3;
            metal.Box(CampColours.Steel, new Placing(new V3(x + 0.05 * Math.Cos(turn), 0.145, z + 0.05 * Math.Sin(turn)), new V3(0.055, 0.006, 0.008), new V3(0, -turn, 0)));
        }
        // The pot on the stove, its handle out to the side, and its lid.
        metal.Tube(Pot, new Placing(new V3(x, 0.205, z), new V3(0.135, 0.11, 0.135)), 1, 18)
            .Tube(0x7b838d, new Placing(new V3(x, 0.264, z), new V3(0.138, 0.008, 0.138)), 1, 18)
            .Tube(0x5c636c, new Placing(new V3(x, 0.272, z), new V3(0.02, 0.012, 0.02)), 1, 8);
        cloth.Box(0x15161a, new Placing(new V3(x + 0.11, 0.23, z), new V3(0.1, 0.012, 0.02)));
        cloth.Tube(Mug, new Placing(new V3(x + 0.24, 0.05, z + 0.12), new V3(0.085, 0.1, 0.085)), 1.05, 14);
        // The sack of snow for melting, its mouth open on the snow in it.
        var sack = (X: 0.4, Z: -0.5);
        cloth.Tube(Sack, new Placing(new V3(sack.X, 0.1, sack.Z), new V3(0.25, 0.2, 0.23)), 0.9, 16)
            .Ball(Sack, new Placing(new V3(sack.X, 0.012, sack.Z), new V3(0.125, 0.02, 0.115)))
            .Tube(0x2d5a92, new Placing(new V3(sack.X, 0.205, sack.Z), new V3(0.215, 0.02, 0.2)), 0.94, 16)
            .Ball(CampColours.Snow, new Placing(new V3(sack.X, 0.215, sack.Z), new V3(0.1, 0.045, 0.092)))
            .Box(0x15161a, new Placing(new V3(sack.X + 0.1, 0.19, sack.Z + 0.05), new V3(0.018, 0.03, 0.014)));
    }

    /// <summary>On the walls and under the roof: the mesh pocket by the door with the messenger and
    /// the meter in it, the gear loft, the socks on their line, and the lantern hung from the peak.</summary>
    private void Walls(CampSolid cloth, CampSolid metal)
    {
        var form = _form;
        // The mesh pocket sewn on the wall by the door, the messenger and the weather meter in it,
        // their tops over its mesh.
        cloth.Merged(
            new CampSolid()
                .Box(Pocket.Back, new Placing(Size: new V3(0.006, 0.2, 0.3)))
                .Box(0xc8262a, new Placing(new V3(0.02, 0.025, -0.07), new V3(0.026, 0.1, 0.052)))
                .Box(0xd7b13a, new Placing(new V3(0.02, 0.035, 0.07), new V3(0.028, 0.12, 0.042)))
                .Box(Pocket.Mesh, new Placing(new V3(0.038, -0.03, 0), new V3(0.005, 0.13, 0.3)))
                .Box(Pocket.Trim, new Placing(new V3(0.038, 0.036, 0), new V3(0.008, 0.012, 0.3))),
            OnWallFacing(-1, form.Room.From + 0.7, 0.46));
        // The gear loft, a net of fine cord sagging under the roof, a hat and gloves in it.
        var loft = (From: 2.4, To: 3.05, Half: 0.36);
        var loftUp = Math.Min(form.InnerCrest(loft.From), form.InnerCrest(loft.To)) - 0.2;
        double SagAt(double across, double along)
        {
            var a = (across + loft.Half) / (2 * loft.Half);
            var b = (along - loft.From) / (loft.To - loft.From);
            return loftUp - 0.07 * Math.Sin(Math.PI * a) * Math.Sin(Math.PI * b);
        }
        for (var strand = 0; strand <= 9; strand++)
        {
            var along = loft.From + (loft.To - loft.From) * strand / 9;
            var cord = Enumerable.Range(0, 9).Select(step =>
            {
                var across = -loft.Half + 2 * loft.Half * step / 8;
                return new V3(across, SagAt(across, along), -along);
            }).ToArray();
            cloth.Piece(Cord(cord, 0.0015), 0x2c3038);
        }
        for (var strand = 0; strand <= 8; strand++)
        {
            var across = -loft.Half + 2 * loft.Half * strand / 8;
            var cord = Enumerable.Range(0, 9).Select(step =>
            {
                var along = loft.From + (loft.To - loft.From) * step / 8;
                return new V3(across, SagAt(across, along), -along);
            }).ToArray();
            cloth.Piece(Cord(cord, 0.0015), 0x2c3038);
        }
        cloth.Ball(0x6b2f3c, new Placing(new V3(-0.1, SagAt(-0.1, 2.62) + 0.025, -2.62), new V3(0.09, 0.035, 0.085)))
            .Ball(0x2a2c31, new Placing(new V3(0.12, SagAt(0.12, 2.8) + 0.018, -2.8), new V3(0.06, 0.018, 0.1), new V3(0, 0.4, 0)))
            .Ball(0x2a2c31, new Placing(new V3(0.2, SagAt(0.2, 2.74) + 0.018, -2.74), new V3(0.06, 0.018, 0.1), new V3(0, 0.7, 0)));
        // The socks drying on a line along the left wall, from its loops by the door to the back,
        // hung by their cuffs, tied at its ends a little under the wall, sagging between them.
        var line = (X: -0.6, From: 1.5, To: 3.0);
        var tied = Math.Min(form.InnerOver(line.X - 0.06, -line.From), form.InnerOver(line.X - 0.06, -line.To));
        double LineUp(double along) => tied - 0.05 * Math.Sin(Math.PI * (along - line.From) / (line.To - line.From));
        var cordPoints = Enumerable.Range(0, 13).Select(step =>
        {
            var along = line.From + (line.To - line.From) * step / 12;
            return new V3(line.X, LineUp(along), -along);
        }).ToArray();
        cloth.Piece(Cord(cordPoints, 0.0018), 0xd9dde3);
        double[] socks = [1.86, 2.12];
        for (var index = 0; index < socks.Length; index++)
        {
            var along = socks[index];
            cloth.Merged(SockShape(Wool), Affine.Compose(new V3(line.X, LineUp(along) - 0.004, -along), Quat.FromEuler(0, Math.PI / 2 + 0.2 - index * 0.35, 0), V3.One));
        }
        // The lantern, hung from the peak on a cord.
        var peak = form.InnerCrest(Lantern.Along);
        var lanternZ = -Lantern.Along;
        cloth.Box(0x111317, new Placing(new V3(0, peak - 0.06, lanternZ), new V3(0.004, 0.12, 0.004)));
        metal.Tube(0x2a2d33, new Placing(new V3(0, peak - 0.13, lanternZ), new V3(0.05, 0.02, 0.05)), 0.8, 12)
            .Tube(0x2a2d33, new Placing(new V3(0, peak - 0.235, lanternZ), new V3(0.055, 0.025, 0.055)), 1.2, 12);
    }

    /// <summary>The guitar at Base Camp, stood on the floor and leant back against the wall behind
    /// the pack, its face to the tent.</summary>
    private void GuitarKit(CampSolid cloth, CampSolid metal)
    {
        var (body, neck, top) = Guitar;
        const double along = 3.02;
        const double lean = 0.42;
        var wall = OnWall(-1, along, 0.55);
        var place = Affine.Compose(new V3(wall.X + 0.22, 0.012, -along), Quat.FromEuler(-lean, Math.PI / 2, 0, EulerOrder.Yxz), V3.One);
        const double round = Math.PI / 2;
        var shape = new CampSolid()
            .Tube(body, new Placing(new V3(0, 0.19, 0), new V3(0.34, 0.095, 0.38), new V3(round, 0, 0)), 1, 24)
            .Tube(body, new Placing(new V3(0, 0.44, 0), new V3(0.27, 0.095, 0.28), new V3(round, 0, 0)), 1, 24)
            .Tube(top, new Placing(new V3(0, 0.19, 0.048), new V3(0.33, 0.004, 0.37), new V3(round, 0, 0)), 1, 24)
            .Tube(top, new Placing(new V3(0, 0.44, 0.048), new V3(0.26, 0.004, 0.27), new V3(round, 0, 0)), 1, 24)
            .Tube(0x150d07, new Placing(new V3(0, 0.37, 0.051), new V3(0.085, 0.003, 0.085), new V3(round, 0, 0)), 1, 16)
            .Box(0x2b1a0e, new Placing(new V3(0, 0.12, 0.054), new V3(0.11, 0.018, 0.012)))
            .Box(neck, new Placing(new V3(0, 0.8, 0.022), new V3(0.052, 0.5, 0.026)))
            .Box(neck, new Placing(new V3(0, 1.1, 0.012), new V3(0.078, 0.14, 0.018), new V3(-0.2, 0, 0)));
        cloth.Merged(shape, place);
        metal.Merged(new CampSolid().Box(CampColours.Steel, new Placing(new V3(0, 0.6, 0.06), new V3(0.036, 0.94, 0.002))), place);
    }

    /// <summary>A wool sock hung from its cuff, flat as a sock hangs: a pale band at the cuff, the
    /// leg down from the line, the heel and the toe in a darker yarn, the foot turned out.</summary>
    private static CampSolid SockShape(int colour)
    {
        // The foot hangs from the heel a little off the vertical, as a wet sock's does.
        const double hang = 0.55;
        const double heel = -0.19;
        const double foot = 0.12;
        return new CampSolid()
            .Tube(Sock.Cuff, new Placing(new V3(0, -0.012, 0), new V3(0.086, 0.026, 0.024)), 1, 12)
            .Limb(colour, 0.17, 0.043, 0.04, 3, new Placing(new V3(0, -0.02, 0), new V3(1, 1, 0.28)))
            .Ball(Sock.Heel, new Placing(new V3(-0.01, heel, 0), new V3(0.044, 0.044, 0.013)))
            .Limb(colour, foot, 0.04, 0.036, 2, new Placing(new V3(0, heel, 0), new V3(1, 1, 0.28), new V3(0, 0, hang)))
            .Ball(Sock.Heel, new Placing(new V3(foot * Math.Sin(hang), heel - foot * Math.Cos(hang), 0), new V3(0.036, 0.034, 0.012)));
    }

    /// <summary>A thin cord along points: a line, a net's strand.</summary>
    private static Geometry Cord(IReadOnlyList<V3> points, double radius) => TentCloth.Tube(points, radius, points.Count * 3);

    /// <summary>The stove's flame, a ring of blue under the pot.</summary>
    private static CampSolid FlameShape() => new CampSolid()
        .Tube(0x6fb8ff, new Placing(new V3(Stove.Across, 0.152, -Stove.Along), new V3(0.09, 0.02, 0.09)), 1.3, 14)
        .Tube(0xd6ecff, new Placing(new V3(Stove.Across, 0.148, -Stove.Along), new V3(0.05, 0.012, 0.05)), 1.2, 12);

    /// <summary>The lantern's globe, lit.</summary>
    private CampSolid GlobeShape()
    {
        var peak = _form.InnerCrest(Lantern.Along);
        return new CampSolid().Ball(0xfff0c8, new Placing(new V3(0, peak - 0.185, -Lantern.Along), new V3(0.045, 0.05, 0.045)), 12);
    }

    /// <summary>The climber's boots and crampons, left in the vestibule while they're in.</summary>
    private static CampSolid BootsShape()
    {
        var solid = new CampSolid();
        double[] boots = [-0.18, -0.36];
        for (var index = 0; index < boots.Length; index++)
        {
            var x = boots[index];
            var z = -(0.58 + index * 0.04);
            solid.Box(CampColours.Rand, new Placing(new V3(x, 0.03, z), new V3(0.12, 0.05, 0.31)))
                .Ball(Boot.Shell, new Placing(new V3(x, 0.11, z - 0.04), new V3(0.065, 0.08, 0.14)))
                .Tube(Boot.Shell, new Placing(new V3(x, 0.22, z + 0.04), new V3(0.12, 0.2, 0.13)), 0.95, 12)
                .Tube(Boot.Cuff, new Placing(new V3(x, 0.34, z + 0.04), new V3(0.115, 0.06, 0.12)), 0.9, 12);
        }
        // The crampons beside them, their straps loose.
        foreach (var x in new[] { -0.6, -0.72 })
        {
            solid.Box(CampColours.Steel, new Placing(new V3(x, 0.02, -0.4), new V3(0.1, 0.008, 0.3)))
                .Box(0xd9a21c, new Placing(new V3(x, 0.03, -0.36), new V3(0.13, 0.006, 0.025)))
                .Box(0xd9a21c, new Placing(new V3(x, 0.03, -0.5), new V3(0.13, 0.006, 0.025)));
        }
        return solid;
    }

    /// <summary>A meal's pouch on the pile left of the seat, between the pack's foot and the door.</summary>
    private static CampSolid PouchShape(int index)
    {
        var across = -0.28 + index % 2 * 0.05;
        var along = 1.72 + index / 2 * 0.03 + index % 2 * 0.2;
        var up = 0.02 + index / 2 * 0.04;
        var turn = new V3(0, 0.3 * (index % 3), 0);
        return new CampSolid()
            .Box(Pouch, new Placing(new V3(across, up, -along), new V3(0.17, 0.035, 0.24), turn))
            .Box(Foil, new Placing(new V3(across, up + 0.004, -along - 0.1), new V3(0.17, 0.036, 0.05), turn));
    }

    /// <summary>A canister of gas by the stove.</summary>
    private static CampSolid CanisterShape(int index)
    {
        var x = -0.32 - index * 0.13;
        return new CampSolid()
            .Tube(Gas, new Placing(new V3(x, 0.045, -0.78), new V3(0.11, 0.09, 0.11)), 0.92, 14)
            .Tube(CampColours.Steel, new Placing(new V3(x, 0.098, -0.78), new V3(0.035, 0.018, 0.035)), 0.8, 10);
    }
}
