using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;

using Everest.Core.Level;

namespace Everest.Core.Camps;

/// <summary>A stone by a tent, in its own frame: where it lies on the ground, how big it is
/// across, and how it's turned about the vertical.</summary>
public readonly record struct Stone(V3 At, double Size, double Turn);

/// <summary>Where the zip's puller is on its way down the door, in the tent's frame, how it's
/// turned, and whether it shows (it's gone once the zip is run to its end).</summary>
public readonly record struct Puller(V3 At, Quat Turn, bool Shown);

/// <summary>
/// One of a camp's own tents in 3D (#454, today's <c>CampTent</c>, #314), the 2D picture's tent:
/// the gold fly over its five poles, its sleeves, its grey vestibules, its vent, the valance along
/// its foot weighed down with stones on Base Camp's rubble and snow at Camp 1, ten guy lines out to
/// rocks or stakes, and what lies by it: an axe stuck in by the door, a barrel and a duffel at
/// Base Camp, oxygen bottles or a marker wand higher up. Its door, in the front vestibule, is a
/// patch of the fly of its own: unzipped, it swings back and folds against the vestibule's side,
/// and the inner tent's door rolls down. Inside, the inner tent over the room's floor (what's in it
/// is <see cref="TentKit"/>'s). Its meshes are in the tent's own frame (<see cref="TentForm"/>),
/// placed by <see cref="World"/>.
/// </summary>
public sealed class CampTent
{
    /// <summary>How fine the fly, its door and the inner tent are cut.</summary>
    public static readonly Fineness FlyCut = new(72, 44);
    public static readonly Fineness DoorCut = new(20, 30);
    public static readonly Fineness InnerCut = new(56, 48);
    public static readonly Fineness InnerDoorCut = new(18, 20);
    /// <summary>How far over the fly's crest the sun on the tent is asked, in metres.</summary>
    private const double AboveCrest = 0.3;
    /// <summary>The bank of snow along each side at Camp 1: from how far in, to how far from the
    /// tail's stake, in how many steps along and across.</summary>
    private static readonly (double From, double To, int Steps, int Across) Bank = (0.4, 0.2, 30, 6);
    /// <summary>How far the door swings back as it folds, in radians, and how much it gathers.</summary>
    private const double SwingAngle = 2.45;
    private const double Gather = 0.5;
    /// <summary>What share of its opening the zip takes, before the door swings.</summary>
    private const double Unzip = 0.35;

    private readonly TentForm _form;
    private readonly TentCloth _cloth;
    private readonly Func<double, double, double> _ground;
    private readonly float[] _closed;
    private readonly (V3 From, V3 Way, int Sign) _hinge;
    private readonly V3[] _zip;
    private double _open = -1;

