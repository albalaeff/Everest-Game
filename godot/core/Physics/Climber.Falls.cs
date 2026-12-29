using Everest.Simulation;

namespace Everest.Physics;

// The climber's falls (#414): the body under gravity, held by their ropes and the ground, a
// landing that hurts or kills, hanging and climbing back up the rope, and being hauled.
public sealed partial class Climber
{
    public void BeginStep() => _falling?.BeginStep(_side);

    public void Integrate(Slope slope)
    {
        if (_falling is not null && !_falling.Holding)
        {
            _falling.Grounded = false;
            _falling.Body.Integrate(slope.Settings.Gravity, slope.SubstepSeconds);
            if (_falling.OldSide is { } old && slope.Glacier is not null)
            {
                // Across the glacier it goes on at its speed: gravity pulls it down, not across (#338).
                var side = _side;
                _side += side - old;
                _falling.OldSide = side;
            }
        }
    }

    /// <summary>Pulls each rope they're clipped to after them.</summary>
    public void PullRopes(Slope slope)
    {
        var where = Where(slope);
        foreach (var carabiner in Carabiners)
        {
            carabiner.Pull(where, slope.Settings.Cowstail);
        }
    }

    /// <summary>Falling, they go no further than each rope they're clipped to lets them.</summary>
    public void HoldOn(Slope slope)
    {
        if (_falling is not null)
        {
            foreach (var carabiner in Carabiners)
            {
                carabiner.Hold(_falling.Body, slope.Settings.Cowstail, Grips(carabiner));
            }
            if (_falling.OnGlacier && Carabiners.Count > 0)
            {
                // Across the glacier, no further from the rope than a cowstail reaches (#338).
                var reach = slope.Settings.Cowstail;
                var held = Math.Min(Math.Max(_side, Slope.RopeSide - reach), Slope.RopeSide + reach);
                if (held != _side)
                {
                    _side = held;
                    _falling.OldSide = held;
                }
            }
        }
    }

    /// <summary>A falling body meets the ground, on snow or ice: it hits it at its speed into it,
    /// nought sliding along a slope or down a wall's face, and past the lethal landing, the fall
    /// kills them. Holding on as they climb back up, they're on their rope, not the ground.</summary>
    public void Land(Slope slope)
    {
        var falling = _falling;
        if (falling is null || falling.Holding)
        {
            return;
        }
        var body = falling.Body;
        // Off the trail, on the glacier's own ground, across it as well as along (#338).
        var glacier = falling.OnGlacier ? slope.Glacier : null;
        var (impact, fromBelow) = glacier is null
            ? body.Landing(slope.Terrain, slope.SubstepSeconds)
            : LandingOnGlacier(slope, glacier, falling);
        if (impact > falling.Impact)
        {
            falling.Impact = impact;
            // Ground that comes up under them, they come down on; a face of ice, they're thrown
            // against (#241).
            falling.OnFace = !fromBelow;
            if (impact >= slope.Settings.LethalLanding)
            {
                _killed = true;
                _walking = Direction.Stop;
            }
        }
        if (glacier is null ? body.Land(slope.Terrain, slope.FrictionAt(body)) : LandOnGlacier(slope, glacier, falling))
        {
            falling.Grounded = true;
        }
    }

    /// <summary>After a sub-step, the fall notes how it goes.</summary>
    public void Note(Slope slope) => _falling?.Note(slope.SubstepSeconds, _side);

    /// <summary>After they or the ropes move, the carabiners that run slide after them.</summary>
    public void Slide(Slope slope)
    {
        var where = Where(slope);
        foreach (var carabiner in Carabiners)
        {
            if (!Grips(carabiner))
            {
                carabiner.SlideToward(where, slope.Settings.Cowstail);
            }
        }
    }

    /// <summary>At the end of a step, a fall whose body lies still on the ground is over: they stand.</summary>
    public void Settle(Slope slope)
    {
        var falling = _falling;
        var step = SimulationClock.StepSeconds;
        if (falling?.Resting(Slope.RestSpeed, step, slope.SubstepSeconds, _side) == true)
        {
            if (StandsWhereItLies(falling, slope))
            {
                Stand(falling, AlongNow(slope));
            }
        }
    }

