using System.Text.Json.Serialization;
using Everest.Simulation;

namespace Everest.Physics;

// The climber's types (#414): what the rest of the game sees of a climber (`ClimberView`), their
// falls, kit and gear, and the shapes their saves keep. The climber is Climber.cs, with its parts
// (the carabiners, the ladder under them, the ice, a fall going on) in Climber.Parts.cs.

/// <summary>A fall, once it's over: the step it began on, how far down it went, and its top speed;
/// how hard it hit the ground, if it fell through the air onto it, and whether a rope held them.</summary>
/// <param name="Drop">Metres from where it began down to its lowest point.</param>
/// <param name="Speed">Metres a second.</param>
/// <param name="Impact">Metres a second, landing from the air: missing from the falls of saves
/// before #190.</param>
/// <param name="Held">Whether they were clipped to a rope as it ended, which held them.</param>
/// <param name="LooseCrampon">Whether a crampon of theirs was loose, which the check they skipped
/// left them (#196): missing where none was.</param>
/// <param name="Broke">Whether the ladder they stood on broke under them (#209): missing where
/// not.</param>
/// <param name="TwoOn">Whether it broke for sliding off its lip with two of them on it (#256):
/// missing where not.</param>
/// <param name="Pulled">Whether a partner pulled them out (#209): missing where not.</param>
/// <param name="PulledBy">Who pulled them out (#212): missing where nobody did.</param>
public sealed record Fall(
    int Step,
    double Drop,
    double Speed,
    double? Impact = null,
    bool? Held = null,
    bool? LooseCrampon = null,
    bool? Broke = null,
    bool? TwoOn = null,
    bool? Pulled = null,
    IReadOnlyList<string>? PulledBy = null);

/// <summary>What a climber checked of their kit before setting off (#196): their crampons fitted
/// and strapped, fresh batteries in their headlamp, their water bottles filled.</summary>
public sealed record Kit(bool Crampons, bool Lamp, bool Water);

/// <summary>What a climber carries that the slope's techniques need: the jumar on their first
/// cowstail, without which that cowstail is a plain carabiner and no rope is climbed; and how many
/// ice tools, the ice axe the first of them, a second technical tool the other.</summary>
/// <param name="FirstAid">Whether they carry a first-aid kit, a tourniquet, a splint and dressings
/// in it (#241): missing where they carry neither kit.</param>
/// <param name="RescueKit">Whether they carry a rescue kit, a rope, two ice screws and pulleys
/// (#241): missing where they carry neither kit.</param>
public sealed record Gear(bool Jumar, double Tools, bool? FirstAid = null, bool? RescueKit = null);

/// <summary>What a rescuer does for a casualty in a step (#241), the haul held: first aid, lifting
/// them onto their back or setting them down, building the anchor of a rescue line, or hauling
/// them up one.</summary>
public enum RescueKind { Aid, Lift, SetDown, Anchor, LineHaul }

/// <summary>What a climber does for a casualty in a step (#241), the haul held: for whom, and how
/// far that piece of the work has come, 0 to 1.</summary>
public sealed record Helping(RescueKind Kind, string Whom, double Progress);

/// <summary>What of their ropes held a climber back as their key took them on
/// (<see cref="ClimberView.HeldBack"/>).</summary>
public enum HeldBack { Jumar, Rope, Cowstail }

/// <summary>A climber's walk across the glacier, as <c>Across</c> set it going: the share of their
/// walk that goes across, to the right above nought and the left below, and where it stops, in
/// metres to the right of the trail's middle (free movement, #338).</summary>
public sealed record AcrossWalk(double Share, double To);

/// <summary>How a pick swung now would bite (#344): soundly, or poorly.</summary>
public enum Bite { Sound, Poor }

/// <summary>A swing of a tool at the ice, as the player points it (<c>Tool</c>): which tool, where,
/// and with which hand, if they said (#344).</summary>
public sealed record Swing(ToolKind Which, double X, double Y, Hand? Hand = null)
{
    /// <summary>A tool action's swing.</summary>
    public static Swing Of(Tool action) => new(action.Which, action.X, action.Y, action.Hand);
}