    /// <param name="pitched">Where it stands.</param>
    /// <param name="form">Its shape.</param>
    /// <param name="cloth">Its cloth, cut from its shape.</param>
    /// <param name="ground">How high the ground is at a point of the world.</param>
    /// <param name="drawStones">Whether its stones are drawn in code, as where no rocks' models are.</param>
    public CampTent(TentStand pitched, TentForm form, TentCloth cloth, Func<double, double, double> ground, bool drawStones)
    {
        Pitched = pitched;
        _form = form;
        _cloth = cloth;
        _ground = ground;
        World = TentFrame.World(pitched.At, pitched.Heading);
        Frame = World.Inverse();
        LanternOwn = new V3(0, form.InnerCrest(TentKit.Lantern.Along) - TentKit.Lantern.Under, -TentKit.Lantern.Along);
        Lantern = World.Point(LanternOwn);
        // Over the fly's crest, where the sun on the tent is asked for its inside.
        Above = World.Point(new V3(0, form.Tall + AboveCrest, -form.Span / 2));

        Fly = cloth.Fly(FlyCut, true);
        Door = cloth.Door(DoorCut);
        _closed = (float[])Door[Geometry.Position].Data.Clone();
        var patch = cloth.DoorPatch();
        var from = form.Fly(new OnFly(patch.Along, patch.Share));
        var to = form.Fly(new OnFly(patch.AlongTo, patch.Share));
        var way = (to - from).Normalized();
        _hinge = (from, way, SwingSign(from, way));
        _zip = cloth.Zip();
        Stones = pitched.Rubble ? PlaceStones() : [];
        Outside = OutsideShape(drawStones);
        PullerShape = new CampSolid()
            .Box(TentZipColour, new Placing(Size: new V3(0.018, 0.03, 0.008)))
            .Box(CampColours.TentValance, new Placing(new V3(0, -0.03, 0), new V3(0.012, 0.03, 0.004)))
            .Build();
        ZipLine = new CampSolid().Piece(TentCloth.Tube(_zip, 0.0045, 60), CampColours.TentValance).Build();
        Sleeves = cloth.Sleeves();
        Stakes = pitched.Rubble ? null : StakesShape();
        Inner = cloth.Inner(InnerCut, true);
        InnerDoor = cloth.InnerDoor(InnerDoorCut);
        Floor = cloth.Floor();
        var outside = new[] { Fly, Door, PullerShape, ZipLine, Outside, Sleeves }.Sum(geometry => geometry.Triangles) + (Stakes?.Triangles ?? 0);
        Triangles = (outside, Inner.Triangles + InnerDoor.Triangles + Floor.Triangles);
        Open(0);
    }

    private const int TentZipColour = CampColours.TentZip;

    public TentStand Pitched { get; }

    /// <summary>The door's hinge: where its left side starts, the way it runs, and which way round the door swings.</summary>
    internal (V3 From, V3 Way, int Sign) Hinge => _hinge;

    /// <summary>The tent's own frame into the world, and the world into it.</summary>
    public Affine World { get; }
    public Affine Frame { get; }

    /// <summary>Where its lantern hangs, in its frame and in the world.</summary>
    public V3 LanternOwn { get; }
    public V3 Lantern { get; }

    /// <summary>Over its crest, in the world: where whether the sun is on it is asked for its inside.</summary>
    public V3 Above { get; }

    /// <summary>The fly, its door's patch left out, and the door, as the last <see cref="Open"/> left it.</summary>
    public Geometry Fly { get; }
    public Geometry Door { get; }

    /// <summary>The zip's puller and the zip along the door's edge, in cloth.</summary>
    public Geometry PullerShape { get; }
    public Geometry ZipLine { get; }

    /// <summary>The vent, the guy lines, the stones (if drawn here), the banks of snow and what lies by it, in cloth.</summary>
    public Geometry Outside { get; }

    /// <summary>The poles' sleeves, in cloth.</summary>
    public Geometry Sleeves { get; }

    /// <summary>The stakes at Camp 1, in metal; none on Base Camp's rubble.</summary>
    public Geometry? Stakes { get; }

    /// <summary>The inner tent, its door's patch left out, its door as the last <see cref="Open"/>
    /// left it, and the floor, in cloth: shown while the eye is in it or at its door.</summary>
    public Geometry Inner { get; }
    public Geometry InnerDoor { get; }
    public Geometry Floor { get; }

    /// <summary>The stones its guy lines are tied to and that weigh its valance down, on Base Camp's rubble.</summary>
    public IReadOnlyList<Stone> Stones { get; }

    /// <summary>How many triangles it has outside, and inside without its kit.</summary>
    public (int Outside, int Inside) Triangles { get; }

    /// <summary>Where the puller is, and whether the inner door shows, as the last <see cref="Open"/> left them.</summary>
    public Puller Puller { get; private set; }
    public bool InnerDoorShown { get; private set; } = true;

