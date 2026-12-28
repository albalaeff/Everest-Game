using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Everest.Kathmandu.Streets;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>What squeezes through the crowd on wheels: motorbikes, bicycles, a rickshaw, and the handcarts, whose men
/// have work of their own (Haulers.cs).</summary>
internal sealed partial class Crowd
{
    private sealed class Ride
    {
        internal string Kind = "";
        internal Node3D Body = null!;
        internal readonly List<(Node3D Wheel, float Radius)> Wheels = [];
        internal Node3D? Crank;
        /// <summary>A motorbike is one of the city's own.</summary>
        internal FleetCar? Bike;
        /// <summary>What the player walks into, while they are near.</summary>
        internal AnimatableBody3D? Solid;
        internal float Turned, Covered;
        internal Soul Rider = null!;
        internal Vector3 At, Way = Vector3.Forward, Aim, Seat;
        internal float Long, Wide, Speed, Top, Yaw, Wait, Gone, Lean, Honk;
        internal int Goal = -1, Tick;
        internal bool Hidden, Held;
        /// <summary>The cart man whose this is.</summary>
        internal Haul? Haul;
        /// <summary>How far ahead of <see cref="At"/> the middle of it is.</summary>
        internal float Fore;
        internal Vector3 Middle => At + Way * Fore;
    }

    private readonly List<Ride> _rides = [];
    private Vector3 _car, _carVelocity;
    private bool _carMoving;

    private void Wheels(CityFleet fleet)
    {
        foreach (var (kind, top) in new[] { ("Moto", 2.4f), ("Bicycle", 1.8f), ("Rickshaw", 1.3f) })
        {
            var ride = new Ride { Kind = kind, Top = top, Body = new Node3D { Name = "Asan" + kind + _rides.Count } };
            _root.AddChild(ride.Body);
            (ride.Long, ride.Wide) = kind switch { "Rickshaw" => (1.4f, .72f), "Bicycle" => (.9f, .32f), _ => (1, .4f) };
            if (kind == "Moto") ride.Bike = fleet.Fit(ride.Body, fleet.Kind(kind), 11, alone: true);
            else
            {
                var model = GD.Load<PackedScene>($"res://vehicles/{kind}.glb").Instantiate<Node3D>();
                ride.Body.AddChild(model);
                foreach (var name in new[] { "WheelF", "WheelR", "WheelLR", "WheelRR" })
                    if (model.FindChild(name, true, false) is Node3D wheel) ride.Wheels.Add((wheel, wheel.Position.Y));
                ride.Crank = model.FindChild("Crank", true, false) as Node3D;
                foreach (var part in model.FindChildren("*", "MeshInstance3D", true, false))
                {
                    var mesh = (MeshInstance3D)part;
                    // The one-piece model stands in beyond the reach of spokes and spinning wheels.
                    if (mesh.Name == "Distance") mesh.VisibilityRangeBegin = 22;
                    else mesh.VisibilityRangeEnd = 22;
                }
            }
            // Narrower than the bars are wide: an elbow gives there.
            var solid = ride.Solid = new AnimatableBody3D { CollisionLayer = 0, CollisionMask = 0, SyncToPhysics = false };
            solid.AddChild(new CollisionShape3D { Position = new(0, .65f, 0), Shape = new BoxShape3D { Size = new((ride.Wide - .06f) * 2, 1.3f, ride.Long * 2) } });
            ride.Body.AddChild(solid);
            var rider = Add(Pick(r => (r & Role.Rider) != 0), Vector3.Zero, 0);
            rider.Size = 1;
            rider.Laden = false;
            rider.Ride = ride;
            ride.Rider = rider;
            Play(rider, kind is "Bicycle" or "Rickshaw" ? Clip.Pedal : Clip.Ride, true);
            _rides.Add(ride);
        }
        Handcarts();
    }

    private void Roll(float dt, Vector3 car, float carSpeed, bool driving)
    {
        _carVelocity = _carVelocity.Lerp((car - _car) / Max(dt, .001f), .3f);
        _car = car;
        _carMoving = car.DistanceSquaredTo(Ason) < 90 * 90;
        if (carSpeed < .3f && !driving) _carVelocity = Vector3.Zero;
        foreach (var r in _rides)
            if (r.Haul is { } haul) Work(haul, dt);
            else Steer(r, dt);
    }

