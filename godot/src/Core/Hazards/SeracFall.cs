using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;
using Everest.Simulation;

namespace Everest.Core.Hazards;

/// <summary>A piece of a serac's fall as it is at a moment: which piece, and where it is, as the move
/// from where it stood in the tower (its points are kept there) to where it is now.</summary>
public readonly record struct PiecePose(int Piece, Affine Place);

/// <summary>
/// A serac's fall (#315), as it happens, for the picture alone: from the tower as it stands, the
/// seconds its crack runs and its ice falls, where on the route its ice lands, the ground there, and
/// a seed of its own; no game state. A crack runs across the tower at a height the seed picks, a few
/// chips fall off it and the snow on its top sloughs off as the top leans out over the trail on its
/// front edge. Then the top breaks off in blocks, cut from the tower's own ice, which fall and tumble
/// life size, the first landing on the route as the hazard comes down, the rest a moment after; each
/// shatters as it lands into chunks that hop and slide to rest across the route, and ice dust bursts
/// up off each landing and billows. What it leaves: the stump, its break fresh, and the rubble, the
/// same whatever the frames were, so a reload lays them again from the strike.
/// </summary>
public sealed class SeracFall
{
    /// <summary>Gravity, metres a second squared.</summary>
    public const double Gravity = 9.81;

    /// <summary>How high up the tower the crack runs, as a share of its height, and how far its plane
    /// tips off level, in radians; how far the top leans out on its front edge before it breaks off.</summary>
    private static readonly (double From, double To) CrackAt = (0.45, 0.62);
    private const double CrackTip = 0.14;
    private static readonly (double From, double To) LeansTo = (0.06, 0.1);

    /// <summary>How many times the top is cut into blocks, and each block into chunks as it lands;
    /// smaller than this, in cubic metres, a piece is left out.</summary>
    private const int BlockCuts = 3;
    private const int ChunkCuts = 3;
    private const double Least = 0.04;

    /// <summary>How far round the spot under the tower its blocks land along the trail and across
    /// it, in metres; how far the chunks go on from where they land, and how long they take.</summary>
    private const double LandsAlong = 2.6;
    private static readonly (double From, double To) LandsAcross = (-1.5, 3.2);
    private static readonly (double From, double To) GoesOn = (0.4, 4.5);
    private static readonly (double From, double To) Slides = (0.5, 1.3);

    /// <summary>How much later than the first a block lands, at most, in seconds.</summary>
    private const double Stagger = 0.45;

    /// <summary>How deep rubble sinks into the snow it lands on, in metres.</summary>
    private const double Sinks = 0.12;

    private readonly List<Block> _blocks = [];
    private readonly List<Chip> _chips = [];
    private readonly List<Debris> _debris = [];
    private readonly List<Puff> _dust = [];
    private readonly Affine _leant;
    private readonly V3 _pivot;
    private readonly V3 _axis;
    private readonly double _leans;

