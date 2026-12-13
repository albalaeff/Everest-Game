namespace Everest.Physics.Testing;

/// <summary>
/// Ground and numbers for the slope physics' tests: each mountain is a piece of ground to lay a
/// section out on. They're made up, and aren't game data: the game's numbers come from the
/// knowledge base (docs/conventions/slope-physics.md). Only tests use it. A partial class: the
/// sections laid out on it, and the scenarios they start, come with the slope physics (#414), in a
/// file of their own.
/// </summary>
public sealed partial class TestMountain
{
    /// <summary>A chance a metre that makes every step slip, however short.</summary>
    public const double Sure = 1e9;

    /// <summary>The altitude of every test mountain's foot. A layout is drawn at life size unless it
    /// says otherwise: a climber's altitude is this and their height on the picture.</summary>
    public const double Foot = 5000;

    /// <summary>
    /// Friction 0.4 holds a slide on ground up to about 22°, and slips come past 25°: on 45° every
    /// step slips. A whole stride walks the flat at the fastest walk, 1 m/s, on all its power; down a
    /// gentle slope at it on less, and up one slower; past 45°, each metre of height costs the same.
    /// A metre down a wall's ladder costs three quarters of a metre up it, so a whole stride comes
    /// down at its footing's speed on all its power, as fast as before #256 on any lesser stride.
    /// A ladder's rungs slip a twentieth of the time a metre; there's no ice, and no ladder bounces,
    /// unless a test lays them; and no landing kills, unless a test says so. A clip goes on at once,
    /// standing still never slips, and nobody passing anyone jolts them (#197), unless a test says
    /// so. No landing hurts, unless a test says so (#241): then every hard one does, a leg on ground
    /// a climber could stand on and an arm on a face; a rescue's anchor takes 4 s, a tourniquet 1,
    /// a splint 3 and a wrap 2, a lift 1, a whole stride hauls a casualty up a rescue line at
    /// 0.5 m/s, and a rescuer carries one at half their stride. A boot sinks into no snow, so it's
    /// walked at one pace on the trail and off it, unless a test lays <see cref="DeepSnow"/> (#357).
    /// </summary>
    public static readonly SlopeSettings Settings = new(
        Gravity: 9.8,
        Friction: 0.4,
        Cowstail: 0.8,
        Clip: 0,
        WalkingCost: [new(-1, 2), new(-0.1, 0.5), new(0, 1), new(0.27, 1.3), new(1, 2.6)],
        Steepest: 60,
        WalkingPower: 1,
        FastestWalk: 1,
        Pace: 1,
        UphillCostShare: 1,
        SlipChance: [new(-45, Sure), new(-25, 0), new(25, 0), new(45, Sure)],
        LadderSpeed: [new(-90, 0.4), new(0, 0.5), new(90, 0.3)],
        LadderDownCost: 0.75,
        LadderSlipChance: [new(0, 0.05)],
        Footing: new FootingSettings(
            Ice: 0,
            IceSteep: 0,
            IceFriction: 0.1,
            Bounce: new BounceSettings(Excite: 0, Damp: 1, Slip: 0, Held: 0.5),
            Crampon: new CramponSettings(LooseAfter: 2, Loose: 0.3, Refit: 1),
            Still: new StillSettings(Steepness: 30, FrontPoints: 0, Bounce: 0, BounceFrom: 1),
            Braced: 0.5,
            Passing: new PassingSettings(Near: 1, Slip: 0)),
        LethalLanding: 1000,
        ClimbBack: 0.5,
        Rappel: 1,
        LadderBreak: new LadderBreakSettings(Creak: 1, Reset: 10, Overload: 0),
        Haul: new HaulSettings(Speed: 0.5, Reach: 3),
        Knock: 3,
        ArrestSpeed: 5,
        AxeReach: 1.5,
        IceClimb: new IceClimbSettings(
            Speed: 0.5,
            OneTool: 0.5,
            Reach: 2.2,
            LockOff: 1.4,
            Pull: 1.6,
            Swing: 0.5,
            Stretch: 2,
            Snap: 0.6,
            OverLip: 0.5,
            Slip: 0,
            OneToolSlip: 4,
            Poor: 5,
            SwingSlip: 0,
            Hang: 0.5),
        Injury: new InjurySettings(
            Sprain: 1000,
            Fracture: 1000,
            Open: 1000,
            Unhurt: new UnhurtChances(Soft: 0, Hard: 0),
            Leg: new LegShares(Flat: 1, Steep: 0),
            Sore: 0.5,
            Wrapped: 0.8),
        Rescue: new RescueSettings(
            Reach: 1.5,
            Anchor: 4,
            Aid: new AidSeconds(Tourniquet: 1, Splint: 3, Wrap: 2),
            Haul: 0.5,
            Lift: 1,
            Carry: 0.5),
        Snowpack: new SnowpackSettings(
            Trodden: new SinkDepths(Hard: 0, Soft: 0),
            Untrodden: new SinkDepths(Hard: 0, Soft: 0),
            Factor: 1.3,
            Deeper: 8.2));

