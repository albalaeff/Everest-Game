using Everest.Simulation;

namespace Everest.Physics;

// The climber's steps (#414): on the ground, across the glacier, on a ladder, down a face on its
// rope; the clip their hands are at, and a stance that can be hard.
public sealed partial class Climber
{
    /// <summary>
    /// Takes this step's steps, on their feet: on a ladder if they're on one or their way steps onto
    /// one, and along the ground otherwise. Each goes as far as their ropes let them, and may slip.
    /// One who takes no step stands, where a stance can be hard (#197).
    /// </summary>
    public void Walk(Slope slope, Moment moment, Hauls? hauls = null, IRescueTasks? rescues = null)
    {
        hauls ??= NoHauls;
        rescues ??= NoRescues;
        _moving = false;
        _exertion = 0;
        _slipChance = 0;
        _stillChance = 0;
        _heldBack = null;
        _pulling = false;
        _took = false;
        _helping = null;
        var swing = _swing;
        _swing = null;
        if (_killed)
        {
            return;
        }
        if (_carrier is not null)
        {
            // On a rescuer's back: where they go, the casualty goes.
            _clipping = [];
            return;
        }
        if (swing is not null)
        {
            Place(swing, slope, moment);
        }
        if (_falling is not null)
        {
            _clipping = [];
            ClimbBack(_falling, slope, hauls.Of(this), hauls.Who(this), hauls.To(this));
            return;
        }
        if (Down)
        {
            // A bone broken: they lie where they are, until they're hauled or carried (#241).
            _walking = Direction.Stop;
            return;
        }
        if (_sheltered)
        {
            // In a tent: no step, and no stance to lose (#258).
            return;
        }
        if (hauls.By(this))
        {
            // Braced at the edge, hand over hand on the rope: all their power, and no step.
            _pulling = true;
            _moving = true;
            _exertion = 1;
            return;
        }
        var task = rescues.Of(this);
        if (task is not null)
        {
            Help(task, slope);
            return;
        }
        Step(slope, moment);
        BearUp();
        if (StandingStill)
        {
            StandStill(slope, moment);
        }
    }

    /// <summary>
    /// How a jolt they can't prevent unbalances them now (#197), a gust, a ladder twisting at a
    /// lashing or a climber passing them on their rope: the share of its chance that slips them.
    /// Nought off their feet, lowering on the rope, and where nothing slips; whole on a ladder, on
    /// the front points, on blue ice and on snow steep enough to slip on, and less standing still,
    /// braced for it; divided by how sure-footed they are.
    /// </summary>
    public double Unsteadiness(Slope slope)
    {
        if (_killed || _falling is not null || _lowering is not null || !Afoot)
        {
            return 0;
        }
        if (_onIce is not null && OnTheRope(_onIce, slope))
        {
            return 0;
        }
        var slips = _onIce is not null || _onLadder is not null || slope.OnIce(_along);
        if (!slips)
        {
            var ahead = slope.Terrain.Ahead(_along, 1);
            var behind = slope.Terrain.Ahead(_along, -1);
            slips = new[] { ahead, behind }.Any(way => slope.SlipChance.At(Steepness.OfWay(way.X, way.Y)) > 0);
        }
        if (!slips)
        {
            return 0;
        }
        var braced = _took ? 1 : slope.Settings.Footing.Braced;
        var sure = Sure(slope);
        return sure > 0 ? braced / sure : double.PositiveInfinity;
    }

    /// <summary>A jolt slips them, from where they stand: a fall, which their rope holds if they're
    /// clipped. Their hands let go of any clip.</summary>
    public void Upset(Slope slope, int step)
    {
        if (_killed || _falling is not null || !Afoot)
        {
            return;
        }
        _clipping = [];
        Fall(slope, StraightDown, 0, step);
    }

    /// <summary>The ladder they're on their feet on, and the rung (#256): none off one, or falling.</summary>
    internal OnLadder? OnRungs => _falling is null && !_killed ? _onLadder : null;

