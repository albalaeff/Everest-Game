using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Core.Level;
using Everest.Physics;

namespace Everest.Core.IceTools;

/// <summary>What the scars read of the ice: where a line first meets it and which way it faces there,
/// and how high the ground is under a point, where what's knocked off the ice comes down.</summary>
public interface IIceSurface
{
    /// <summary>Where the line from <paramref name="from"/> along <paramref name="way"/> (a length of 1)
    /// first meets the ice within <paramref name="far"/> metres, and the way out of the ice there, a
    /// length of 1; none where it meets none.</summary>
    (V3 At, V3 Normal)? Cast(V3 from, V3 way, double far);

    /// <summary>How high the ground is under <paramref name="at"/>, or −∞ with none under it.</summary>
    double GroundUnder(V3 at);
}

/// <summary>
/// The ice as the physics has it, in the world (<see cref="Trail.Place"/>): the physics' line slid
/// sideways into the trail, so a point of the world is as far up the valley as its <c>−z</c> and as
/// high as its <c>y</c>, whatever it is to the side. A line meets the ice where its shadow on the
/// plane meets the physics' line, as a look does (<see cref="IceAim"/>); the ice faces out of the
/// line there, turned with the trail.
/// </summary>
public sealed class TrailIce(Terrain terrain, Trail trail) : IIceSurface
{
    private const double Exact = 1e-12;

    public (V3 At, V3 Normal)? Cast(V3 from, V3 way, double far)
    {
        // On the plane: x is −z, y is y.
        var eye = new Point(-from.Z, from.Y);
        var flat = new Point(-way.Z, way.Y);
        var length = Math.Sqrt(flat.X * flat.X + flat.Y * flat.Y);
        if (length < Exact)
        {
            return null;
        }
        // How far the line goes on the plane for each metre it goes in the world.
        var look = new Point(flat.X / length, flat.Y / length);
        var reach = far * length;
        var low = Math.Min(eye.X, eye.X + look.X * reach) - 0.5;
        var high = Math.Max(eye.X, eye.X + look.X * reach) + 0.5;
        var near = terrain.Nearest(new Point(Math.Clamp(low, terrain.Points[0].X, terrain.Points[^1].X), eye.Y)).Along;
        var along = Math.Max(near - 2, 0);
        var start = terrain.Point(along);
        (double T, Point Start, Point End, double S)? best = null;
        while (along < terrain.Length)
        {
            var next = terrain.CornerAhead(along, 1);
            if (next <= along)
            {
                break;
            }
            var end = terrain.Point(next);
            if (Cross(eye, look, start, end) is { } hit && hit.T <= reach && (best is null || hit.T < best.Value.T))
            {
                best = (hit.T, start, end, hit.S);
            }
            if (Math.Min(start.X, end.X) > high)
            {
                break;
            }
            along = next;
            start = end;
        }
        if (best is not { } found)
        {
            return null;
        }
        var at = from + way * (found.T / length);
        // The line's way there, into the world, and the way out of it, square to it and to the side.
        var tx = found.End.X - found.Start.X;
        var ty = found.End.Y - found.Start.Y;
        var x = at.Z * -1;
        var tangent = new V3(trail.Drift(x) * tx, ty, -tx).Normalized();
        var normal = new V3(1, 0, 0).Cross(tangent).Normalized();
        if (normal.Dot(way) > 0)
        {
            normal = -normal;
        }
        return (at, normal);
    }

    public double GroundUnder(V3 at) => terrain.Height(-at.Z);

    private static (double T, double S)? Cross(Point eye, Point look, Point start, Point end)
    {
        var ex = end.X - start.X;
        var ey = end.Y - start.Y;
        var across = look.X * ey - look.Y * ex;
        if (Math.Abs(across) < Exact)
        {
            return null;
        }
        var ax = start.X - eye.X;
        var ay = start.Y - eye.Y;
        var t = (ax * ey - ay * ex) / across;
        var s = (ax * look.Y - ay * look.X) / across;
        return t >= 0 && s >= 0 && s <= 1 ? (t, s) : null;
    }
}

/// <summary>What a mark on the ice is: where a pick bit soundly, where it bit poorly and a plate of
/// ice broke off round it, or where a boot's front points kicked in.</summary>
public enum ScarKind { Sound, Poor, Kick }

