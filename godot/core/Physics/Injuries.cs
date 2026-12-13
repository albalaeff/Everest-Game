namespace Everest.Physics;

/// <summary>The limb a hard landing hurts: a leg, landing feet first, or an arm, thrown onto steep ice.</summary>
public enum InjuryPart { Leg, Arm }

/// <summary>How badly: a sprain, a bone broken under the skin, or one broken through it, which bleeds.</summary>
public enum InjuryKind { Sprain, Fracture, OpenFracture }

/// <summary>An injury a landing left, and what first aid has done for it since: plain data, as saves
/// keep it.</summary>
/// <param name="Step">The step of the landing that did it.</param>
/// <param name="Tourniquet">Whether a tourniquet is on it: an open fracture bleeds until one is.</param>
/// <param name="Splinted">Whether it's immobilised: a fracture splinted, a sprain wrapped.</param>
/// <param name="Aid">The seconds of first aid given so far on what it's due next.</param>
public sealed record Injury(InjuryPart Part, InjuryKind Kind, int Step, bool Tourniquet, bool Splinted, double Aid);

/// <summary>The chance a climber walks away from a hard landing unhurt: at the slowest that hurts,
/// and just short of the one that kills.</summary>
public sealed record UnhurtChances(double Soft, double Hard);

/// <summary>The share of the hurt landings that hurt a leg: coming down on ground they could stand
/// on, feet first, and thrown onto a face of ice.</summary>
public sealed record LegShares(double Flat, double Steep);

/// <summary>
/// How a landing injures (#241), handed to the physics with its other numbers: the speeds into the
/// ground, in m/s at life size, from which a landing can sprain, break a bone and break it open,
/// below the one that kills; the chance a climber walks away from one unhurt, at the slowest that
/// hurts and just short of the one that kills, a straight line between; the share of the hurt
/// landings that hurt a leg, coming down on ground they could stand on, feet first, and thrown onto
/// a face of ice; and the share of their stride a sprained leg leaves them, and of their hands'
/// work a sprained arm, until it's wrapped and once it is.
/// </summary>
public sealed record InjurySettings(
    double Sprain,
    double Fracture,
    double Open,
    UnhurtChances Unhurt,
    LegShares Leg,
    double Sore,
    double Wrapped);

/// <summary>How long each piece of first aid takes a rescuer at a whole stride, in seconds of play:
/// the tourniquet on a limb that bleeds, the splint on a fracture, and the wrap on a sprain.</summary>
public sealed record AidSeconds(double Tourniquet, double Splint, double Wrap);

/// <summary>A piece of first aid: the tourniquet, the splint or the wrap.</summary>
public enum AidKind { Tourniquet, Splint, Wrap }

/// <summary>What first aid an injury is due next, and how far it has come, 0 to 1.</summary>
public sealed record AidDue(AidKind What, InjuryPart Part, double Progress);

/// <summary>
/// A climber's injuries (#241): what their hard landings have left them, a limb at a time, and
/// what first aid has done for each. A landing's speed says how bad it can be, and how they came
/// down, which chance draws once, says whether it hurt at all and which limb took it: feet first
/// on ground they could stand on, mostly a leg; thrown onto a face of ice, mostly an arm. A sprain
/// slows them; a fracture ends their climb where they lie, and they aren't moved until what bleeds
/// has a tourniquet on and what's broken is splinted. Its state is plain data, which a save keeps.
/// </summary>
public sealed class Injuries
{
    private readonly List<Injury> _list;

    public Injuries(IReadOnlyList<Injury>? list = null)
    {
        _list = [.. list ?? []];
    }

    /// <summary>Every injury they have, in the order they came.</summary>
    public IReadOnlyList<Injury> All => _list;

    /// <summary>
    /// A landing at <paramref name="speed"/> into the ground, on a face of ice (<paramref name="steep"/>)
    /// or on ground they could stand on, as <paramref name="drawn"/>, a fraction from 0 up to 1, has
    /// them come down: unhurt, the likelier the slower it was; or hurt, in a leg or an arm, a sprain
    /// below the speed that breaks a bone, a fracture from it and an open one from the speed that
    /// breaks it open. The same limb hurt again keeps the worse of the two. A landing slower than
    /// any that hurts, or one that kills, hurts nothing here. Returns what it did, or none.
    /// </summary>
    public Injury? Land(double speed, bool steep, double drawn, int step, InjurySettings settings, double lethal)
    {
        if (!(speed >= settings.Sprain) || speed >= lethal)
        {
            return null;
        }
        var (soft, hard) = settings.Unhurt;
        var span = lethal - settings.Sprain;
        var share = span > 0 ? (speed - settings.Sprain) / span : 1;
        var unhurt = soft + (hard - soft) * share;
        if (drawn < unhurt)
        {
            return null;
        }
        // The rest of the draw says how they came down: the lower of it, on their legs.
        var how = unhurt < 1 ? (drawn - unhurt) / (1 - unhurt) : 0;
        var part = how < (steep ? settings.Leg.Steep : settings.Leg.Flat) ? InjuryPart.Leg : InjuryPart.Arm;
        var kind = speed >= settings.Open ? InjuryKind.OpenFracture : speed >= settings.Fracture ? InjuryKind.Fracture : InjuryKind.Sprain;
        var injury = new Injury(part, kind, step, Tourniquet: false, Splinted: false, Aid: 0);
        var before = _list.FindIndex(had => had.Part == part);
        if (before < 0)
        {
            _list.Add(injury);
            return injury;
        }
        if (Worse(kind) <= Worse(_list[before].Kind))
        {
            return null;
        }
        _list[before] = injury;
        return injury;
    }