    /// <summary>A casualty on their back (#241): every step they took takes all they have.</summary>
    private void BearUp()
    {
        if (_passenger is not null && _moving)
        {
            _exertion = 1;
        }
    }

    /// <summary>Whether they're on their feet and took no step this step: not lowering on a rope,
    /// which holds them, and not in a fall.</summary>
    private bool StandingStill => !_took && _falling is null && _lowering is null && _onLine is null;

    /// <summary>This step's step, on their feet: none while their hands are at a clip or a crampon.</summary>
    private void Step(Slope slope, Moment moment)
    {
        if (_clipping.Count > 0)
        {
            ClipOn(slope);
            if (_clipping.Count > 0)
            {
                if (_onIce is not null)
                {
                    // Hanging still on the tools while a hand clips: that's work too.
                    _moving = true;
                    _exertion = slope.Settings.IceClimb.Hang;
                }
                return;
            }
            // The last carabiner's on: their hands are free for the rest of the step.
        }
        if (_refitting > 0)
        {
            // Kneeling to refit a crampon: no step till it's on.
            _refitting = Math.Max(0, _refitting - SimulationClock.StepSeconds);
            if (_refitting == 0)
            {
                _cramponLoose = false;
            }
            return;
        }
        if (_onIce is not null)
        {
            ClimbIce(_onIce, slope, moment);
            OntoLine();
            return;
        }
        if (_lowering is not null)
        {
            Lower(_lowering, slope, moment);
            OntoLine();
            return;
        }
        if (_onLine is not null)
        {
            RideLine(_onLine, slope);
            OntoLine();
            return;
        }
        if (_stride > 0)
        {
            // The route's ladders and rescue lines are on the trail: off it, no step takes them there.
            var onLadder = _onLadder ?? (OnTrail ? LadderAhead(slope) : null);
            var line = onLadder is null && OnTrail ? LineHere(slope) : null;
            if (line is not null)
            {
                // Onto the rescue line, and off the route's ropes: its rope holds them from here.
                _onLine = line;
                _first = null;
                _second = null;
                _clipping = [];
                _towardViewer = false;
                _across = null;
                RideLine(line, slope);
                OntoLine();
            }
            else if (onLadder is null)
            {
                WalkAcross(slope, WalkGround(slope, moment), moment);
            }
            else
            {
                Climb(onLadder, slope, moment);
                OntoLine();
            }
        }
    }

    /// <summary>Their walk across the glacier from now on (<c>Across</c>): a share of nought, or
    /// none, stops it; past a whole share it's a whole one, and never past the valley's walls.</summary>
    private void GoAcross(Across across)
    {
        var way = Math.Min(Math.Max(across.Share, -1), 1);
        _across = way > 0 || way < 0
            ? new AcrossWalk(way, Math.Min(Math.Max(across.To, -Slope.Valley), Slope.Valley))
            : null;
    }

