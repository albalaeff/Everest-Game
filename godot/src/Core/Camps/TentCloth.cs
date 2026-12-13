using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;

using Everest.Core.Level;

namespace Everest.Core.Camps;

/// <summary>A stretch of a tent's surface by its bounds: from <c>Along</c> to <c>AlongTo</c> metres
/// in, and from <c>Share</c> to <c>ShareTo</c> across.</summary>
public readonly record struct Patch(double Along, double AlongTo, double Share, double ShareTo);

/// <summary>How finely a sheet of cloth is cut: so many steps along the tent, and so many across.</summary>
public readonly record struct Fineness(int Along, int Across);

/// <summary>The poles' shadows on the inner tent, as its inside shows them through the fly: how
/// dark each point of it is (<c>Texels</c>, a byte a texel, <c>Rows</c> along the room from
/// <c>From</c> for <c>Length</c> metres, <c>Columns</c> across from its left foot to its right), and
/// how much of the light a pole takes at its middle.</summary>
public sealed record PoleShade(byte[] Texels, int Columns, int Rows, double From, double Length, double Dark);

/// <summary>
/// A tent's cloth as meshes (#454, today's <c>TentCloth</c>, #314), cut from its shape
/// (<see cref="TentForm"/>): the fly, gold over the room and grey over the vestibules, pulled taut
/// along its poles and sagging a little between them as a dome's panels do; the poles' sleeves;
/// the door in the front vestibule, a patch of its own that opens; the zip round it; the inner
/// tent, cream over a grey bathtub floor, with a door of its own in its front wall; and the floor.
/// Each point carries its colour (<c>aColor</c>, linear), where it is on the tent (<c>aOn</c>: metres
/// along, share across) and how free it is between the poles (<c>aSlack</c>).
/// </summary>
public sealed class TentCloth
{
    /// <summary>The front vestibule's door, as a patch of the fly: from near its stake to most of
    /// the way to the room, and out to near the ground on both sides.</summary>
    public static readonly Patch DoorShares = new(0.04, 0.84, -0.9, 0.9);
    /// <summary>The inner tent's door in its front wall: its share of the room's length, and across.</summary>
    public static readonly (double Along, double Share) InnerDoorShares = (0.3, 0.56);
    /// <summary>How far the cloth sags between its poles at most, in metres, and how far from a
    /// pole it takes to.</summary>
    private static readonly (double Most, double Reach) Sag = (0.075, 0.55);
    /// <summary>How far out of the fly a sleeve's middle is, and its radius.</summary>
    private static readonly (double Out, double Radius) Sleeve = (0.014, 0.017);
    /// <summary>The inner tent's bathtub floor: how high its grey comes up the walls.</summary>
    public const double Tub = 0.11;
    private const int Cream = 0xf0d68c;
    /// <summary>How much of the light a pole's shadow on the inner tent takes, through the fly; out
    /// to how far from its line it's whole, and to how far it fades, in metres.</summary>
    private static readonly (double Dark, double Core, double Wide) PoleShadow = (0.4, 0.012, 0.05);
    /// <summary>How finely the poles' shade is baked: texels along the room and across it.</summary>
    private static readonly (int Along, int Across) PoleTexels = (160, 320);
    public const int TubGrey = 0x383c45;
    private const int FloorGrey = 0x2c3037;

    public const string ColourChannel = "aColor";
    public const string OnChannel = "aOn";
    public const string SlackChannel = "aSlack";

    private readonly TentForm _form;

    public TentCloth(TentForm form)
    {
        _form = form;
        var (vestibule, length, tail) = (form.Vestibule, form.Length, form.Tail);
        var room = form.Room;
        static (OnFly, OnFly) Hoop(double along) => (new OnFly(along, -1), new OnFly(along, 1));
        (OnFly From, OnFly To)[] lines =
        [
            (new OnFly(room.From, -1), new OnFly(room.To, 1)),
            (new OnFly(room.From, 1), new OnFly(room.To, -1)),
            Hoop(room.From + length / 2),
            Hoop(vestibule * 0.92),
            Hoop(room.To + tail * 0.36),
        ];
        Poles = lines.Select(line => Line(line.From, line.To, 0)).ToArray();
    }

    /// <summary>The poles: each from where it stands on the ground to where it stands on the other
    /// side, as points of the fly: two crossing the room corner to corner, one across its middle,
    /// and a hoop over each vestibule.</summary>
    public IReadOnlyList<V3[]> Poles { get; }

    /// <summary>The fly, its door's patch left out when <paramref name="door"/> says: gold over the
    /// room, or a team's own colour, grey over the vestibules.</summary>
    public Geometry Fly(Fineness fineness, bool door, int room = CampColours.Tent)
    {
        var skip = door ? DoorPatch() : (Patch?)null;
        return Sheet(fineness, new Patch(0, _form.Span, -1, 1), skip, room);
    }

