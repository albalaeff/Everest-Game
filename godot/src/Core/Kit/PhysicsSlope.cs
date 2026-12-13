using System.Collections.Generic;
using Everest.Core.Ropes;
using Everest.Physics;

namespace Everest.Core.Kit;

/// <summary>What the kit reads of the physics' ladders: each one's ends, how it is, which end has
/// torn free of a broken one, and how far it's been hauled back up.</summary>
public interface IKitLadders
{
    IReadOnlyList<string> Ladders { get; }

    IReadOnlyList<Point> Ladder(string id);

    LadderCondition LadderCondition(string id);

    LadderEnd? LadderTorn(string id);

    double LadderRaised(string id);
}

/// <summary>The physics' slope as the route's kit reads it: its ropes and ladders, its ground's line
/// and its bare ice, read as they are each time (#453).</summary>
public sealed class PhysicsSlope(SlopePhysics physics) : ILinedSlope, IKitLadders
{
    private readonly IReadOnlyList<string> _ropes = physics.Ropes;
    private readonly IReadOnlyList<string> _ladders = physics.Ladders;

    public SlopePhysics Physics { get; } = physics;

    public IReadOnlyList<string> Ropes => _ropes;

    public IReadOnlyList<Point> Rope(string id) => Physics.Rope(id);

    public double RopeLength(string id) => Physics.RopeLength(id);

    public IReadOnlyList<Stretch> Ice => Physics.Ice;

    public IReadOnlyList<Pair> Ground => Physics.Terrain.Points;

    public double Along(Point point) => Physics.Terrain.Nearest(point).Along;

    public Point At(double along) => Physics.Terrain.Point(along);

    public IReadOnlyList<string> Ladders => _ladders;

    public IReadOnlyList<Point> Ladder(string id) => Physics.Ladder(id);

    public LadderCondition LadderCondition(string id) => Physics.LadderCondition(id);

    public LadderEnd? LadderTorn(string id) => Physics.LadderTorn(id);

    public double LadderRaised(string id) => Physics.LadderRaised(id);
}