    /// <summary>
    /// Across the glacier, the way their walk across goes (free movement, #338): at the speed their
    /// stride pays for along the ground they walked this step, the share of it the way across takes,
    /// or, walking across alone or held where they are along it, at the speed on the level. No
    /// further than where the player's game found the glacier clear (<c>Across.To</c>): there, the
    /// walk across is over. Clipped to a fixed rope, no further from it than a cowstail reaches: the
    /// rope holds them back while they push on. On their feet on the ground only: a ladder, a face, a
    /// rope down one and a rescue line take them onto the line (<see cref="OntoLine"/>). On the
    /// glacier's own ground, once the game has handed it in (<see cref="Slope.Glacier"/>), its towers,
    /// tents, steps too steep and walls stop them where they are, the walk going on once the way is
    /// clear again; off the trail, walking straight across, they go at the pace its slope across
    /// costs, and slip by it.
    /// </summary>
    private void WalkAcross(Slope slope, GroundStep? along, Moment moment)
    {
        var across = _across;
        if (across is null || !OnTheirFeet)
        {
            return;
        }
        var way = across.Share > 0 ? 1 : -1;
        var roped = Carabiners.Count > 0;
        var reach = Slope.RopeSide + way * slope.Settings.Cowstail;
        var held = roped && (across.To - reach) * way > 0;
        var to = held ? reach : across.To;
        var left = (to - _side) * way;
        if (left <= Exact)
        {
            _side = left > -Exact ? to : _side;
            if (held && (across.To - _side) * way > Exact)
            {
                _heldBack = HeldBack.Cowstail;
            }
            else
            {
                _across = null;
            }
            return;
        }
        var glacier = slope.Glacier;
        var steep = along is null ? GlacierSteepness(slope, 0) : null;
        var step = along ?? WalkingStepOn(slope, steep ?? Level);
        var metres = step.Speed * Math.Abs(across.Share) * SimulationClock.StepSeconds;
        if (steep is { } upOrDown && (slope.Walking.SteeperUp(upOrDown) || slope.Walking.SteeperDown(upOrDown)))
        {
            // Too steep across the glacier to walk: they stop, pushing on.
            return;
        }
        if (glacier is not null)
        {
            // The glacier's ground in the way: as far as it's clear, the walk held there till it is.
            var clear = glacier.Reach(slope.Terrain.Point(_along), _side, way, Math.Min(metres, left));
            var room = (clear - _side) * way;
            if (room <= Exact)
            {
                return;
            }
            if (room < Math.Min(metres, left) - Exact)
            {
                (to, left, metres) = (clear, room, room);
            }
        }
        var from = _side;
        // To the last float there, where a step's metres land within a hair of it.
        _side = metres >= left - Exact ? to : _side + way * metres;
        if (!_took)
        {
            if (steep is { } slant)
            {
                // Off the trail on the glacier's own slope, the walk across slips by it as a walk along
                // the ground does, the fall going on across the glacier the way they walked (#338).
                Stepped(slope, moment, NoLaunch, step.Launch, Math.Abs(_side - from), slope.SlipChance.At(slant), across: across.Share);
            }
            else
            {
                _moving = true;
                _took = true;
                _onTheMove += SimulationClock.StepSeconds;
            }
            _exertion = step.Exertion;
        }
    }

    /// <summary>
    /// How steep the glacier's own ground is off the trail the way they walk (free movement, #338), as
    /// its heights have it: its rise along the ground <paramref name="way"/> (−1, 0 or 1) over the
    /// stretch ahead a step along is judged by (<see cref="Slope.GlacierAhead"/>), and across it over
    /// the stride from the mark at or behind them that the glacier judges a walk across by
    /// (<see cref="Slope.GlacierStride"/>), each at its share of the walk. So ground the glacier lets them onto is
    /// never steeper than anyone walks. None on the trail, where the route's line is the ground, or
    /// with no glacier.
    /// </summary>
    private Steepness? GlacierSteepness(Slope slope, int way)
    {
        if (slope.Glacier is not { } glacier || OnTrail)
        {
            return null;
        }
        var across = _across?.Share ?? 0;
        var alongShare = way == 0 ? 0 : AlongShare;
        if (alongShare == 0 && across == 0)
        {
            return null;
        }
        var terrain = slope.Terrain;
        var here = terrain.Point(_along);
        var rise = 0.0;
        if (alongShare != 0)
        {
            var there = terrain.Point(_along + way * Slope.GlacierAhead);
            var run = Math.Abs(there.X - here.X);
            if (run > Exact)
            {
                rise += alongShare * (glacier.Height(there, _side) - glacier.Height(here, _side)) / run;
            }
        }
        if (across != 0)
        {
            var turn = across > 0 ? 1 : -1;
            const double stride = Slope.GlacierStride;
            var mark = (turn > 0 ? Math.Floor(_side / stride) : Math.Ceiling(_side / stride)) * stride;
            var up = glacier.Height(here, mark + turn * stride) - glacier.Height(here, mark);
            rise += Math.Abs(across) * up / stride;
        }
        return Steepness.OfWay(1, rise);
    }

    private readonly record struct GroundStep(double Speed, double Exertion, double Launch);

