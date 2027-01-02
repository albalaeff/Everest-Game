using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Godot;
using static Everest.Kathmandu.Streets;
using Flat = System.Numerics.Vector2;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    private Vector3 Ground(Vector3 point) => point with { Y = _grade.WalkHeight(point) };

    private readonly CityDay _day;
    private readonly StreetWeather _weather;
    private readonly List<(Vector3 Wall, Vector3 Normal, string Sign, bool Open)> _fronts;
    private readonly List<Walker> _near = [];
    private Walker? _vendor, _guest;
    private FruitTray? _tray;
    private int _trades;
    private static readonly Vector3 MarketWay = Ason.DirectionTo(Durbar);
    private static readonly Vector3 MarketSide = MarketWay.Cross(Vector3.Up);
    internal static readonly Vector3 Stall = Ason + MarketWay * 56.64f + MarketSide * 4.42f;
    /// <summary>Mira's tray: its foot, with the goods towards the lane.</summary>
    internal static readonly Transform3D Tray = new(new Basis(Vector3.Up, Mathf.Atan2(-MarketSide.X, -MarketSide.Z)), Stall + MarketSide * .74f + MarketWay * .58f);
    private static readonly Vector3 Vending = Stall + MarketWay * .16f + MarketSide * .074f, Browsing = Valley.Market(55.76f, 4.33f);
    /// <summary>Where Mira and Jo stand and walk, for the carts to keep clear of.</summary>
    internal static readonly Vector3[] Posts = [Vending, .. Enumerable.Range(0, 12).Select(i => Valley.Market(49.64f, 4.33f).Lerp(Browsing, i / 11f))];

    // MarketPeople binds the three trading roles on the short shop run explicitly.
    private Trade Occupation(Vector3 a, Vector3 b, int index)
    {
        if (a.DistanceSquaredTo(Airport) < 40 * 40) return Trade.Passenger;
        if (a.DistanceSquaredTo(Durbar) < 42 * 42 || a.DistanceSquaredTo(Thamel) < 70 * 70)
            return index % 3 == 0 ? Trade.Guide : Trade.Visitor;
        return ((_people.Count + _elsewhere) % 4) switch { 0 => Trade.Runner, 1 => Trade.Visitor, _ => Trade.Neighbour };
    }

    private void Bind(Walker p)
    {
        switch (p.Person.Job)
        {
            case Trade.Vendor:
                _vendor = p;
                _tray = new FruitTray(_root, Ground(Tray.Origin), -MarketSide);
                _tray.Show(_day.Stock);
                p.Body.Position = p.Home = p.Work = Vending;
                p.Facing = MarketSide;
                p.Place = "the market";
                break;
            case Trade.Supplier:
            case Trade.Buyer:
                p.Body.Position = p.Home = p.A;
                p.Work = p.B;
                p.Facing = p.A.DirectionTo(p.B);
                p.Place = "Mira’s stall";
                break;
            case Trade.Passenger:
                p.Place = "the pickup lane";
                break;
            default:
                if (p.A != p.B) Front(p);
                break;
        }
    }

    // Only use a real facade facing this particular piece of pavement. Aim along the
    // safe strip, not at a shop door or through the solid display plinth.
    private void Front(Walker p)
    {
        var direction = p.A.DirectionTo(p.B);
        float length = p.A.DistanceTo(p.B);
        float best = float.MaxValue;
        foreach (var (wall, normal, sign, open) in _fronts)
        {
            if (Math.Abs(direction.Dot(normal)) > .01f) continue;
            float along = (wall - p.A).Dot(direction);
            if (along < .4f || along > length - .4f) continue;
            var point = p.A + direction * along;
            float depth = (point - wall).Dot(normal);
            if (depth is < 1.1f or > 1.3f) continue;
            if (open) p.Awning = point - normal * .12f;
            float score = Math.Abs(along - length * .72f) + (open ? 0 : length);
            if (score >= best) continue;
            best = score;
            p.Work = point;
            p.Facing = -normal;
            p.Place = sign.Length == 0 ? "the storefront" : sign;
        }
    }

    // Leave 12 m between the last visible pixels and admission for the chase camera.
    // Mobile supports material dithering but ignores GeometryInstance3D self-fades.
    private const float OutdoorAdmission = 120, OutdoorReach = OutdoorAdmission - 10;
    private readonly Dictionary<Material, Material> _outdoorMaterials = [];
    private readonly Dictionary<(MeshInstance3D, int), Material?> _originalSurfaces = [];
    private readonly HashSet<Walker> _fadingOutdoors = [];

    private Material OutdoorMaterial(Material source)
    {
        if (_outdoorMaterials.TryGetValue(source, out var material)) return material;
        material = (Material)source.Duplicate();
        if (material is BaseMaterial3D cloth)
        {
            // Godot reverses the fade when min > max. Match the head's distance band.
            cloth.DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelDither;
            cloth.DistanceFadeMinDistance = OutdoorReach - 2;
            cloth.DistanceFadeMaxDistance = OutdoorReach - 24;
        }
        else if (material is ShaderMaterial head && head.GetShaderParameter("native_head").AsBool())
            head.SetShaderParameter("crowd_reach", OutdoorReach);
        return _outdoorMaterials[source] = material;
    }

    // Include the broom alongside the skinned surfaces. Restore the overrides
    // before pooling so the next wearer can have a different job and wardrobe.
    private void OutdoorSurfaces(Walker p, bool active)
    {
        foreach (var part in p.Body.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
        {
            if (part.Mesh is not { } mesh) continue;
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            {
                if (active && part.GetActiveMaterial(i) is { } source)
                {
                    _originalSurfaces[(part, i)] = part.GetSurfaceOverrideMaterial(i);
                    part.SetSurfaceOverrideMaterial(i, OutdoorMaterial(source));
                }
                else if (!active && _originalSurfaces.Remove((part, i), out var original))
                    part.SetSurfaceOverrideMaterial(i, original!);
            }
        }
    }

    // The forecourt has one watcher. Crossing priority is independent of the glance.
    private Vector3? _taxiWindow;

    private void Pedestrians(float dt, Vector3 viewer, Vector3 car)
    {
        _near.Clear();
        _afar.Clear();
        _tick++;
        _seen = viewer;
        foreach (var p in _people)
        {
            float distance = viewer.DistanceSquaredTo(p.Body.Position);
            bool active = distance < (p.Body.Visible ? 73 * 73 : 65 * 65);
            // The few outdoor actors with their own skeletons have no distant
            // batch. Bring them in with their stalls, well before the close crowd.
            bool outdoorRig = p.Shape is null && !Indoors(p) && p != _courier && p.Person.Job != Trade.Keeper;
            if (outdoorRig)
                active = distance < (p.Body.Visible ? 132 * 132 : OutdoorAdmission * OutdoorAdmission);
            if (p.Person.Job == Trade.Keeper)
            {
                active = distance < (p.Body.Visible ? 70 * 70 : 62 * 62)
                    && p.Body.ToLocal(viewer).Z < 3.5f
                    && (p.Room == null || !p.Room.Call("closed").AsBool());
                if (p.Hawks) active = distance < (p.Body.Visible ? 60 * 60 : 54 * 54);
            }
            // Change density on admission only. A visible person must never vanish at noon, nor a hawker pack up before one's eyes.
            if (active && !p.Shown) active = !p.Absent && About(p);
            p.Absent = !active && !p.Shown && distance < Gone * Gone && (p.Absent || !About(p));
            if (active && !p.Body.Visible && p == _sweeper)
            {
                active = !_day.Bandh && _day.Minute >= 330 && _day.Minute < 600;
            }
            // Nobody turns up where a vehicle is just now.
            if (active && !p.Body.Visible && Taken(Streets.Plan(p.Body.Position))) active = false;
            if (p == _courier) active = Courier(dt, viewer);
            // Restore the untouched near materials (including their shadow
            // passes) before reaching the street. Both versions are opaque
            // throughout this band. Remove overrides before returning a rig.
            if (outdoorRig && (!active || distance < 76 * 76) && _fadingOutdoors.Remove(p))
                OutdoorSurfaces(p, false);
            if (active != p.Body.Visible) Show(p, active);
            if (outdoorRig && active && distance > 80 * 80 && _fadingOutdoors.Add(p))
                OutdoorSurfaces(p, true);
            if (active) _near.Add(p);
            else Distant(p, distance, dt);
        }
        // The taxi follows its own clearance envelope, including when off camera.
        bool watch = _curbWalker != null && _rankTaxi != null &&
            _rankTaxi.Call("advance", dt, viewer, viewer == car, _curbWalker.Body, _curbWalker.Back).AsBool();
        // Eye height over the Rank's front right seat (tools/fleet/taxi.py).
        _taxiWindow = watch && _rankTaxi is { } cab && cab.Get("watching").AsBool()
            ? cab.ToGlobal(new Vector3(.335f, 1.15f, .02f)) : null;
        bool headOnHold = watch && _rankTaxi!.Call("is_head_on_holding").AsBool();
        foreach (var p in _near)
        {
            if (p == _courier) continue;
            p.Hands?.Restore();
            Think(p, dt);
            Act(p, dt, watch && p == _curbWalker, headOnHold && p == _curbWalker);
            if (p.Shape is not null)
            {
                Turn(p, dt);
                Attend(p, viewer, dt);
                p.Driver?.Notice(p, p.Shape, viewer, _time, viewer == car);
                Manner(p, dt);
                continue;
            }
            Shift(p);
            if (p.Standing) p.Expression!.Breathe(_time);
            MarketAction(p, viewer, dt);
            if (p.Standing && p.Person.Job == Trade.Keeper)
            {
                var customer = p.Body.ToLocal(viewer);
                bool serving = customer.Z is < -.55f and > -4.7f && Math.Abs(customer.X) < 3.2f;
                p.Attention = Mathf.MoveToward(p.Attention, serving ? 1 : 0, dt * 1.65f);
                p.Expression!.Attend(_time, customer, p.Attention);
            }
            bool speaking = p.Chat > 0 && p.Telling;
            p.Expression!.Converse(dt, p.Pass, p.Body.Position.DistanceSquaredTo(viewer),
                speaking, p.Chat > 0 && !speaking || p.Pass is { Heeds: true }, p.Seller);
        }
        if (_birds.Loft is not { } loft) return;
        loft.Walkers.Clear();
        loft.Walkers.Add(viewer);
        loft.Standing.Clear();
        foreach (var (at, walks) in Visitors.About(StupaPigeons.Near)) (walks ? loft.Walkers : loft.Standing).Add(at);
    }

    private bool Taken(Flat at)
    {
        foreach (var v in _traffic.Near(at, 8))
            if (v.Active && v.Box.Holds(at, .5f)) return true;
        return false;
    }

    private void Think(Walker p, float dt)
    {
        if (_shopping.ContainsKey(p) || p.Body.Visible && (_tick + p.Person.Id) % 8 == 0 && ConsiderShop(p)) return;
        p.Chat = Math.Max(0, p.Chat - dt);
        if (p.Chat <= 0) (p.With, p.Telling) = (null, false);
        p.Cooldown = Math.Max(0, p.Cooldown - dt);
        p.Think -= dt;
        if (p.Think > 0) return;
        p.Think = .34f + .023f * (p.Person.Id % 9);
        if (p.Person.Plan(_day)) Start(p);
        bool sheltered = p.Sheltering;
        Cover(p);
        // A queue at the awning is not a blockage on the original route.
        if (sheltered != p.Sheltering)
        {
            p.Wait = 0;
            p.Rest = 0;
        }
        if (p.Cooldown <= 0 && p.Chat <= 0 && !p.Sheltering && p.Body.Visible) Meet(p);
    }

    private void Start(Walker p)
    {
        if (p == _guest || p == _vendor) _guest = null;
        p.Leaving = false;
        p.Stops = 0;
        p.Nook = null;
        p.WaitingLook = Vector3.Zero;
        p.Depart = p.Wait = p.Rest = 0;
        p.Pickup = p == _curbWalker && p.Person.Goal == Errand.Queue;
        p.Back = false;
        p.Target = p.Person.Goal switch
        {
            Errand.Home or Errand.Close => p.Home,
            Errand.Meet or Errand.Rest or Errand.Eat => p.A.Lerp(p.B, .35f),
            _ => p.Work
        };
        p.NextStop = p.Home;
    }

    private readonly StupaPigeons _birds;

    private static void FaceToward(Walker p, Vector3 direction, float dt)
    {
        if (p.Person.Job == Trade.Vendor) return;
        // Nowhere in particular: a turn already begun comes to rest.
        if (direction.LengthSquared() < .001f) direction = Vector3.Forward.Rotated(Vector3.Up, p.Body.Rotation.Y + p.Swing * .12f);
        float yaw = Mathf.Atan2(-direction.X, -direction.Z);
        if (p.Shape is not null) { p.Toward = yaw; return; }
        float current = p.Body.Rotation.Y;
        float turn = Mathf.AngleDifference(current, yaw);
        float limit = p.InHall ? dt * 3.2f : p.Stops > 0 ? dt * 4.5f : Mathf.Pi;
        p.Body.Rotation = Vector3.Up * (current + Mathf.Clamp(turn * Math.Min(1, dt * 6), -limit, limit));
    }

    private void Stand(Walker p, float dt, Vector3? look, bool coast = true)
    {
        // The last step is walked to its end.
        if (coast && p.Shape is not null && !p.Standing && p.Speed > .08f && Coast(p, dt)) return;
        p.Speed = p.Aside = p.Dodge = 0;
        p.Past = null;
        p.Body.Velocity = p.Going = Vector3.Zero;
        if (p.Nook is { } nook) Sidle(p, nook, dt);
        if (look is { } way) FaceToward(p, way, dt);
        if (p.Standing) return;
        p.Standing = true;
        p.Motion?.Seek(p.Cycle + 1d / 30, true);
    }

    private bool Coast(Walker p, float dt)
    {
        p.Speed = Mathf.MoveToward(p.Speed, 0, dt * 2.7f);
        var way = -p.Body.Basis.Z;
        if (p.Body.Visible && p.Body.TestMove(p.Body.Transform, way * .12f)) return false;
        Carried(p);
        var step = Beside(p, way * p.Speed * dt);
        p.Body.Position = Ground(p.Body.Position + step);
        p.Going = step / dt;
        Stride(p, step.Length(), backing: false, covered: false);
        return true;
    }

    private void Act(Walker p, float dt, bool watch, bool headOnHold = false)
    {
        if (_shopping.TryGetValue(p, out var visit)) { visit.Step(this, p, dt); return; }
        if (p.Over is { } over && over.Step(this, p, dt)) return;
        if (!watch && p.Chat > 0 && p.Hears)
        {
            Stand(p, dt, Listening(p));
            return;
        }
        if (watch || p.Chat > 0)
        {
            var look = watch ? (_taxiWindow ?? p.Here) - p.Here : (p.With?.Here ?? p.Look) - p.Here;
            Stand(p, dt, look, coast: !headOnHold);
            return;
        }
        // A brief check back before setting out, once per visit to the city.
        // The scene clock freezes with the map and never resets on readmission.
        if (p.Person.Goal == Errand.Queue && _pickupWalks.TryGetValue(p, out var walk) && _time < walk.Delay)
        {
            Stand(p, dt, walk.LookBack - p.Here);
            return;
        }
        if (p.Depart > 0 && !p.Sheltering)
        {
            p.Depart -= dt;
            if (p.Depart <= 0)
            {
                p.Leaving = true;
                p.Target = p.NextStop;
                p.Wait = 0;
                p.Nook = null;
            }
        }
        if (!p.Person.Travelling && !p.Sheltering && !p.Leaving)
        {
            Stand(p, dt, p.Stops > 0 ? p.WaitingLook : p.Facing);
            return;
        }
        var end = p.Sheltering ? p.Awning : p.Target;
        var delta = end - p.Body.Position;
        delta.Y = 0;
        // A step to the side of it, up to the window, is still there.
        if (delta.LengthSquared() > (p.Nook is null ? .0225f : 1.4f))
        {
            Walk(p, dt, delta);
            return;
        }
        if (p.Leaving && !p.Sheltering)
        {
            PauseAtStop(p);
            Stand(p, dt, p.Stops > 0 ? p.WaitingLook : p.B - p.A);
            return;
        }
        Stand(p, dt, p.Facing);
        if (p.Person.Travelling && !p.Sheltering) Arrive(p, dt);
    }

    private void Walk(Walker p, float dt, Vector3 delta)
    {
        var body = p.Body;
        bool near = body.Visible;
        p.Nook = null;
        if (near) Carried(p);
        var heading = Lane(p, delta, delta.Normalized());
        p.Held = Math.Max(0, p.Held - dt);
        if (!near) (p.Dodge, p.Slow, p.Past) = (0, 1, null);
        else if (!p.InHall && (_tick + p.Person.Id) % 4 == 0) Round(p, heading);
        var left = LeftOf(heading);
        FaceToward(p, p.Shape is null ? heading : heading + left * (p.Aside * .5f), dt);
        float pace = p.InHall ? .85f + .07f * (p.Person.Id % 5) : 1.23f + .04f * (p.Person.Id % 5);
        if (p.Person.Goal == Errand.Queue && _pickupWalks.TryGetValue(p, out var walk))
            pace = p.Target.IsEqualApprox(p.Work) ? walk.Pace : walk.Pace * .87f;
        bool covered = p.FloorTrim > 0 || p.Sheltering && delta.LengthSquared() < 1
            || near && _day.Rain > 0 && StreetWeather.CoverAt(body.Position + Vector3.Up) > .65f;
        if (!covered && _day.Rain > 0)
        {
            // Some visitors hurry toward the eaves. The same cornering, crowd,
            // surface and approach limits below still own the actual stride.
            if (p.Person.Job is Trade.Visitor or Trade.Neighbour && p.Person.Id % 4 != 0)
                pace *= 1 + (.10f + .03f * (p.Person.Id % 4)) * Mathf.SmoothStep(.42f, .94f, _day.Rain);
            var surface = RoadSurface.At(body.Position);
            pace *= 1 - _day.Rain * Math.Clamp(.84f - surface.Grip(_day.Rain), 0, .45f) * .45f;
        }
        // Keep the walk in phase with distance and the turn in phase with the feet.
        var ahead = -body.Basis.Z;
        float alignment = Math.Max(0, ahead.Dot(heading));
        float approach = Math.Min(pace, .28f + delta.Length() * 1.8f) * p.Slow;
        p.Aside = Mathf.MoveToward(p.Aside, p.Dodge, dt * 1.6f);
        // Up against a tree already, the first step is the one to the side.
        if (p.Stuck > .1f && p.Dodge != 0 && Math.Abs(p.Aside) < .06f) p.Aside = Math.Sign(p.Dodge) * .06f;
        var aside = left * p.Aside;
        if (p.Pass is { About: true } q)
        {
            q.Errand = Crowds.Passage.Plan(heading * approach);
            approach *= q.Pace;
            aside += new Vector3(q.Drift.X, 0, q.Drift.Y);
        }
        // Never carry speed backwards into a turn when the destination changes: a figure walks on the way it still faces.
        bool shaped = p.Shape is not null;
        p.Speed = alignment <= 0 && !shaped ? 0 : Mathf.MoveToward(p.Speed, approach * alignment, dt * 3);
        var way = shaped ? ahead.Lerp(heading, Mathf.SmoothStep(.1f, .75f, alignment)).Normalized() : heading;
        var start = body.Position;
        var velocity = way * p.Speed + aside;
        bool blocked = near && body.TestMove(body.Transform, (velocity.LengthSquared() > .01f ? velocity.Normalized() : heading) * .26f);
        // Straight on is shut, but there is a way round.
        if (blocked && aside.LengthSquared() > .0025f && !body.TestMove(body.Transform, aside.Normalized() * .09f))
            (blocked, velocity, p.Speed) = (false, aside, Mathf.MoveToward(p.Speed, 0, dt * 6));
        if (!blocked)
        {
            velocity = Beside(p, velocity * dt) / dt;
            if (near)
            {
                body.Velocity = velocity;
                body.MoveAndSlide();
                // A dog that gets up beside them shoves them off, but not all in one tick.
                body.Position = Ground(start + (body.Position - start).LimitLength((velocity.Length() + 1) * dt));
            }
            else body.Position = Ground(body.Position + velocity * dt);
        }
        else if (p.Stuck > .15f) Part(p, dt);
        float step = start.DistanceTo(body.Position);
        p.Going = (body.Position - start) with { Y = 0 } / dt;
        p.Stuck = alignment > .5f && step < dt * .12f ? p.Stuck + dt : Math.Max(0, p.Stuck - 2 * dt);
        if (blocked || p.Speed > .25f && step < dt * .05f)
        {
            // Turned already in this step.
            Stand(p, dt, null);
            p.Wait += dt;
            if (p.Wait > 5 && !p.Sheltering)
            {
                // Keep a completed trade intact when the player blocks the return path.
                if (p.Leaving && p.Person.Job == Trade.Buyer) p.Wait = 0;
                else if (p.Leaving && p.Person.BetweenVisits) PauseAtStop(p, blocked: true);
                else
                {
                    p.Person.Finish(_day, false);
                    p.Leaving = false;
                }
            }
            return;
        }
        if (step <= .00001f) return;
        Stride(p, step, backing: false, covered);
    }

    private void Stride(Walker p, float step, bool backing, bool covered)
    {
        p.Wait = 0;
        // Release the additive standing pose before the next stride owns those bones.
        if (p.Standing) p.Expression?.Release();
        p.Standing = false;
        bool foot;
        if (p.Shape is { } s)
        {
            p.Stride += step;
            s.Speed += (p.Speed - s.Speed) * .15f;
            if (s.Speed > .12f) s.Begin(Asan.Clip.Walk);
            if (!Asan.Acting.Gait(s.Clip)) return;
            foot = s.Cover(backing ? -step : step);
        }
        else
        {
            double cycleLength = p.Style % 2 == 0 ? 1.60 : 1.50;
            int previous = (int)(2 * p.Stride / cycleLength);
            p.Stride += step;
            double phase = p.Stride / cycleLength % 1;
            p.Motion!.Seek(p.Cycle * (backing ? 1 - phase : phase), true);
            foot = (int)(2 * p.Stride / cycleLength) != previous;
        }
        if (foot && p.Body.Visible)
            Contacts.Foot(p.Body.Position, p.FloorTrim > 0 || covered && _shopping.ContainsKey(p), covered ? 0 : _day.Rain, player: false, speed: p.Speed);
    }


    private void Arrive(Walker p, float dt)
    {
        if (p.Rest == 0 && !p.Pickup) StandAside(p, AtWindow(p) ? .56f : .5f);
        p.Rest += dt;
        if (p.Rest < (p.InHall ? .7f : p.Pickup ? 1.1f : 2.1f + p.Person.Id % 4 * .42f)) return;
        if (p.Pickup)
        {
            // Check the approaching cab once, then walk to the north pickup point.
            p.Pickup = false;
            p.Back = true;
            p.Target = p.A;
            p.Rest = 0;
            return;
        }
        if (p.Person.Goal is Errand.Buy or Errand.Deliver)
        {
            Exchange(p);
            return;
        }
        p.Person.Finish(_day, true);
        PauseAtStop(p);
    }
}