    /// <summary>Whether a bone is broken: they can't go on, and lie where they are until they're carried.</summary>
    public bool Broken => _list.Any(injury => injury.Kind != InjuryKind.Sprain);

    /// <summary>Whether an open fracture bleeds still, no tourniquet on it.</summary>
    public bool Bleeding => _list.Any(injury => injury.Kind == InjuryKind.OpenFracture && !injury.Tourniquet);

    /// <summary>Whether they can be moved: nothing bleeds, and every fracture is splinted.</summary>
    public bool Movable => !Bleeding && _list.All(injury => injury.Kind == InjuryKind.Sprain || injury.Splinted);

    /// <summary>The share of their stride their legs leave them: all of it unhurt, less on a sprain,
    /// and a little more of it back once it's wrapped.</summary>
    public double Legs(InjurySettings settings) => Share(InjuryPart.Leg, settings);

    /// <summary>The share of their hands' work their arms leave them: on a rope, the tools and a haul.</summary>
    public double Grip(InjurySettings settings) => Share(InjuryPart.Arm, settings);

    /// <summary>Whether an arm is broken: no rope climbed, no pick swung, nobody hauled.</summary>
    public bool NoGrip => _list.Any(injury => injury.Part == InjuryPart.Arm && injury.Kind != InjuryKind.Sprain);

    /// <summary>What first aid is due next, the most pressing first: the tourniquet on what bleeds,
    /// then the splint on what's broken, then the wrap on a sprain; none once all is done.</summary>
    public AidDue? Due(AidSeconds seconds)
    {
        if (Next() is not { } next)
        {
            return null;
        }
        var what = DueOn(_list[next]);
        var takes = Takes(seconds, what);
        return new AidDue(what, _list[next].Part, takes > 0 ? Math.Min(1, _list[next].Aid / takes) : 1);
    }

    /// <summary><paramref name="given"/> seconds more of first aid on what's due next: once it has had
    /// what it takes, the tourniquet is on, or the splint, or the wrap. Whether anything was left to
    /// treat.</summary>
    public bool Treat(double given, AidSeconds seconds)
    {
        if (Next() is not { } next)
        {
            return false;
        }
        var injury = _list[next];
        var what = DueOn(injury);
        var aid = injury.Aid + given;
        var done = aid >= Takes(seconds, what) - 1e-9;
        _list[next] = !done
            ? injury with { Aid = aid }
            : what == AidKind.Tourniquet
                ? injury with { Tourniquet = true, Aid = 0 }
                : injury with { Splinted = true, Aid = 0 };
        return true;
    }

    /// <summary>Where the injury first aid goes to next is in the list, or none.</summary>
    private int? Next()
    {
        var bleeding = _list.FindIndex(injury => injury.Kind == InjuryKind.OpenFracture && !injury.Tourniquet);
        var broken = _list.FindIndex(injury => injury.Kind != InjuryKind.Sprain && !injury.Splinted);
        var sprained = _list.FindIndex(injury => injury.Kind == InjuryKind.Sprain && !injury.Splinted);
        return bleeding >= 0 ? bleeding : broken >= 0 ? broken : sprained >= 0 ? sprained : null;
    }

    private static AidKind DueOn(Injury injury)
    {
        if (injury.Kind == InjuryKind.OpenFracture && !injury.Tourniquet)
        {
            return AidKind.Tourniquet;
        }
        return injury.Kind == InjuryKind.Sprain ? AidKind.Wrap : AidKind.Splint;
    }

    /// <summary>How long a piece of first aid takes.</summary>
    private static double Takes(AidSeconds seconds, AidKind what) => what switch
    {
        AidKind.Tourniquet => seconds.Tourniquet,
        AidKind.Splint => seconds.Splint,
        _ => seconds.Wrap,
    };

    /// <summary>How bad each kind is, to keep the worse of two on one limb.</summary>
    private static int Worse(InjuryKind kind) => kind switch
    {
        InjuryKind.Sprain => 1,
        InjuryKind.Fracture => 2,
        _ => 3,
    };

    private double Share(InjuryPart part, InjurySettings settings)
    {
        var hurt = _list.Find(injury => injury.Part == part);
        if (hurt is null)
        {
            return 1;
        }
        return hurt.Splinted ? settings.Wrapped : settings.Sore;
    }
}