    /// <param name="tower">The tower as it stands, its ice in the world.</param>
    /// <param name="toward">The way out from the tower to the trail, level.</param>
    /// <param name="crack">How long its crack runs before its top breaks off, in seconds.</param>
    /// <param name="fall">How long its ice falls to the route once it breaks off, in seconds.</param>
    /// <param name="landing">The spot of the route its ice lands round.</param>
    /// <param name="along">The way along the trail there, level.</param>
    /// <param name="ground">How high the ground is at a point of the world, −∞ off it.</param>
    /// <param name="seed">The fall's own seed: the same seed falls the same way.</param>
    public SeracFall(IceMesh tower, V3 toward, double crack, double fall, V3 landing, V3 along, Func<double, double, double> ground, double seed)
    {
        Crack = Math.Max(crack, 0);
        Fall = Math.Max(fall, 0);
        var random = SeededRandom.FromSeed(seed);
        var (low, high, _) = tower.Bounds();
        var front = toward.Normalized();
        var across = V3.Up.Cross(front).Normalized();
        var tall = high.Y - low.Y;

        // The crack: a plane across the tower, tipped a little, the front lower.
        var crackAt = new V3((low.X + high.X) / 2, low.Y + tall * Between(random, CrackAt), (low.Z + high.Z) / 2);
        var tip = (random.Fraction() - 0.5) * CrackTip;
        var normal = V3.Up.Rotated(Quat.FromAxisAngle(front, tip)).Rotated(Quat.FromAxisAngle(across, -CrackTip * 0.5 * random.Fraction()));
        var (stump, top) = tower.Cut(normal, normal.Dot(crackAt));
        Stump = stump;
        Top = top;

        // It leans out on its front edge, about the line across it where its break meets its front.
        var reach = top.Points.Count > 0 ? top.Points.Max(point => (point - crackAt).Dot(front)) : 0;
        _pivot = crackAt + front * reach;
        _axis = across;
        _leans = Between(random, LeansTo);
        _leant = About(_pivot, Quat.FromAxisAngle(_axis, _leans));

        // The top broken into blocks; the pieces too small to see left out.
        var pieces = new List<IceMesh> { top };
        var topMiddle = top.Middle;
        for (var cut = 0; cut < BlockCuts; cut++)
        {
            var way = RandomWay(random, 0.5);
            var through = topMiddle + new V3((random.Fraction() - 0.5) * 2, (random.Fraction() - 0.5) * 2, (random.Fraction() - 0.5) * 2);
            pieces = [.. pieces.SelectMany(piece =>
            {
                var (a, b) = piece.Cut(way, way.Dot(through));
                return new[] { a, b };
            }).Where(piece => piece.Triangles > 0 && piece.Volume > Least)];
        }
        // The front lowest first: it lands as the hazard comes down.
        pieces = [.. pieces.OrderBy(piece => piece.Middle.Y - 0.6 * piece.Middle.Dot(front))];
        var right = across;
        for (var index = 0; index < pieces.Count; index++)
        {
            var piece = pieces[index];
            var middle = piece.Middle;
            var start = _leant.Point(middle);
            var lands = Fall + (index == 0 ? 0 : Stagger * (0.25 + 0.75 * random.Fraction()));
            var offAlong = ((index + 0.5) / pieces.Count - 0.5) * 2 * LandsAlong + (random.Fraction() - 0.5);
            var offAcross = Between(random, LandsAcross);
            var spot = landing + along.Normalized() * offAlong + front * offAcross;
            var floor = Ground(ground, spot, landing.Y);
            var below = middle.Y - piece.Bounds().Low.Y;
            var target = new V3(spot.X, floor + below * 0.6, spot.Z);
            var lift = new V3(0, 0.5 * Gravity * lands * lands, 0);
            var velocity = lands > 1e-6 ? (target - start + lift) / lands : V3.Zero;
            var spinWay = RandomWay(random, 1);
            // It goes on tumbling the way the lean began it, and some way of its own.
            var spin = _axis * (1.2 + random.Fraction()) + spinWay * (random.Fraction() * 2.5);
            var block = new Block(piece, middle, start, velocity, spin, lands, target);
            _blocks.Add(block);
            Chunks(block, ground, random, landing.Y);
        }

        // Chips off the crack as it runs, falling to the route.
        var chips = 5;
        for (var index = 0; index < chips && Crack > 0.05; index++)
        {
            var born = Crack * (0.15 + 0.8 * random.Fraction());
            var from = crackAt + front * (reach * (0.6 + 0.4 * random.Fraction())) + across * ((random.Fraction() - 0.5) * 3);
            var size = 0.15 + 0.25 * random.Fraction();
            _chips.Add(new Chip(IceMesh.Chip(size, random), born, from, front * (0.6 + random.Fraction()) + across * ((random.Fraction() - 0.5) * 0.8), Ground(ground, from + front * 2, landing.Y)));
        }

        // The snow on its top sloughing off as it leans: falling down its front.
        for (var index = 0; index < 10 && Crack > 0.05; index++)
        {
            var born = Crack * (0.2 + 0.8 * random.Fraction());
            var from = new V3(_pivot.X, high.Y - 0.5, _pivot.Z) + across * ((random.Fraction() - 0.5) * 4) + front * 0.3;
            _dust.Add(new Puff(born, from, front * (1 + random.Fraction()) + new V3(0, -4 - 3 * random.Fraction(), 0), 0.8, -1.5, (0.4, 1.8, 1.2), 0.5, 1.6, 1));
        }

        // Ice dust off each landing, bursting out and up and billowing into a cloud that hangs and
        // drifts; more off the first. And the shards each landing throws out, skittering to rest. Drawn
        // from a seed of their own: the chips and the slough before them are drawn only while a crack
        // runs, and what's left lies the same however long it ran.
        var thrown = SeededRandom.FromSeed(seed * 31 + 7);
        foreach (var block in _blocks)
        {
            var first = block == _blocks[0];
            var count = first ? 30 : 12;
            var lands = Crack + block.Lands;
            for (var index = 0; index < count; index++)
            {
                var round = thrown.Fraction() * Math.PI * 2;
                var out_ = new V3(Math.Cos(round), 0, Math.Sin(round)) * (3 + 8 * thrown.Fraction()) + new V3(0, 1 + 4 * thrown.Fraction(), 0);
                var size = 0.8 + 1.2 * thrown.Fraction();
                _dust.Add(new Puff(
                    lands + 0.15 * thrown.Fraction(),
                    block.Landing + new V3(0, 0.4, 0),
                    out_,
                    1.3,
                    0.3 + 0.8 * thrown.Fraction(),
                    (size, size * (3.5 + 3.5 * thrown.Fraction()), 1.8 + 1.5 * thrown.Fraction()),
                    0.75 + 0.25 * thrown.Fraction(),
                    4.5 + 4.5 * thrown.Fraction(),
                    0.45));
            }
            var shards = first ? 14 : 6;
            for (var index = 0; index < shards; index++)
            {
                var mesh = IceMesh.Chip(0.25 + 0.6 * thrown.Fraction(), thrown);
                var round = thrown.Fraction() * Math.PI * 2;
                var way = new V3(Math.Cos(round), 0, Math.Sin(round));
                var spot = block.Landing + way * (1.5 + 6 * thrown.Fraction());
                var thinnest = mesh.Thinnest();
                var lies = Quat.FromAxisAngle(V3.Up, thrown.Fraction() * Math.PI * 2)
                    * Quat.FromUnitVectors(thinnest.Y < 0 ? thinnest * -1 : thinnest, V3.Up);
                var bottom = mesh.Moved(Affine.Rotation(lies)).Bounds().Low.Y;
                var rest = new V3(spot.X, Ground(ground, spot, landing.Y) - bottom - 0.04, spot.Z);
                var from = new V3(block.Landing.X, Ground(ground, block.Landing, landing.Y) + 0.3, block.Landing.Z);
                _debris.Add(new Debris(mesh, lands + 0.05 * thrown.Fraction(), from, rest, lies, 0.5 + 0.7 * thrown.Fraction(), 0.6 + 1.6 * thrown.Fraction(), RandomWay(thrown, 1)));
            }
        }
        Ends = Math.Max(
            _blocks.Count == 0 ? Crack + Fall : _blocks.Max(block => Crack + block.Lands + block.Chunks.DefaultIfEmpty().Max(chunk => chunk?.Moves ?? 0)),
            _debris.Count == 0 ? Crack + Fall : _debris.Max(shard => shard.Lands + shard.Moves));
        Settles = _dust.Count == 0 ? Ends : Math.Max(Ends, _dust.Max(puff => puff.Gone));
    }