    /// <summary>The door's patch of the fly alone, as it hangs closed.</summary>
    public Geometry Door(Fineness fineness) => Sheet(fineness, DoorPatch(), null, CampColours.Tent);

    /// <summary>The door's patch in the tent's metres.</summary>
    public Patch DoorPatch() => DoorShares with { Along = DoorShares.Along * _form.Vestibule, AlongTo = DoorShares.AlongTo * _form.Vestibule };

    /// <summary>The zip round the door, on the fly: up its right side from near the stake, over its
    /// top, and down its left, the side it folds back on.</summary>
    public V3[] Zip()
    {
        var (along, alongTo, share, shareTo) = DoorPatch();
        return
        [
            .. Line(new OnFly(along, shareTo), new OnFly(alongTo, shareTo), 0.004, 14),
            .. Line(new OnFly(alongTo, shareTo), new OnFly(alongTo, share), 0.004, 22).Skip(1),
            .. Line(new OnFly(alongTo, share), new OnFly(along, share), 0.004, 14).Skip(1),
        ];
    }

    /// <summary>The poles' sleeves, tubes along the poles, gold over the room and grey on the
    /// vestibules' hoops, with the poles' tips in their grommets at the ground.</summary>
    public Geometry Sleeves()
    {
        var solid = new CampSolid();
        for (var index = 0; index < Poles.Count; index++)
        {
            var pole = Poles[index];
            var colour = index < 3 ? CampColours.TentShade : CampColours.TentPorchShade;
            solid.Piece(Tube(pole, Sleeve.Radius, 48), colour);
            foreach (var end in new[] { pole[0], pole[^1] })
            {
                solid.Box(CampColours.TentValance, new Placing(new V3(end.X, 0.03, end.Z), new V3(0.04, 0.06, 0.04)));
            }
        }
        return solid.Build();
    }

    /// <summary>The inner tent over the room, its door's patch left out when <paramref name="door"/>
    /// says: cream walls on a grey bathtub floor that comes a hand's breadth up them.</summary>
    public Geometry Inner(Fineness fineness, bool door)
    {
        var (from, to) = _form.Room;
        return InnerSheet(fineness, new Patch(from, to, -1, 1), door ? InnerDoorPatch() : null);
    }

    /// <summary>The inner tent's door's patch alone.</summary>
    public Geometry InnerDoor(Fineness fineness) => InnerSheet(fineness, InnerDoorPatch(), null);

    /// <summary>The inner door in the tent's metres.</summary>
    public Patch InnerDoorPatch()
    {
        var from = _form.Room.From;
        var (along, share) = InnerDoorShares;
        return new Patch(from, from + along * _form.Length, -share, share);
    }

    /// <summary>The room's floor, a little over the ground, its corners cut as the inner tent's are.</summary>
    public Geometry Floor()
    {
        var (from, to) = _form.Room;
        var grey = Colours.Linear(FloorGrey);
        return Grid(new Fineness(24, 12), new Patch(from, to, -1, 1), null,
            at => (new V3(at.Share * (_form.Half(at.Along) - 0.005), 0.006, -at.Along), grey, 0));
    }

    /// <summary>A line across the fly from one point of it to another, <paramref name="out_"/>
    /// metres out of it, in <paramref name="steps"/> pieces: a pole's sleeve, a seam, a zip.</summary>
    public V3[] Line(OnFly from, OnFly to, double? out_ = null, int steps = 40)
    {
        var outward = out_ ?? Sleeve.Out;
        var points = new V3[steps + 1];
        for (var step = 0; step <= steps; step++)
        {
            var share = (double)step / steps;
            var at = new OnFly(from.Along + (to.Along - from.Along) * share, from.Share + (to.Share - from.Share) * share);
            var point = _form.Fly(at);
            var normal = _form.FlyNormal(at);
            points[step] = new V3(point.X + normal.X * outward, point.Y + normal.Y * outward, point.Z + normal.Z * outward);
        }
        return points;
    }

    /// <summary>A tube along points, as a solid's piece: a sleeve, a guy line, a zip.</summary>
    public static Geometry Tube(IReadOnlyList<V3> points, double radius, int steps) => Shapes.Tube(points, radius, steps, 5);