    /// <summary>Bends the way somebody on wheels wants to go to the left of the lane and round what stands in it, and
    /// says how many metres are clear in front of them. They go <paramref name="way"/> from a point, with so much of them
    /// ahead of it.</summary>
    private float Clear(Ride r, Vector3 from, Vector3 way, float front, ref Vector3 want)
    {
        // Keep left where there is room for two.
        var left = P(want.Z, -want.X);
        if (r.Haul is not { Line: { X: not 0 } } && _ways!.Room(from + left * .9f) > r.Wide + .5f) want = (want + left * .16f).Normalized();
        var side = P(-way.Z, way.X);
        float gap = 9;
        void Block(Vector3 at, float wide)
        {
            var d = at - from;
            float ahead = d.Dot(way) - front, off = d.Dot(side);
            // Somebody at a cart man's elbow isn't in his way.
            if (ahead > -front && Abs(off) < (r.Haul is null ? r.Wide + (ahead > 0 ? wide : .1f) : ahead > 0 ? .25f + wide : .25f)) gap = Min(gap, ahead);
        }
        var (kx, kz) = Key(from + way * (front + .8f));
        for (int x = kx - 2; x <= kx + 2; x++)
            for (int z = kz - 2; z <= kz + 2; z++)
                if (_near.TryGetValue((x, z), out var list)) foreach (var s in list) if (s != r.Rider) Block(s.Here, .2f);
        float people = gap;
        Block(_player, .3f);
        r.Held = gap < people;
        // Round the player who goes on standing there, where there is more room beside them.
        var you = (_player - from) with { Y = 0 };
        float before = you.Dot(way) - front, across = you.Dot(side), need = r.Wide + .45f;
        if (r.Haul is null && r.Wait > 1.2f && before is > -1 and < 1.5f && Abs(across) < need)
            want = (want + side * (across + (_ways!.Room(_player + side * need) < _ways.Room(_player - side * need) ? -need : need)) * .8f).Normalized();
        if (_carMoving) Block(_car, 1.6f);
        foreach (var o in _rides)
        {
            if (o == r || o.Hidden) continue;
            if (o.Haul is { Parked: true })
            {
                Pass(r, o, ref want, ref gap);
                continue;
            }
            var d = (o.Middle - from) with { Y = 0 };
            float reach = d.Length(), near = Max(6, front + o.Long + 2.5f);
            if (reach > near || reach < .01f) continue;
            // Two that meet: each bears left, and the later one in the list waits.
            if (d.Dot(way) > 0 && Abs(d.Dot(side)) < r.Wide + o.Wide + .25f)
            {
                want = (want + left * .5f * (1 - reach / near)).Normalized();
                if (o.Way.Dot(way) > .2f || _rides.IndexOf(o) < _rides.IndexOf(r)) Block(o.Middle - way * Abs(o.Way.Dot(way)) * (o.Long - .9f), o.Wide + .1f);
            }
        }
        return gap;
    }

    // Round a cart that stands unloading: past it on whichever side is wider, well before getting there.
    private void Pass(Ride r, Ride parked, ref Vector3 want, ref float gap)
    {
        var d = (parked.Middle - r.Middle) with { Y = 0 };
        float reach = d.Length();
        if (reach > parked.Long + r.Long + 4 || d.Dot(want) < -parked.Long) return;
        var across = P(-parked.Way.Z, parked.Way.X);
        // The work goes on at the one side of it, so the other is the way by.
        float side = parked.Haul!.Round.Side == 0 ? 1 : -1, need = parked.Wide + r.Wide + .35f;
        float off = -d.Dot(across) * side, along = Abs(d.Dot(parked.Way)), tight = parked.Wide + r.Wide + .06f;
        if (off > need || along > parked.Long + r.Long + 3.5f) return;
        want = (want + across * side * Mathf.Clamp((need - off) * 1.3f, 0, 1.6f)).Normalized();
        if (along < parked.Long + r.Long + .5f && off < tight) gap = Min(gap, Max(.3f, along - parked.Long - r.Long));
    }