/// <summary>A climber as the rest of the game sees them: the rendering, the rules above and the
/// tests.</summary>
/// <param name="Altitude">Metres above sea level, as the altimeter reads them on the section's
/// scale.</param>
/// <param name="Falling">Off their feet: sliding, in the air, or hanging on a rope.</param>
/// <param name="Dead">Killed: they lie where they came to rest, and do nothing more.</param>
/// <param name="Moving">Whether they took a step in the last step.</param>
/// <param name="Exertion">The share of their stride's power their last step took: all of it on a
/// ladder and wherever the power holds them back, less where their footing does, and nought
/// still.</param>
/// <param name="First">The rope the first cowstail is clipped to, the jumar's, or none.</param>
/// <param name="Second">The rope the second cowstail is clipped to, or none.</param>
/// <param name="FirstAt">Where the first cowstail's carabiner is on its rope, or none: the picture
/// draws it there.</param>
/// <param name="SecondAt">Where the second's is, or none.</param>
/// <param name="JumarHeld">Whether their hand slides the jumar: its key is held.</param>
/// <param name="Ladder">The ladder they're on, or none.</param>
/// <param name="Falls">Each fall that's over, in order.</param>
/// <param name="SlipChance">The chance each metre of their last step had of slipping (#208): by the
/// ground it was on, blue ice, a ladder or steep snow, and as carefully as they went; nought
/// standing still or on safe ground.</param>
/// <param name="Hanging">Hanging on their rope off the ground, where they can climb back up it to
/// where they slipped.</param>
/// <param name="Kit">What they checked of their kit.</param>
/// <param name="CramponLoose">Whether a crampon has come loose (#196).</param>
/// <param name="Refitting">Whether they're refitting it (#196).</param>
/// <param name="Hauling">Whether they're hauling a partner up the rope now (#209).</param>
/// <param name="HaulHeld">Whether they hold the haul at all (#209).</param>
/// <param name="OnIce">Whether they're on the ice, on their tools and front points.</param>
/// <param name="Picks">Where each pick in the ice is, the one they hang from first.</param>
/// <param name="PickHands">Whose hand's tool each pick is (#344).</param>
/// <param name="PickPoor">Whether the one they hang from bites poorly.</param>
/// <param name="Lowering">Whether they're lowering themselves down a face of ice on the fixed rope
/// that runs down it.</param>
/// <param name="Gear">What they carry of the gear the slope's techniques need.</param>
/// <param name="Clipping">The cowstail whose carabiner is going onto a rope now, their hands at it,
/// or none (#197).</param>
/// <param name="StillChance">The chance a second they had of slipping standing still where they
/// stood in the last step (#197): on the front points of a face, on a ladder bouncing hard, or on
/// blue ice steeper than a flat foot holds on; nought on the move, and anywhere else.</param>
/// <param name="HeldBack">What of their ropes held them back in the last step, as their key took
/// them on (#247): the jumar gripping its rope, or a rope's length past its anchor, which no
/// carabiner runs past; or, walking across the glacier, a cowstail's reach from the rope it's
/// clipped to (#338); none where they stepped or stood, or a wall or a ladder's end stopped them.
/// The coach and the agents read it.</param>
/// <param name="Sheltered">Whether they're in a tent, under cover (#258): there they stay put,
/// whatever their keys say, until the tents let them out.</param>
/// <param name="Facing">Which way along the slope they face: the way they last walked, up the
/// route to begin with.</param>
/// <param name="TowardViewer">Whether they've turned out of it to face the viewer, standing
/// (#235).</param>
/// <param name="Injuries">What their hard landings have left them, and what first aid has done for
/// each (#241).</param>
/// <param name="Down">Down: a bone broken, they lie where they came to rest and take no step, until
/// someone carries them (#241).</param>
/// <param name="CarriedBy">Who carries them on their back, or none (#241).</param>
/// <param name="Carrying">Whom they carry, or none (#241).</param>
/// <param name="OnLine">The rescue line they're on, going down it or back up it, or hauled up it,
/// or none (#241).</param>
/// <param name="Hauled">Whether they're hauled up it, a casualty on the rope (#241).</param>
/// <param name="Helping">What they did for a casualty in the last step, the haul held, or none
/// (#241).</param>
/// <param name="Side">Where they stand across the glacier, in metres to the right of the trail's
/// middle, to its left below nought (free movement, #338), a casualty on a rescuer's back where
/// the rescuer stands.</param>
/// <param name="OnTrail">Whether that's on the trail, within <c>Slope.Trail</c> of its middle, where
/// the route's ladders, faces, ropes down and tents' doors are.</param>
/// <param name="Across">The share of their walk that goes across the glacier, the sine of its angle
/// with the route, to the right above nought (<c>Across</c>); nought where they walk no way across
/// it. The picture turns them the way they walk, and the agents read it.</param>
/// <param name="RisingOnPick">The last sound placement is taking weight or lifting the feet.</param>
public sealed record ClimberView(
    double X,
    double Y,
    double Altitude,
    bool Falling,
    bool Dead,
    Direction Walking,
    bool Moving,
    double Exertion,
    string? First,
    string? Second,
    Point? FirstAt,
    Point? SecondAt,
    bool JumarHeld,
    string? Ladder,
    IReadOnlyList<Fall> Falls,
    double SlipChance,
    bool Hanging,
    Kit Kit,
    bool CramponLoose,
    bool Refitting,
    bool Hauling,
    bool HaulHeld,
    bool OnIce,
    IReadOnlyList<Point> Picks,
    IReadOnlyList<Hand> PickHands,
    bool PickPoor,
    bool Lowering,
    Gear Gear,
    Cowstail? Clipping,
    double StillChance,
    HeldBack? HeldBack,
    int Facing,
    bool TowardViewer,
    IReadOnlyList<Injury> Injuries,
    bool Down,
    string? CarriedBy,
    string? Carrying,
    string? OnLine,
    bool Hauled,
    Helping? Helping,
    bool Sheltered,
    double Side,
    bool OnTrail,
    double Across,
    bool RisingOnPick = false);

