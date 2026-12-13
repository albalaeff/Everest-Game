using System;
using System.Collections.Generic;
using Everest.Core.Climbers;
using Everest.Core.Level;
using Everest.Core.Ropes;
using Everest.Physics;

namespace Everest.Core.Kit;

/// <summary>A rail or a rung of a ladder as a body falling against it meets it: a bar from one
/// point to another, so thick from its middle (#375).</summary>
public readonly record struct KitBar(V3 From, V3 To, double Radius);

/// <summary>
/// A ladder as the kit lays it (today's <c>KitLadder</c>): its mesh's geometry, in its own frame,
/// and that frame as laid and as it is now; its ends on the middle of its rungs, the way across it,
/// and its length; its rails and rungs as bars, and its middle; and how it has broken, if it has:
/// since when, how far the picture has it hauled back up, and whether it's swung off where it was
/// laid.
/// </summary>
public sealed class KitLadder
{
    internal KitLadder(string id, Geometry geometry, Affine laid, V3 start, V3 end, V3 right, double length,
        IReadOnlyList<KitBar> bars, V3 middle, LadderCondition condition, double since, double raised)
    {
        Id = id;
        Geometry = geometry;
        Laid = laid;
        Matrix = laid;
        Start = start;
        End = end;
        Right = right;
        Length = length;
        Bars = bars;
        Middle = middle;
        Broken = new BrokenLadder(length);
        Condition = condition;
        Since = since;
        Raised = raised;
    }

    public string Id { get; }

    /// <summary>Its rails, rungs and lashings, each point with its colour (<c>aColor</c>).</summary>
    public Geometry Geometry { get; }

    /// <summary>Where its mesh goes, laid; and where it is now, swung down if it broke.</summary>
    public Affine Laid { get; }

    public Affine Matrix { get; internal set; }

    public V3 Start { get; }

    public V3 End { get; }

    public V3 Right { get; }

    public double Length { get; }

    public IReadOnlyList<KitBar> Bars { get; }

    public V3 Middle { get; }

    public BrokenLadder Broken { get; }

    public LadderCondition Condition { get; internal set; }

    public double Since { get; internal set; }

    public double Raised { get; internal set; }

    /// <summary>Whether it hangs off where it was laid: it moves, so it throws its shadow with the
    /// climbers', not the ground's.</summary>
    public bool Swung { get; internal set; }
}

/// <summary>
/// What the route is made of, where the physics has it (today's <c>RouteKit</c>, #453): the fixed
/// ropes (<see cref="FixedLines"/>), anchor to anchor beside the trail, moving as the climbers'
/// gear holds them near the player; and the aluminium ladders, across the crevasses and up the
/// walls, lashed end to end where one isn't long enough. A ladder that breaks swings down into its
/// crevasse from the end that holds (<see cref="BrokenLadder"/>, #375).
/// </summary>
public sealed class RouteKit
{
    /// <summary>How far apart a ladder's rungs are (<c>LadderHolds.SPACING</c>), how wide it is, and
    /// how long each section is.</summary>
    public const double RungSpacing = 0.28;
    public const double Width = 0.36;
    public const double Section = 2.4;

    /// <summary>How far out from the ground's line a ladder's rungs are, to their middle: the ladder
    /// laid off it, and the rails' half-depth.</summary>
    public const double RungOut = 0.055;

    /// <summary>How thick a rail and a rung are to a body falling against them, in metres from their
    /// middles.</summary>
    public const double Rail = 0.035;
    public const double Rung = 0.014;

    private static readonly V3 Down = new(0, -1, 0);

    private readonly IKitLadders _physics;
    private readonly Trail _trail;
    private readonly List<KitLadder> _ladders = [];

    /// <summary>The picture's seconds, which sway a broken ladder.</summary>
    private double _elapsed;

    public RouteKit(IKitLadders physics, Trail trail, FixedLines lines)
    {
        _physics = physics;
        _trail = trail;
        Lines = lines;
        foreach (var id in physics.Ladders)
        {
            var ends = physics.Ladder(id);
            if (ends.Count >= 2)
            {
                _ladders.Add(Ladder(id, ends[0], ends[1]));
            }
        }
    }

    public FixedLines Lines { get; }

    /// <summary>Each ladder as laid, in the physics' order.</summary>
    public IReadOnlyList<KitLadder> Ladders => _ladders;