    /// <summary>The poles' shadows on the inner tent, baked once for every tent of this shape:
    /// each texel as dark as its point is near a pole over it, level with it.</summary>
    public PoleShade PoleShadeOf()
    {
        var (rows, columns) = PoleTexels;
        var (dark, core, wide) = PoleShadow;
        var (from, to) = _form.Room;
        var pieces = new List<double[]>();
        foreach (var pole in Poles)
        {
            for (var index = 1; index < pole.Length; index++)
            {
                var a = pole[index - 1];
                var b = pole[index];
                pieces.Add([a.X, a.Z, b.X, b.Z, Math.Min(a.X, b.X) - wide, Math.Max(a.X, b.X) + wide, Math.Min(a.Z, b.Z) - wide, Math.Max(a.Z, b.Z) + wide]);
            }
        }
        var data = new byte[rows * columns];
        for (var row = 0; row < rows; row++)
        {
            var along = from + (to - from) * (row + 0.5) / rows;
            for (var column = 0; column < columns; column++)
            {
                var point = _form.Inner(new OnFly(along, -1 + 2 * (column + 0.5) / columns));
                var nearest = wide;
                foreach (var piece in pieces)
                {
                    if (point.X < piece[4] || point.X > piece[5] || point.Z < piece[6] || point.Z > piece[7])
                    {
                        continue;
                    }
                    nearest = Math.Min(nearest, ToPiece(point.X, point.Z, piece[0], piece[1], piece[2], piece[3]));
                }
                data[row * columns + column] = (byte)Math.Floor(255 * (1 - Smooth(core, wide, nearest)) + 0.5);
            }
        }
        return new PoleShade(data, columns, rows, from, to - from, dark);
    }

    /// <summary>The fly's sheet over a patch, less the cells of <paramref name="skip"/>: each point
    /// on the fly, pulled in a little between the poles, in its colour.</summary>
    private Geometry Sheet(Fineness fineness, Patch patch, Patch? skip, int own)
    {
        var room = _form.Room;
        var gold = Colours.Linear(own);
        var grey = Colours.Linear(CampColours.TentPorch);
        var valance = Colours.Linear(CampColours.TentValance);
        return Grid(fineness, patch, skip, at =>
        {
            var point = _form.Fly(at);
            var normal = _form.FlyNormal(at);
            var sag = SagAt(point, at);
            var slack = Slack(point, at);
            var inRoom = Math.Min(Smooth(room.From - 0.04, room.From + 0.04, at.Along), 1 - Smooth(room.To - 0.04, room.To + 0.04, at.Along));
            var colour = grey.Lerp(gold, inRoom);
            // The valance's dark band along the foot.
            colour = colour.Lerp(valance, 1 - Smooth(0.05, 0.08, point.Y));
            return (new V3(point.X - normal.X * sag, point.Y - normal.Y * sag, point.Z - normal.Z * sag), colour, slack);
        });
    }

    /// <summary>The inner tent's sheet over a patch, less the cells of <paramref name="skip"/>:
    /// cream, its grey bathtub floor its material's to draw (<see cref="Tub"/>).</summary>
    private Geometry InnerSheet(Fineness fineness, Patch patch, Patch? skip)
    {
        var colour = Colours.Linear(Cream);
        return Grid(fineness, patch, skip, at => (_form.Inner(at), colour, 0), _form.Room);
    }

    /// <summary>How far a point is from a piece of a line, (ax, az) to (bx, bz).</summary>
    private static double ToPiece(double x, double z, double ax, double az, double bx, double bz)
    {
        var dx = bx - ax;
        var dz = bz - az;
        var lengthSquared = dx * dx + dz * dz;
        var share = lengthSquared < 1e-12 ? 0 : Math.Min(Math.Max(((x - ax) * dx + (z - az) * dz) / lengthSquared, 0), 1);
        return V8.Hypot(x - (ax + dx * share), z - (az + dz * share));
    }