    /// <summary>How long its crack runs, and its ice falls, in seconds.</summary>
    public double Crack { get; }

    public double Fall { get; }

    /// <summary>What stands of the tower once its top has gone, its break fresh; and the top, which
    /// leans out and breaks into the blocks.</summary>
    public IceMesh Stump { get; }

    public IceMesh Top { get; }

    /// <summary>When every piece has come to rest, and when its dust has gone too, in seconds from
    /// the crack's start.</summary>
    public double Ends { get; }

    public double Settles { get; }

    /// <summary>The blocks the top breaks into, each with the chunks it shatters into.</summary>
    public IReadOnlyList<Block> Blocks => _blocks;

    public IReadOnlyList<Chip> Chips => _chips;

    /// <summary>The shards thrown out off each landing.</summary>
    public IReadOnlyList<Debris> Shards => _debris;

    /// <summary>Its dust and the snow off its top.</summary>
    public IReadOnlyList<Puff> Dust => _dust;

    /// <summary>The meshes it draws, numbered as <see cref="PiecePose.Piece"/> numbers them: the top,
    /// then each block, then each block's chunks in turn, then the chips, then the shards.</summary>
    public IReadOnlyList<IceMesh> Pieces =>
    [
        Top,
        .. _blocks.Select(block => block.Mesh),
        .. _blocks.SelectMany(block => block.Chunks.Select(chunk => chunk.Mesh)),
        .. _chips.Select(chip => chip.Mesh),
        .. _debris.Select(shard => shard.Mesh),
    ];