/// <summary>A mark on the ice: where its middle is, its turn (across, up the slot, out of the ice),
/// how wide it is, which cell of the craters' texture it's drawn from, how deep at its deepest as a
/// share of its width, and when it was made, on the scars' own clock.</summary>
public readonly record struct Scar(V3 At, V3 Across, V3 Up, V3 Out, double Size, int Column, int Row, double Deep, double Born);

/// <summary>A piece of ice knocked off a face: a chip, a shard of a plate, or a plate. Where it is
/// and how fast it goes, in the world; how it's turned and how it spins, in radians a second about
/// the world's axes; how it's drawn out each way of its own; how big it is; how long it has flown, or
/// lain, and how long it may; a point of the face it came off and the way out of that face, which it
/// doesn't go back into; how high the ground is under it; whether it lies there, how many times it has
/// bounced, and whether the player's own pick knocked it off.</summary>
public sealed class Piece
{
    public V3 At;
    public V3 Speed;
    public Quat Turn = Quat.Identity;
    public V3 Spin;
    public V3 Face;
    public V3 Out;
    public V3 Shape = V3.One;
    public double Size;
    public double Age = double.PositiveInfinity;
    public double Life;
    public double Ground = double.NegativeInfinity;
    public bool Lain;
    public int Bounces;
    public bool Own;

    /// <summary>Whether it's flying or lying, not yet gone.</summary>
    public bool Live => Age < Life;

    /// <summary>How big it's drawn now: shrinking away at the end of its flight or its lying there.</summary>
    public double Drawn => Age >= Life ? 0 : Size * Math.Clamp((Life - Age) / (Lain ? IceScars.ShrinksLain : IceScars.ShrinksFlying), 0, 1);
}

/// <summary>A puff of powder: where it starts, how fast it goes out, when it was made, how long it
/// lives and how wide it is at its start.</summary>
public readonly record struct Puff(V3 At, V3 Speed, double Born, double Life, double Size);

/// <summary>Ice come down where it can be heard (#372): a plate of it shattering on the ground under
/// the face it broke off, where, how big it was across, in metres, and whether the player's own pick
/// broke it off.</summary>
public readonly record struct IceFall(V3 At, double Size, bool Own);

/// <summary>
/// What picks and boots do to a face of ice (#344, #372, today's <c>IceStrikes</c>' rules). Where a
/// pick bites soundly it leaves a crater; where it bites poorly, into brittle ice, a plate of it breaks
/// off round the pick, a hand's breadth across, and leaves a shallow bowl; where a boot's front points
/// kick in, two small slots side by side (<see cref="Scar"/>, drawn as holes by the picture). The
/// marks stay half an hour and fade. The plate falls, tumbling, off the face and shatters on the
/// ground under it; the chips spin off the face, and fall, bounce and lie on the ground under it, where
/// they stay a few minutes; a puff of powder drifts and thins. Each mark is laid where the pick's blade
/// went in, found on the ice along the blade's own line, its slot along the blade's flat. Pools of so
/// many, the oldest taken again. Seeded, so the same strikes mark the same. Pure.
/// </summary>
public sealed class IceScars
{
    /// <summary>How many marks of picks and of boots there are at most, how many chips, plates and
    /// puffs of powder.</summary>
    public const int PickMarks = 96;
    public const int KickMarks = 64;
    public const int Chips = 256;
    public const int Plates = 6;
    public const int Puffs = 160;
    /// <summary>How long a mark stays, and how long of that it takes to fade, in seconds; how long its
    /// cracks take to grow out.</summary>
    public const double Stays = 1800;
    public const double Fades = 60;
    public const double Grow = 0.09;
    /// <summary>How many marks the texture has across and up, and how many of its columns are picks'.</summary>
    public const int CellsAcross = 4;
    public const int CellsUp = 2;
    private const int PickColumns = 3;
    /// <summary>How long a piece shrinks away at the end of its flight, or of its lying there.</summary>
    public const double ShrinksFlying = 0.3;
    public const double ShrinksLain = 2;

    private static readonly (double Low, double High) ChipShape = (0.55, 1.25);
    private static double MarkSize(ScarKind kind) => kind switch { ScarKind.Sound => 0.18, ScarKind.Poor => 0.34, _ => 0.07 };
    private static double Depth(ScarKind kind) => kind switch { ScarKind.Sound => 0.035, ScarKind.Poor => 0.06, _ => 0.02 };
    private const double MarkSpread = 0.15;
    private const double Over = 0.003;
    private const double SeekBefore = 0.35;
    private const double SeekPast = 0.35;
    private const double KickBack = 0.1;
    private const double KickUp = 0.03;
    private const double KickReach = 0.45;
    private const double Wander = 0.06;

