using Everest.Physics;

namespace Everest.Content;

/// <summary>
/// The slope physics' numbers, from the knowledge base (docs/conventions/slope-physics.md →
/// Numbers): gravity, the snow's friction and the cost of walking by gradient, which are facts;
/// and the walking power, the fastest walk, the ladder speeds, the slips' chances (#208), the
/// cowstail's reach, a clip's time, the hard stances and the jolts (#197), a hazard's knock,
/// self-arrest, the lethal landing and the climb back, coefficients fitted to the Icefall's hours
/// and the chronicle (content/facts/technique.json). The ground walked runs from the steepest down
/// to the steepest up, the Icefall's; a ladder, from down a wall to across to up one. And how a hard
/// landing injures and a casualty is rescued (#241): the speeds that sprain, break a bone and break
/// it open, the chance of walking away and the limb that takes it, and a sprain's pace
/// (content/facts/medicine.json), a rescue's reach, the minutes of its anchor and of each piece of
/// first aid, the haul up a rescue line, the lift and the carry. And the snow underfoot (#357): how
/// far a boot sinks into the trail and into snow nobody has trodden, coefficients from frozen hard
/// to the softest, and what walking costs as the boot sinks deeper, Pandolf's terrain factor, a
/// fact.
///
/// The records are life's numbers. The mountain's clock runs faster than the route is drawn
/// (<c>time.compression</c> over <c>route.drawn-scale</c>), so the climber walks and climbs that
/// many times faster than in life over the drawn ground, and slips at a metre's chance as in life,
/// and a ladder's bounce dies away that many times faster; a clip takes its seconds, and a chance a
/// second comes, the clock's times faster; a section takes its real hours by the clock. A fall, a
/// knock, a landing and the reaches are at life size, as the walls they happen on are drawn.
/// </summary>
public sealed class SlopeFacts
{
    /// <summary>A wall, as a ladder's steepness in degrees: straight up.</summary>
    public const double Wall = 90;

    /// <summary>Centimetres a metre: the records give how far a boot sinks, and how the terrain
    /// factor rises with it, by the centimetre.</summary>
    private const double Centimetres = 100;