    /// <summary>How the top leans <paramref name="seconds"/> after the crack began, in radians: slowly
    /// at first, then faster, until it breaks off.</summary>
    public double Lean(double seconds)
    {
        if (Crack <= 1e-6)
        {
            return _leans;
        }
        var share = Math.Clamp(seconds / Crack, 0, 1);
        return _leans * share * share;
    }

    /// <summary>The pieces that show <paramref name="seconds"/> after the crack began, and where:
    /// the top leaning till it breaks off, then the blocks falling till each lands, then its chunks
    /// sliding to rest and lying there; the chips falling while the crack runs.</summary>
    public IEnumerable<PiecePose> At(double seconds)
    {
        if (seconds < Crack)
        {
            yield return new PiecePose(0, About(_pivot, Quat.FromAxisAngle(_axis, Lean(seconds))));
        }
        else
        {
            var since = seconds - Crack;
            var chunkIndex = 1 + _blocks.Count;
            for (var index = 0; index < _blocks.Count; index++)
            {
                var block = _blocks[index];
                if (since < block.Lands)
                {
                    yield return new PiecePose(1 + index, block.Flying(since, _leant));
                }
                else
                {
                    var landed = block.Flying(block.Lands, _leant);
                    for (var chunk = 0; chunk < block.Chunks.Count; chunk++)
                    {
                        yield return new PiecePose(chunkIndex + chunk, block.Chunks[chunk].Sliding(since - block.Lands, landed));
                    }
                }
                chunkIndex += block.Chunks.Count;
            }
        }
        var chipIndex = 1 + _blocks.Count + _blocks.Sum(block => block.Chunks.Count);
        for (var index = 0; index < _chips.Count; index++)
        {
            if (_chips[index].Falling(seconds) is { } place)
            {
                yield return new PiecePose(chipIndex + index, place);
            }
        }
        var shardIndex = chipIndex + _chips.Count;
        for (var index = 0; index < _debris.Count; index++)
        {
            if (_debris[index].At(seconds) is { } place)
            {
                yield return new PiecePose(shardIndex + index, place);
            }
        }
    }

    /// <summary>The rubble, each chunk and shard where it comes to rest, its points in the world.</summary>
    public IEnumerable<IceMesh> Rubble()
    {
        foreach (var block in _blocks)
        {
            var landed = block.Flying(block.Lands, _leant);
            foreach (var chunk in block.Chunks)
            {
                yield return chunk.Mesh.Moved(chunk.Sliding(chunk.Moves, landed));
            }
        }
        foreach (var shard in _debris)
        {
            yield return shard.Mesh.Moved(shard.Rests);
        }
    }

    /// <summary>How hard the picture shakes <paramref name="seconds"/> after the crack began, from
    /// nothing to about 1, where the ice lands: a tremor while the crack runs, a jolt as each block
    /// lands, dying away.</summary>
    public double Shake(double seconds)
    {
        var shake = seconds >= 0 && seconds < Crack ? 0.12 + 0.18 * (seconds / Crack) : 0;
        foreach (var block in _blocks)
        {
            var after = seconds - Crack - block.Lands;
            if (after >= 0)
            {
                var hit = block == _blocks[0] ? 1.0 : 0.45;
                shake = Math.Max(shake, hit * Math.Exp(-after * 2.5));
            }
        }
        return shake;
    }

    /// <summary>A turn of <paramref name="turn"/> about <paramref name="point"/>.</summary>
    private static Affine About(V3 point, Quat turn) =>
        Affine.Translation(point.X, point.Y, point.Z) * Affine.Rotation(turn) * Affine.Translation(-point.X, -point.Y, -point.Z);

    private static double Between(SeededRandom random, (double From, double To) range) =>
        range.From + (range.To - range.From) * random.Fraction();