    /// <summary>How a burst of chips flies off the ice: how many, how fast, how big, each between two
    /// bounds, and how much faster upwards; how far they spread from straight out of the ice, in
    /// radians; and how many puffs of powder go with them.</summary>
    private readonly record struct Burst(int Chips, (double, double) Speed, (double, double) Size, double Lift, double Spread, int Puffs);

    private static readonly Burst SoundBurst = new(10, (0.8, 2.3), (0.006, 0.016), 0.6, 0.9, 12);
    private static readonly Burst PoorBurst = new(16, (0.5, 1.7), (0.008, 0.022), 0.6, 1.2, 20);
    private static readonly Burst PulledBurst = new(4, (0.3, 0.9), (0.004, 0.01), 0.6, 1.0, 6);
    private static readonly Burst KickBurst = new(3, (0.3, 0.9), (0.003, 0.008), 0.3, 1.0, 4);
    private static readonly Burst ShatterBurst = new(10, (0.5, 1.8), (0.01, 0.032), 0.2, 1.2, 10);

    private static readonly (double, double) PlateSize = (0.085, 0.11);
    private static readonly (double, double) PlateAway = (0.3, 0.9);
    private static readonly (double, double) PlateUp = (0, 0.4);
    private static readonly (double, double) PlateTumble = (4, 9);
    private const double Gravity = 9.8;
    private const double ChipDrag = 0.4;
    private const double PlateDrag = 0.85;
    private const double Flies = 3;
    private const double Lies = 240;
    private const double BounceFast = 0.9;
    private const int BounceMost = 2;
    private const double BounceUp = 0.3;
    private const double BounceAlong = 0.5;
    private const double BounceOff = 0.3;
    private const double FallOut = 0.3;
    private const double FallUp = 0.05;
    private const double Lying = 0.002;
    private static readonly (double, double) PuffSpeed = (0.15, 0.55);
    private static readonly (double, double) PuffSize = (0.025, 0.06);
    private static readonly (double, double) PuffLife = (0.7, 1.4);
    /// <summary>A flake of ice turned over to lie on the face it broke along, which is its flat side.</summary>
    private static readonly Quat FaceDown = Quat.FromUnitVectors(new V3(0, 0, 1), new V3(0, -1, 0));
    private static readonly V3 Up = new(0, 1, 0);

    private readonly IIceSurface _ice;
    private readonly Scar?[] _picks = new Scar?[PickMarks];
    private readonly Scar?[] _kicks = new Scar?[KickMarks];
    private readonly Piece[] _chips = new Piece[Chips];
    private readonly Piece[] _plates = new Piece[Plates];
    private readonly Puff?[] _puffs = new Puff?[Puffs];
    private readonly List<IceFall> _fallen = [];
    private int _nextPick;
    private int _nextKick;
    private int _nextChip;
    private int _nextPlate;
    private int _nextPuff;
    private uint _seed = 0x2f6e2b1;

    public IceScars(IIceSurface ice)
    {
        _ice = ice;
        for (var index = 0; index < Chips; index++)
        {
            _chips[index] = new Piece();
        }
        for (var index = 0; index < Plates; index++)
        {
            _plates[index] = new Piece();
        }
    }

    /// <summary>The scars' own clock, which the marks' cracks grow by and the powder drifts by, in seconds.</summary>
    public double Now { get; private set; }

    /// <summary>How many times the marks of picks or boots have changed: a new one laid.</summary>
    public int Laid { get; private set; }

    /// <summary>The picks' marks and the boots' marks, by their slots in the pools (none in a slot not yet used).</summary>
    public IReadOnlyList<Scar?> PickScars => _picks;

    public IReadOnlyList<Scar?> KickScars => _kicks;

    public IReadOnlyList<Piece> ChipPieces => _chips;

    public IReadOnlyList<Piece> PlatePieces => _plates;

    public IReadOnlyList<Puff?> PuffPool => _puffs;

    /// <summary>The plates that shattered on the ground since the last frame (<see cref="Update"/>).</summary>
    public IReadOnlyList<IceFall> Fallen => _fallen;

