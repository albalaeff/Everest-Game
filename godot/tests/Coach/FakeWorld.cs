using Everest.Core.Coach;
using Everest.Physics;
using Everest.Simulation;

namespace Everest.Tests.Coaching;

/// <summary>Climbers and a route as today's coach tests make them up.</summary>
internal static class Made
{
    /// <summary>A climber standing at <paramref name="x"/> on flat ground, steady, clipped to nothing.</summary>
    public static ClimberView Standing(double x) => new(
        X: x,
        Y: 0,
        Altitude: 5400,
        Falling: false,
        Dead: false,
        Walking: Direction.Stop,
        Moving: false,
        Exertion: 0,
        First: null,
        Second: null,
        FirstAt: null,
        SecondAt: null,
        JumarHeld: false,
        Ladder: null,
        Falls: [],
        SlipChance: 0,
        Hanging: false,
        Kit: new Everest.Physics.Kit(true, true, true),
        CramponLoose: false,
        Refitting: false,
        Hauling: false,
        HaulHeld: false,
        OnIce: false,
        Picks: [],
        PickHands: [],
        PickPoor: false,
        Lowering: false,
        Gear: new Gear(true, 1),
        Clipping: null,
        StillChance: 0,
        HeldBack: null,
        Facing: 1,
        TowardViewer: false,
        Injuries: [],
        Down: false,
        CarriedBy: null,
        Carrying: null,
        OnLine: null,
        Hauled: false,
        Helping: null,
        Sheltered: false,
        Side: 0,
        OnTrail: true,
        Across: 0);

    /// <summary>A climber walking on at <paramref name="x"/>.</summary>
    public static ClimberView Walking(double x) => Standing(x) with { Moving = true, Walking = Direction.Right };
}

/// <summary>
/// A route along a flat, as today's coach tests have it: a rope from 10 to 20 m and the next from 20 to
/// 30, a ladder up a wall at 40 m, one across a crevasse from 50 to 56, blue ice from 70 to 80, and
/// seracs from 90 to 100. Everything else is what the test sets.
/// </summary>
internal class FakeWorld : IPointerWorld
{
    public ClimberView View { get; set; } = Made.Standing(0);

    public bool Assisted { get; set; }

    public bool Dark { get; set; }

    public HazardKind? Going { get; set; }

    public JoltKind? Jolting { get; set; }

    public bool Passer { get; set; }

    public Dictionary<string, LadderCondition> Conditions { get; set; } = [];

    public bool Partner { get; set; }

    /// <summary>How many others are on each ladder (#256).</summary>
    public Dictionary<string, int> On { get; set; } = [];

    public CasualtyStage? Hurt { get; set; }

    public IceWallEnd? Wall { get; set; }

    public bool DeadEnd { get; set; }

    public (Point Foot, Point Top)? Face { get; set; }

    public Point? PickAt { get; set; }

    public Point? Lift { get; set; }

    /// <summary>The rope a clip would take, if the test says so; else by where the climber stands.</summary>
    public Func<string?>? Within { get; set; }

    public Dictionary<string, IReadOnlyList<Point>> Shapes { get; } = new()
    {
        ["one"] = [new Point(10, 0), new Point(20, 0)],
        ["two"] = [new Point(20, 0), new Point(30, 0)],
        ["wall"] = [new Point(40, 0), new Point(40, 5)],
        ["crevasse"] = [new Point(50, 0), new Point(56, 0)],
    };

    public ClimberView Player() => View;

    public bool InTheDark() => Dark;

    public HazardKind? Warning() => Going;

    public JoltKind? Jolt() => Jolting;

    public bool Passing() => Passer;

    public LadderCondition Condition(string ladder) => Conditions.GetValueOrDefault(ladder, LadderCondition.Whole);

    public bool PartnerHangs() => Partner;

    public int OthersOn(string ladder) => On.GetValueOrDefault(ladder);

    public CasualtyStage? Casualty() => Hurt;

    public double Along() => View.X;

    public IceWallEnd? IceWall() => Wall;

    public bool InADeadEnd() => DeadEnd;

    public virtual string? RopeWithin()
    {
        if (Within is not null)
        {
            return Within();
        }
        var x = View.X;
        if (x >= 10 && x < 20)
        {
            return "one";
        }
        return x >= 20 && x <= 30 ? "two" : null;
    }

    public IReadOnlyList<string> Ropes { get; set; } = ["one", "two"];

    public IReadOnlyList<Point> Rope(string id) => Shapes.GetValueOrDefault(id) ?? [];

    public IReadOnlyList<string> Ladders { get; set; } = ["wall", "crevasse"];

    public IReadOnlyList<Point> Ladder(string id) => Shapes.GetValueOrDefault(id) ?? [];

    public IReadOnlyList<Stretch> Ice { get; set; } = [new Stretch(70, 80)];

    public IReadOnlyList<HazardZone> Zones { get; set; } = [new HazardZone("seracs", HazardKind.Serac, 90, 100)];

    public (Point Foot, Point Top)? IceFace() => Face;

    public Point? PickSpot() => PickAt;

    public Point? LiftPoint() => Lift;
}

/// <summary>Where the coach keeps what's been learnt, in a plain string.</summary>
internal sealed class Kept : ICoachStorage
{
    public string? Text { get; set; }

    public string? Load() => Text;

    public void Store(string kept) => Text = kept;
}
