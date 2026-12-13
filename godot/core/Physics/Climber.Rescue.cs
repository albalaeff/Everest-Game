using Everest.Simulation;

namespace Everest.Physics;

// The climber in a rescue (#414, #241): their injuries and first aid, a casualty on a rescuer's
// back, and the rescue lines down to where the route doesn't reach.
public sealed partial class Climber
{
    /// <summary>Down (#241): a bone broken, off the rope and off anyone's back, they lie where they
    /// came to rest, and take no step until they're carried.</summary>
    public bool Down => !_killed && _injuries.Broken && _falling is null && _carrier is null;

    /// <summary>Where a rescuer finds them, for first aid or to lift them: on the ground, standing
    /// or lying, alive, off any ladder, ice, rope and back; none otherwise.</summary>
    public double? Reachable => _killed || _lowering is not null ? null : OnTheGround;

    /// <summary>Whether they can be moved: nothing bleeds, and what's broken is splinted.</summary>
    public bool Movable => _injuries.Movable;

    /// <summary>What they carry of the gear, their kits among it.</summary>
    public Gear Carries => _gear;

    /// <summary>Whom they carry on their back, or none.</summary>
    public Climber? Carrying => _passenger;

    /// <summary>Whether their key is let go: they stand where they are.</summary>
    public bool StandsStill => _walking == Direction.Stop;

    /// <summary>The rescue line they're hauled up, or none.</summary>
    public RescueLine? HauledOn => Down ? _onLine : null;

    /// <summary>How many kits they've used up so far (#241).</summary>
    public KitsUsed KitsSpent => _spent;

    /// <summary>Whether the haul they hold can lift a casualty onto their back, or set one down: it
    /// hasn't done either yet (#241).</summary>
    public bool LiftsAnew => !_holdSpent;

    /// <summary>Injures them as a landing would have, between steps: the god mode's (#245), to
    /// stage a rescue. On their feet, they go down where they stand if it breaks a bone.</summary>
    public void Injure(InjuryPart part, InjuryKind kind, int step)
    {
        var hurt = new Injury(part, kind, step, Tourniquet: false, Splinted: false, Aid: 0);
        var kept = _injuries.All.Where(injury => injury.Part != part);
        _injuries = new Injuries([.. kept, hurt]);
        if (_injuries.Broken && _falling is null)
        {
            _walking = Direction.Stop;
            _onLadder = null;
            _onIce = null;
            _lowering = null;
            _clipping = [];
        }
    }

    /// <summary>Whether there may be rescue work to do for them (#241): hurt, on someone's back or on
    /// a rescue line, or on the ground where the route doesn't reach. Nobody looks for any otherwise.</summary>
    public bool NeedsHelp(Slope slope)
    {
        if (_killed)
        {
            return _carrier is not null;
        }
        if (_injuries.All.Count > 0 || _carrier is not null || _onLine is not null)
        {
            return true;
        }
        return _falling is null && _onLadder is null && slope.Faces.DeadEnd(_along);
    }

    /// <summary>Where they are if they're where the route doesn't reach, a dead end
    /// (<see cref="Faces.DeadEnd"/>), on the ground there and alive: a rescue line can be thrown to
    /// them. None otherwise.</summary>
    public double? StrandedAt(Slope slope) => Reachable is { } at && slope.Faces.DeadEnd(at) ? at : null;

    /// <summary>What first aid they're due next, or none.</summary>
    public AidDue? AidDue(AidSeconds seconds) => _killed ? null : _injuries.Due(seconds);

    /// <summary><paramref name="given"/> seconds more of first aid on what they're due next. Whether
    /// that was the last of it: nothing more is due.</summary>
    public bool Treated(double given, AidSeconds seconds) => _injuries.Treat(given, seconds) && _injuries.Due(seconds) is null;

    /// <summary><paramref name="given"/> seconds more of <paramref name="by"/> lifting them onto their
    /// back, or setting them down off it. Whether that makes the <paramref name="takes"/> seconds it
    /// takes. Another's hands start it over.</summary>
    public bool Lifted(string by, double given, double takes)
    {
        var before = _lift is not null && _lift.By == by ? _lift.Seconds : 0;
        _lift = new LiftSave(by, before + given);
        return _lift.Seconds >= takes - Exact;
    }

    /// <summary>How far a lift of theirs has come, as a share of the <paramref name="takes"/> seconds
    /// it takes.</summary>
    public double LiftProgress(double takes) => _lift is null || !(takes > 0) ? 0 : Math.Min(1, _lift.Seconds / takes);

    /// <summary>Nobody's hands are on them in this step: a lift half done is let go.</summary>
    public void LetGo() => _lift = null;

    /// <summary>The haul they hold has lifted a casualty or set one down: it does neither again until
    /// it's let go.</summary>
    public void SpendHold() => _holdSpent = true;

    /// <summary>Takes a casualty onto their back (#241): off their own ropes and any rescue line,
    /// they go where their carrier goes from now on.</summary>
    public void Shoulder(Climber casualty)
    {
        _passenger = casualty;
        casualty._carrier = this;
        casualty._lift = null;
        casualty._onLine = null;
        casualty._first = null;
        casualty._second = null;
        casualty._clipping = [];
        casualty._walking = Direction.Stop;
    }

    /// <summary>Sets the casualty on their back down where they stand, or where their body lies.</summary>
    public void SetDown(Slope slope)
    {
        var casualty = _passenger;
        if (casualty is null)
        {
            return;
        }
        casualty._along = AlongNow(slope);
        casualty._side = _side;
        casualty._carrier = null;
        casualty._lift = null;
        _passenger = null;
    }