    /// <summary>A way the seed picks: anywhere, with <paramref name="upright"/> how much of the up and
    /// down it may have, 0 level, 1 any.</summary>
    private static V3 RandomWay(SeededRandom random, double upright)
    {
        var round = random.Fraction() * Math.PI * 2;
        var up = (random.Fraction() - 0.5) * 2 * upright;
        var flat = Math.Sqrt(Math.Max(1 - up * up, 0));
        return new V3(Math.Cos(round) * flat, up, Math.Sin(round) * flat).Normalized();
    }

    /// <summary>The ground under a point, or <paramref name="fallback"/> off it.</summary>
    private static double Ground(Func<double, double, double> ground, V3 at, double fallback)
    {
        var y = ground(at.X, at.Z);
        return double.IsFinite(y) ? y : fallback;
    }

    /// <summary>The chunks a block shatters into as it lands: each going on the way it flew, the
    /// small ones further, hopping, to rest on the ground, sunk a little, turned as it lies.</summary>
    private static void Chunks(Block block, Func<double, double, double> ground, SeededRandom random, double fallback)
    {
        var pieces = new List<IceMesh> { block.Mesh };
        for (var cut = 0; cut < ChunkCuts; cut++)
        {
            var way = RandomWay(random, 1);
            var through = block.Middle + new V3((random.Fraction() - 0.5) * 0.8, (random.Fraction() - 0.5) * 0.8, (random.Fraction() - 0.5) * 0.8);
            pieces = [.. pieces.SelectMany(piece =>
            {
                var (a, b) = piece.Cut(way, way.Dot(through), 0.8);
                return new[] { a, b };
            }).Where(piece => piece.Triangles > 0 && piece.Volume > Least * 0.25)];
        }
        // On the way it flew, from where it broke off to where it lands, however long it took.
        var flown = new V3(block.Landing.X - block.Start.X, 0, block.Landing.Z - block.Start.Z);
        var onward = flown.LengthSquared > 1e-6 ? flown.Normalized() : new V3(1, 0, 0);
        var biggest = pieces.Count == 0 ? 1 : pieces.Max(piece => piece.Volume);
        foreach (var piece in pieces)
        {
            var middle = piece.Middle;
            var small = 1 - Math.Min(piece.Volume / biggest, 1);
            var round = (random.Fraction() - 0.5) * 2.2;
            var way = onward.Rotated(Quat.FromAxisAngle(V3.Up, round));
            var far = GoesOn.From + (GoesOn.To - GoesOn.From) * (0.3 * random.Fraction() + 0.7 * small);
            // Where it lies, and how: on its broadest face, its thinnest way up, as a slab of ice
            // comes to rest; turned any way about the up, and tipped a little on what's under it.
            var thinnest = piece.Thinnest();
            var flat = Quat.FromUnitVectors(thinnest.Y < 0 ? thinnest * -1 : thinnest, V3.Up);
            var lies = Quat.FromAxisAngle(V3.Up, random.Fraction() * Math.PI * 2)
                * Quat.FromAxisAngle(RandomWay(random, 0), (random.Fraction() - 0.5) * 0.5)
                * flat;
            var turned = piece.Moved(Affine.Rotation(lies));
            var low = turned.Bounds().Low.Y;
            var spot = block.Landing + way * far;
            var floor = Ground(ground, spot, fallback);
            var offset = turned.Middle.Y - low;
            var rest = new V3(spot.X, floor + offset - Sinks, spot.Z);
            var moves = Slides.From + (Slides.To - Slides.From) * random.Fraction();
            var hop = small * (0.3 + 0.9 * random.Fraction());
            block.Chunks.Add(new Chunk(piece, middle, lies, rest, moves, hop));
        }
    }

    /// <summary>A block of the top: its ice where it stood, its middle there, and where its middle
    /// was as the top broke off; how fast it goes then and how it spins (an axis, its length the
    /// turn a second, in radians); when it lands, in seconds after the break, and where its middle is
    /// then; and the chunks it shatters into.</summary>
    public sealed record Block(IceMesh Mesh, V3 Middle, V3 Start, V3 Velocity, V3 Spin, double Lands, V3 Landing)
    {
        public List<Chunk> Chunks { get; } = [];