    /// <summary>Where a hanging climber would be brought back onto their feet: their way back up the
    /// rope, to the ground or the rung they slipped off; and off a face of ice, where they slipped
    /// being no place a partner can stand by, the end of it they come off it at
    /// (<see cref="OffTheFace"/>, #305): its lip, up the rope that goes there, or its foot, a rope of
    /// theirs reaching no higher, where a partner helps them down. None for one on their feet, or
    /// not hanging (#209).</summary>
    public Point? LiftPoint(Slope slope)
    {
        var falling = _falling;
        if (falling?.From is null || !Hangs(slope))
        {
            return null;
        }
        if (LipOf(falling, slope) is { } lip)
        {
            return lip.Point;
        }
        var from = falling.From;
        if (from.Ladder is not null)
        {
            return slope.Ladder(from.Ladder).Point(from.Rung);
        }
        return slope.Terrain.Point(OffTheFace(from.Along, slope));
    }

    /// <summary>Where a hauler can haul them up from (#239): within the haul's reach of their way
    /// back up the rope; and, hanging off a ladder that stands, of either of its ends across a
    /// crevasse, or of its top up a wall: the rope along it is anchored past its ends, and whoever
    /// pulls it in at one brings them up there. Against one of a crevasse's walls, only its own lip
    /// (#256): the other's rope would drag them along the ice, down the wall. An end is one only
    /// where every rope they hang on reaches it (#305): hanging on the rope they came on, anchored
    /// short of the ladder, nobody pulls them up the ladder's own. None for one who doesn't hang.</summary>
    public IReadOnlyList<HaulPoint> HaulPoints(Slope slope)
    {
        var lift = LiftPoint(slope);
        var falling = _falling;
        if (lift is null || falling is null)
        {
            return [];
        }
        var own = new HaulPoint(lift.Value, null);
        var from = falling.From;
        if (falling.Lip is not null || from?.Ladder is null)
        {
            return [own];
        }
        var ladder = slope.Ladder(from.Ladder);
        if (ladder.Condition == LadderCondition.Broken)
        {
            return [own];
        }
        HaulPoint[] ends = [.. ladder.Ends.Select(along => new HaulPoint(slope.Terrain.Point(along), along))];
        IReadOnlyList<HaulPoint> InReach(HaulPoint end) => RopesReach(end.Point, slope) ? [end] : [];
        if (!ladder.Across)
        {
            var top = ends.Aggregate((high, end) => end.Point.Y > high.Point.Y ? end : high);
            return [own, .. InReach(top)];
        }
        var surface = slope.Terrain.Nearest(falling.Body);
        if (Distance(surface, falling.Body) > Touch)
        {
            return [own, .. ends.SelectMany(InReach)];
        }
        double Nearer(HaulPoint end) => Math.Abs(end.Lip!.Value - surface.Along);
        return [own, .. InReach(ends.Aggregate((near, end) => Nearer(end) < Nearer(near) ? end : near))];
    }

    /// <summary>Whether they can haul someone now: holding the haul, on their feet on the ground,
    /// alive and with a stride to brace on, on the trail, where the fixed ropes run (#338); and where
    /// they stand.</summary>
    public Point? Hauler(Slope slope) => _passenger is null && OnTrail ? Helper(slope) : null;

    /// <summary>Whether they can work for a casualty now (#241), and where they stand along the
    /// ground: the haul held, on their feet on the ground, their arms whole, wherever across the
    /// glacier; a casualty on their back, they can still set them down.</summary>
    public Point? Helper(Slope slope)
    {
        var able = _haulHeld
            && !_killed
            && Afoot
            && _falling is null
            && _onLadder is null
            && _onIce is null
            && _lowering is null
            && _refitting <= 0
            && !_injuries.NoGrip
            && _stride > 0;
        return able ? slope.Terrain.Point(_along) : null;
    }

    /// <summary>How hard they haul: their stride's share of the haul's speed.</summary>
    public double HaulStride => _stride;

    /// <summary>The ladder under them broke: off it they fall, straight down, from the rung they
    /// stood on; their rope holds them if they're clipped (#209).</summary>
    public void OffBroken(Ladder ladder, Slope slope, int step)
    {
        var on = _onLadder;
        if (on is null || on.Ladder != ladder || _killed)
        {
            return;
        }
        Fall(slope, StraightDown, 0, step, new FromSave(ladder.Id, on.Rung, _along));
        if (_falling is not null)
        {
            // Out to the nearer lip, along the rope.
            _falling.Broke = true;
            _falling.TwoOn = ladder.Slipped;
            _falling.Lip = ladder.End(on.Rung <= ladder.Length / 2 ? -1 : 1).Along;
        }
    }