    /// <summary>At the end of a step, the casualty on their back is where they are; and if either of
    /// the two has died, the one carried lies where the carrier came to rest.</summary>
    public void Bring(Slope slope)
    {
        var passenger = _passenger;
        if (passenger is null)
        {
            return;
        }
        passenger._along = AlongNow(slope);
        passenger._side = _side;
        var atRest = _falling is null && _onLadder is null && _onIce is null;
        if ((_killed || passenger._killed) && atRest)
        {
            SetDown(slope);
        }
    }

    /// <summary>Off anyone's back, and nobody on theirs: the god mode's, before it stands them
    /// elsewhere (#245).</summary>
    public void Unlink(Slope slope)
    {
        _carrier?.SetDown(slope);
        SetDown(slope);
    }

    /// <summary>Hauled <paramref name="metres"/> up a rescue line toward its anchor, a casualty
    /// clipped to it (#241): along the ground's line, up the wall's face and over its lip, where they
    /// lie on the ground. Let go, they stay where they've come to: the pulley holds the rope.</summary>
    public void HauledUp(RescueLine line, double metres)
    {
        var room = Math.Abs(line.Top - _along);
        if (metres >= room - Exact)
        {
            _along = line.Top;
            _onLine = null;
            return;
        }
        _onLine = line;
        _along += line.Top > _along ? metres : -metres;
    }

    /// <summary>A first-aid kit of theirs is used up.</summary>
    public void SpendFirstAid() => _spent = _spent with { FirstAid = _spent.FirstAid + 1 };

    /// <summary>A rescue kit of theirs is used up.</summary>
    public void SpendRescueKit() => _spent = _spent with { RescueKit = _spent.RescueKit + 1 };

    /// <summary>What they did for a casualty in this step, for their view.</summary>
    public void Helped(Helping helping) => _helping = helping;

    /// <summary>Whether they're on their own feet, or could be: not down with a bone broken, not on
    /// a rescuer's back, and not on a rescue line.</summary>
    private bool Afoot => !Down && _carrier is null && _onLine is null;

    /// <summary>How far their strides go now: the body's share, less on a sprained leg
    /// (<see cref="Injuries.Legs"/>), and the carry's share of it with a casualty on their back
    /// (#241).</summary>
    private double Gait(Slope slope)
    {
        var (injury, rescue) = (slope.Settings.Injury, slope.Settings.Rescue);
        return _stride * _injuries.Legs(injury) * (_passenger is null ? 1 : rescue.Carry);
    }

    /// <summary>This step's work for a casualty, the haul held (#241), and no step of their own:
    /// hauling on a rescue line they pull as on any haul, and a lift takes all their power too; at
    /// first aid and at an anchor only their hands work.</summary>
    private void Help(RescueTask task, Slope slope)
    {
        var heavy = task.Kind is RescueKind.LineHaul or RescueKind.Lift or RescueKind.SetDown;
        _pulling = task.Kind == RescueKind.LineHaul;
        _moving = heavy;
        _exertion = heavy ? 1 : 0;
        _towardViewer = false;
        // They turn to whom they work for.
        var theirs = task.Casualty.AlongNow(slope);
        if (task.Kind != RescueKind.SetDown && theirs != _along)
        {
            _facing = theirs > _along ? 1 : -1;
        }
    }

    /// <summary>The rescue line they go onto from where they stand, on their feet on the ground
    /// (#241): down it from its anchor on the key straight down, and up it from by its foot, in the
    /// dead end there, on the key straight up, their arms whole and nobody on their back. None on any
    /// other key, a diagonal's too, which walks the route.</summary>
    private RescueLine? LineHere(Slope slope)
    {
        var down = _walking == Direction.Down;
        var up = _walking == Direction.Up && _passenger is null && !_injuries.NoGrip;
        if (!down && !up)
        {
            return null;
        }
        var reach = slope.Settings.Rescue.Reach;
        foreach (var line in slope.Lines.Values)
        {
            if (!line.Ready)
            {
                continue;
            }
            if (down && Math.Abs(_along - line.Top) <= AtAnAnchor)
            {
                return line;
            }
            var byFoot = Math.Abs(_along - line.Foot) <= reach && slope.Faces.DeadEnd(_along);
            if (up && byFoot)
            {
                return line;
            }
        }
        return null;
    }

    /// <summary>
    /// On a rescue line (#241): a key that points down takes them down the ground's line to the
    /// line's foot at the rappel's speed, and one that points up back up it to its anchor at the
    /// climb back's, as fast as their arms let them; at either end they're on their feet. The line
    /// holds them all the way: nothing slips them off it. Nobody goes up it with a casualty on their
    /// back.
    /// </summary>
    private void RideLine(RescueLine line, Slope slope)
    {
        var settings = slope.Settings;
        var up = Upward && _passenger is null && !_injuries.NoGrip;
        var down = Downward;
        _exertion = settings.IceClimb.Hang;
        var pace = Gait(slope) * (up ? _injuries.Grip(settings.Injury) : 1);
        if ((!up && !down) || pace <= 0)
        {
            return;
        }
        var speed = (down ? settings.Rappel : settings.ClimbBack) * pace * _technique;
        var end = down ? line.Foot : line.Top;
        var room = Math.Abs(end - _along);
        var metres = Math.Min(speed * SimulationClock.StepSeconds, room);
        _moving = true;
        _exertion = up ? 1 : settings.IceClimb.Hang;
        if (metres >= room - Exact)
        {
            // At its foot, or back at its anchor: on their feet.
            _along = end;
            _onLine = null;
            return;
        }
        _along += end > _along ? metres : -metres;
    }
}