    /// <summary>The door open so far, 0 shut to 1, the zip run down first and then the door swung
    /// back, the inner door rolled down: <see cref="Door"/> and <see cref="InnerDoor"/> moved. False
    /// when it was open as far already.</summary>
    public bool Open(double open)
    {
        var shut = Math.Min(Math.Max(open, 0), 1);
        if (Math.Abs(shut - _open) < 1e-4)
        {
            return false;
        }
        _open = shut;
        var unzipped = TentCloth.Smooth(0, Unzip, shut);
        var swung = TentCloth.Smooth(Unzip * 0.7, 1, shut);
        Pull(unzipped);
        Swing(swung);
        RollInner(TentCloth.Smooth(0.25, 0.9, shut));
        return true;
    }

    /// <summary>The puller, run so far along the zip: from near the stake up the right side and over.</summary>
    private void Pull(double share)
    {
        var at = share * (_zip.Length - 1);
        var index = Math.Min((int)Math.Floor(at), _zip.Length - 2);
        var from = _zip[index];
        var to = _zip[index + 1];
        Puller = new Puller(from.Lerp(to, at - index), Quat.FromUnitVectors(V3.Up, (to - from).Normalized()), share < 0.999);
    }

    /// <summary>The door swung <paramref name="share"/> of the way back about its left side,
    /// gathering as it goes.</summary>
    private void Swing(double share)
    {
        var positions = Door[Geometry.Position];
        var angle = _hinge.Sign * SwingAngle * share;
        var gather = 1 - Gather * share;
        var cos = Math.Cos(angle);
        var sin = Math.Sin(angle);
        var way = _hinge.Way;
        for (var index = 0; index < positions.Count; index++)
        {
            var point = new V3(_closed[3 * index], _closed[3 * index + 1], _closed[3 * index + 2]) - _hinge.From;
            var axial = point.Dot(way);
            // Rodrigues: about the hinge's line by the angle.
            var across = way.Cross(point);
            var turned = point * cos + across * sin + way * (axial * (1 - cos));
            var radial = (turned + way * -axial) * gather;
            radial = radial + way * axial + _hinge.From;
            // Cloth folded back sags a little toward the ground.
            radial = radial with { Y = radial.Y - 0.04 * share * Math.Min(radial.Y, 0.5) };
            positions.Set(index, radial with { Y = Math.Max(radial.Y, 0.01) });
        }
        Shapes.ComputeNormals(Door);
    }

    /// <summary>The inner tent's door rolled <paramref name="share"/> of the way down to its foot.</summary>
    private void RollInner(double share)
    {
        var positions = InnerDoor[Geometry.Position];
        // Where each point is on the tent, as the sheet was cut.
        var on = InnerDoor[TentCloth.OnChannel];
        var patch = _cloth.InnerDoorPatch();
        for (var index = 0; index < positions.Count; index++)
        {
            var rolled = patch.Along + (on[index, 0] - patch.Along) * (1 - 0.94 * share);
            var point = _form.Inner(new OnFly(rolled, on[index, 1]));
            positions.Set(index, point with { Y = point.Y + 0.01 * share });
        }
        Shapes.ComputeNormals(InnerDoor);
        InnerDoorShown = share < 0.99;
    }

    /// <summary>Which way the door swings about its hinge: so its middle goes out of the tent.</summary>
    private int SwingSign(V3 from, V3 way)
    {
        var patch = _cloth.DoorPatch();
        var centre = new OnFly((patch.Along + patch.AlongTo) / 2, 0);
        var middle = _form.Fly(centre);
        var out_ = _form.FlyNormal(centre);
        double Turned(int sign) => ((middle - from).Rotated(Quat.FromAxisAngle(way, sign * 0.3)) + from - middle).Dot(out_);
        return Turned(1) > Turned(-1) ? 1 : -1;
    }