    /// <summary>How far the fly sags in at a point: nothing on a pole or at the ground where it's
    /// staked, the most well between the poles; never in through the inner tent.</summary>
    private double SagAt(V3 point, OnFly at)
    {
        var sag = Sag.Most * Slack(point, at);
        // Never in through the inner tent: as far in as stays 2 cm clear of it, found by halves.
        var normal = _form.FlyNormal(at);
        bool Clear(double depth)
        {
            var x = point.X - normal.X * depth;
            var y = point.Y - normal.Y * depth;
            var z = point.Z - normal.Z * depth;
            return y - _form.InnerOver(x, z) >= 0.02 || _form.InnerOver(x, z) <= 0;
        }
        if (Clear(sag))
        {
            return sag;
        }
        var low = 0.0;
        var high = sag;
        for (var step = 0; step < 8; step++)
        {
            var middle = (low + high) / 2;
            if (Clear(middle))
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

    /// <summary>How free a point of the fly is, 0 to 1: held on a pole or staked at the foot, or
    /// well between the poles, where it sags and shivers on the gust.</summary>
    private double Slack(V3 point, OnFly at)
    {
        var nearest = double.PositiveInfinity;
        foreach (var pole in Poles)
        {
            foreach (var on in pole)
            {
                nearest = Math.Min(nearest, V8.Hypot(on.X - point.X, on.Y - point.Y, on.Z - point.Z));
            }
        }
        var crest = _form.Crest(at.Along);
        var staked = Smooth(0, 0.35, point.Y) * Smooth(0.05, 0.3, crest);
        return Smooth(0.03, Sag.Reach, nearest) * staked;
    }

    /// <summary>A grid of points over a patch, <paramref name="place"/> putting each where it goes
    /// with its colour and its slack, faced out of the tent; the cells inside
    /// <paramref name="skip"/> left out; the steps along crowding toward the ends of
    /// <paramref name="ends"/>, where a sheet stands up steeply.</summary>
    private static Geometry Grid(Fineness fineness, Patch patch, Patch? skip, Func<OnFly, (V3 At, V3 Colour, double Slack)> place, (double From, double To)? ends = null)
    {
        var alongs = Steps(patch.Along, patch.AlongTo, fineness.Along, skip?.Along, skip?.AlongTo, ends);
        var shares = Steps(patch.Share, patch.ShareTo, fineness.Across, skip?.Share, skip?.ShareTo, null);
        var count = alongs.Length * shares.Length;
        var positions = new float[count * 3];
        var colours = new float[count * 3];
        var on = new float[count * 2];
        var slacks = new float[count];
        for (var i = 0; i < alongs.Length; i++)
        {
            for (var j = 0; j < shares.Length; j++)
            {
                var (at, colour, slack) = place(new OnFly(alongs[i], shares[j]));
                var point = i * shares.Length + j;
                positions[3 * point] = (float)at.X;
                positions[3 * point + 1] = (float)at.Y;
                positions[3 * point + 2] = (float)at.Z;
                colours[3 * point] = (float)colour.X;
                colours[3 * point + 1] = (float)colour.Y;
                colours[3 * point + 2] = (float)colour.Z;
                on[2 * point] = (float)alongs[i];
                on[2 * point + 1] = (float)shares[j];
                slacks[point] = (float)slack;
            }
        }
        static bool Inside(double low, double high, double? from, double? to) =>
            from is { } f && to is { } t && low >= f - 1e-9 && high <= t + 1e-9;
        var indices = new List<int>();
        for (var i = 0; i < alongs.Length - 1; i++)
        {
            for (var j = 0; j < shares.Length - 1; j++)
            {
                if (skip is { } cut && Inside(alongs[i], alongs[i + 1], cut.Along, cut.AlongTo) && Inside(shares[j], shares[j + 1], cut.Share, cut.ShareTo))
                {
                    continue;
                }
                var a = i * shares.Length + j;
                var b = a + shares.Length;
                // Wound so its front faces out of the tent.
                indices.AddRange([a, a + 1, b, b, a + 1, b + 1]);
            }
        }
        var geometry = new Geometry()
            .Set(Geometry.Position, positions, 3)
            .Set(ColourChannel, colours, 3)
            .Set(OnChannel, on, 2)
            .Set(SlackChannel, slacks, 1);
        geometry.Index = [.. indices];
        Shapes.ComputeNormals(geometry);
        return geometry;
    }

    /// <summary>Points from <paramref name="from"/> to <paramref name="to"/> about
    /// <paramref name="count"/> apart, with the bounds of a patch among them, so its cells' edges
    /// fall on them; even, or even in a cosine's measure that crowds them toward the ends of
    /// <paramref name="ends"/>.</summary>
    private static double[] Steps(double from, double to, int count, double? keepFrom, double? keepTo, (double From, double To)? ends)
    {
        double ToMeasure(double along) => ends is { } e ? Math.Acos(1 - 2 * (along - e.From) / (e.To - e.From)) / Math.PI : along;
        double FromMeasure(double measure) => ends is { } e ? e.From + (e.To - e.From) * (1 - Math.Cos(Math.PI * measure)) / 2 : measure;
        var (low, high) = (ToMeasure(from), ToMeasure(to));
        var points = new double[count + 1];
        for (var step = 0; step <= count; step++)
        {
            points[step] = step == 0 ? from : step == count ? to : FromMeasure(low + (high - low) * step / count);
        }
        foreach (var keep in new[] { keepFrom, keepTo })
        {
            if (keep is { } k && k > from && k < to)
            {
                var nearest = 0;
                for (var index = 0; index < points.Length; index++)
                {
                    if (Math.Abs(points[index] - k) < Math.Abs(points[nearest] - k))
                    {
                        nearest = index;
                    }
                }
                if (nearest > 0 && nearest < points.Length - 1)
                {
                    points[nearest] = k;
                }
            }
        }
        return points;
    }

    internal static double Smooth(double from, double to, double value)
    {
        var share = Math.Min(Math.Max((value - from) / (to - from), 0), 1);
        return share * share * (3 - 2 * share);
    }
}
