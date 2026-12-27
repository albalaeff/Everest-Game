using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Traffic;
using Everest.Kathmandu.Police;
using Godot;
using Flat = System.Numerics.Vector2;

namespace Everest.Kathmandu;

/// <summary>The city's traffic as it is seen: each vehicle of <see cref="CityTraffic"/> has its body here, with
/// wheels on the road, lamps, people aboard and an engine. What it does next is decided there.</summary>
internal sealed partial class StreetLife
{
    private const int Fleet = 420;
    /// <summary>Drawn as far as the streets run. Nothing joins or leaves the traffic nearer than this.</summary>
    private const float Sight = CityTraffic.Unseen - 5;

    private sealed class Motor(Vehicle self, AnimatableBody3D body, CollisionShape3D solid, FleetCar visual)
    {
        private readonly Transform3D _upright = solid.Transform;
        private float _leant;
        internal readonly Vehicle Self = self;
        internal readonly AnimatableBody3D Body = body;
        internal readonly FleetCar Visual = visual;
        internal FleetKind Kind => Visual.Kind;
        internal readonly TrafficMotion Motion = new(visual);
        internal bool Out;
        internal float Lean, Heading, Travelled;

        /// <summary>What can be bumped into stays upright over the wheels when the bike leans.</summary>
        internal void Upright()
        {
            if (MathF.Abs(Lean - _leant) < .02f) return;
            _leant = Lean;
            solid.Transform = new Transform3D(new Basis(Vector3.Back, -Lean), Vector3.Zero) * _upright;
        }
    }

    private readonly List<Motor> _motors = [];
    private readonly CityTraffic _traffic;
    private readonly List<TrafficPolice> _police = [];
    private readonly Herd _herd;
    private float _owed;
    private Flat _viewerWas, _carWas;

    /// <summary>The player's own car, for the others to keep clear of.</summary>
    internal Node3D? Hero { get; set; }
    /// <summary>Someone is at the driver's door of the 4×4, or about to open it: the traffic leaves room for both.</summary>
    internal bool DoorInUse { get; set; }
    /// <summary>The rules behind what is seen, for the overlay and the checks.</summary>
    internal CityTraffic City => _traffic;
    /// <summary>The dogs and cows.</summary>
    internal Herd Animals => _herd;
    internal IEnumerable<(Vehicle Self, AnimatableBody3D Body)> Rolling => _motors.Select(m => (m.Self, m.Body));
    internal int Afoot => _near.Count;
    /// <summary>Milliseconds one step of the traffic takes, lately.</summary>
    internal float Cost { get; private set; }
    /// <summary>Everything in the streets that can have people in it, the airport's waiting row last.</summary>
    internal IEnumerable<FleetCar> Vehicles => _motors.Select(m => m.Visual).Concat(_rank.Select(r => r.Visual));
    /// <summary>Whether drivers have their lamps on.</summary>
    internal static bool Dipped(CityDay day) => day.Daylight < .45f || day.Rain > .32f;
    /// <summary>For pictures: the nth nearest of a kind on the move, or held up with a "!" after it. Also "Cow", "Dog",
    /// "Police", "Barrow" and "Roadworks", "Pilgrim" by the prayer wheels, and "Crossing" for somebody on their way over.</summary>
    internal Node3D? Passing(string kind, int nth, Vector3 near)
    {
        bool still = kind.EndsWith('!');
        var found = kind switch
        {
            "Police" => _police.Select(p => p.Figure),
            "Barrow" or "Roadworks" => _kerbs.Bodies.Where(b => b.Name.ToString().StartsWith(kind, StringComparison.Ordinal)),
            "Pilgrim" => _people.Where(p => p.ByWall && p.Body.Visible && p.Speed > .5f).Select(p => (Node3D)p.Body),
            "Crossing" => _people.Where(p => p.Over is { Crossing: true } && p.Speed > .5f).Select(p => (Node3D)p.Body),
            _ when kind.StartsWith("Cow", StringComparison.Ordinal) || kind.StartsWith("Dog", StringComparison.Ordinal) => _herd.Seen(kind),
            _ => _motors.Where(m => m.Kind.Name == kind.TrimEnd('!') && m.Out && (still ? m.Self.Speed < .1f && m.Self.Dwell <= 0 && m.Self.Cause != Cause.None : m.Self.Speed > (m.Kind.Pedalled ? 1 : 3))).Select(m => (Node3D)m.Body)
        };
        return found.OrderBy(b => b.GlobalPosition.DistanceSquaredTo(near)).Skip(nth).FirstOrDefault();
    }