    /// <summary>The guy lines' anchors on the fly and their pegs on the ground, in the tent's frame:
    /// two from the front hoop out to the vestibule's sides, four from the room's sides, two from
    /// its middle hoop and two from the tail's hoop.</summary>
    private (V3 From, V3 Peg)[] Guys()
    {
        var (from, to) = _form.Room;
        // A point `share` of the way along a pole from where it stands on the ground: the
        // diagonals from the room's front corners, left then right, the hoops from the left.
        V3 On(int pole, double share)
        {
            var line = _cloth.Poles[pole];
            var index = (int)Math.Floor(share * (line.Length - 1) + 0.5);
            return line[index];
        }
        static V3 Peg(double x, double along) => new(x, 0, -along);
        var half = _form.Width / 2;
        return
        [
            (On(3, 0.2), Peg(-1.0, -0.12)),
            (On(3, 0.8), Peg(1.0, -0.12)),
            (On(0, 0.14), Peg(-half - 0.95, from + 0.2)),
            (On(1, 0.86), Peg(-half - 0.95, to - 0.2)),
            (On(1, 0.14), Peg(half + 0.95, from + 0.2)),
            (On(0, 0.86), Peg(half + 0.95, to - 0.2)),
            (On(2, 0.14), Peg(-half - 1.15, (from + to) / 2)),
            (On(2, 0.86), Peg(half + 1.15, (from + to) / 2)),
            (On(4, 0.2), Peg(-0.85, _form.Span + 0.55)),
            (On(4, 0.8), Peg(0.85, _form.Span + 0.55)),
        ];
    }

    /// <summary>How high the ground is at a point of the tent's frame, over the tent's own ground.</summary>
    public double GroundAt(double x, double z)
    {
        var world = World.Point(new V3(x, 0, z));
        return _ground(world.X, world.Z) - Pitched.At.Y;
    }

