namespace Everest.Physics;

// The slope physics' settings, from `slope.ts`, in a file of their own (#408): the slope comes in
// the next piece of #399 (#414), and its settings are handed in from the knowledge base
// (`SlopeFacts`) and from the tests' mountains before it.

/// <summary>A ladder across a crevasse bounces under the steps on it.</summary>
/// <param name="Excite">How much each metre walked on it sets it going for each metre of its length.</param>
/// <param name="Damp">How much of it dies away a second.</param>
/// <param name="Slip">How much each unit of it adds to the chance a metre on it slips.</param>
/// <param name="Held">The share of it the steps set going while someone holds its rope taut from
/// one of its ends (#212).</param>
public sealed record BounceSettings(double Excite, double Damp, double Slip, double Held);

/// <summary>A crampon not checked before setting off (#196).</summary>
/// <param name="LooseAfter">The seconds on the move after which it comes loose, on the next ladder.</param>
/// <param name="Loose">How sure-footed a loose one leaves its climber, a share.</param>
/// <param name="Refit">The seconds a refit takes, standing.</param>
public sealed record CramponSettings(double LooseAfter, double Loose, double Refit);

/// <summary>Standing still where a stance is hard (#197), each a chance a second at a
/// sure-footedness of 1.</summary>
/// <param name="Steepness">On blue ice steeper than this, in degrees, a crampon's flat foot no longer
/// holds.</param>
/// <param name="FrontPoints">On the front points, on a face of ice or on blue ice steeper than
/// <paramref name="Steepness"/>.</param>
/// <param name="Bounce">For each unit of a ladder's bounce past <paramref name="BounceFrom"/>, the
/// sway a crossing sets going on its own.</param>
public sealed record StillSettings(double Steepness, double FrontPoints, double Bounce, double BounceFrom);

/// <summary>One climber passing another on a rope they share (#197).</summary>
/// <param name="Near">How near along the ground, in metres.</param>
/// <param name="Slip">The chance it slips the one passed where a slip can happen, as a jolt does.</param>
public sealed record PassingSettings(double Near, double Slip);

/// <summary>
/// How a climber keeps their feet (#208): each metre they walk on blue ice, a ladder or steep snow
/// has a chance of slipping, by what's under them, divided by how sure-footed they are: a careful
/// pace's more, a hurried or tired one's less (<c>Legs.sureness</c>). Standing still never slips but
/// where a stance is hard (#197): on the front points, on a ladder bouncing hard, on ice steeper
/// than a flat foot holds on. And a jolt they can't prevent, a gust, a ladder twisting, a climber
/// passing them on their rope, slips them at its chance where a slip can happen. The chances are a
/// metre's at a sure-footedness of 1, and standing's a second's.
/// </summary>
/// <param name="Ice">The chance a metre of blue ice on the level slips.</param>
/// <param name="IceSteep">How much more it is for each unit of the sine of its slope, up or down.</param>
/// <param name="IceFriction">How hard blue ice holds what slides on it: snow's friction for ice.</param>
/// <param name="Bounce">A ladder across a crevasse bounces under the steps on it.</param>
/// <param name="Crampon">A crampon not checked before setting off (#196).</param>
/// <param name="Still">Standing still where a stance is hard (#197).</param>
/// <param name="Braced">The share of a jolt's chance, a gust, a ladder twisting, a climber passing
/// (#197), that slips a climber standing still, braced for it, against one on the move.</param>
/// <param name="Passing">One climber passing another on a rope they share (#197).</param>
public sealed record FootingSettings(
    double Ice,
    double IceSteep,
    double IceFriction,
    BounceSettings Bounce,
    CramponSettings Crampon,
    StillSettings Still,
    double Braced,
    PassingSettings Passing);