    // A casualty riding on a rescuer's back uses the existing carry pace. A slip still
    // launches at the unmodified physical speed, even when the drawn step is shorter.
    private TravelPace? Travel(Slope slope) => _passenger is null ? slope.Travel?.Invoke(Id) : null;

    /// <summary>How fast they walk on <paramref name="steepness"/>, at their technique's share of
    /// what their stride pays for and never past the fastest walk, slower through snow a boot sinks
    /// deeper into than the trail's, and the share of their stride's power that takes: TypeScript's
    /// <c>walkingStep</c>.</summary>
    private GroundStep WalkingStepOn(Slope slope, Steepness steepness)
    {
        var step = slope.Walking.Step(steepness, Gait(slope));
        // Their technique's share, clipped or not, and never past the fastest walk (#197); off the
        // trail's packed middle, the snow's share of it at the same effort (#357).
        var cover = Math.Abs(_side) > Snowpack.Packed && slope.Glacier is { } glacier
            ? glacier.SnowCover(slope.Terrain.Point(_along), _side) : 1;
        var snow = slope.Snowpack.Pace(_along, _side, cover);
        var speed = Math.Min(step.Speed * _technique, slope.Settings.FastestWalk);
        return new GroundStep((Travel(slope)?.Walking(speed) ?? speed) * snow, step.Exertion, speed * snow);
    }

    /// <summary>The share of their walk that goes along the ground: all of it, but for what their
    /// walk across the glacier takes, as the two make one way.</summary>
    private double AlongShare
    {
        get
        {
            var share = _across?.Share ?? 0;
            return Math.Sqrt(1 - share * share);
        }
    }

    /// <summary>On a ladder, a face, a rope down one or a rescue line: those are on the trail's
    /// middle, and it takes a climber who stood beside it onto it, a step's worth at a time. Their
    /// walk across is over.</summary>
    private void OntoLine()
    {
        _across = null;
        var step = OntoLineSpeed * SimulationClock.StepSeconds;
        _side = _side > 0 ? Math.Max(_side - step, 0) : Math.Min(_side + step, 0);
    }

    /// <summary>Whether they're on their own feet on the ground: not on a ladder, a face, a rope down
    /// one or a rescue line, nor in a fall, down or on a rescuer's back.</summary>
    private bool OnTheirFeet => Afoot && _falling is null && _onLadder is null && _onIce is null && _lowering is null;

    /// <summary>The clip their hands are at, a step on: its carabiner goes onto its rope once its
    /// seconds are up, and the next cowstail's clip begins.</summary>
    private void ClipOn(Slope slope)
    {
        if (_clipping.Count == 0)
        {
            return;
        }
        var clip = _clipping[0];
        ClippingSave[] after = [.. _clipping.Skip(1)];
        var left = clip.Left - SimulationClock.StepSeconds;
        if (left > Exact)
        {
            _clipping = [clip with { Left = left }, .. after];
            return;
        }
        _clipping = after;
        Fasten(clip.Cowstail, new Carabiner(slope.Rope(clip.Rope), clip.Slide));
    }