    /// <summary>What's outside in cloth and rock: the vent, the valance weighed down, the guy lines
    /// tied to rocks or to their stakes' loops, and what lies by the tent.</summary>
    private Geometry OutsideShape(bool drawStones)
    {
        var form = _form;
        var solid = new CampSolid();
        var rubble = Pitched.Rubble;
        // The vent on the crest, a hood over a dark slot, facing the door.
        var ventAlong = form.Vestibule + 0.47 * form.Length;
        var top = form.Crest(ventAlong);
        solid.Ball(CampColours.TentShade, new Placing(new V3(0, top + 0.01, -ventAlong), new V3(0.17, 0.05, 0.09)))
            .Box(CampColours.TentInside, new Placing(new V3(0, top + 0.012, -ventAlong + 0.07), new V3(0.2, 0.03, 0.01)));
        // The guy lines, each from its anchor down to its peg, and what holds it there.
        foreach (var (from, peg) in Guys())
        {
            var tied = new V3(peg.X, GroundAt(peg.X, peg.Z) + (rubble ? 0.12 : 0.06), peg.Z);
            solid.Piece(TentCloth.Tube([from, from.Lerp(tied, 0.5), tied], 0.0028, 6), CampColours.GuyLine);
        }
        if (drawStones)
        {
            foreach (var (at, size, turn) in Stones)
            {
                solid.Ball(CampColours.Rock, new Placing(new V3(at.X, at.Y + size * 0.25, at.Z), new V3(size, size * 0.6, size * 0.8), new V3(0, turn, 0.15)), 7);
            }
        }
        // The valance along the foot weighed down with snow at Camp 1, a bank of it shovelled along
        // each side: Base Camp's has stones.
        if (!rubble)
        {
            foreach (var side in new[] { -1, 1 })
            {
                solid.Piece(SnowBank(side), CampColours.Snow);
            }
        }
        // What lies by it, the 2D picture's: the axe stuck in by the door, then at Base Camp a
        // barrel and a duffel behind it, higher up oxygen bottles or a marker wand.
        var axeX = form.Width / 2 + 0.45;
        var axeZ = -(form.Vestibule + 0.3);
        var axeY = GroundAt(axeX, axeZ);
        // Its spike pushed into the ground, leant a little.
        var stuck = Affine.Compose(new V3(axeX, axeY - 0.07, axeZ), Quat.FromEuler(0, 0.6, 0.12), V3.One);
        var axe = new IceAxe(IceAxe.Long.Axe, CampColours.AxeShaft);
        solid.Merged(axe.Metal(), stuck).Merged(axe.Grip(), stuck);
        V3 Behind(double x, double beyond)
        {
            var z = -(form.Span + beyond);
            return new V3(x, GroundAt(x, z), z);
        }
        if (rubble)
        {
            var barrel = Behind(0.55, 0.5);
            solid.Tube(CampColours.Barrel, new Placing(new V3(barrel.X, barrel.Y + 0.3, barrel.Z), new V3(0.4, 0.6, 0.4)), 1, 16)
                .Tube(CampColours.BarrelBand, new Placing(new V3(barrel.X, barrel.Y + 0.2, barrel.Z), new V3(0.41, 0.04, 0.41)), 1, 16)
                .Tube(CampColours.BarrelBand, new Placing(new V3(barrel.X, barrel.Y + 0.42, barrel.Z), new V3(0.41, 0.04, 0.41)), 1, 16)
                .Tube(0x1a2c55, new Placing(new V3(barrel.X, barrel.Y + 0.61, barrel.Z), new V3(0.42, 0.03, 0.42)), 1, 16);
            if (Pitched.Index % 2 == 1)
            {
                var duffel = Behind(-0.45, 1.2);
                solid.Tube(CampColours.Duffel, new Placing(new V3(duffel.X, duffel.Y + 0.19, duffel.Z), new V3(0.38, 0.8, 0.38), new V3(0, 0.4, Math.PI / 2)), 1, 14)
                    .Box(CampColours.Strap, new Placing(new V3(duffel.X, duffel.Y + 0.2, duffel.Z), new V3(0.05, 0.4, 0.4), new V3(0, 0.4, 0)));
            }
        }
        else if (Pitched.Index % 2 == 0)
        {
            double[] bottles = [0.35, 0.5, 0.65];
            for (var index = 0; index < bottles.Length; index++)
            {
                var bottle = Behind(bottles[index], 0.45 + index * 0.04);
                solid.Tube(CampColours.Bottle, new Placing(new V3(bottle.X, bottle.Y + 0.06, bottle.Z), new V3(0.11, 0.55, 0.11), new V3(Math.PI / 2, 0.15 * index, 0)), 1, 12)
                    .Tube(CampColours.Valve, new Placing(new V3(bottle.X, bottle.Y + 0.06, bottle.Z - 0.31), new V3(0.04, 0.07, 0.04), new V3(Math.PI / 2, 0, 0)));
            }
        }
        else
        {
            var wand = Behind(0.2, 0.5);
            solid.Tube(CampColours.Wand, new Placing(new V3(wand.X, wand.Y + 0.55, wand.Z), new V3(0.014, 1.15, 0.014), new V3(0.04, 0, 0.05)))
                .Box(CampColours.WandFlag, new Placing(new V3(wand.X + 0.12, wand.Y + 1.02, wand.Z), new V3(0.24, 0.16, 0.004), new V3(0, 0.5, 0)));
        }
        return solid.Build();
    }

    /// <summary>The stones on Base Camp's rubble, in the tent's frame: one each guy line is tied
    /// to, and smaller ones along the valance at its foot, each its own size and turned its own way.</summary>
    private Stone[] PlaceStones()
    {
        var stones = new List<Stone>();
        static double Vary(double x, double z) => Math.Abs(Math.Sin(x * 12.9898 + z * 78.233) * 43758.5453) % 1;
        foreach (var (_, peg) in Guys())
        {
            var y = GroundAt(peg.X, peg.Z);
            stones.Add(new Stone(new V3(peg.X, y, peg.Z), 0.34 + 0.16 * Vary(peg.X, peg.Z), 6.3 * Vary(peg.Z, peg.X)));
        }
        for (var along = 0.25; along < _form.Span - 0.2; along += 0.3)
        {
            foreach (var side in new[] { -1, 1 })
            {
                var x = side * (_form.Reach(along) + 0.1);
                var y = GroundAt(x, -along);
                stones.Add(new Stone(new V3(x, y, -along), 0.14 + 0.09 * Vary(x, along), 6.3 * Vary(along, x)));
            }
        }
        return [.. stones];
    }

