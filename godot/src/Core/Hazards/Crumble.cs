using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Climbers;
using Everest.Simulation;

namespace Everest.Core.Hazards;

/// <summary>
/// Snow and ice giving way into a crevasse (#315), for the picture alone: a snow bridge under a
/// climber dropping into the dark, or the lip a broken ladder's end tore out of crumbling after it.
/// Lumps of it fall, tumbling, and are gone into the crevasse; a puff of its snow bursts up and hangs
/// over the hole, and more pours down after them. Seconds are its own, from when it goes.
/// </summary>
public sealed class Crumble
{
    private readonly List<Lump> _lumps = [];
    private readonly List<Puff> _puffs = [];

    /// <param name="at">Where it gives way.</param>
    /// <param name="into">The way down into the crevasse: straight down under a bridge, out and down
    /// off a lip.</param>
    /// <param name="width">How wide the snow that goes is, in metres.</param>
    /// <param name="depth">How far down the lumps are seen to fall before they're gone, in metres.</param>
    /// <param name="snow">How white it is: 1 a snow bridge, less where ice breaks off a lip too.</param>
    /// <param name="seed">Its own seed.</param>
    /// <param name="across">Which way, level, it spreads across: by default across the way down.</param>
    public Crumble(V3 at, V3 into, double width, double depth, double snow, double seed, V3? across = null)
    {
        var random = SeededRandom.FromSeed(seed);
        var down = into.Normalized();
        var level = new V3(down.X, 0, down.Z);
        var side = across ?? (level.LengthSquared > 1e-6 ? V3.Up.Cross(level.Normalized()) : new V3(1, 0, 0));
        var count = 9;
        for (var index = 0; index < count; index++)
        {
            var size = width * (0.12 + 0.18 * random.Fraction());
            var from = at + side * ((random.Fraction() - 0.5) * width) + level * ((random.Fraction() - 0.5) * width * 0.5) + new V3(0, -0.1, 0);
            var born = index < 4 ? 0.05 * random.Fraction() : 0.2 + 1.4 * random.Fraction();
            var drift = level * (0.4 + random.Fraction()) + side * ((random.Fraction() - 0.5) * 0.6);
            _lumps.Add(new Lump(IceMesh.Chip(size, random), born, from, drift, at.Y - depth, size));
        }
        for (var index = 0; index < 12; index++)
        {
            var born = index < 6 ? 0.03 * random.Fraction() : 0.3 + 1.6 * random.Fraction();
            var round = random.Fraction() * Math.PI * 2;
            var out_ = new V3(Math.Cos(round), 0, Math.Sin(round)) * (0.8 + 1.5 * random.Fraction());
            var rising = index < 6;
            var size = width * (0.25 + 0.2 * random.Fraction());
            _puffs.Add(new Puff(
                born,
                at + side * ((random.Fraction() - 0.5) * width) + new V3(0, rising ? 0.2 : -0.3, 0),
                rising ? out_ + new V3(0, 1.5 + random.Fraction(), 0) : down * (2 + 2 * random.Fraction()),
                1.2,
                rising ? 0.3 : -1.2,
                (size, size * (2.5 + random.Fraction()), 1.2),
                rising ? 0.55 : 0.4,
                rising ? 2.5 + 1.5 * random.Fraction() : 1.2,
                snow));
        }
        Settles = Math.Max(_puffs.Max(puff => puff.Gone), _lumps.Max(lump => lump.Born + Math.Sqrt(2 * depth / SeracFall.Gravity)));
    }

    /// <summary>A snow bridge giving way under a climber at <paramref name="at"/>, the trail crossing
    /// it <paramref name="heading"/>: the crevasse it spanned runs across the trail. A hole opens in
    /// the snow, longer across the trail than along it, its edge ragged, the crevasse's blue walls seen
    /// going down into the dark through it; its snow drops in with a puff.</summary>
    public static Crumble Bridge(V3 at, V3 heading, double seed)
    {
        var way = new V3(heading.X, 0, heading.Z);
        way = way.LengthSquared > 1e-9 ? way.Normalized() : new V3(0, 0, -1);
        var across = V3.Up.Cross(way).Normalized();
        var random = SeededRandom.FromSeed(seed * 17 + 5);
        var length = 1.2 + 0.4 * random.Fraction();
        var width = 0.5 + 0.2 * random.Fraction();
        var rim = new List<V3>();
        for (var index = 0; index < RimCorners; index++)
        {
            var round = 2 * Math.PI * (index + 0.3 * (random.Fraction() - 0.5)) / RimCorners;
            var reach = 0.8 + 0.3 * random.Fraction();
            rim.Add(at + across * (Math.Cos(round) * length * reach) + way * (Math.Sin(round) * width * reach));
        }
        return new Crumble(at, new V3(0, -1, 0), 1.8, 14, 1, seed, across)
        {
            Hole = new Pit(at, across, way, rim, BridgeSnow, length + 3, width * 1.25, 14),
        };
    }

    /// <summary>How many corners a bridge's hole has round its edge.</summary>
    public const int RimCorners = 16;

    /// <summary>How thick a snow bridge's snow is, in metres: its cut edge shows white round the hole.</summary>
    public const double BridgeSnow = 0.45;

    /// <summary>The hole a snow bridge left, or none where a lip crumbles into a crevasse already open.</summary>
    public Pit? Hole { get; private init; }

    public IReadOnlyList<Lump> Lumps => _lumps;

    public IReadOnlyList<Puff> Puffs => _puffs;

    /// <summary>When it's all gone, in seconds.</summary>
    public double Settles { get; }

    /// <summary>A snow bridge's hole: its middle, the crevasse's way (<paramref name="Along"/>, level)
    /// and the trail's (<paramref name="Across"/>), its ragged edge round the middle, level with it,
    /// how thick its snow is, and the crevasse under it: how far it reaches each way along from the
    /// middle, half its width and how deep it's seen, in metres.</summary>
    public sealed record Pit(V3 Middle, V3 Along, V3 Across, IReadOnlyList<V3> Rim, double Snow, double Reach, double Half, double Depth);

    /// <summary>A lump of it: its ice about its own middle at the origin, when it goes, from where, how
    /// fast it drifts out, how deep it's seen to go, and how big it is.</summary>
    public sealed record Lump(IceMesh Mesh, double Born, V3 From, V3 Drift, double Gone, double Size)
    {
        /// <summary>Where it is <paramref name="seconds"/> in, and how much of its size it still has:
        /// none before it goes or once it's gone down out of sight.</summary>
        public (Affine Place, double Scale)? At(double seconds)
        {
            var t = seconds - Born;
            if (t < 0)
            {
                return null;
            }
            var at = From + Drift * t + new V3(0, -0.5 * SeracFall.Gravity * t * t, 0);
            if (at.Y < Gone)
            {
                return null;
            }
            var turn = Quat.FromAxisAngle(new V3(0.3, 0.8, 0.5).Normalized(), t * 5 + Size);
            return (Affine.Translation(at.X, at.Y, at.Z) * Affine.Rotation(turn), 1);
        }
    }
}
