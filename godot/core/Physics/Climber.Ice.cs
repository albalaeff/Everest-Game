using Everest.Simulation;

namespace Everest.Physics;

// The climber's ice tools (#414): a pick swung into a face, the crampons' step down from a lip,
// and the climb up and down a face on the tools and the front points.
public sealed partial class Climber
{
    /// <summary>
    /// How a pick swung now at a point would bite, judged as the step will judge it, without
    /// swinging it (#344): soundly, poorly (at full stretch, or into brittle ice), or not at all: out
    /// of their reach, off the ice, with no tool, or no hand to swing it. The crampons' step down
    /// from a lip onto its face bites soundly. A swing's chance of coming off is the step's own.
    /// </summary>
    public Bite? BiteOf(Swing swing, Slope slope)
    {
        var sliding = _falling is not null && _falling.Grounded && !Hangs(slope);
        var refits = swing.Which == ToolKind.Crampons
            && _cramponLoose
            && _falling is null
            && _onLadder is null
            && _onIce is null
            && _lowering is null
            && _onLine is null
            && _refitting <= 0;
        var helpless = _killed || _sheltered || Down || _carrier is not null;
        if (helpless || _injuries.NoGrip || sliding || refits)
        {
            return null;
        }
        return JudgeSwing(swing, slope) switch
        {
            null => null,
            Swung.First { Poor: true } or Swung.Next { Poor: true } => Bite.Poor,
            _ => Bite.Sound,
        };
    }

    /// <summary>
    /// A tool pointed at the ice, with the hand that swings it (#344). The ice axe: on the ice
    /// already, the next pick, swung in where it was pointed if their arm reaches it, between the
    /// height of their shoulder and full stretch above their feet, or over the lip of their face;
    /// standing at a face's foot, on a ledge of it, or hanging against it on their rope, the first
    /// pick, and they're on the ice, but never once they stand on its lip. The crampons, pointed down
    /// a face from its lip: they turn to face the ice, the axe planted over the lip, and step down
    /// onto it. A pick swung at full stretch, or into brittle ice, bites poorly. The hand's tool
    /// comes out of the ice and goes in where it's swung, and the other hand's pick stays in; a swing
    /// with no other pick in the ice, the axe alone's or a tool's swung out of turn, leaves them on
    /// their front points as it swings, and now and then that's a fall.
    /// </summary>
    private void Place(Swing swing, Slope slope, Moment moment)
    {
        var swung = JudgeSwing(swing, slope);
        if (swung is null)
        {
            return;
        }
        var hand = swing.Hand ?? _onIce?.Free ?? Hand.Right;
        if (swung is Swung.StepDown down)
        {
            _along = down.Face.Top;
            _onIce = new OnIce(down.Face, [new InIce(down.Lip, hand)], false);
            return;
        }
        if (swung is Swung.First first)
        {
            if (_falling is not null && first.Stand is { } stand)
            {
                Stand(_falling, stand);
            }
            _onIce = new OnIce(first.Face, [new InIce(first.Along, hand)], first.Poor, !first.Poor, slope.Settings.IceClimb.Swing);
            return;
        }
        var next = (Swung.Next)swung;
        var onIce = _onIce;
        if (onIce is null)
        {
            return;
        }
        // The other hand's pick stays in the ice: on the axe alone there's none.
        InIce[] kept = _gear.Tools < 2 ? [] : [.. onIce.Picks.Where(held => held.Hand != hand)];
        if (kept.Length == 0)
        {
            var sure = Sure(slope);
            var chance = sure > 0 ? slope.Settings.IceClimb.SwingSlip / sure : 1;
            if (moment.Random.Chance(Math.Min(1, chance)))
            {
                Fall(slope, StraightDown, 0, moment.Step);
                return;
            }
        }
        onIce.Picks = [new InIce(next.Along, hand), .. kept];
        onIce.Poor = next.Poor;
        // A pick that bites soundly, they step up under it once it has; on one that bites poorly
        // they stay, to swing again or move on it as they choose (#372).
        onIce.Rising = !next.Poor;
        onIce.Biting = slope.Settings.IceClimb.Swing;
    }

    /// <summary>What a swing does now (<see cref="Swung"/>), or nothing: <see cref="Place"/>'s rules,
    /// all but its chance.</summary>
    private Swung? JudgeSwing(Swing swing, Slope slope)
    {
        // The faces of ice are on the trail: on their feet off it, there's none to swing at.
        var offTheTrail = _falling is null && _onIce is null && !OnTrail;
        if (_gear.Tools <= 0
            || _onLadder is not null
            || _lowering is not null
            || _onLine is not null
            || Down
            || _refitting > 0
            || offTheTrail)
        {
            return null;
        }
        var (terrain, settings) = (slope.Terrain, slope.Settings);
        var pointed = new Point(swing.X, swing.Y);
        var surface = terrain.Nearest(pointed);
        if (Distance(surface, pointed) > settings.IceClimb.Snap)
        {
            return null;
        }
        if (swing.Which == ToolKind.Crampons)
        {
            return StepDown(surface.Along, slope);
        }
        if (slope.FaceFor(surface.Along) is not { } found)
        {
            return null;
        }
        var (falling, onIce) = (_falling, _onIce);
        if (falling is not null)
        {
            // Hanging against the ice, or lying at its foot: near enough to swing a pick into it.
            var body = terrain.Nearest(falling.Body);
            var near = Distance(body, falling.Body) <= settings.AxeReach;
            var still = Hangs(slope) || falling.Grounded;
            if (!near || !still || !Reaches(found, surface, body.Along, body.Y, slope))
            {
                return null;
            }
            var poorly = BitesPoorly(surface, body.Y, slope);
            return new Swung.First(found.Face, surface.Along, poorly, body.Along);
        }
        if (onIce is null && _along == found.Face.Top)
        {
            // On their feet on its lip, they're up it: down it is the crampons', kicked in below them.
            return null;
        }
        var feet = terrain.Point(_along);
        if (!Reaches(found, surface, _along, feet.Y, slope))
        {
            return null;
        }
        var poor = BitesPoorly(surface, feet.Y, slope);
        if (onIce is null)
        {
            return new Swung.First(found.Face, surface.Along, poor, null);
        }
        return found.Face == onIce.Face ? new Swung.Next(surface.Along, poor) : null;
    }