    /// <summary>The metal of the stakes at Camp 1: a V-stake in the snow at each guy line's peg.</summary>
    private Geometry StakesShape()
    {
        var solid = new CampSolid();
        foreach (var (_, peg) in Guys())
        {
            var y = GroundAt(peg.X, peg.Z);
            solid.Box(CampColours.Picket, new Placing(new V3(peg.X, y + 0.04, peg.Z), new V3(0.025, 0.12, 0.012), new V3(0.35, Math.Atan2(peg.X, peg.Z), 0)));
        }
        return solid.Build();
    }

    /// <summary>The bank of snow shovelled onto the valance along one side, <paramref name="side"/>
    /// −1 the left or 1 the right: a low mound from past the door to the tail, its inner edge under
    /// the fly's foot, a hand high and a forearm wide, uneven as a shovel leaves it, coming down to
    /// the snow at its ends.</summary>
    private Geometry SnowBank(int side)
    {
        var form = _form;
        var (from, to, steps, across) = Bank;
        var end = form.Span - to;
        var rows = new List<V3[]>();
        for (var step = 0; step <= steps; step++)
        {
            var along = from + (end - from) * step / steps;
            // Out from the fly's foot, level, square to the foot's line here.
            var ahead = form.Reach(Math.Min(along + 0.02, end));
            var behind = form.Reach(Math.Max(along - 0.02, from));
            double outX = side;
            var outZ = (ahead - behind) / 0.04;
            var outward = V8.Hypot(outX, outZ);
            var (ox, oz) = (outX / outward, outZ / outward);
            var foot = form.Reach(along) + 0.03;
            var wide = 0.27 + 0.05 * Math.Sin(along * 3.3 + side * 2);
            var tapered = TentCloth.Smooth(from, from + 0.3, along) * TentCloth.Smooth(end, end - 0.3, along);
            var high = (0.075 + 0.02 * Math.Sin(along * 5.1 + side) + 0.012 * Math.Sin(along * 13.7 + side * 3)) * tapered;
            var row = new V3[across + 1];
            for (var point = 0; point <= across; point++)
            {
                var share = -1 + 2.0 * point / across;
                var x = side * foot + ox * share * (wide / 2);
                var z = -along + oz * share * (wide / 2);
                var y = GroundAt(x, z) + high * Math.Pow(Math.Max(1 - share * share, 0), 0.8) - 0.015;
                row[point] = new V3(x, y, z);
            }
            rows.Add(row);
        }
        var positions = new float[rows.Count * (across + 1) * 3];
        for (var i = 0; i < rows.Count; i++)
        {
            for (var j = 0; j <= across; j++)
            {
                var at = 3 * (i * (across + 1) + j);
                (positions[at], positions[at + 1], positions[at + 2]) = ((float)rows[i][j].X, (float)rows[i][j].Y, (float)rows[i][j].Z);
            }
        }
        var indices = new List<int>();
        for (var i = 0; i < rows.Count - 1; i++)
        {
            for (var j = 0; j < across; j++)
            {
                var a = i * (across + 1) + j;
                var b = a + across + 1;
                // Wound so its front faces up, whichever side it lies on.
                if (side > 0)
                {
                    indices.AddRange([a, a + 1, b, b, a + 1, b + 1]);
                }
                else
                {
                    indices.AddRange([a, b, a + 1, b, b + 1, a + 1]);
                }
            }
        }
        var geometry = new Geometry().Set(Geometry.Position, positions, 3);
        geometry.Index = [.. indices];
        Shapes.ComputeNormals(geometry);
        return geometry;
    }
}