/// <summary>A cowstail's carabiner going onto a rope (#197), as saves keep it: which cowstail, the
/// rope and where on it, and the seconds of the clip still to go.</summary>
public sealed record ClippingSave(Cowstail Cowstail, string Rope, double Slide, double Left);

/// <summary>A cowstail's carabiner on a rope, as saves keep it: the rope, and where on it.</summary>
public sealed record CarabinerSave(string Rope, double Slide);

/// <summary>Where on a ladder a climber stands, as saves keep it: the ladder, and the rung.</summary>
public sealed record OnLadderSave(string Ladder, double Rung);

/// <summary>Where a climber slipped from: a ladder's rung, or the ground <paramref name="Along"/>
/// it where <paramref name="Ladder"/> is null, which the save writes.</summary>
public sealed record FromSave(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? Ladder,
    double Rung,
    double Along);

/// <summary>A climber on the ice, as saves keep them: a length along the ground on their face,
/// where each pick is along it and whose hand's tool it is, whether the one they hang from bites
/// poorly, whether they're stepping up under it on their own, and how long until the last pick has
/// bitten. The hands are missing from the saves of builds before them (#344), and the step up from
/// those before it (#372).</summary>
public sealed record OnIceSave(
    double At,
    IReadOnlyList<double> Picks,
    IReadOnlyList<Hand>? Hands,
    bool Poor,
    bool? Rising = null,
    double? Biting = null);

/// <summary>A climber lowering themselves down a face on its rope, as saves keep them: a length
/// along the ground on their face.</summary>
public sealed record LoweringSave(double At);

/// <summary>A fall going on, as saves keep it.</summary>
/// <param name="From">Where they slipped from: missing from the saves of falls before #190, which
/// nobody climbs back from.</param>
/// <param name="Broke">Off a ladder that broke (#209): missing where not, and from the saves of
/// falls before it.</param>
/// <param name="TwoOn">Off a ladder that slid off its lip under two (#256): missing where not.</param>
/// <param name="Pulled">Pulled out by a partner (#209): missing where not.</param>
/// <param name="Lip">The lip they climb back to, where they came from, off a ladder that broke
/// (#209): missing where none.</param>
/// <param name="Pullers">Who has hauled them so far (#212): missing where nobody has.</param>
/// <param name="Judged">The hardest landing judged for what it injured so far (#241): missing from
/// the saves of falls before it, and where none was judged.</param>
/// <param name="OnFace">Whether the hardest was onto a face of ice (#241): missing where not.</param>
/// <param name="OldSide">Off the trail on the glacier's own ground, where across it the body was a
/// sub-step before (#338): missing for a fall on the route's line, and from the saves before it.</param>
public sealed record FallingSave(
    int Step,
    double Top,
    double Lowest,
    double Speed,
    bool Grounded,
    ParticleSave Body,
    FromSave? From = null,
    double? Impact = null,
    bool? Holding = null,
    bool? Broke = null,
    bool? TwoOn = null,
    bool? Pulled = null,
    double? Lip = null,
    IReadOnlyList<string>? Pullers = null,
    double? Judged = null,
    bool? OnFace = null,
    double? OldSide = null);

/// <summary>A casualty being lifted onto a rescuer's back, or set down off it: by whom, and the
/// seconds of it so far.</summary>
public sealed record LiftSave(string By, double Seconds);