    /// <summary>How many picks' marks are on the ice now.</summary>
    public int Count => Live(_picks);

    /// <summary>How many boots' marks are on the ice now.</summary>
    public int Kicked => Live(_kicks);

    /// <summary>A pick struck the ice along <paramref name="blade"/>: a crater where its blade went in,
    /// or the bowl of a plate broken off where it bit poorly and the plate coming away; chips and
    /// powder off it.</summary>
    public void Struck(Blade blade, bool poor, bool own)
    {
        var (found, normal, cut) = Surface(blade);
        Mark(poor ? ScarKind.Poor : ScarKind.Sound, found, normal, cut);
        var ground = GroundUnder(found, normal);
        Spray(found, normal, poor ? PoorBurst : SoundBurst, ground, found, normal);
        if (poor)
        {
            Plate(found, normal, ground, own);
        }
    }

    /// <summary>A pick pulled out of the ice along <paramref name="blade"/>: a few crumbs off its mark.</summary>
    public void Pulled(Blade blade)
    {
        var (found, normal, _) = Surface(blade);
        Spray(found, normal, PulledBurst, GroundUnder(found, normal), found, normal);
    }

    /// <summary>A boot's front points kicked into the ice (#372): the middle of its sole at
    /// <paramref name="sole"/>, the boot pointing <paramref name="heading"/> about the vertical, 0 up
    /// the valley. Two slots on the ice ahead of its toe, upright, and a few crumbs off them; nothing
    /// where there's no ice there.</summary>
    public void KickedIn(V3 sole, double heading)
    {
        var ahead = new V3(-Math.Sin(heading), 0, -Math.Cos(heading));
        var start = sole + ahead * -KickBack + new V3(0, KickUp, 0);
        if (_ice.Cast(start, ahead, KickBack + KickReach) is not { } hit)
        {
            return;
        }
        var (found, normal) = hit;
        // The slots up and down the face, or along the boot on ice that lies back.
        var cut = Up + normal * -normal.Y;
        if (cut.LengthSquared < 1e-4)
        {
            cut = ahead + normal * -normal.Dot(ahead);
        }
        Mark(ScarKind.Kick, found, normal, cut.Normalized());
        Spray(found, normal, KickBurst, double.NegativeInfinity, found, normal);
    }

    /// <summary>A frame, <paramref name="seconds"/> after the last: the chips and plates flown on,
    /// fallen and come down, the powder drifted.</summary>
    public void Update(double seconds)
    {
        _fallen.Clear();
        Now += seconds;
        Fly(_chips, seconds, ChipDrag, false);
        Fly(_plates, seconds, PlateDrag, true);
    }

    /// <summary>How many of <paramref name="marks"/> are on the ice now: made less than
    /// <see cref="Stays"/> seconds before.</summary>
    private int Live(Scar?[] marks)
    {
        var live = 0;
        foreach (var mark in marks)
        {
            if (mark is { } laid && Now - laid.Born < Stays)
            {
                live++;
            }
        }
        return live;
    }

    private void Fly(Piece[] pieces, double seconds, double drag, bool shatters)
    {
        var kept = Math.Pow(drag, seconds);
        foreach (var piece in pieces)
        {
            if (piece.Age >= piece.Life)
            {
                continue;
            }
            piece.Age += seconds;
            if (piece.Lain)
            {
                continue;
            }
            if (Fall(piece, seconds, kept) && shatters)
            {
                Shatter(piece);
                piece.Age = piece.Life;
            }
        }
    }

    /// <summary>A piece flying on: slowed by the air, pulled down, turned as it spins, kept out of the
    /// face it came off, and onto the ground under it, where it bounces if it came down fast, else lies
    /// flat, its broken side down. Whether it came down onto the ground.</summary>
    private bool Fall(Piece piece, double seconds, double kept)
    {
        piece.Speed *= kept;
        piece.Speed = piece.Speed with { Y = piece.Speed.Y - Gravity * seconds };
        piece.At += piece.Speed * seconds;
        var spin = piece.Spin.Length;
        if (spin > 1e-6)
        {
            piece.Turn = (Quat.FromAxisAngle(piece.Spin / spin, spin * seconds) * piece.Turn).Normalized();
        }
        var into = (piece.At - piece.Face).Dot(piece.Out);
        if (into < 0)
        {
            piece.At += piece.Out * -into;
            var back = piece.Speed.Dot(piece.Out);
            if (back < 0)
            {
                piece.Speed += piece.Out * (-back * (1 + BounceOff));
            }
        }
        if (piece.At.Y > piece.Ground)
        {
            return false;
        }
        piece.At = piece.At with { Y = piece.Ground + Lying };
        if (-piece.Speed.Y > BounceFast && piece.Bounces < BounceMost)
        {
            piece.Speed = new V3(piece.Speed.X * BounceAlong, -piece.Speed.Y * BounceUp, piece.Speed.Z * BounceAlong);
            piece.Spin *= BounceAlong;
            piece.Bounces++;
            return true;
        }
        piece.Lain = true;
        piece.Turn = Quat.FromAxisAngle(Up, 2 * Math.PI * Chance()) * FaceDown;
        piece.Age = 0;
        piece.Life = Lies;
        return true;
    }

