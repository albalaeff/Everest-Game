using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed class StreetLife
{
    private sealed class Motor(AnimatableBody3D body, Curve3D path, float at, float speed, MeshInstance3D[] wheels)
    {
        public readonly AnimatableBody3D Body = body;
        public readonly Curve3D Path = path;
        public readonly MeshInstance3D[] Wheels = wheels;
        public float At = at, Cruise = speed, Speed;
        public Vector3 Here => Path.SampleBaked(At);
        public Vector3 Ahead(float by) => Path.SampleBaked((At + by) % Path.GetBakedLength());
    }

    private readonly List<Motor> _motors = [];
    private readonly List<Walker> _people = [];
    private readonly Node3D _root;
    private readonly RoadGrade _grade;
    private readonly Random _random = new(163);
    private readonly List<PackedScene> _cast = [];
    internal IReadOnlyList<PackedScene> Cast => _cast;
    private readonly Dictionary<int, Stack<Node3D>> _waiting = [];
    private int _style;
    private int _publicCount;
    private readonly Dictionary<int, List<Vector3>> _assigned = [];
    private readonly Walker? _curbWalker;
    private readonly AnimatableBody3D? _rankTaxi;
    private float _time;

    public StreetLife(Node3D root, Valley valley, Mesh wheel)
    {
        _root = root;
        _grade = valley.Grade;
        // A pool keeps rigs and animation sampling local to the visible neighbourhood.
        var names = new[] { "Security_Male_01" }.Concat(
            Enumerable.Range(1, 21).SelectMany(i => new[] { $"Male_Adult_{i:00}", $"Female_Adult_{i:00}" }))
            .Concat(new[]{
                "Business_Female_01","Business_Male_01","Business_Female_02","Business_Male_02",
                "Business_Female_03","Business_Male_03","Business_Female_04","Business_Male_04",
                "Business_Male_05","Business_Male_06","Business_Male_07","Delivery_Male_01",
                "Sports_Female_01","Sports_Male_01","Sports_Female_02","Gardener_Male_01",
                "Construction_Male_01","Construction_Female_01","Construction_Male_02","Chef_Female_01",
                "Female_Party_01","Female_Party_02","Pilot_Female_01","Pilot_Male_01",
                "Security_Female_01"});
        foreach (var name in names)
        {
            string path = $"res://climbers/city/{name}.gltf";
            if (ResourceLoader.Exists(path)) _cast.Add(GD.Load<PackedScene>(path));
        }
        GD.Print($"Kathmandu cast: {_cast.Count} character scenes");
        _publicCount = _cast.Count - 4;
        const float hallTile = .02f;
        Person(P(675, 149), P(675, 149), -Mathf.Pi / 2, 0, hallTile);
        Person(P(670, 144), P(670, 158), 0, _cast.Count - 3, hallTile);
        Person(P(668, 157), P(668, 143), 0, _cast.Count - 2, hallTile);
        Person(P(674, 153), P(674, 153), -Mathf.Pi / 2, _cast.Count - 1, hallTile);
        foreach (var shop in Shops)
        {
            var pos = shop.Door + new Vector3(1.02f, 0, -6.66f).Rotated(Vector3.Up, shop.Yaw);
            Person(pos, pos, shop.Yaw + Mathf.Pi, new[] { 19, 22, 29 }[Array.IndexOf(Shops, shop)], clerk: true);
        }
        for (int i = 0; i < 4; i++)
        {
            var start = Park + P(-19 + i * 12, -28);
            Person(start, start + P(0, 55), 0, 51 + i);
        }
        foreach (int sign in new[] { -1, 1 })
        {
            for (int i = 0; i < 4; i++)
            {
                var start = P(678.9f + i * 2, 150 + sign * (4 + i % 2));
                Person(start, start, Mathf.Pi / 2, NextStyle(start), hallTile);
            }
        }
        foreach (var (a, b) in valley.Walks)
        {
            int count = Math.Max(1, (int)(a.DistanceTo(b) / (a.X < -390 ? 20 : 36)));
            for (int i = 0; i < count; i++)
                Person(a.Lerp(b, (i + .07f) / count), a.Lerp(b, (i + .93f) / count), 0, NextStyle(a.Lerp(b, (i + .5f) / count)));
        }
        Color[] colors = [new("dddbcc"), new("556776"), new("a45239"), new("508a8b"), new("ece4cf"), new("52516a")];
        var cars = Array.ConvertAll(colors, c => Model.Coachwork(c, false, c == colors[0] || c == colors[3]));
        for (int j = 0; j < 9; j++)
        {
            if (j == 3 || j == 7) continue;
            if (j == 8)
            {
                // Bind the trimmed AirportHall walk, never a pool index or a second actor.
                _curbWalker = _people.Find(p => p.A.IsEqualApprox(P(659, 142.26f)) && p.B.IsEqualApprox(P(659, 157.74f)));
                var spur = Roads.Find(r => r.A == Airport && r.B == Gate);
                if (_curbWalker != null && spur.Width == 12)
                {
                    var edge = Airport + Vector3.Up.Cross(-spur.Dir) * (spur.Width / 2);
                    _rankTaxi = GD.Load<GDScript>("res://src/Kathmandu/ForecourtTaxi.gd").New(edge).As<AnimatableBody3D>();
                }
            }
            var taxi = j == 8 && _rankTaxi != null ? _rankTaxi : new StaticBody3D();
            taxi.CollisionLayer = 8;
            taxi.CollisionMask = 0;
            taxi.Transform = new Transform3D
            {
                Origin = P(614.5f + j * 3, 140),
                Basis = Basis.FromEuler(Vector3.Up * (Mathf.Pi + (j % 3 - 1) * .025f))
            };
            root.AddChild(taxi);
            taxi.AddChild(new CollisionShape3D { Position = Vector3.Up * .81f, Shape = new BoxShape3D { Size = new(2, 1.43f, 4.52f) } });
            Model.Part(taxi, cars[j % 2 == 0 ? 4 : j % cars.Length], Vector3.Zero);
            for (int k = 0; k < 4; k++) Model.Part(taxi, wheel, new(k % 2 == 0 ? -.9f : .9f, .38f, k < 2 ? -1.39f : 1.39f));
            if (j % 2 == 0)
            {
                var taxiSign = new Model();
                taxiSign.Box(0, 1.72f, 0, .53f, .18f, .22f, StreetMesh.Gold);
                Model.Part(taxi, taxiSign.Done(), Vector3.Zero);
                taxi.AddChild(new Label3D
                {
                    Text = "TAXI",
                    Position = new(0, 1.72f, -.115f),
                    Rotation = Vector3.Up * Mathf.Pi,
                    Modulate = StreetMesh.Ink,
                    OutlineSize = 0,
                    FontSize = 44,
                    PixelSize = .0035f
                });
            }
        }
        foreach (var circuit in Circuits)
            foreach (bool reverse in new[] { true, false })
            {
                var points = (Vector3[])circuit.Clone();
                if (reverse) Array.Reverse(points);
                var path = new Curve3D();
                // The tangent points are offset to the left of each direction of travel.
                for (int j = 0; j <= points.Length; j++)
                {
                    int i = j % points.Length;
                    var p = points[i];
                    var before = points[(i + points.Length - 1) % points.Length].DirectionTo(p);
                    var after = p.DirectionTo(points[(i + 1) % points.Length]);
                    var first = p - before * 6 + Vector3.Up.Cross(before) * 2.02f;
                    var last = p + after * 6 + Vector3.Up.Cross(after) * 2.02f;
                    path.AddPoint(first, Vector3.Zero, before * 3.4f);
                    if (j < points.Length) path.AddPoint(last, -after * 3.4f);
                }
                int n = (int)(path.GetBakedLength() / 144);
                for (int j = 0; j < n; j++)
                {
                    var car = new AnimatableBody3D { CollisionLayer = 8, CollisionMask = 0, SyncToPhysics = false };
                    root.AddChild(car);
                    car.AddChild(new CollisionShape3D { Position = Vector3.Up * .81f, Shape = new BoxShape3D { Size = new(2, 1.43f, 4.52f) } });
                    Model.Part(car, cars[_random.Next(cars.Length)], Vector3.Zero);
                    var wheels = new MeshInstance3D[4];
                    for (int k = 0; k < 4; k++) wheels[k] = Model.Part(car, wheel, new(k % 2 == 0 ? -.9f : .9f, .38f, k < 2 ? -1.39f : 1.39f));
                    var motor = new Motor(car, path, (j + _random.NextSingle() * .45f) * path.GetBakedLength() / n, 8 + _random.NextSingle() * 4, wheels);
                    _motors.Add(motor);
                    Place(motor, 0);
                }
            }
        // Add local keepers after all seeded movement choices. Their floor is the shop slab.
        for (int i = 0; i < valley.Stores.Count - Shops.Length; i++)
        {
            var room = valley.Stores[i];
            var pos = room.ToGlobal(new Vector3(1.02f, 0, -6.66f));
            Person(pos, pos, room.Rotation.Y + Mathf.Pi, 1 + (i * 13 + 5) % 42, .006f, true, pos.Y);
        }
        GD.Print($"Street life: {_people.Count} people, {_motors.Count} traffic vehicles");
    }

    // Keep recurring cast members apart even when two sidewalks meet at a junction.
    private int NextStyle(Vector3 midpoint)
    {
        int best = 1;
        float furthest = -1;
        for (int i = 0; i < _publicCount; i++)
        {
            int candidate = 1 + (_style++ * 17) % _publicCount;
            if (candidate is >= 51 and <= 54) continue;
            if (!_assigned.TryGetValue(candidate, out var places)) return candidate;
            float nearest = places.Min(p => p.DistanceSquaredTo(midpoint));
            if (nearest > 180 * 180) return candidate;
            if (nearest > furthest) { furthest = nearest; best = candidate; }
        }
        return best;
    }

    private sealed class Walker(CharacterBody3D body, int style, Vector3 a, Vector3 b, float floorTrim)
    {
        public readonly CharacterBody3D Body = body;
        public readonly float FloorTrim = floorTrim;
        public readonly int Style = style;
        public readonly Vector3 A = a, B = b;
        public bool Clerk;
        public float Attention;
        public Node3D? Model;
        public AnimationPlayer? Motion;
        public Face? Expression;
        public double Cycle;
        public float Stride, Wait;
        public bool Back;
    }

    private void Person(Vector3 a, Vector3 b, float yaw, int style, float floorTrim = 0, bool clerk = false, float? level = null)
    {
        if (!_assigned.TryGetValue(style, out var locations)) _assigned[style] = locations = [];
        locations.Add((a + b) / 2);
        var start = a.Lerp(b, _random.NextSingle());
        var body = new CharacterBody3D
        {
            Rotation = Vector3.Up * yaw,
            CollisionLayer = 0,
            CollisionMask = 1 | 4 | 8 | 16 | 32,
            MotionMode = CharacterBody3D.MotionModeEnum.Floating,
            Position = start with { Y = level ?? _grade.Height(start) },
            Visible = false
        };
        _root.AddChild(body);
        body.AddChild(new CollisionShape3D { Position = Vector3.Up * .91f, Shape = new CapsuleShape3D { Radius = .24f, Height = 1.77f } });
        _people.Add(new Walker(body, style, a, b, floorTrim) { Clerk = clerk });
    }

    private void Show(Walker p, bool active)
    {
        if (!_waiting.TryGetValue(p.Style, out var pool)) _waiting.Add(p.Style, pool = new());
        p.Body.Visible = active;
        p.Body.CollisionLayer = active ? 16u : 0;
        if (!active)
        {
            p.Expression!.Release();
            p.Body.RemoveChild(p.Model!);
            pool.Push(p.Model!);
            p.Model = null;
            p.Motion = null;
            p.Expression = null;
            return;
        }
        p.Model = pool.TryPop(out var free) ? free : _cast[p.Style].Instantiate<Node3D>();
        p.Body.AddChild(p.Model);
        p.Model.Rotation = Vector3.Up * Mathf.Pi;
        // Keep the original sole adjustment. Height already includes the footway.
        p.Model.Position = Vector3.Up * (p.FloorTrim - .005f);
        p.Motion = (AnimationPlayer)p.Model.FindChild("AnimationPlayer", true, false);
        string clip = p.Motion.GetAnimationList().First(n => n != "RESET");
        p.Motion.Play(clip);
        p.Motion.Pause();
        p.Cycle = p.Motion.GetAnimation(clip).Length - 1d / 30;
        p.Motion.Seek(p.A == p.B ? p.Cycle + 1d / 30 : 0, true);
        p.Expression = new Face(p.Model, p.A);
    }

    internal void Dispose()
    {
        foreach (var pool in _waiting.Values)
            foreach (var model in pool) model.Free();
    }

    private void Place(Motor m, float dt)
    {
        m.At = (m.At + m.Speed * dt) % m.Path.GetBakedLength();
        var here = m.Here;
        m.Body.Transform = _grade.AxlePose(here, here.DirectionTo(m.Ahead(.75f)));
        if (m.Body.Visible)
            foreach (var w in m.Wheels) w.Rotation = Vector3.Left * (m.At / .38f);
    }

    public void Step(float dt, Vector3 viewer, Vector3 car)
    {
        _time += dt;
        foreach (var p in _people)
        {
            var body = p.Body;
            float dist = body.Position.DistanceSquaredTo(viewer);
            bool active = dist < (body.Visible ? 73 * 73 : 65 * 65);
            if (p.Clerk)
            {
                var local = body.ToLocal(viewer);
                active = dist < (body.Visible ? 36 * 36 : 31 * 31) && local.Z < 1.6f;
            }
            if (active != body.Visible) Show(p, active);
            // Keep the taxi running off camera. The helper may pause this walker on its own path.
            bool waiting = p == _curbWalker && _rankTaxi != null
                && _rankTaxi.Call("advance", dt, viewer, viewer == car, body, p.Back).AsBool();
            if (!active) continue;
            bool walking = p.A != p.B;
            // Start the normal blocked-path timer before the capsule touches a parked vehicle.
            if (p == _curbWalker && !waiting && p.Wait <= .7f
                && body.TestMove(body.Transform, (p.Back ? Vector3.Forward : Vector3.Back) * .5f))
            {
                p.Wait += dt;
                waiting = true;
            }

            if (waiting)
            {
                body.Velocity = Vector3.Zero;
                p.Motion!.Seek(p.Cycle + 1d / 30, true);
            }
            else if (walking)
            {
                var diff = (p.Back ? p.A : p.B) - body.Position;
                diff.Y = 0;
                var heading = diff.Normalized();
                if (diff.LengthSquared() < .12f || p.Wait > .7f) { p.Back = !p.Back; p.Wait = 0; }
                else
                {
                    body.Rotation = Vector3.Up * Mathf.LerpAngle(body.Rotation.Y, Mathf.Atan2(-heading.X, -heading.Z), Math.Min(1, dt * 8));
                    var start = body.Position;
                    body.Velocity = heading * 1.35f;
                    body.MoveAndSlide();
                    body.Position = body.Position with { Y = _grade.Height(body.Position) };
                    float step = start.DistanceTo(body.Position);
                    p.Wait = step < dt * .35f ? p.Wait + dt : 0;
                    p.Stride += step;
                    p.Motion!.Seek(p.Cycle * (p.Stride / (p.Style % 2 == 0 ? 1.60 : 1.50) % 1), true);
                }
            }
            else
            {
                p.Expression!.Breathe(_time);
                if (p.Clerk)
                {
                    var customer = body.ToLocal(viewer);
                    bool serving = customer.Z is < -.55f and > -4.7f && Math.Abs(customer.X) < 3.2f;
                    p.Attention = Mathf.MoveToward(p.Attention, serving ? 1 : 0, dt * 1.65f);
                    p.Expression.Attend(_time, customer, p.Attention);
                }
            }
            p.Expression!.Update(_time, dist < 14 * 14);
        }
        foreach (var m in _motors)
        {
            var here = m.Here;
            float distance = m.Body.Position.DistanceSquaredTo(viewer);
            m.Body.Visible = distance < 205 * 205;
            float goal = m.Cruise;
            if (distance < 155 * 155)
            {
                var f = here.DirectionTo(m.Ahead(3));
                bool Blocked(Vector3 other, float radius)
                {
                    var offset = other - here;
                    float gap = offset.Dot(f);
                    return gap > .02f && gap < radius + m.Speed * .75f && MathF.Abs(offset.Dot(f.Cross(Vector3.Up))) < 1.97f;
                }
                if (Blocked(viewer, 3.8f) || Blocked(car, 5.25f)
                    || _motors.Exists(o => o != m && Blocked(o.Body.Position, 5))
                    || _people.Exists(p => p.Body.Visible && Blocked(p.Body.Position, 3.4f))) goal = 0;
                else if (f.Dot(here.DirectionTo(m.Ahead(11))) < .97f) goal = 4;
            }
            m.Speed = Mathf.MoveToward(m.Speed, goal, (goal < m.Speed ? 8 : 2.4f) * dt);
            Place(m, dt);
        }
    }
}
