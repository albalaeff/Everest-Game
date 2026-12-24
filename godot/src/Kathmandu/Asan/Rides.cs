using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Everest.Kathmandu.Streets;
using static System.MathF;

namespace Everest.Kathmandu.Asan;

/// <summary>What squeezes through the crowd on wheels: motorbikes, bicycles, a rickshaw, pushed carts.</summary>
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
        internal float Turned, Covered;
        internal Soul Rider = null!;
        internal Vector3 At, Way = Vector3.Forward, Aim, Seat;
        internal float Long, Wide, Speed, Top, Yaw, Wait, Gone, Lean, Honk;
        internal int Goal = -1, Tick;
        internal bool Hidden;
    }

    private readonly List<Ride> _rides = [];
    private Vector3 _car, _carVelocity;
    private bool _carMoving;

    private void Wheels(CityFleet fleet)
    {
        foreach (var (kind, top) in new[] { ("Moto", 2.4f), ("Bicycle", 1.8f), ("Cart", .85f), ("Rickshaw", 1.3f), ("Cart", .75f) })
        {
            var ride = new Ride { Kind = kind, Top = top, Body = new Node3D { Name = "Asan" + kind + _rides.Count } };
            _root.AddChild(ride.Body);
            (ride.Long, ride.Wide) = kind switch { "Rickshaw" => (1.4f, .72f), "Cart" => (1.25f, .55f), "Bicycle" => (.9f, .32f), _ => (1, .4f) };
            if (kind == "Cart") Barrow(ride, _rides.Count, _tole.Surface);
            else if (kind == "Moto") ride.Bike = fleet.Fit(ride.Body, fleet.Kind(kind), 11, alone: true);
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
            bool cart = kind == "Cart";
            var look = Pick(r => (r & (cart ? Role.Keeper : Role.Rider)) != 0 && (!cart || (r & Role.Elder) == 0));
            var rider = Add(look, Vector3.Zero, 0);
            rider.Size = 1;
            rider.Laden = false;
            rider.Ride = ride;
            ride.Rider = rider;
            Play(rider, cart ? Clip.Push : kind is "Bicycle" or "Rickshaw" ? Clip.Pedal : Clip.Ride, true);
            _rides.Add(ride);
        }
    }

    // A four-wheeled fruit cart: planks on bicycle wheels, with the morning's fruit.
    private static void Barrow(Ride ride, int seed, Material surface)
    {
        var deck = new Model();
        Color wood = new("7a5533"), paint = seed % 2 == 0 ? new("2f6f86") : new("8c3a2b"), iron = new("34322f");
        deck.Box(0, .8f, 0, .98f, .05f, 1.75f, wood);
        foreach (int s in new[] { -1, 1 })
        {
            deck.Box(s * .48f, .88f, 0, .035f, .13f, 1.75f, paint);
            deck.Box(0, .88f, s * .865f, .98f, .13f, .035f, paint);
            deck.Box(s * .3f, .56f, .52f, .05f, .46f, .05f, iron);
            deck.Box(s * .3f, .56f, -.52f, .05f, .46f, .05f, iron);
            deck.Box(s * .24f, .94f, 1.05f, .035f, .035f, .42f, iron);
        }
        deck.Box(0, .34f, .52f, .96f, .035f, .035f, iron);
        deck.Box(0, .34f, -.52f, .96f, .035f, .035f, iron);
        deck.Box(0, .98f, 1.25f, .6f, .04f, .04f, iron);
        Model.Part(ride.Body, deck.Done(), Vector3.Zero);
        foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
            {
                var spokes = new Model();
                for (int i = 0; i < 26; i++)
                {
                    float a = i * Tau / 26;
                    spokes.Box(0, .32f * Cos(a), .32f * Sin(a), .035f, .034f, .082f, iron, pitch: a);
                    if (i < 8) spokes.Box(0, 0, 0, .008f, .62f, .008f, new("8a8880"), pitch: i * PI / 8);
                }
                ride.Wheels.Add((Model.Part(ride.Body, spokes.Done(), new(x * .46f, .34f, z * .52f)), .34f));
            }
        var random = new Random(seed);
        Good[] kinds = [Good.Orange, Good.Apple, Good.Lemon, Good.Banana];
        for (int half = 0; half < 2; half++)
        {
            var good = kinds[(seed + half) % 4];
            var fruit = Wares.Mound(random, good, .43f, .4f, .2f).ToArray();
            for (int level = 0; level < Wares.Levels; level++)
            {
                var mesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = Wares.Mesh(good, level), InstanceCount = fruit.Length };
                for (int i = 0; i < fruit.Length; i++)
                {
                    mesh.SetInstanceTransform(i, new(Basis.FromEuler(new(fruit[i].P.X * 9 % .8f, fruit[i].Around + i, fruit[i].P.Z * 9 % .8f)), fruit[i].P));
                    mesh.SetInstanceColor(i, Colors.White.Darkened(i * .37f % .2f));
                }
                ride.Body.AddChild(new MultiMeshInstance3D
                {
                    Multimesh = mesh, MaterialOverride = surface, Position = new(0, .83f, half * .86f - .43f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    VisibilityRangeBegin = level == 0 ? 0 : Wares.Until[level - 1], VisibilityRangeEnd = level == Wares.Levels - 1 ? 60 : Wares.Until[level]
                });
            }
            var under = new Model();
            under.Box(0, .87f, half * .86f - .43f, .7f, .08f, .66f, new Color(good == Good.Orange ? "a85a12" : good == Good.Apple ? "7a1c16" : "9a8420"));
            Model.Part(ride.Body, under.Done(), Vector3.Zero);
        }
    }

    private void Roll(float dt, Vector3 car, float carSpeed, bool driving)
    {
        _carVelocity = _carVelocity.Lerp((car - _car) / Max(dt, .001f), .3f);
        _car = car;
        _carMoving = car.DistanceSquaredTo(Ason) < 90 * 90;
        if (carSpeed < .3f && !driving) _carVelocity = Vector3.Zero;
        foreach (var r in _rides) Steer(r, dt);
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
                return;
            }
            r.Goal = -1;
            return;
        }
        if (++r.Tick % 6 == 0) r.Aim = _ways!.Down(_riding!.Result[r.Goal], r.At, r.Kind == "Cart" ? 6 : 7);
        var want = ((r.Aim - r.At) with { Y = 0 }).Normalized();
        // Keep left where there is room for two.
        var left = P(want.Z, -want.X);
        if (_ways!.Room(r.At + left * .9f) > r.Wide + .5f) want = (want + left * .16f).Normalized();
        r.Way = P(Sin(r.Yaw), Cos(r.Yaw));
        var side = P(-r.Way.Z, r.Way.X);
        float gap = 9;
        void Block(Vector3 at, float wide)
        {
            var d = at - r.At;
            float ahead = d.Dot(r.Way) - r.Long;
            if (ahead > -r.Long && Abs(d.Dot(side)) < r.Wide + (ahead > 0 ? wide : .1f)) gap = Min(gap, ahead);
        }
        var (kx, kz) = Key(r.At + r.Way * 1.8f);
        for (int x = kx - 2; x <= kx + 2; x++)
            for (int z = kz - 2; z <= kz + 2; z++)
                if (_near.TryGetValue((x, z), out var list)) foreach (var s in list) Block(s.At, .2f);
        Block(_player, .3f);
        if (_carMoving) Block(_car, 1.6f);
        foreach (var o in _rides)
        {
            if (o == r || o.Hidden) continue;
            var d = (o.At - r.At) with { Y = 0 };
            float reach = d.Length();
            if (reach > 6 || reach < .01f) continue;
            // Two that meet: each bears left, and the later one in the list waits.
            if (d.Dot(r.Way) > 0 && Abs(d.Dot(side)) < r.Wide + o.Wide + .25f)
            {
                want = (want + left * .5f * (1 - reach / 6)).Normalized();
                if (o.Way.Dot(r.Way) > .2f || _rides.IndexOf(o) < _rides.IndexOf(r)) Block(o.At - o.Way * 0, o.Wide + .1f);
            }
        }
        float yaw = Atan2(want.X, want.Z), off = Mathf.AngleDifference(r.Yaw, yaw);
        float top = r.Top * Mathf.Clamp(1.25f - Abs(off) * .9f, .25f, 1) * Mathf.Clamp((gap - .25f) * .75f, 0, 1);
        r.Wait = top < .15f ? r.Wait + dt : Max(0, r.Wait - dt);
        // Whoever has waited long enough edges on through.
        if (r.Wait > 5) top = Max(top, .3f);
        r.Speed = Mathf.MoveToward(r.Speed, top, dt * (top < r.Speed ? 3.4f : 1.1f));
        float turn = Mathf.Clamp(off * 2.6f, -1.5f, 1.5f) * Mathf.Clamp(r.Speed / .6f, .12f, 1);
        r.Yaw += turn * dt;
        r.Way = P(Sin(r.Yaw), Cos(r.Yaw));
        var next = r.At + r.Way * r.Speed * dt;
        if (!_ways.Free(next, .3f) && _ways.Free(r.At, .3f)) next = r.At.Lerp(next, .3f) + (_ways.Down(_riding!.Result[r.Goal], r.At, 2) - r.At with { Y = 0 }).Normalized() with { Y = 0 } * dt * .3f;
        r.At = next;
        float front = _ways.Floor(r.At + r.Way * r.Long * .6f, r.At.Y), back = _ways.Floor(r.At - r.Way * r.Long * .6f, r.At.Y);
        r.At.Y = Mathf.Lerp(r.At.Y, (front + back) / 2, Abs(r.At.Y) < .01f ? 1 : 1 - Exp(-14 * dt));
        bool two = r.Kind is "Moto" or "Scooter" or "Bicycle";
        r.Lean = Mathf.Lerp(r.Lean, two ? turn * r.Speed * .05f + (r.Speed < .4f ? .035f * Sin(_time * 1.3f + r.Tick * .001f) : 0) : 0, 1 - Exp(-5 * dt));
        r.Body.Visible = true;
        // The models face -z.
        r.Body.Transform = new(Basis.FromEuler(new(0, r.Yaw + PI, r.Lean)), r.At);
        r.Seat = r.Kind == "Cart" ? r.At - r.Way * 1.72f : r.At;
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
            else if (r.Kind != "Cart") Ring(r);
        }
    }
}