        /// <summary>Where it is <paramref name="since"/> seconds after the break, from where
        /// <paramref name="leant"/> had it then.</summary>
        public Affine Flying(double since, Affine leant)
        {
            var t = Math.Min(since, Lands);
            var at = Lands > 1e-6 ? Start + Velocity * t + new V3(0, -0.5 * Gravity * t * t, 0) : Landing;
            var spun = Spin.Length > 1e-9 ? Quat.FromAxisAngle(Spin.Normalized(), Spin.Length * t) : Quat.Identity;
            var turn = spun * Quat.FromRotation(leant);
            return Affine.Translation(at.X, at.Y, at.Z) * Affine.Rotation(turn) * Affine.Translation(-Middle.X, -Middle.Y, -Middle.Z);
        }
    }

    /// <summary>A chunk of a block: its ice where it stood in the tower, its middle there; how it
    /// lies at rest and where its middle rests; how long it takes to get there from where it lands,
    /// and how high it hops on the way.</summary>
    public sealed record Chunk(IceMesh Mesh, V3 Middle, Quat Lies, V3 Rest, double Moves, double Hop)
    {
        /// <summary>Where it is <paramref name="since"/> seconds after its block landed, from where
        /// the block's landing put it.</summary>
        public Affine Sliding(double since, Affine landed)
        {
            if (since >= Moves)
            {
                // At rest, exactly where it lies whatever its landing was: a reload lays it there.
                return Affine.Translation(Rest.X, Rest.Y, Rest.Z) * Affine.Rotation(Lies) * Affine.Translation(-Middle.X, -Middle.Y, -Middle.Z);
            }
            var share = Math.Clamp(since / Math.Max(Moves, 1e-6), 0, 1);
            var eased = 1 - (1 - share) * (1 - share) * (1 - share);
            var from = landed.Point(Middle);
            var at = from.Lerp(Rest, eased) + new V3(0, Hop * 4 * share * (1 - share), 0);
            var turn = Quat.FromRotation(landed).Slerp(Lies, eased);
            return Affine.Translation(at.X, at.Y, at.Z) * Affine.Rotation(turn) * Affine.Translation(-Middle.X, -Middle.Y, -Middle.Z);
        }
    }

    /// <summary>A shard a landing throws out: its ice about its own middle at the origin, when it's
    /// thrown (seconds from the crack's start), from where on the ground to where it rests and how it
    /// lies there, how long it takes, how high it's thrown, and the way it tumbles meanwhile.</summary>
    public sealed record Debris(IceMesh Mesh, double Lands, V3 From, V3 Rest, Quat Lies, double Moves, double Hop, V3 Tumbles)
    {
        /// <summary>Where it rests.</summary>
        public Affine Rests => Affine.Translation(Rest.X, Rest.Y, Rest.Z) * Affine.Rotation(Lies);

        /// <summary>Where it is <paramref name="seconds"/> after the crack began: none before it's thrown.</summary>
        public Affine? At(double seconds)
        {
            var since = seconds - Lands;
            if (since < 0)
            {
                return null;
            }
            if (since >= Moves)
            {
                return Rests;
            }
            var share = since / Moves;
            var eased = 1 - (1 - share) * (1 - share);
            var at = From.Lerp(Rest, eased) + new V3(0, Hop * 4 * share * (1 - share), 0);
            var turn = Quat.FromAxisAngle(Tumbles, (1 - eased) * 5) * Lies;
            return Affine.Translation(at.X, at.Y, at.Z) * Affine.Rotation(turn);
        }
    }

    /// <summary>A chip off the crack: its ice about its own middle at the origin, when it breaks off,
    /// from where, how fast it drifts out, and the ground it falls to, where it's gone.</summary>
    public sealed record Chip(IceMesh Mesh, double Born, V3 From, V3 Drift, double Floor)
    {
        public Affine? Falling(double seconds)
        {
            var t = seconds - Born;
            if (t < 0)
            {
                return null;
            }
            var at = From + Drift * t + new V3(0, -0.5 * Gravity * t * t, 0);
            if (at.Y < Floor)
            {
                return null;
            }
            var turn = Quat.FromAxisAngle(new V3(0.6, 0.3, 0.74).Normalized(), t * 7);
            return Affine.Translation(at.X, at.Y, at.Z) * Affine.Rotation(turn);
        }
    }
}