    /// <summary>Whether a climber whose feet are <paramref name="feet"/> along the ground,
    /// <paramref name="height"/> high, reaches a pick's place on a face: their feet on that face or
    /// at its foot, and the place between their shoulder and their full stretch above them, or over
    /// its lip within their stretch.</summary>
    private static bool Reaches((Face Face, bool Over) found, Point place, double feet, double height, Slope slope)
    {
        var (reach, lockOff) = (slope.Settings.IceClimb.Reach, slope.Settings.IceClimb.LockOff);
        var face = found.Face;
        var atFace = face.Holds(feet) || Math.Abs(feet - face.Foot) <= AtFace;
        var rise = place.Y - height;
        var low = found.Over ? 0 : lockOff;
        return atFace && rise >= low - Exact && rise <= reach + Exact;
    }

    /// <summary>Whether a pick swung in at <paramref name="place"/> by a climber whose feet are
    /// <paramref name="height"/> high bites poorly: at full stretch, or into brittle ice.</summary>
    private static bool BitesPoorly(SurfacePoint place, double height, Slope slope) =>
        place.Y - height > slope.Settings.IceClimb.Stretch || slope.OnBrittle(place.Along);

    /// <summary>From a face's lip, down onto it: pointed at the face below their feet, they turn to
    /// face the ice, plant the axe over the lip and step down onto their front points.</summary>
    private Swung.StepDown? StepDown(double pointed, Slope slope)
    {
        if (_falling is not null || _onIce is not null || _lowering is not null)
        {
            return null;
        }
        var face = slope.Faces.Below(_along, AtLip);
        if (face is null || slope.Faces.At(pointed) != face)
        {
            return null;
        }
        var (terrain, settings) = (slope.Terrain, slope.Settings);
        var planted = face.Top + face.Up * settings.IceClimb.OverLip;
        var lip = Math.Min(Math.Max(planted, 0), terrain.Length);
        if (!RopesLet(terrain.Point(face.Top), slope))
        {
            return null;
        }
        return new Swung.StepDown(face, lip);
    }

    /// <summary>
    /// On the ice: a key that points up walks their feet up the face until the pick they hang from
    /// is at their shoulder, and one that points down, down it until their arm is straight; the next
    /// pick, swung in, takes them further. A pick that bit soundly has them step up under it on
    /// their own, with no key, until they hang from it on a bent arm, <c>Pull</c> under it (#372); a
    /// key that points down ends that. A pick planted over the lip takes them up onto the ground at
    /// the top, and the face's foot puts them back on their feet. They go at the ice's speed, a share
    /// of it on the axe alone, as far as their ropes let them, and each metre slips at the ice's
    /// chance: more on the axe alone, and more on a pick that bites poorly. Hanging still on the
    /// tools is work too.
    /// </summary>
    private void ClimbIce(OnIce onIce, Slope slope, Moment moment)
    {
        var (terrain, settings) = (slope.Terrain, slope.Settings);
        var ice = settings.IceClimb;
        var face = onIce.Face;
        _moving = true;
        _exertion = ice.Hang;
        var pushed = Upward;
        var down = Downward;
        if (down)
        {
            onIce.Rising = false;
        }
        // The pick they swung in last bites, and only then do they step up under it on their own.
        var biting = onIce.Biting > 0;
        var step = SimulationClock.StepSeconds;
        onIce.Biting = onIce.Biting > step + Exact ? onIce.Biting - step : 0;
        var up = pushed || (onIce.Rising && !biting);
        var pace = Gait(slope) * _injuries.Grip(settings.Injury);
        if ((!up && !down) || pace <= 0)
        {
            return;
        }
        var hold = terrain.Point(onIce.Hold).Y;
        var over = !face.Holds(onIce.Hold);
        var under = pushed ? ice.LockOff : ice.Pull;
        var limit = up
            ? face.AlongAt(over ? face.TopHeight : hold - under)
            : face.AlongAt(hold - ice.Reach);
        var way = up ? face.Up : face.Up > 0 ? -1 : 1;
        var room = (limit - _along) * way;
        if (room <= Exact)
        {
            // Hanging from it on a bent arm: they've stepped up as far as they go on their own.
            onIce.Rising = false;
            return;
        }
        var twoTools = _gear.Tools >= 2;
        var speed = ice.Speed * pace * _technique * (twoTools ? 1 : ice.OneTool);
        var metres = Math.Min((Travel(slope)?.Climbing(speed) ?? speed) * SimulationClock.StepSeconds, room);
        var next = _along + way * metres;
        if (!MayStep(terrain.Point(next), slope))
        {
            return;
        }
        var ahead = terrain.Ahead(_along, way);
        _along = next;
        _exertion = 1;
        var off = up ? face.Top : face.Foot;
        if (Math.Abs(next - off) <= Exact)
        {
            // Over the lip, or down at the foot: on their feet.
            _along = off;
            _onIce = null;
        }
        var chance = ice.Slip * (twoTools ? 1 : ice.OneToolSlip) * (onIce.Poor ? ice.Poor : 1);
        Stepped(slope, moment, ahead, speed, metres, chance);
    }
}