    /// <summary>
    /// Standing still where a stance is hard (#197): on the front points, their calves tiring, on a
    /// face, the more on the axe alone and on a pick that bites poorly, and on blue ice steeper than
    /// a crampon's flat foot holds on, under their feet: the flat at a crevasse's lip or a wall's
    /// foot is no such stance; and on a ladder, by how hard it bounces past what a crossing's own
    /// sway does. Each has a chance a second of slipping, divided by how sure-footed they are;
    /// anywhere else, standing still never slips.
    /// </summary>
    private void StandStill(Slope slope, Moment moment)
    {
        var still = slope.Settings.Footing.Still;
        var iceClimb = slope.Settings.IceClimb;
        double chance = 0;
        if (_onIce is not null && !OnTheRope(_onIce, slope))
        {
            var oneTool = _gear.Tools < 2 ? iceClimb.OneToolSlip : 1;
            chance = still.FrontPoints * oneTool * (_onIce.Poor ? iceClimb.Poor : 1);
        }
        else if (_onLadder is not null)
        {
            chance = still.Bounce * Math.Max(0, _onLadder.Ladder.Bounce - still.BounceFrom);
        }
        else if (slope.OnIce(_along))
        {
            var ahead = slope.Terrain.Ahead(_along, 1);
            var behind = slope.Terrain.Ahead(_along, -1);
            // The ground under their feet: at a corner, a lip or a wall's foot, the gentler side is
            // the one they stand on (#237).
            var steepness = Math.Min(
                Math.Abs(Steepness.OfWay(ahead.X, ahead.Y).Sine),
                Math.Abs(Steepness.OfWay(behind.X, behind.Y).Sine));
            chance = steepness > Steepness.OfDegrees(still.Steepness).Sine ? still.FrontPoints : 0;
        }
        if (!(chance > 0))
        {
            return;
        }
        var sure = Sure(slope);
        _stillChance = sure > 0 ? chance / sure : double.PositiveInfinity;
        if (moment.Random.Chance(Math.Min(1, _stillChance * SimulationClock.StepSeconds)))
        {
            Fall(slope, StraightDown, 0, moment.Step);
        }
    }

    /// <summary>Whether, on the ice, a rope of theirs holds them where they are, its reach letting
    /// them no higher up the face: they rest on it, their weight off their front points, as at a
    /// changeover there, and nothing slips them off.</summary>
    private bool OnTheRope(OnIce onIce, Slope slope)
    {
        var higher = slope.Terrain.Point(_along + onIce.Face.Up * Touch);
        return Carabiners.Count > 0 && !RopesLet(higher, slope);
    }

    /// <summary>
    /// Along the ground at the speed their stride's power pays for on its steepness, no faster than
    /// the fastest walk, up to the next corner or ladder's end, and at their technique's share of it
    /// clipped to a rope. Ground too steep to walk up stops them, and so does the ground under a
    /// ladder; ground too steep to walk down is a fall. Each metre walked on steep snow or blue ice
    /// slips at the same chance, however fast: more the steeper it is (#208).
    /// </summary>
    private GroundStep? WalkGround(Slope slope, Moment moment)
    {
        var way = Ways(_walking);
        // The ropes down the faces are on the trail: off it, no lip is theirs to go down.
        var roped = Downward && OnTrail ? RopedDown(slope, way) : null;
        if (roped is not null)
        {
            _lowering = new Lowering(roped);
            Lower(_lowering, slope, moment);
            return null;
        }
        if (way == 0 || slope.UnderLadder(_along, way))
        {
            return null;
        }
        var (terrain, walking) = (slope.Terrain, slope.Walking);
        var ahead = terrain.Ahead(_along, way);
        // Off the trail on the glacier's own ground, its slope the way they walk (#338).
        var steepness = GlacierSteepness(slope, way) ?? Steepness.OfWay(ahead.X, ahead.Y);
        var step = WalkingStepOn(slope, steepness);
        var speed = step.Speed;
        if (walking.SteeperUp(steepness))
        {
            return null;
        }
        if (walking.SteeperDown(steepness))
        {
            // On the rope that runs down it, they stop at the edge, to lower themselves down it; else
            // they go off it at the speed they walk at in life (#278). Off the trail the line's edge
            // isn't under their feet: they stop.
            if (OnTrail && RopedDown(slope, way) is null)
            {
                Fall(slope, ahead, step.Launch / slope.Settings.Pace, moment.Step);
            }
            return null;
        }
        var stop = slope.StopAhead(_along, way);
        // Walking across the glacier too, the share of the walk that goes along it.
        var walked = _along + way * speed * AlongShare * SimulationClock.StepSeconds;
        var along = way > 0 ? Math.Min(walked, stop) : Math.Max(walked, stop);
        if (!MayStep(terrain.Point(along), slope))
        {
            return null;
        }
        if (!OnTrail && slope.Glacier is { } glacier
            && !glacier.ClearAlong(terrain.Point(_along), terrain.Point(_along + way * Slope.GlacierAhead), _side))
        {
            // A tower, a tent or a step too steep just ahead along the glacier, off the trail: they go
            // no further along it, where the player's game slides the push across instead.
            return null;
        }
        var metres = Math.Abs(along - _along);
        _along = along;
        _exertion = step.Exertion;
        var footing = slope.Settings.Footing;
        var ice = slope.OnIce(along) ? footing.Ice * (1 + footing.IceSteep * Math.Abs(steepness.Sine)) : 0;
        // Off the trail, a slip goes across the glacier at the share of the walk that goes across it (#338).
        Stepped(slope, moment, ahead, step.Launch, metres, slope.SlipChance.At(steepness) + ice, across: _across?.Share ?? 0);
        return step;
    }