    /// <summary>Where the street is that this policeman is about to stop, or to call on.</summary>
    internal float? Signal(Node3D officer, Gesture sign) => _police.Find(p => p.Figure == officer)?.Showing(sign);

    private static Vector3 Lift(Flat p) => new(p.X, 0, p.Y);

    private CityTraffic Traffic()
    {
        var map = Streets.TrafficMap();
        _kerbs = new Kerbside(_root, _fleet, _grade, _fruit, Streets.Roadside(map));
        var city = new CityTraffic(map, _day, Fleet, Streets.Busy, Streets.Terminals.Select(Streets.Plan));
        city.Settle(9, 22, Streets.Grazing);
        city.Fill();
        return city;
    }

    private void Post()
    {
        foreach (var node in _traffic.Map.Crossroads)
            if (node.Officer != null) _police.Add(new(_root, node, _fleet, _grade));
    }

    private void Join(Vehicle v)
    {
        var kind = _fleet.Kind(v.Machine.Name);
        var car = new AnimatableBody3D { CollisionMask = 0, CollisionLayer = 0, SyncToPhysics = false, Visible = false };
        _root.AddChild(car);
        var solid = kind.Solid(kind.Bike ? 1.6f : 0);
        car.AddChild(solid);
        var motor = new Motor(v, car, solid, _fleet.Fit(car, kind, v.Index));
        _motors.Add(motor);
        Show(motor, v.Active);
        if (v.Active) Place(motor, 0);
    }

    // Somewhere out of sight one of them has parked for the day, or set off.
    private static void Show(Motor m, bool active)
    {
        m.Out = active;
        m.Body.CollisionLayer = active ? 8u : 0;
        if (active) return;
        m.Body.Visible = false;
        m.Body.Position = Vector3.Down * 80;
    }

    private void Place(Motor m, float dt)
    {
        var v = m.Self;
        var pose = _grade.AxlePose(Lift(v.Front), Lift(v.Rear), m.Kind.Track);
        pose.Origin -= pose.Basis.Z * m.Kind.Middle;
        float speed = Flat.Dot(v.Velocity, v.Heading), heading = MathF.Atan2(-pose.Basis.Z.X, -pose.Basis.Z.Z);
        if (m.Kind.Bike && dt > 0)
        {
            // Lean until weight and bend are in balance, or on to the foot that is down.
            float turn = Mathf.AngleDifference(m.Heading, heading) / dt;
            float lean = v.Speed < .2f ? m.Kind.Pedalled ? .1f : .045f : Mathf.Clamp(MathF.Atan(speed * turn / 9.81f), -.55f, .55f);
            m.Lean = Mathf.Lerp(m.Lean, lean, 1 - MathF.Exp(-6 * dt));
            pose.Basis *= new Basis(Vector3.Back, m.Lean);
            m.Upright();
        }
        m.Heading = heading;
        m.Travelled += speed * dt;
        m.Body.Transform = pose;
        m.Motion.Step(pose, speed, dt, m.Body.Visible, _grade);
    }

    // Whoever is on the road without a number plate, for the drivers to see.
    private void Bystanders(float dt, Vector3 viewer, Vector3 car)
    {
        _traffic.Passers.Clear();
        Flat me = Streets.Plan(viewer), hero = Streets.Plan(car);
        Flat Moved(Flat now, Flat was) => dt > 0 && Flat.DistanceSquared(now, was) < 9 ? (now - was) / dt : default;
        var basis = Hero?.Basis ?? Basis.Identity;
        var ahead = Flat.Normalize(new(-basis.Z.X, -basis.Z.Z));
        // Its model's middle is a little behind the origin of its body.
        const float half = 1.02f, room = 1.25f;
        _traffic.Passers.Add(new(PasserKind.Car, new(hero, ahead, 2.32f, half), Moved(hero, _carWas)));
        if (DoorInUse) _traffic.Passers.Add(new(PasserKind.Door, new(hero + new Flat(-ahead.Y, ahead.X) * (half + room / 2), ahead, 1.6f, room / 2), default));
        if (viewer.DistanceSquaredTo(car) > .25f)
        {
            var going = Moved(me, _viewerWas);
            _traffic.Passers.Add(new(PasserKind.Player, new(me, going.LengthSquared() > .04f ? Flat.Normalize(going) : Flat.UnitX, .3f, .3f), going));
        }
        (_viewerWas, _carWas) = (me, hero);
        foreach (var p in _near)
        {
            if (p.Over is { Crossing: true } || p.InHall || p.Hawks) continue;
            var f = -p.Body.Basis.Z;
            _traffic.Passers.Add(new(PasserKind.Person, new(Streets.Plan(p.Body.Position), Flat.Normalize(new(f.X, f.Z)), .24f, .3f),
                p.Standing ? default : new Flat(f.X, f.Z) * p.Speed));
        }
    }