    /// <summary>A plate come down where it lands: broken into shards that fly up off the ground and
    /// come down round it, a puff of powder, and told to those who hear it.</summary>
    private void Shatter(Piece plate)
    {
        Spray(plate.At, Up, ShatterBurst, plate.Ground, plate.Face, plate.Out);
        _fallen.Add(new IceFall(plate.At, plate.Size * 2, plate.Own));
    }

    /// <summary>Where a blade went into the ice: where the blade's line crosses it, looked for from a
    /// way back along it, the ice's own slope there, and the way the blade's flat cut it, upwards; or
    /// the blade's point and straight back out along it, if the ice isn't found.</summary>
    private (V3 Found, V3 Normal, V3 Cut) Surface(Blade blade)
    {
        var along = blade.Point - blade.From;
        var reach = along.Length;
        along = reach < 1e-6 ? new V3(0, 0, -1) : along / reach;
        V3 found;
        V3 normal;
        if (_ice.Cast(blade.From + along * -SeekBefore, along, SeekBefore + reach + SeekPast) is { } hit)
        {
            (found, normal) = hit;
            if (normal.Dot(along) > 0)
            {
                normal = -normal;
            }
        }
        else
        {
            found = blade.Point;
            normal = -along;
        }
        // The blade's flat crosses the ice along its cut; a blade lying flat on the ice cut it upright.
        var cut = blade.Flat.Cross(normal);
        if (cut.LengthSquared < 1e-4)
        {
            cut = Up + normal * -normal.Y;
            if (cut.LengthSquared < 1e-4)
            {
                cut = new V3(0, 0, 1) + normal * -normal.Z;
            }
        }
        cut = cut.Normalized();
        if (cut.Y < 0)
        {
            cut = -cut;
        }
        return (found, normal, cut);
    }

    /// <summary>How high the ground is that what's knocked off the ice at <paramref name="at"/>,
    /// facing <paramref name="normal"/>, falls onto: a little out from the face.</summary>
    private double GroundUnder(V3 at, V3 normal)
    {
        var out_ = new V3(normal.X, 0, normal.Z);
        var level = out_.Length;
        var start = level > 1e-3 ? at + out_ * (FallOut / level) : at;
        var ground = _ice.GroundUnder(start + new V3(0, FallUp, 0));
        return ground <= at.Y + FallUp ? ground : double.NegativeInfinity;
    }

    /// <summary>A mark on the ice at <paramref name="at"/>, facing <paramref name="normal"/>: its slot
    /// along <paramref name="cut"/>, turned a little its own way.</summary>
    private void Mark(ScarKind kind, V3 at, V3 normal, V3 cut)
    {
        var up = cut.Rotated(Quat.FromAxisAngle(normal, (Chance() - 0.5) * 2 * Wander));
        var across = up.Cross(normal);
        var size = MarkSize(kind) * (1 + (Chance() * 2 - 1) * MarkSpread);
        var deep = Depth(kind) / size;
        var place = at + normal * Over;
        Laid++;
        if (kind == ScarKind.Kick)
        {
            _kicks[_nextKick] = new Scar(place, across, up, normal, size, PickColumns, Chance() < 0.5 ? 0 : 1, deep, Now);
            _nextKick = (_nextKick + 1) % KickMarks;
            return;
        }
        // Sound strikes the texture's upper row; poor ones its lower.
        var column = Math.Min((int)Math.Floor(Chance() * PickColumns), PickColumns - 1);
        _picks[_nextPick] = new Scar(place, across, up, normal, size, column, kind == ScarKind.Sound ? 1 : 0, deep, Now);
        _nextPick = (_nextPick + 1) % PickMarks;
    }