    /// <summary>
    /// After the step's sub-steps, the fall's hardest landing so far is judged for what it did to
    /// them (#241), once for each landing harder than the last judged: from the speed that sprains
    /// up to the one that kills, chance draws how they came down (<see cref="Injuries.Land"/>);
    /// slower than that, nothing is drawn. A casualty on their back takes the same landing, to the
    /// death.
    /// </summary>
    public void Judge(Slope slope, Moment moment)
    {
        var falling = _falling;
        if (falling is null || falling.Impact <= falling.Judged)
        {
            return;
        }
        var (impact, onFace) = (falling.Impact, falling.OnFace);
        falling.Judged = impact;
        Hurt(impact, onFace, slope, moment);
        var passenger = _passenger;
        if (passenger is not null)
        {
            if (impact >= slope.Settings.LethalLanding)
            {
                passenger._killed = true;
            }
            passenger.Hurt(impact, onFace, slope, moment);
        }
    }

    /// <summary>Off their feet, thrown down the section, toward its start, at the knock's speed:
    /// what a hazard does when it goes. One already falling falls on.</summary>
    public void Knock(Slope slope, int step)
    {
        if (_falling is null && _carrier is null)
        {
            // From where their feet are, or their body lies: a rescue line's hold is gone.
            _along = AlongNow(slope);
            Fall(slope, slope.Terrain.Ahead(_along, -1), slope.Settings.Knock, step);
        }
    }

    /// <summary>Killed by a hazard: knocked down as by <see cref="Knock"/>, and they never get up.</summary>
    public void Kill(Slope slope, int step)
    {
        Knock(slope, step);
        _killed = true;
        _walking = Direction.Stop;
    }

    /// <summary>Whether a fall that comes to rest at <paramref name="along"/> is over there: on
    /// ground they could stand on, and, for a climber their rope holds, not a dead end, a ledge down
    /// a crevasse's wall or the snow at its foot, where they still hang on the rope to climb back up
    /// it.</summary>
    private bool StandsAt(double along, Slope slope)
    {
        var held = Carabiners.Count > 0 && slope.Faces.DeadEnd(along);
        return Standable(along, slope) && !held;
    }

    /// <summary>Whether a climber at rest at <paramref name="along"/> could stand there: on ground no
    /// steeper than they walk, not against a wall's face, where only their rope holds them.</summary>
    private static bool Standable(double along, Slope slope)
    {
        var (terrain, walking) = (slope.Terrain, slope.Walking);
        Steepness SteepnessOf(int way)
        {
            var ahead = terrain.Ahead(along, way);
            return Steepness.OfWay(ahead.X, ahead.Y);
        }
        var forward = SteepnessOf(1);
        var back = SteepnessOf(-1);
        bool Wall(Steepness it) => walking.SteeperUp(it) || walking.SteeperDown(it);
        return !(Wall(forward) && Wall(back));
    }

    /// <summary>The completed falls and the current fall if the climber is dead. The debrief can
    /// open before the body comes to rest.</summary>
    internal IReadOnlyList<Fall> DebriefFalls() =>
        _killed && _falling is { } falling
            ? [.. _falls, falling.Record(Carabiners.Count > 0, _cramponLoose)]
            : [.. _falls];

    /// <summary>Back on their feet after a fall, at <paramref name="along"/>.</summary>
    private void Stand(Falling falling, double along)
    {
        _falls.Add(falling.Record(Carabiners.Count > 0, _cramponLoose));
        _along = along;
        _falling = null;
        if (_injuries.Broken)
        {
            // A bone broken, they stay down where the fall left them (#241).
            _walking = Direction.Stop;
        }
    }

    /// <summary>Whether they hang on their rope off the ground, to climb back up it to where they
    /// slipped: alive, clipped, and their body in the air, against a wall's face, on a ledge or a
    /// crevasse's foot nobody walks out of, or held where they've climbed to.</summary>
    private bool Hangs(Slope slope)
    {
        var falling = _falling;
        if (falling?.From is null || _killed || Carabiners.Count == 0)
        {
            return false;
        }
        if (falling.Holding || !falling.Grounded)
        {
            return true;
        }
        return !StandsWhereItLies(falling, slope);
    }

    /// <summary>Whether a climber whose fall has come to rest stands where it left them: on the
    /// glacier's own ground off the trail, anywhere (#338); on the route's line, where it lets them
    /// (<see cref="StandsAt"/>).</summary>
    private bool StandsWhereItLies(Falling falling, Slope slope) =>
        (falling.OnGlacier && slope.Glacier is not null && !OnTrail) || StandsAt(AlongNow(slope), slope);