    /// <summary>Nobody ever slips.</summary>
    public static readonly SlopeSettings Calm = Settings with
    {
        SlipChance = [new(0, 0)],
        LadderSlipChance = [new(0, 0)],
    };

    /// <summary>Nobody slips, and the snow is as the Icefall's (#357): a boot sinks a centimetre into
    /// the trail and 3 into snow nobody has trodden frozen hard, 5 and 20 at its softest; walking on
    /// it costs 1.3 times a hard road's, and 0.082 more for each centimetre a boot sinks.</summary>
    public static readonly SlopeSettings DeepSnow = Calm with
    {
        Snowpack = new SnowpackSettings(
            Trodden: new SinkDepths(Hard: 0.01, Soft: 0.05),
            Untrodden: new SinkDepths(Hard: 0.03, Soft: 0.2),
            Factor: 1.3,
            Deeper: 8.2),
    };

    /// <summary>Every step taken on any ground, or on a ladder, slips.</summary>
    public static readonly SlopeSettings Harsh = Settings with
    {
        SlipChance = [new(0, Sure)],
        LadderSlipChance = [new(0, Sure)],
    };

    /// <summary>A slip now and then on steep ground: about one in 13 m of a 40° slope.</summary>
    public static readonly SlopeSettings Firm = Calm with
    {
        SlipChance = [new(-45, 0.1), new(-25, 0), new(25, 0), new(45, 0.1)],
    };

    /// <summary>Nobody slips but on a ladder, where every step slips.</summary>
    public static readonly SlopeSettings IcyLadders = Calm with
    {
        LadderSlipChance = [new(0, Sure)],
    };

    /// <summary>Snow never slips, but a metre of blue ice on the level does one time in five at a
    /// steady pace, and one in two on a slope of 30°: a steady climber slips within a few metres of
    /// it, and one twenty times as sure-footed seldom does. A ladder across bounces as it's walked,
    /// each unit of it adding a tenth to a metre's chance; and a landing faster than 12 m/s, a drop
    /// of about 7 m, kills.</summary>
    public static readonly SlopeSettings Slippery = Calm with
    {
        Footing = Calm.Footing with
        {
            Ice = 0.2,
            IceSteep = 3,
            IceFriction = 0.05,
            Bounce = new BounceSettings(Excite: 0.5, Damp: 1, Slip: 0.1, Held: 0.5),
        },
        LethalLanding = 12,
    };

    /// <summary>Snow to lay on a test mountain's ground: hummocks 3 m long rising 20 cm, and the
    /// crust's bumps on them, level a metre round the walls and the ladders and rising over 2 m past.</summary>
    public static readonly SnowLayout Snow = new(
        Waves: [new(3, 0.2), new(1, 0.05)],
        Rounding: 1,
        Margin: 1,
        Blend: 2,
        Seed: 1,
        Level: []);

    /// <summary>A hundred metres of flat ground.</summary>
    public static readonly TestMountain Flat = new([new(0, 0), new(100, 0)]);

    /// <summary>A run-out of 40 m, a 40° slope 65.3 m long, and a ledge above it.</summary>
    public static readonly TestMountain Slope = new([new(0, 0), new(40, 0), new(90, 42), new(120, 42)]);

    /// <summary>A 15° slope, where friction holds a slide.</summary>
    public static readonly TestMountain Gentle = new([new(0, 0), new(100, 26.8)]);

    /// <summary>Steeper than the test's 45°: 21 m up over 20 m across, 29 m long, then 4 up over 3,
    /// and a ledge.</summary>
    public static readonly TestMountain Steep = new([new(0, 0), new(20, 21), new(35, 41), new(60, 41)]);

    /// <summary>Flat ground with a crevasse 3 m wide and 30 m deep, from x = 20 to 23.</summary>
    public static readonly TestMountain Crevasse = new([new(0, 0), new(20, 0), new(20, -30), new(23, -30), new(23, 0), new(50, 0)]);

    /// <summary>Flat ground up to a wall 10 m high at x = 20, and flat above it: its foot is 20 m
    /// along the ground, and its top 30 m.</summary>
    public static readonly TestMountain Wall = new([new(0, 0), new(20, 0), new(20, 10), new(50, 10)]);

    private TestMountain(IReadOnlyList<Pair> ground) => Ground = ground;

    public IReadOnlyList<Pair> Ground { get; }

    public Terrain Terrain => new(Ground);

    /// <summary>Where <paramref name="metres"/> up the 40° slope of <see cref="Slope"/> is, along its ground.</summary>
    public static double UpTheSlope(double metres) => 40 + metres;
}