/// <summary>
/// How a climber goes up and down ice too steep to walk, on their ice tools and the front points
/// of their crampons (<c>OnIce</c>): a pick swung in above them, the feet walked up under it, the
/// next pick swung in higher. The ice axe alone climbs it, slower and less surely; a second tool
/// makes it a climb of two picks, one always in the ice.
/// </summary>
/// <param name="Speed">How fast a whole stride climbs on two tools, in m/s.</param>
/// <param name="OneTool">The share of it on the axe alone.</param>
/// <param name="Reach">How high above their feet a pick goes in at full stretch, in metres up.</param>
/// <param name="LockOff">How far below a pick their feet stop, locked off with the pick at their
/// shoulder, in metres up. Between the two, a climber moves; past either, they swing the next pick
/// in first.</param>
/// <param name="Pull">How far below a pick that bites soundly a climber's feet come up under it on
/// their own, in metres: they kick their front points up until they hang from it on a bent arm
/// (#372). Between <paramref name="LockOff"/> and <paramref name="Stretch"/>; a key that points up
/// takes them on to <paramref name="LockOff"/>.</param>
/// <param name="Swing">How long a pick takes to bite once it's swung in, in seconds: the feet come
/// up under it on their own only after (#372).</param>
/// <param name="Stretch">Above this height over their feet a pick is swung at full stretch, and
/// bites poorly.</param>
/// <param name="Snap">How near the ice the player has to point for a pick to go in, in metres.</param>
/// <param name="OverLip">How far past a face's lip a pick is planted to top out over it, in metres.</param>
/// <param name="Slip">The chance a metre climbed slips on two sound picks.</param>
/// <param name="OneToolSlip">How many times likelier it is on the axe alone.</param>
/// <param name="Poor">How many times likelier it is on a pick that bites poorly: over-reached, or in
/// brittle ice.</param>
/// <param name="SwingSlip">The chance a swing comes off for a climber on the axe alone, who hangs on
/// their front points while it's out of the ice.</param>
/// <param name="Hang">The share of a stride's power that hanging still on the tools takes.</param>
public sealed record IceClimbSettings(
    double Speed,
    double OneTool,
    double Reach,
    double LockOff,
    double Pull,
    double Swing,
    double Stretch,
    double Snap,
    double OverLip,
    double Slip,
    double OneToolSlip,
    double Poor,
    double SwingSlip,
    double Hang);

/// <summary>A ladder staged to break (#209), or sliding off its lip under two (#256).</summary>
/// <param name="Creak">The seconds it creaks before it breaks.</param>
/// <param name="Reset">The seconds two climbers at whole strides take to haul it back up and lash it
/// across once it has (#228).</param>
/// <param name="Overload">The chance that one across a crevasse slides off its lip as a climber steps
/// onto it with someone already on it.</param>
public sealed record LadderBreakSettings(double Creak, double Reset, double Overload);

/// <summary>Hauling a partner who hangs on the rope (#209).</summary>
/// <param name="Speed">How fast a whole stride hauls them up it, in m/s.</param>
/// <param name="Reach">How near the point they're hauled to the hauler has to stand, in metres.</param>
public sealed record HaulSettings(double Speed, double Reach);