    public SlopeFacts(KnowledgeBase knowledge)
    {
        double Number(string name) => knowledge.Number($"technique.{name}");
        var speedUp = knowledge.Number("time.compression") / knowledge.Number("route.drawn-scale");
        double Fast(string name) => Number(name) * speedUp;
        double Medicine(string name) => knowledge.Number($"medicine.{name}");
        // The mountain's minutes as seconds of play: the clock runs `time.compression` times faster.
        double MountainMinutes(double value) => value * 60 / knowledge.Number("time.compression");
        double Minutes(string name) => MountainMinutes(Number(name));
        double Seconds(string name) => Number(name) / knowledge.Number("time.compression");
        // A chance a second of the mountain's as one a second of play: the clock runs that much faster.
        double PerSecond(string name) => Number(name) * knowledge.Number("time.compression");
        var steepest = knowledge.Range("route.icefall-steepness").Max;
        var slipFree = Number("slip-free-steepness");
        var slip = Number("slip-steep");
        Settings = new SlopeSettings(
            Gravity: Number("gravity"),
            Friction: Number("snow-friction"),
            Cowstail: Number("cowstail-reach"),
            Clip: Seconds("clip-time"),
            WalkingCost: WalkingCost(knowledge),
            Steepest: steepest,
            WalkingPower: Fast("walking-power"),
            FastestWalk: Fast("fastest-walk"),
            Pace: speedUp,
            UphillCostShare: Number("uphill-cost-share"),
            SlipChance: [new(-steepest, slip), new(-slipFree, 0), new(slipFree, 0), new(steepest, slip)],
            // Down a wall's ladder their footing holds them to the speed up it, less what they lose
            // coming down (#256), and their power buys it at the cost a metre down takes.
            LadderSpeed:
            [
                new(-Wall, Fast("ladder-speed-up") * (1 - Number("ladder-down-slower"))),
                new(0, Fast("ladder-speed-across")),
                new(Wall, Fast("ladder-speed-up")),
            ],
            LadderDownCost: Number("ladder-down-cost"),
            LadderSlipChance: [new(0, Number("ladder-slip"))],
            Footing: new FootingSettings(
                Ice: Number("ice-slip"),
                IceSteep: Number("ice-slip-steep"),
                IceFriction: Number("ice-friction"),
                Bounce: new BounceSettings(
                    Excite: Number("ladder-bounce-excite"),
                    Damp: Fast("ladder-bounce-damp"),
                    Slip: Number("ladder-bounce-slip"),
                    Held: Number("ladder-bounce-held")),
                Crampon: new CramponSettings(
                    LooseAfter: Minutes("loose-crampon-after"),
                    Loose: Number("loose-crampon-footing"),
                    Refit: Minutes("crampon-refit")),
                Still: new StillSettings(
                    Steepness: Number("flat-footing"),
                    FrontPoints: PerSecond("front-points-slip"),
                    Bounce: PerSecond("ladder-still-slip"),
                    BounceFrom: Number("ladder-still-from")),
                Braced: Number("jolt-braced"),
                Passing: new PassingSettings(Near: Number("passing-near"), Slip: Number("passing-slip"))),
            LethalLanding: Number("lethal-landing"),
            ClimbBack: Fast("climb-back-speed"),
            Rappel: Fast("rappel-speed"),
            // A ladder slides off its lip under two once a step, not a second (#256): as in life.
            LadderBreak: new LadderBreakSettings(
                Creak: Seconds("ladder-creak"),
                Reset: Minutes("ladder-reset"),
                Overload: Number("ladder-overload-slip")),
            Haul: new HaulSettings(Speed: Fast("haul-speed"), Reach: Number("haul-reach")),
            Knock: Number("knock-speed"),
            ArrestSpeed: Number("arrest-speed"),
            AxeReach: Number("axe-reach"),
            IceClimb: new IceClimbSettings(
                Speed: Fast("ice-climb-speed"),
                OneTool: Number("ice-climb-one-tool"),
                Reach: Number("pick-reach"),
                LockOff: Number("pick-lock-off"),
                Pull: Number("pick-pull"),
                Swing: Number("pick-swing"),
                Stretch: Number("pick-stretch"),
                Snap: Number("pick-snap"),
                OverLip: Number("pick-over-lip"),
                Slip: Number("ice-climb-slip"),
                OneToolSlip: Number("ice-climb-one-tool-slip"),
                Poor: Number("poor-pick-slip"),
                SwingSlip: Number("axe-swing-slip"),
                Hang: Number("ice-hang-effort")),
            // A landing's speeds are life's, as the falls are (#241); a rescue's minutes are the
            // mountain's, and its haul goes over the drawn ground as the others do.
            Injury: new InjurySettings(
                Sprain: Medicine("sprain-landing"),
                Fracture: Medicine("fracture-landing"),
                Open: Medicine("open-fracture-landing"),
                Unhurt: new UnhurtChances(Soft: Medicine("landing-unhurt-soft"), Hard: Medicine("landing-unhurt-hard")),
                Leg: new LegShares(Flat: Medicine("landing-leg-flat"), Steep: Medicine("landing-leg-steep")),
                Sore: Medicine("sprain-pace"),
                Wrapped: Medicine("sprain-wrapped-pace")),
            Rescue: new RescueSettings(
                Reach: Number("rescue-reach"),
                Anchor: Minutes("rescue-anchor-minutes"),
                Aid: new AidSeconds(
                    Tourniquet: MountainMinutes(Medicine("tourniquet-minutes")),
                    Splint: MountainMinutes(Medicine("splint-minutes")),
                    Wrap: MountainMinutes(Medicine("wrap-minutes"))),
                Haul: Fast("rescue-haul-speed"),
                Lift: Minutes("carry-lift-minutes"),
                Carry: Number("carry-pace")),
            // A boot's sink is life's, as the picture draws it; the terrain factor has no unit but
            // the depth's, and slows the sped-up walk by the same share as in life.
            Snowpack: new SnowpackSettings(
                Trodden: Sink(knowledge, "trail-sink"),
                Untrodden: Sink(knowledge, "untrodden-sink"),
                Factor: Number("snow-terrain-factor"),
                Deeper: Number("snow-terrain-factor-depth") * Centimetres));
    }

    public SlopeSettings Settings { get; }

    /// <summary>How far a boot sinks into the snow, in metres, by the record
    /// <c>technique.&lt;name&gt;</c>'s range of centimetres: frozen hard, its least, and at its
    /// softest, its most.</summary>
    private static SinkDepths Sink(KnowledgeBase knowledge, string name)
    {
        var (min, max) = knowledge.Range($"technique.{name}");
        return new SinkDepths(Hard: min / Centimetres, Soft: max / Centimetres);
    }

    /// <summary>The cost of walking by gradient, as Minetti et al. measured it: down the steepest
    /// gradient measured, down the least costly, on the level and up the steepest; and up the
    /// gradient past which the muscles work at their efficiency, where a metre of height costs what
    /// it costs up the steepest. Walking derives the steeper ground's, up and down, from the steepest
    /// measured.</summary>
    private static GradientPoint[] WalkingCost(KnowledgeBase knowledge)
    {
        double Number(string name) => knowledge.Number($"technique.walking-cost-{name}");
        var (min, max) = knowledge.Range("technique.walking-cost-gradients");
        var efficient = knowledge.Number("technique.walking-efficiency-gradient");
        static double Sine(double gradient) => gradient / Math.Sqrt(1 + gradient * gradient);
        var steepUp = Number("steep-up");
        return
        [
            new(min, Number("steep-down")),
            new(Number("least-gradient"), Number("least")),
            new(0, Number("level")),
            new(efficient, steepUp * Sine(efficient) / Sine(max)),
            new(max, steepUp),
        ];
    }
}