    /// <summary>The face of ice that drops from the lip they stand at, the way along the ground
    /// <paramref name="way"/> points (either way, for straight down), with a rope they're clipped to
    /// running down it (<see cref="Rope.RunsDown"/>). None where a ladder stands at the lip, which
    /// is the way down there, or where no rope of theirs runs down it.</summary>
    private Face? RopedDown(Slope slope, int way)
    {
        var face = slope.Faces.Below(_along, AtLip);
        if (face is null || slope.LadderEndBy(face.Top, Slope.ByALadder))
        {
            return null;
        }
        var downward = face.Up > 0 ? -1 : 1;
        if (way != 0 && way != downward)
        {
            return null;
        }
        var cowstail = slope.Settings.Cowstail;
        return Carabiners.Any(carabiner => carabiner.Rope.RunsDown(face, cowstail)) ? face : null;
    }

    /// <summary>
    /// Lowering down a face on its rope: a key that points down takes their feet down the face's
    /// line at the rappel's speed, their technique's share of it, to its foot, where they're on their
    /// feet; one that points up takes them back up it on the jumar, at the climb back's, to its lip.
    /// Their ropes hold them as they go, and the rope through their descender holds a slip: there's
    /// none. Off the rope down it, nothing holds them, and they fall. On their front points against
    /// the ice, it takes the share of their power hanging on the tools does, and all of it going
    /// back up.
    /// </summary>
    private void Lower(Lowering lowering, Slope slope, Moment moment)
    {
        var face = lowering.Face;
        var (terrain, settings) = (slope.Terrain, slope.Settings);
        if (!Carabiners.Any(carabiner => carabiner.Rope.RunsDown(face, settings.Cowstail)))
        {
            Fall(slope, StraightDown, 0, moment.Step);
            return;
        }
        var up = Upward;
        var jumar = _first is not null && _gear.Jumar;
        _exertion = settings.IceClimb.Hang;
        var pace = Gait(slope);
        if ((!Downward && !(up && jumar)) || pace <= 0)
        {
            return;
        }
        var speed = (Downward ? settings.Rappel : settings.ClimbBack) * pace * _technique;
        var end = Downward ? face.Foot : face.Top;
        var way = end > _along ? 1 : -1;
        var room = Math.Abs(end - _along);
        var metres = Math.Min(speed * SimulationClock.StepSeconds, room);
        var next = _along + way * metres;
        if (!MayStep(terrain.Point(next), slope))
        {
            return;
        }
        _along = metres >= room - Exact ? end : next;
        _moving = true;
        _exertion = up ? 1 : settings.IceClimb.Hang;
        if (_along == end)
        {
            // At the foot, or back at the lip: on their feet.
            _lowering = null;
        }
    }