    /// <summary>Hanging on their rope, a key that points up climbs them back up it toward where they
    /// slipped, at the climb's speed, on the jumar: with the first cowstail on the rope and a jumar
    /// on it. A carabiner alone climbs no rope: they clip the jumar on first, climb the ice on their
    /// tools, or wait for a partner's haul. Free on the rope they go straight to where they slipped;
    /// against the ice they go along it, up a wall's face and over its lip, never through it, holding
    /// on where they are as they go. Back on that rung, or on ground they can walk off, they're on
    /// their feet, shaken.</summary>
    private void ClimbBack(Falling falling, Slope slope, double hauled, IReadOnlyList<string> haulers, double? to)
    {
        var up = Upward;
        var from = falling.From;
        var jumar = _first is not null && _gear.Jumar && !_injuries.Broken;
        var pace = Gait(slope) * _injuries.Grip(slope.Settings.Injury);
        var own = up && jumar && pace > 0 ? slope.Settings.ClimbBack * pace * _technique : 0;
        if (own + hauled <= 0 || !Hangs(slope) || from is null)
        {
            return;
        }
        if (hauled > 0 && to is not null && falling.Lip is null)
        {
            // Hauled from a ladder's end, they come up there, and climb that way too from now (#239).
            falling.Lip = to;
        }
        var terrain = slope.Terrain;
        var body = falling.Body;
        var step = (own + hauled) * SimulationClock.StepSeconds;
        falling.Holding = true;
        falling.Pulled = falling.Pulled || hauled > 0;
        var pullers = falling.Pullers;
        falling.Pullers = [.. pullers, .. haulers.Where(hauler => !pullers.Contains(hauler))];
        _moving = own > 0;
        _exertion = own > 0 ? 1 : 0;
        var lip = LipOf(falling, slope);
        var surface = terrain.Nearest(body);
        if (Distance(surface, body) <= Touch)
        {
            // Against the ice: along it to the ground they came off, or the lip their ladder stands on.
            var exit = lip?.Along
                ?? (from.Ladder is null
                    ? OffTheFace(from.Along, slope)
                    : EndInReach(slope.Ladder(from.Ladder), body, slope).Along);
            var away = exit - surface.Along;
            if (Math.Abs(away) <= step)
            {
                Stand(falling, exit);
                return;
            }
            var next = surface.Along + (away > 0 ? step : -step);
            var point = terrain.Point(next);
            body.Place(point.X, point.Y);
            if (StandsAt(next, slope) && !slope.UnderALadder(next))
            {
                Stand(falling, next);
            }
            return;
        }
        var back = from.Ladder is null ? OffTheFace(from.Along, slope) : from.Along;
        var target = lip?.Point
            ?? (from.Ladder is null ? terrain.Point(back) : slope.Ladder(from.Ladder).Point(from.Rung));
        var x = target.X - body.X;
        var y = target.Y - body.Y;
        var apart = Math.Sqrt(x * x + y * y);
        if (apart <= step)
        {
            if (lip is { } reached)
            {
                Stand(falling, reached.Along);
                return;
            }
            if (from.Ladder is not null)
            {
                _onLadder = new OnLadder(slope.Ladder(from.Ladder), from.Rung);
            }
            Stand(falling, back);
            return;
        }
        var ahead = new Point(body.X + x / apart * step, body.Y + y / apart * step);
        // The ice in the way stops them at its surface, and they go on along it.
        var placed = terrain.Holds(ahead) ? (Point)terrain.Nearest(ahead) : ahead;
        body.Place(placed.X, placed.Y);
    }

    /// <summary>Where a climber who hangs climbs back to: the lip nearer where they stood on a
    /// ladder that broke under them, or the nearer end of one that's broken now, there being no rung
    /// to go back to; none otherwise.</summary>
    private static (double Along, Point Point)? LipOf(Falling falling, Slope slope)
    {
        if (falling.Lip is { } lip)
        {
            return (lip, slope.Terrain.Point(lip));
        }
        var from = falling.From;
        if (from?.Ladder is null)
        {
            return null;
        }
        var ladder = slope.Ladder(from.Ladder);
        return ladder.Condition == LadderCondition.Broken ? ladder.NearerEnd(falling.Body) : null;
    }