    /// <summary>A frame, <paramref name="seconds"/> after the last, before the ropes' steps: the
    /// ropes near <paramref name="player"/> move, and a broken ladder swings. Whether a ladder broke,
    /// or was laid back, this frame.</summary>
    public bool Update(V3 player, double seconds = 0)
    {
        Lines.Live(player);
        _elapsed += seconds;
        var changed = false;
        foreach (var ladder in _ladders)
        {
            var condition = _physics.LadderCondition(ladder.Id);
            if (condition != ladder.Condition)
            {
                ladder.Since = 0;
                ladder.Condition = condition;
            }
            ladder.Since += seconds;
            var raised = condition == LadderCondition.Broken ? _physics.LadderRaised(ladder.Id) : 0;
            ladder.Raised += (raised - ladder.Raised) * Math.Min(seconds / BrokenLadder.Catches, 1);
            changed = Swing(ladder) || changed;
        }
        return changed;
    }

    /// <summary>The rungs of a ladder from one point of the physics' plane to another as a climber on
    /// it reaches them, in metres up it from its lower end: a rung every 28 cm from the end it was
    /// laid from; and how far up it a point of the plane on it is.</summary>
    public (double Lowest, double Highest, double Up) Rungs(Point from, Point to, Point at)
    {
        var length = Laid(from, to).Length;
        var x = to.X - from.X;
        var y = to.Y - from.Y;
        var across = x * x + y * y;
        var share = Math.Min(Math.Max(((at.X - from.X) * x + (at.Y - from.Y) * y) / (across == 0 ? 1 : across), 0), 1);
        var last = RungSpacing / 2 + Math.Max(Math.Ceiling((length - RungSpacing / 2) / RungSpacing) - 1, 0) * RungSpacing;
        return y >= 0
            ? (RungSpacing / 2, last, share * length)
            : (length - last, length - RungSpacing / 2, (1 - share) * length);
    }

    /// <summary>Where a point of a ladder from one point of the physics' plane to another is,
    /// <paramref name="up"/> metres up it from its lower end, on the middle of its rungs.</summary>
    public V3 OnLadder(Point from, Point to, double up)
    {
        var laid = Laid(from, to);
        return laid.Start + laid.Out * RungOut + laid.Along * (to.Y >= from.Y ? up : laid.Length - up);
    }

    /// <summary>The ladders' rails and rungs within <paramref name="reach"/> of
    /// <paramref name="near"/>, as bars a falling body doesn't go through, into
    /// <paramref name="into"/>. A broken ladder's aren't: it swings away under the body.</summary>
    public List<KitBar> Bars(V3 near, double reach, List<KitBar> into)
    {
        into.Clear();
        foreach (var ladder in _ladders)
        {
            if (!ladder.Swung && ladder.Middle.DistanceTo(near) <= ladder.Length / 2 + 0.5 + reach)
            {
                into.AddRange(ladder.Bars);
            }
        }
        return into;
    }

    /// <summary>A turn of <paramref name="angle"/> about <paramref name="axis"/>, as three.js's
    /// <c>makeRotationAxis</c> makes it.</summary>
    internal static Affine RotationAxis(V3 axis, double angle)
    {
        var c = JsTrig.Cos(angle);
        var s = JsTrig.Sin(angle);
        var t = 1 - c;
        var (x, y, z) = (axis.X, axis.Y, axis.Z);
        var tx = t * x;
        var ty = t * y;
        return new Affine(
            new V3(tx * x + c, tx * y + s * z, tx * z - s * y),
            new V3(tx * y - s * z, ty * y + c, ty * z + s * x),
            new V3(tx * z + s * y, ty * z - s * x, t * z * z + c),
            V3.Zero);
    }

    /// <summary>A broken ladder swung down into its crevasse from the end that holds, as far as it
    /// has come round; a whole one laid. Whether it broke or was laid back this frame.</summary>
    private bool Swing(KitLadder ladder)
    {
        LadderEnd? torn = ladder.Condition == LadderCondition.Broken ? _physics.LadderTorn(ladder.Id) : null;
        var swung = torn is not null;
        var changed = swung != ladder.Swung;
        ladder.Swung = swung;
        if (torn is null)
        {
            if (changed)
            {
                ladder.Matrix = ladder.Laid;
            }
            return changed;
        }
        // Hanging straight down from the end that holds: turned about the way across it, as far
        // round as takes its free end from where it was laid to below that end.
        var holds = torn == LadderEnd.Start ? ladder.End : ladder.Start;
        var way = ((torn == LadderEnd.Start ? ladder.Start : ladder.End) - holds).Normalized();
        var full = Math.Atan2(way.Cross(Down).Dot(ladder.Right), way.Dot(Down));
        var (round, sway) = ladder.Broken.Hanging(ladder.Since, ladder.Raised, _elapsed);
        var turn = Affine.Translation(holds.X, holds.Y, holds.Z)
            * RotationAxis(ladder.Right, full * round + Math.Sign(full) * sway)
            * Affine.Translation(-holds.X, -holds.Y, -holds.Z);
        ladder.Matrix = turn * ladder.Laid;
        return changed;
    }