    /// <summary>A plate of brittle ice broken off round where a pick went in, coming away from the
    /// face, tumbling over, to fall onto the ground; not off ice that lies back, which a plate stays on.</summary>
    private void Plate(V3 at, V3 normal, double ground, bool own)
    {
        if (normal.Y > Math.Sqrt(0.5))
        {
            return;
        }
        var plate = _plates[_nextPlate];
        _nextPlate = (_nextPlate + 1) % Plates;
        var up = (Up + normal * -normal.Y).Normalized().Rotated(Quat.FromAxisAngle(normal, 2 * Math.PI * Chance()));
        var across = up.Cross(normal);
        plate.Turn = Quat.FromRotation(Affine.Basis(across, up, normal));
        plate.At = at + normal * (Over * 2);
        plate.Speed = normal * Within(PlateAway) + Up * Within(PlateUp);
        // Over and down, about its own width across the face, and a little every way.
        plate.Spin = normal.Cross(Up).Normalized() * -Within(PlateTumble) + new V3(Chance() - 0.5, Chance() - 0.5, Chance() - 0.5);
        plate.Face = at;
        plate.Out = normal;
        plate.Shape = V3.One;
        plate.Size = Within(PlateSize);
        plate.Age = 0;
        plate.Life = Flies * 2;
        plate.Ground = ground;
        plate.Lain = false;
        plate.Bounces = 0;
        plate.Own = own;
    }

    /// <summary>Chips and powder off the ice at <paramref name="at"/>, flying out about
    /// <paramref name="toward"/>, to come down on the ground <paramref name="ground"/> high; kept out of
    /// the face they came off, which <paramref name="face"/> is a point of and <paramref name="out_"/>
    /// the way out of.</summary>
    private void Spray(V3 at, V3 toward, Burst burst, double ground, V3 face, V3 out_)
    {
        for (var made = 0; made < burst.Chips; made++)
        {
            var chip = _chips[_nextChip];
            _nextChip = (_nextChip + 1) % Chips;
            chip.At = at + toward * 0.01;
            chip.Speed = Way(toward, burst.Spread) * Within(burst.Speed);
            chip.Speed = chip.Speed with { Y = chip.Speed.Y + burst.Lift };
            chip.Turn = Quat.FromAxisAngle(new V3(Chance(), Chance(), 0.5).Normalized(), 6 * Chance());
            chip.Spin = new V3(Chance() - 0.5, Chance() - 0.5, Chance() - 0.5) * 60;
            chip.Face = face;
            chip.Out = out_;
            chip.Shape = new V3(Within(ChipShape), Within(ChipShape), 1);
            chip.Size = Within(burst.Size);
            chip.Age = 0;
            chip.Life = Flies;
            chip.Ground = ground;
            chip.Lain = false;
            chip.Bounces = 0;
            chip.Own = false;
        }
        for (var made = 0; made < burst.Puffs; made++)
        {
            var start = at + toward * 0.015;
            var going = Way(toward, 1.4) * Within(PuffSpeed);
            _puffs[_nextPuff] = new Puff(start, going, Now, Within(PuffLife), Within(PuffSize));
            _nextPuff = (_nextPuff + 1) % Puffs;
        }
    }

    /// <summary>A way out of the ice, <paramref name="spread"/> radians about <paramref name="normal"/>
    /// at most, a length of 1.</summary>
    private V3 Way(V3 normal, double spread)
    {
        var up = new V3(0, 1, 0) + normal * -normal.Y;
        if (up.LengthSquared < 1e-4)
        {
            up = new V3(1, 0, 0);
        }
        up = up.Normalized();
        var aside = up.Cross(normal);
        var off = spread * Math.Sqrt(Chance());
        var round = 2 * Math.PI * Chance();
        return (normal * Math.Cos(off) + up * (Math.Sin(off) * Math.Sin(round)) + aside * (Math.Sin(off) * Math.Cos(round))).Normalized();
    }

    private double Within((double Low, double High) bounds) => bounds.Low + (bounds.High - bounds.Low) * Chance();

    /// <summary>The next of the scars' own chances, 0 to 1 (a xorshift).</summary>
    private double Chance()
    {
        var x = _seed;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _seed = x;
        return _seed / 4294967296.0;
    }
}