    /// <summary>Whether every rope they're clipped to reaches <paramref name="point"/>: its length
    /// lets them be there, on a carabiner that runs, as the jumar does while they climb back or are
    /// hauled.</summary>
    private bool RopesReach(Point point, Slope slope)
    {
        var cowstail = slope.Settings.Cowstail;
        return Carabiners.All(carabiner => carabiner.Lets(point, cowstail, false));
    }

    /// <summary>The end of the ladder they hang off that they come back to along the ice: the one
    /// nearer their body, or the other where their ropes reach only that.</summary>
    private (double Along, Point Point) EndInReach(Ladder ladder, Point body, Slope slope)
    {
        var nearer = ladder.NearerEnd(body);
        var others = ladder.Ends.Where(along => along != nearer.Along).ToArray();
        if (others.Length == 0 || RopesReach(nearer.Point, slope))
        {
            return nearer;
        }
        var other = others[0];
        var point = slope.Terrain.Point(other);
        return RopesReach(point, slope) ? (other, point) : nearer;
    }

    /// <summary>A landing at <paramref name="impact"/> into the ground hurts them, or doesn't, as
    /// chance has it.</summary>
    private void Hurt(double impact, bool onFace, Slope slope, Moment moment)
    {
        var (injury, lethalLanding) = (slope.Settings.Injury, slope.Settings.LethalLanding);
        if (_killed || !(impact >= injury.Sprain) || impact >= lethalLanding)
        {
            return;
        }
        var drawn = moment.Random.Fraction();
        _injuries.Land(impact, onFace, drawn, moment.Step, injury, lethalLanding);
    }

    /// <summary>Self-arrest: the ice axe driven into the ground at <paramref name="axe"/>, within
    /// reach above their body, ends a slide still slow enough to hold, and they stand where it
    /// stopped. In the air, or too fast, it holds nothing.</summary>
    private void Arrest(Point axe, Slope slope)
    {
        var falling = _falling;
        if (falling is null || !falling.Grounded)
        {
            return;
        }
        var body = falling.Body;
        var (arrestSpeed, axeReach) = (slope.Settings.ArrestSpeed, slope.Settings.AxeReach);
        var x = axe.X - body.X;
        var y = axe.Y - body.Y;
        var reached = y >= 0 && Math.Sqrt(x * x + y * y) <= axeReach;
        if (reached && body.Speed(slope.SubstepSeconds) <= arrestSpeed)
        {
            Stand(falling, AlongNow(slope));
        }
    }

    /// <summary>Off their feet from where they stand, going <paramref name="ahead"/> at
    /// <paramref name="speed"/>: off a ladder, past it, from the rung <paramref name="on"/> it they
    /// stood on, or from the ground; in the air if their feet weren't on it. Off the trail on the
    /// glacier's own ground, from where they stand on it, and across it too, at
    /// <paramref name="across"/>'s share of their speed, the rest of it along (#338).</summary>
    private void Fall(Slope slope, Point ahead, double speed, int step, FromSave? on = null, double across = 0)
    {
        var foot = Where(slope);
        var seconds = slope.SubstepSeconds;
        var onGlacier = FallsOnGlacier(slope);
        var along = 1.0;
        if (onGlacier)
        {
            foot = new Point(foot.X, GroundUnder(slope, slope.Glacier!, foot.X, _side));
            along = Math.Sqrt(Math.Max(0, 1 - across * across));
        }
        var body = new Particle(
            foot.X,
            foot.Y,
            foot.X - ahead.X * speed * along * seconds,
            foot.Y - ahead.Y * speed * along * seconds);
        var from = on
            ?? (_onLadder is null
                ? new FromSave(null, 0, _along)
                : new FromSave(_onLadder.Ladder.Id, _onLadder.Rung, _along));
        _onLadder = null;
        _onIce = null;
        _lowering = null;
        _towardViewer = false;
        _falling = new Falling(body, step, foot.Y, foot.Y, speed, from)
        {
            OldSide = onGlacier ? _side - across * speed * seconds : null,
        };
    }

    /// <summary>Where a climber who slipped at <paramref name="along"/> gets back on their feet:
    /// there, or, off a face of ice, where nobody stands, at its top, up the rope they hang on; or at
    /// its foot, where a rope of theirs is anchored below the face and reaches no higher (#197): they
    /// let themselves down to it.</summary>
    private double OffTheFace(double along, Slope slope)
    {
        var face = slope.Faces.At(along);
        if (face is null || along == face.Foot || along == face.Top)
        {
            return along;
        }
        return RopesReach(slope.Terrain.Point(face.Top), slope) ? face.Top : face.Foot;
    }
}