    /// <summary>A ladder from one point of the physics' plane to another as bars, as
    /// <see cref="Ladder"/> draws it: each rail from end to end, past the ends where it's lashed,
    /// and each rung between them.</summary>
    private List<KitBar> BarsOf(Point from, Point to)
    {
        var length = Laid(from, to).Length;
        var bars = new List<KitBar>();
        foreach (var side in (ReadOnlySpan<int>)[-1, 1])
        {
            bars.Add(new KitBar(OnRungs(from, to, side * Width / 2, -0.25), OnRungs(from, to, side * Width / 2, length + 0.25), Rail));
        }
        for (var rung = RungSpacing / 2; rung < length; rung += RungSpacing)
        {
            bars.Add(new KitBar(OnRungs(from, to, -Width / 2, rung), OnRungs(from, to, Width / 2, rung), Rung));
        }
        return bars;
    }

    /// <summary>A point of a ladder, so far across it and so far along it from its
    /// <paramref name="from"/> end, on the middle of its rungs.</summary>
    private V3 OnRungs(Point from, Point to, double across, double along)
    {
        var laid = Laid(from, to);
        return laid.Start + laid.Out * RungOut + laid.Right * across + laid.Along * along;
    }

    /// <summary>A ladder's frame in the world: its <paramref name="from"/> end, the way along it,
    /// the way out of the ground it's laid on and across it, and its length.</summary>
    private (V3 Start, V3 Along, V3 Out, V3 Right, double Length) Laid(Point from, Point to)
    {
        var a = _trail.Place(from);
        var b = _trail.Place(to);
        var start = new V3(a.X, a.Y, a.Z);
        var way = new V3(b.X - a.X, b.Y - a.Y, b.Z - a.Z);
        var length = way.Length;
        var along = way.Normalized();
        var right = new V3(1, 0, 0);
        var @out = right.Cross(along).Normalized();
        right = @out.Cross(along).Normalized();
        return (start, along, @out, right, length);
    }

    /// <summary>A ladder from one point of the physics' plane to another: two rails and a rung every
    /// 28 cm, in sections lashed end to end with cord.</summary>
    private KitLadder Ladder(string id, Point from, Point to)
    {
        var (start, along, @out, right, length) = Laid(from, to);
        var solid = new Solid();
        var alloy = KitColours.Ladder;
        foreach (var side in (ReadOnlySpan<int>)[-1, 1])
        {
            solid.Box(alloy, new Placing(new V3(side * Width / 2, 0.035, length / 2), new V3(0.028, 0.07, length + 0.5)));
        }
        for (var rung = RungSpacing / 2; rung < length; rung += RungSpacing)
        {
            solid.Tube(alloy, new Placing(new V3(0, 0.035, rung), new V3(0.028, Width, 0.028), new V3(0, 0, Math.PI / 2)), 1, 6);
        }
        for (var joint = Section; joint < length - 0.6; joint += Section)
        {
            foreach (var side in (ReadOnlySpan<int>)[-1, 1])
            {
                solid.Box(KitColours.Lashing, new Placing(new V3(side * Width / 2, 0.035, joint), new V3(0.05, 0.09, 0.22)));
            }
        }
        var condition = _physics.LadderCondition(id);
        var laid = Affine.Basis(right, @out, along) with { Origin = start + @out * (RungOut - 0.035) };
        return new KitLadder(
            id,
            solid.Build(),
            laid,
            OnRungs(from, to, 0, 0),
            OnRungs(from, to, 0, length),
            right,
            length,
            BarsOf(from, to),
            OnRungs(from, to, 0, length / 2),
            condition,
            // A ladder already broken when the climb loads hangs from the first frame.
            condition == LadderCondition.Broken ? BrokenLadder.Settle : 0,
            _physics.LadderRaised(id));
    }
}