/// <summary>
/// The numbers the slope physics runs on, handed to it (docs/conventions.md → Data, not
/// literals): the page and the room server take them from the knowledge base, and the tests have
/// test numbers of their own.
/// </summary>
/// <param name="Gravity">Gravity's pull, in m/s².</param>
/// <param name="Friction">How hard snow and ice hold what slides on them, a climber or a rope: the
/// push into the ground times this is how much friction takes from a slide, and its arctangent is
/// the steepest ground that stops one.</param>
/// <param name="Cowstail">How far a cowstail reaches from a climber to their rope, in metres.</param>
/// <param name="Clip">How long the typical client's hands take to clip a cowstail's carabiner onto a
/// rope, in seconds, standing (#197): a climber's technique shares it as it shares their speed;
/// nought clips at once.</param>
/// <param name="WalkingCost">The energy a metre of walking takes of each kilogram moved, in J/kg/m,
/// by the gradient ahead: from the steepest measured down to the steepest measured up.</param>
/// <param name="Steepest">The steepest ground a climber walks, up or down, in degrees: steeper up
/// stops them, and steeper down is a fall.</param>
/// <param name="WalkingPower">The power a whole stride walks on, in W for each kilogram moved.</param>
/// <param name="FastestWalk">The fastest a climber walks, in m/s, whatever power they have to spare.</param>
/// <param name="Pace">How many times faster than in life a climber goes over the drawn ground, the
/// speeds above with it: the mountain's clock over the drawing's scale (#167). A slip, or a step off
/// an edge, launches them at the speed they walk at in life, as the falls are life's (#278).</param>
/// <param name="UphillCostShare">The share of the climb's extra cost, a metre up a slope over a metre
/// on the level, that a stride pays: 1 as measured, less where the game eases the climb.</param>
/// <param name="SlipChance">The chance a metre walked slips, by the steepness ahead (#208): on snow,
/// before what ice and their care do to it.</param>
/// <param name="LadderSpeed">A climber's speed along a ladder by its steepness the way they go, in
/// m/s, at a whole stride: across a crevasse at 0°, up a wall at 90°, and down it at −90°, where
/// it's their footing's (#256).</param>
/// <param name="LadderDownCost">What a metre down a wall's ladder costs, as a share of what a metre
/// up it does (#256): the stride's power buys the speed up over it, and the footing's speed down
/// holds them to it.</param>
/// <param name="LadderSlipChance">The chance a metre climbed on a ladder slips, by its steepness the
/// way they go: the rungs' own, before a crossing's bounce.</param>
/// <param name="Footing">How a climber keeps their feet, and loses them.</param>
/// <param name="LethalLanding">The speed a falling body hits the ground at, in m/s, past which the
/// fall kills: life size, as the falls are.</param>
/// <param name="ClimbBack">How fast a climber hanging on their rope climbs back up it to where they
/// slipped, at a whole stride, in m/s.</param>
/// <param name="Rappel">How fast a climber lowers themselves down a face of ice on the fixed rope that
/// runs down it, at a whole stride, in m/s: the rope through their descender, their front points on
/// the ice.</param>
/// <param name="LadderBreak">A ladder staged to break (#209), or sliding off its lip under two (#256).</param>
/// <param name="Haul">Hauling a partner who hangs on the rope (#209).</param>
/// <param name="Knock">How fast a hazard that goes throws a climber down the slope, in m/s.</param>
/// <param name="ArrestSpeed">The fastest slide a climber can stop with the ice axe driven into the
/// slope, in m/s: self-arrest works in a slide's first moments, or not at all.</param>
/// <param name="AxeReach">How far from their body a sliding climber can drive the ice axe in, in metres.</param>
/// <param name="IceClimb">Climbing ice too steep to walk, on the tools.</param>
/// <param name="Injury">How a hard landing injures (#241).</param>
/// <param name="Rescue">How a casualty is rescued (#241).</param>
/// <param name="Snowpack">How far a boot sinks into the snow, on the trail and off it, and how much
/// that slows a walker (#357).</param>
public sealed record SlopeSettings(
    double Gravity,
    double Friction,
    double Cowstail,
    double Clip,
    IReadOnlyList<GradientPoint> WalkingCost,
    double Steepest,
    double WalkingPower,
    double FastestWalk,
    double Pace,
    double UphillCostShare,
    IReadOnlyList<SteepnessPoint> SlipChance,
    IReadOnlyList<SteepnessPoint> LadderSpeed,
    double LadderDownCost,
    IReadOnlyList<SteepnessPoint> LadderSlipChance,
    FootingSettings Footing,
    double LethalLanding,
    double ClimbBack,
    double Rappel,
    LadderBreakSettings LadderBreak,
    HaulSettings Haul,
    double Knock,
    double ArrestSpeed,
    double AxeReach,
    IceClimbSettings IceClimb,
    InjurySettings Injury,
    RescueSettings Rescue,
    SnowpackSettings Snowpack);