    private void Drive(float dt, Vector3 viewer, Vector3 car, bool dipped)
    {
        _owed = Math.Min(_owed + dt, 5 * CityTraffic.Tick);
        while (_owed > CityTraffic.Tick * .999f)
        {
            _owed -= CityTraffic.Tick;
            Bystanders(CityTraffic.Tick, viewer, car);
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            _traffic.Step(Streets.Plan(viewer));
            Cost += .05f * ((float)System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds - Cost);
            foreach (var honk in _traffic.Honks) _horns.Sound(honk, Lift(honk.From.Front) + Vector3.Up * (_grade.Height(Lift(honk.From.Front)) + 1), viewer);
            foreach (var m in _motors)
            {
                bool fresh = m.Out != m.Self.Active;
                if (fresh) Show(m, m.Self.Active);
                if (!m.Out) continue;
                m.Body.Visible = Flat.DistanceSquared(m.Self.Front, _traffic.Viewer) < Sight * Sight;
                // From where it set off, not from where it last parked.
                Place(m, fresh ? 0 : CityTraffic.Tick);
            }
        }
        foreach (var police in _police) police.Update(dt, _time, viewer, Dipped(_day));
        _herd.Step(dt, viewer, viewer.DistanceSquaredTo(car) > .25f);
        _trafficAudio.Begin();
        foreach (var m in _motors)
        {
            if (!m.Out || !m.Body.Visible) continue;
            var v = m.Self;
            float distance = m.Body.Position.DistanceSquaredTo(viewer);
            if (distance < 22 * 22 && v.Speed > 1.4f)
            {
                var basis = m.Body.Basis;
                foreach (var wheel in m.Visual.Wheels)
                {
                    var point = wheel.GlobalPosition - basis.Y * m.Kind.Radius;
                    Contacts.Tyre(point, -basis.Z * v.Speed, basis.X * Math.Sign(wheel.Position.X),
                        RoadSurface.At(point), _day.Rain, dt);
                }
            }
            // A foot stays on the brake while it waits.
            bool braking = m.Motion.Braking || v.Speed < .15f && v.Cause != Cause.None && v.Dwell <= 0 && !m.Kind.Bike;
            if (dipped) _fleet.Lights.Add(m.Kind, m.Body.Transform, _grade, braking);
            m.Visual.Work(dt, v.Speed, v.Speed < .12f);
            m.Visual.Update(distance, braking, Signal(m), dipped, m.Travelled);
            _trafficAudio.Offer(m.Body, m.Kind, distance, v.Speed, braking);
        }
        _fleet.FlushProxies();
        _trafficAudio.End(dt, _trafficAttenuationDb);
        _horns.Listen(_trafficAttenuationDb);
        PoliceWhistle.Muffled = _trafficAttenuationDb;
        _horns.Step(dt);
    }

    // Most drivers signal a turn before they make it, and when they pull in to the kerb.
    private float Signal(Motor m)
    {
        var v = m.Self;
        if (v.Driver.Patience < .3f || (_time + v.Index * .137f) % .72f > .36f) return 0;
        if (v.Dwell > 0 || v.Cause == Cause.Kerb) return -1;
        var turn = v.Pass?.Turn ?? (v.Next is { } next && v.Way.End - v.S < 28 ? v.Way.To.To(v.Way, next) : null);
        return turn is { Left: true } ? -1 : turn is { Right: true } ? 1 : 0;
    }
}