/// <summary>A climber as saves keep them. The fields from <paramref name="SlipChance"/> on are
/// missing from the saves of builds before them, and most of them where there's nothing to keep;
/// <paramref name="OnLadder"/>, <paramref name="First"/>, <paramref name="Second"/> and
/// <paramref name="Falling"/> are written as null where there's none.</summary>
/// <param name="Technique">The share of the speed they go at in crampons, on the ground, on a
/// ladder and on the ice, and of the typical client's pace at clipping a carabiner onto a rope
/// (#197).</param>
/// <param name="Along">Where they stand, along the ground, when they're on their feet and not on a
/// ladder.</param>
/// <param name="Exertion">Missing from the saves of builds before steps had a cost (#150): all of
/// their power on the move, as it was then.</param>
/// <param name="JumarHeld">Whether their hand slides the jumar: its key is held.</param>
/// <param name="SlipChance">Missing from the saves of builds before the slips' chance (#208):
/// safe.</param>
/// <param name="Sureness">Missing from the saves of builds before the slips' chance (#208):
/// sure.</param>
/// <param name="Kit">Missing from the saves of builds before the gear check (#196): all of it
/// checked, and nothing loose.</param>
/// <param name="HaulHeld">Missing from the saves of builds before the haul (#209), and where it's
/// not held.</param>
/// <param name="Gear">Missing from the saves of builds before the ice tools: the jumar and the ice
/// axe.</param>
/// <param name="OnIce">Missing where they're on their feet.</param>
/// <param name="Lowering">Missing from the saves of builds before the rappel, and where they're not
/// lowering.</param>
/// <param name="Clipping">Missing from the saves of builds before the clip took its time (#197),
/// and where no clip is going on.</param>
/// <param name="StillChance">The chance of slipping standing still, nought where it's
/// missing.</param>
/// <param name="HeldBack">Missing where nothing held them back in the last step, and from the
/// saves of builds before #247.</param>
/// <param name="Facing">Missing from the saves of builds before the turn to the viewer (#235), and
/// where they face up the route.</param>
/// <param name="Injuries">Missing from the saves of builds before a landing injured (#241), and
/// where there's nothing to keep, as for the rest of the rescue's fields: unhurt, carried by nobody
/// and carrying nobody, on no rescue line, nobody lifting them, and no kit spent.</param>
/// <param name="HoldSpent">Whether the haul they hold has lifted a casualty or set one down already
/// (#241).</param>
/// <param name="Sheltered">Missing from the saves of builds before the tents (#258), and where
/// they're not in one.</param>
/// <param name="Side">Missing from the saves of builds before free movement (#338), and where they
/// stand on the trail's middle.</param>
/// <param name="Across">Missing where they walk nowhere across the glacier.</param>
public sealed record ClimberSave(
    string Id,
    double Technique,
    double Along,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] OnLadderSave? OnLadder,
    Direction Walking,
    double Stride,
    bool Moving,
    double? Exertion,
    bool JumarHeld,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] CarabinerSave? First,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] CarabinerSave? Second,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] FallingSave? Falling,
    IReadOnlyList<Fall> Falls,
    bool Dead,
    double? SlipChance = null,
    double? Sureness = null,
    Kit? Kit = null,
    bool? CramponLoose = null,
    double? Refitting = null,
    double? OnTheMove = null,
    bool? HaulHeld = null,
    Gear? Gear = null,
    OnIceSave? OnIce = null,
    LoweringSave? Lowering = null,
    IReadOnlyList<ClippingSave>? Clipping = null,
    double? StillChance = null,
    HeldBack? HeldBack = null,
    int? Facing = null,
    bool? TowardViewer = null,
    IReadOnlyList<Injury>? Injuries = null,
    string? CarriedBy = null,
    string? Carrying = null,
    string? OnLine = null,
    bool? HoldSpent = null,
    LiftSave? Lift = null,
    KitsUsed? Spent = null,
    bool? Sheltered = null,
    double? Side = null,
    AcrossWalk? Across = null);

/// <summary>Who hauls whom this step (#209): the speed a hanging climber is hauled up at, in m/s
/// (<paramref name="Of"/>), who hauls them (<paramref name="Who"/>, #212), the lip they're hauled
/// up to where it isn't their own way back (<paramref name="To"/>, #239), and whether a climber is
/// hauling (<paramref name="By"/>).</summary>
public sealed record Hauls(
    Func<Climber, double> Of,
    Func<Climber, IReadOnlyList<string>> Who,
    Func<Climber, double?> To,
    Func<Climber, bool> By);

/// <summary>A place a hanging climber can be hauled up to (#239): a hauler stands within the
/// haul's reach of <paramref name="Point"/>; <paramref name="Lip"/> is where along the ground they
/// come up, or none for their own way back.</summary>
public sealed record HaulPoint(Point Point, double? Lip);

/// <summary>A rope within a climber's reach, and where on it: what a clip takes.</summary>
public sealed record RopeInReach(Rope Rope, double Slide);