    /// <summary>Along a ladder at their technique's share of the speed their stride goes at on it,
    /// by its steepness the way they go (<see cref="LadderClimbing"/>: down a wall, their footing
    /// holds them back), and off it onto the ground at its end.</summary>
    private void Climb(OnLadder onLadder, Slope slope, Moment moment)
    {
        var (ladder, rung) = (onLadder.Ladder, onLadder.Rung);
        var way = ladder.Way(_walking);
        if (way == 0)
        {
            return;
        }
        var steepness = ladder.Steepness(way);
        var step = slope.LadderClimbing.Step(steepness, Gait(slope));
        var speed = step.Speed * _technique;
        var end = ladder.End(way);
        var climbed = rung + way * (Travel(slope)?.Ladder(speed, steepness) ?? speed) * SimulationClock.StepSeconds;
        var next = way > 0 ? Math.Min(climbed, end.Rung) : Math.Max(climbed, end.Rung);
        if (!MayStep(ladder.Point(next), slope))
        {
            return;
        }
        var (bounce, crampon) = (slope.Settings.Footing.Bounce, slope.Settings.Footing.Crampon);
        // A crampon not checked comes loose on a ladder, once they've been on the move long enough.
        if (!_kit.Crampons && !_cramponLoose && _onTheMove >= crampon.LooseAfter)
        {
            _cramponLoose = true;
        }
        ladder.Shake(next - rung, bounce.Excite);
        ladder.Passed(rung, next, moment.Step, Id);
        var chance = slope.LadderSlipChance.At(steepness) + bounce.Slip * ladder.Bounce;
        _onLadder = next == end.Rung ? null : new OnLadder(ladder, next);
        _along = next == end.Rung ? end.Along : _along;
        _exertion = step.Exertion;
        Stepped(slope, moment, ladder.Ahead(way), speed, Math.Abs(next - rung), chance, new FromSave(ladder.Id, next, _along));
    }

    /// <summary>The ladder their way steps onto from where they stand, at its end there.</summary>
    private OnLadder? LadderAhead(Slope slope)
    {
        var ladder = slope.LadderFrom(_along, _walking);
        return ladder is null ? null : new OnLadder(ladder, ladder.RungAt(_along));
    }

    /// <summary>Whether every rope they're clipped to lets them stand at <paramref name="foot"/>.</summary>
    private bool RopesLet(Point foot, Slope slope) => Holder(foot, slope) is null;

    /// <summary>Whether their ropes let them step to <paramref name="foot"/>, the step their key asks
    /// for; if not, what held them back is noted for their view (#247).</summary>
    private bool MayStep(Point foot, Slope slope)
    {
        var holder = Holder(foot, slope);
        if (holder is not null)
        {
            _heldBack = holder;
        }
        return holder is null;
    }

    /// <summary>What of their ropes keeps them from <paramref name="foot"/>: a rope's length, which
    /// no carabiner runs past, where even a running one wouldn't let them; else the jumar, gripping
    /// where it is; none where every rope lets them.</summary>
    private HeldBack? Holder(Point foot, Slope slope)
    {
        var cowstail = slope.Settings.Cowstail;
        Carabiner[] refusing = [.. Carabiners.Where(carabiner => !carabiner.Lets(foot, cowstail, Grips(carabiner)))];
        if (refusing.Length == 0)
        {
            return null;
        }
        return refusing.Any(carabiner => !carabiner.Lets(foot, cowstail, false)) ? HeldBack.Rope : HeldBack.Jumar;
    }

    /// <summary>After a step of <paramref name="metres"/> <paramref name="ahead"/> at
    /// <paramref name="speed"/>, from <paramref name="on"/> the rung it ended on, if any: the
    /// carabiners follow, and the step slips at <paramref name="chance"/> a metre, divided by how
    /// sure-footed they are (#208), drawn from the expedition's chance, at the speed they walk at in
    /// life. A step on safe ground draws nothing.</summary>
    private void Stepped(Slope slope, Moment moment, Point ahead, double speed, double metres, double chance, FromSave? on = null, double across = 0)
    {
        _moving = true;
        _took = true;
        _onTheMove += SimulationClock.StepSeconds;
        Slide(slope);
        var sure = Sure(slope);
        _slipChance = chance <= 0 ? 0 : sure > 0 ? chance / sure : double.PositiveInfinity;
        if (_slipChance > 0 && metres > 0)
        {
            if (moment.Random.Chance(Math.Min(1, _slipChance * metres)))
            {
                // The slip launches them at the speed they walk at in life, as the falls are (#278).
                Fall(slope, ahead, speed / slope.Settings.Pace, moment.Step, on, across);
            }
        }
    }
}