    private void Steer(Ride r, float dt)
    {
        if (r.Hidden)
        {
            if ((r.Gone -= dt) > 0) return;
            var gate = Ason + Ways.Gates[_random.Next(6)];
            if (gate.DistanceSquaredTo(_player) < 26 * 26) { r.Gone = 1; return; }
            (r.Hidden, r.At, r.Goal, r.Speed) = (false, gate, -1, 0);
            r.Rider.Away = false;
        }
        if (r.Goal < 0)
        {
            do r.Goal = _random.Next(6); while ((Ason + Ways.Gates[r.Goal]).DistanceSquaredTo(r.At) < 20 * 20);
            r.Aim = _ways!.Down(_riding!.Result[r.Goal], r.At, 6);
            var way = (r.Aim - r.At) with { Y = 0 };
            if (way.LengthSquared() > .01f) r.Yaw = Atan2(way.X, way.Z);
        }
        var goal = Ason + Ways.Gates[r.Goal];
        if (goal.DistanceSquaredTo(r.At with { Y = goal.Y }) < 9)
        {
            if (_player.DistanceSquaredTo(r.At) > 22 * 22)
            {
                (r.Hidden, r.Gone, r.Body.Visible, r.Rider.Away) = (true, 3 + _random.NextSingle() * 9, false, true);
                r.Solid!.CollisionLayer = 0;
                return;
            }
            r.Goal = -1;
            return;
        }
        if (++r.Tick % 6 == 0) r.Aim = _ways!.Down(_riding!.Result[r.Goal], r.At, 7);
        var want = ((r.Aim - r.At) with { Y = 0 }).Normalized();
        r.Way = P(Sin(r.Yaw), Cos(r.Yaw));
        float gap = Clear(r, r.At, r.Way, r.Long, ref want);
        float yaw = Atan2(want.X, want.Z), off = Mathf.AngleDifference(r.Yaw, yaw);
        float top = r.Top * Mathf.Clamp(1.25f - Abs(off) * .9f, .25f, 1) * Mathf.Clamp((gap - .25f) * .75f, 0, 1);
        r.Wait = top < .15f ? r.Wait + dt : Max(0, r.Wait - dt);
        // Whoever has waited long enough edges on through, but not over the player's feet.
        if (r.Held ? r.Wait > 1.5f && gap > .2f : r.Wait > 5) top = Max(top, .4f);
        r.Speed = Mathf.MoveToward(r.Speed, top, dt * (top < r.Speed ? 3.4f : 1.1f));
        float turn = Mathf.Clamp(off * 2.6f, -1.5f, 1.5f) * Mathf.Clamp(r.Speed / .6f, .12f, 1);
        r.Yaw += turn * dt;
        r.Way = P(Sin(r.Yaw), Cos(r.Yaw));
        var next = r.At + r.Way * r.Speed * dt;
        if (!_ways!.Free(next, .3f) && _ways.Free(r.At, .3f)) next = r.At.Lerp(next, .3f) + (_ways.Down(_riding!.Result[r.Goal], r.At, 2) - r.At with { Y = 0 }).Normalized() with { Y = 0 } * dt * .3f;
        r.At = next;
        float front = _ways.Floor(r.At + r.Way * r.Long * .6f, r.At.Y), back = _ways.Floor(r.At - r.Way * r.Long * .6f, r.At.Y);
        r.At.Y = Mathf.Lerp(r.At.Y, (front + back) / 2, Abs(r.At.Y) < .01f ? 1 : 1 - Exp(-14 * dt));
        bool two = r.Kind is "Moto" or "Scooter" or "Bicycle";
        r.Lean = Mathf.Lerp(r.Lean, two ? turn * r.Speed * .05f + (r.Speed < .4f ? .035f * Sin(_time * 1.3f + r.Tick * .001f) : 0) : 0, 1 - Exp(-5 * dt));
        r.Body.Visible = true;
        // The models face -z.
        r.Body.Transform = new(Basis.FromEuler(new(0, r.Yaw + PI, r.Lean)), r.At);
        r.Solid!.CollisionLayer = !_driving && r.At.DistanceSquaredTo(_player) < 25 ? 8u : 0;
        r.Seat = r.At;
        r.Rider.At = r.Seat;
        r.Rider.Speed = r.Speed;
        r.Rider.Yaw = r.Yaw;
        foreach (var (wheel, radius) in r.Wheels) wheel.RotateX(-r.Speed * dt / radius);
        if (r.Bike is { } bike)
        {
            r.Covered += r.Speed * dt;
            // The bars follow the bend, more of it at a walking pace.
            r.Turned = Mathf.Lerp(r.Turned, Mathf.Clamp(Atan(bike.Kind.Wheelbase * turn / Max(r.Speed, .4f)), -.5f, .5f), 1 - Exp(-6 * dt));
            var fork = bike.Kind.Turned(r.Turned);
            bike.Fork!.Transform = fork;
            for (int i = 0; i < 2; i++)
            {
                var spin = new Transform3D(new Basis(Vector3.Left, r.Covered / bike.Kind.Radius % Tau), bike.Kind.Hubs[i]);
                bike.Wheels[i].Transform = i == 0 ? fork * spin : spin;
            }
            bike.Update(_eye.DistanceSquaredTo(r.At), top < r.Speed - .2f, 0, false, r.Covered);
        }
        r.Crank?.RotateX(-r.Speed * dt * .42f * Tau);
        r.Honk -= dt;
        if (r.Honk < 0 && r.Speed < r.Top * .4f && gap < 1.6f)
        {
            r.Honk = 6 + _random.NextSingle() * 9;
            if (r.Kind is "Moto" or "Scooter") Horn?.Invoke(r.At + Vector3.Up);
            else Ring(r);
        }
    }
}
