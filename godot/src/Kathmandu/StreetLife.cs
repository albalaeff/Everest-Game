using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Everest.Core.Kathmandu;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    private sealed class Motor(AnimatableBody3D body, Curve3D path, float at, float speed, FleetCar visual, float room)
    {
        public readonly AnimatableBody3D Body = body;
        public readonly Curve3D Path = path;
        public readonly FleetCar Visual = visual;
        public readonly FleetKind Kind = visual.Kind;
        public readonly TrafficMotion Motion = new(visual);
        public float At = at, Cruise = speed, Speed, Queued, Lean, Heading;
        /// <summary>Where the rear axle stands. It is towed by the front one, and cuts the corners a little.</summary>
        public Vector3 Tail;
        /// <summary>For a bike: metres to the right of its lane, how fast that changes, and what it is to become.</summary>
        public float Aside, Drift, Line;
        public readonly float Room = room;
        public bool Backing;
        public Vector3 Here => Ahead(0);
        public Vector3 Lane(float by) => Path.SampleBaked(Mathf.PosMod(At + by, Path.GetBakedLength()));
        public Vector3 Ahead(float by) => Aside == 0 ? Lane(by) : Lane(by) + Lane(by - .2f).DirectionTo(Lane(by + .2f)).Cross(Vector3.Up) * Aside;
    }

    private readonly List<Motor> _motors = [];
    private readonly List<(Node3D Car, FleetCar Visual)> _rank = [];
    /// <summary>Everything in the streets that can have people in it, the airport's waiting row last.</summary>
    internal IEnumerable<FleetCar> Vehicles => _motors.Select(m => m.Visual).Concat(_rank.Select(r => r.Visual));
    /// <summary>Whether drivers have their lamps on.</summary>
    internal static bool Dipped(CityDay day) => day.Daylight < .45f || day.Rain > .32f;
    /// <summary>For pictures: the nth nearest of a kind on the move.</summary>
    internal Node3D? Passing(string kind, int nth, Vector3 near) => kind == "Pilgrim" ? _people.Where(p => p.ByWall && p.Body.Visible && p.Speed > .5f)
        .OrderBy(p => p.Body.Position.DistanceSquaredTo(near)).Skip(nth).FirstOrDefault()?.Body : _motors.Where(m => m.Kind.Name == kind && m.Speed > 3)
        .OrderBy(m => m.Body.Position.DistanceSquaredTo(near)).Skip(nth).FirstOrDefault()?.Body;
    /// <summary>The men who walk along the prayer wheels, the nearest first.</summary>
    internal IEnumerable<Node3D> Praying(Vector3 near, float within) => _people.Where(p => p.ByWall && p.Body.Visible && p.Chat <= 0
        && !_cast[p.Style].ResourcePath.Contains("Female") && p.Body.Position.DistanceSquaredTo(near) < within * within)
        .OrderBy(p => p.Body.Position.DistanceSquaredTo(near)).Select(p => p.Body);
    /// <summary>Whether somebody is between so far behind and so far ahead of one who walks that way, and no further to the side.</summary>
    internal bool InTheWay(Vector3 at, Vector3 way, float from, float to, float aside)
    {
        foreach (var p in _near)
        {
            var off = (p.Body.Position - at) with { Y = 0 };
            float along = off.Dot(way);
            if (p.Body.Visible && along > from && along < to && (off - way * along).Length() < aside) return true;
        }
        return false;
    }
    private readonly TrafficAudio _trafficAudio;
    internal readonly RoadContacts Contacts;
    private readonly CityFleet _fleet;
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

    public StreetLife(Node3D root, Valley valley, CityFleet fleet)
    {
        _root = root;
        _fleet = fleet;
        _trafficAudio = new TrafficAudio(root);
        Contacts = new RoadContacts(root);
        _grade = valley.Grade;
        _day = valley.Day;
        _weather = new StreetWeather(root);
        _fronts = valley.Fronts;
        _stupa = valley.Boudhanath;
        _birds = valley.BoudhaBirds;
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
        Person(P(675, 149), P(675, 149), -Mathf.Pi / 2, 0, Trade.Clerk, hallTile);
        Person(P(670, 144), P(670, 158), 0, _cast.Count - 3, Trade.Runner, hallTile);
        Person(P(668, 157), P(668, 143), 0, _cast.Count - 2, Trade.Runner, hallTile);
        Person(P(674, 153), P(674, 153), -Mathf.Pi / 2, _cast.Count - 1, Trade.Clerk, hallTile);
        foreach (var shop in Shops)
        {
            var pos = shop.Door + new Vector3(1.02f, 0, -6.66f).Rotated(Vector3.Up, shop.Yaw);
            Person(pos, pos, shop.Yaw + Mathf.Pi, new[] { 19, 22, 29 }[Array.IndexOf(Shops, shop)], Trade.Keeper);
        }
        for (int i = 0; i < 4; i++)
        {
            var start = Park + P(-19 + i * 12, -28);
            Person(start, start + P(0, 55), 0, 51 + i, Trade.Neighbour);
        }
        WaitingAreas(hallTile);
        foreach (var (a, b) in valley.Walks)
        {
            int count = Math.Max(1, (int)(a.DistanceTo(b) / (a.X < -390 ? 20 : 36)));
            for (int i = 0; i < count; i++)
            {
                var mid = a.Lerp(b, (i + .5f) / count);
                Person(a.Lerp(b, (i + .07f) / count), a.Lerp(b, (i + .93f) / count), 0,
                    NextStyle(mid), Occupation(a, b, i));
            }
        }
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
            var kind = fleet.Kind(j == 1 ? "Volt" : j == 5 ? "Crest" : "Rank");
            taxi.AddChild(kind.Solid());
            _rank.Add((taxi, fleet.Fit(taxi, kind, j, parked: true)));
        }
        foreach (var circuit in Circuits)
            foreach (bool reverse in new[] { true, false })
            {
                var points = (Vector3[])circuit.Clone();
                if (reverse) Array.Reverse(points);
                bool wide = Enumerable.Range(0, points.Length).All(i => Width(points[i], points[(i + 1) % points.Length]) >= 12);
                var cars = Lane(points, 2.02f, 6);
                var coaches = Lane(points, 2.02f, 8);
                int n = (int)(cars.GetBakedLength() / 144);
                for (int j = 0; j < n; j++)
                {
                    var kind = fleet.Next(_random.Next(100), wide);
                    var path = kind.Long ? coaches : cars;
                    float at = (j + _random.NextSingle() * .45f) * path.GetBakedLength() / n, cruise = 8 + _random.NextSingle() * 4;
                    Join(kind, path, at, kind.Name switch { "Tempo" => cruise * .66f, "Freight" => cruise * .72f, "Bus" => cruise * .8f, _ => cruise });
                }
            }
        // Four in five of the city's vehicles have two wheels. They keep to the left of the cars and
        // slip past when those stop. They draw on a chance of their own, after everything seeded above.
        var rider = new Random(2026);
        foreach (var circuit in Circuits)
            foreach (bool reverse in new[] { true, false })
            {
                var points = (Vector3[])circuit.Clone();
                if (reverse) Array.Reverse(points);
                float narrow = Enumerable.Range(0, points.Length).Min(i => Width(points[i], points[(i + 1) % points.Length]));
                float left = Math.Min(3.6f, narrow / 2 - .8f);
                var path = Lane(points, left, 6.5f);
                int n = (int)(path.GetBakedLength() / 105);
                for (int j = 0; j < n; j++)
                    Join(fleet.Kind(rider.NextSingle() < .58f ? "Moto" : "Scooter"), path,
                        (j + rider.NextSingle() * .8f) * path.GetBakedLength() / n, 8.5f + rider.NextSingle() * 4.5f, left - .5f);
            }
        fleet.PrepareProxies();
        // Add local keepers after all seeded movement choices. Their floor is the shop slab.
        for (int i = 0; i < valley.Stores.Count - Shops.Length; i++)
        {
            var room = valley.Stores[i];
            var pos = room.ToGlobal(new Vector3(1.02f, 0, -6.66f));
            Person(pos, pos, room.Rotation.Y + Mathf.Pi, 1 + (i * 13 + 5) % 42, Trade.Keeper, .006f);
            _people[^1].Body.Position = pos;
            _people[^1].Room = room;
        }
        // Add the pickup parties and authored market visits after seeded traffic.
        PickupParties();
        LeaveAsan();
        MarketPeople();
        Pilgrims();
        GD.Print($"Street life: {_people.Count} people, {_motors.Count} traffic vehicles");
    }

    private static float Width(Vector3 a, Vector3 b) => Roads.Find(r => r.A == a && r.B == b || r.A == b && r.B == a).Width;

    // A circuit driven on the left, its corners rounded off as arcs that begin a few metres before the junction.
    private static Curve3D Lane(Vector3[] points, float offset, float reach)
    {
        var path = new Curve3D();
        for (int j = 0; j <= points.Length; j++)
        {
            int i = j % points.Length;
            var p = points[i];
            var from = points[(i + points.Length - 1) % points.Length];
            var to = points[(i + 1) % points.Length];
            var before = from.DirectionTo(p);
            var after = p.DirectionTo(to);
            Vector3 left = Vector3.Up.Cross(before), then = Vector3.Up.Cross(after);
            float off = offset, start = reach;
            // Out towards the middle first where a narrow street turns left, or the rear wheels climb the kerb.
            if (after.Dot(left) > .2f && Math.Min(Width(from, p), Width(p, to)) < 9) (off, start) = (offset * .5f + .1f, 5);
            var first = p - before * start + left * off;
            var last = p + after * start + then * off;
            float turn = before.AngleTo(after), chord = first.DistanceTo(last);
            float handle = turn < .05f ? chord / 3 : 4f / 3 * MathF.Tan(turn / 4) * chord / (2 * MathF.Sin(turn / 2));
            path.AddPoint(first, Vector3.Zero, before * handle);
            if (j < points.Length) path.AddPoint(last, -after * handle);
        }
        return path;
    }

    // Room: how far to the right of its lane a bike may ride to get past something, to just short of the middle.
    private void Join(FleetKind kind, Curve3D path, float at, float cruise, float room = 0)
    {
        var car = new AnimatableBody3D { CollisionLayer = 8, CollisionMask = 0, SyncToPhysics = false };
        _root.AddChild(car);
        car.AddChild(kind.Solid(kind.Bike ? 1.6f : 0));
        var motor = new Motor(car, path, at, cruise, _fleet.Fit(car, kind, _motors.Count), room);
        _motors.Add(motor);
        Place(motor, 0);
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

    private sealed class Walker(CharacterBody3D body, int style, Vector3 a, Vector3 b, Resident person, float floorTrim)
    {
        public readonly CharacterBody3D Body = body;
        public readonly float FloorTrim = floorTrim;
        public readonly int Style = style;
        public readonly Vector3 A = a, B = b;
        public Node3D? Room;
        public float Attention;
        public Node3D? Model;
        public AnimationPlayer? Motion;
        public Face? Expression;
        public MarketPose? Hands;
        public double Cycle;
        public float Stride, Wait;
        public bool Back, Sheltering, Pickup, Standing, Leaving;
        public readonly Resident Person = person;
        public bool InHall => Person.Job == Trade.Passenger && FloorTrim > 0;
        public Vector3 WaitingLook, NextStop;
        public int Stops;
        public float CoverUntil, SeekCoverAfter;
        public Vector3 Target, Facing, Home = a, Work = b, Awning, Look;
        public string Place = "the corner";
        public float Rest, Speed, Chat, Cooldown, Think, Bearing, Depart;
        public int Corners;
        /// <summary>How far from the stupa a pilgrim walks round it. Whoever walks by the wall keeps a hand on its wheels.</summary>
        public float Orbit = BoudhaPlan.Kora;
        public bool ByWall;
        /// <summary>For how many more arcs of the way they walk further out, round somebody who stands in it.</summary>
        public int Skirt;
        public int Arcs => ByWall ? WallArcs : PathArcs;
    }

    private Walker Person(Vector3 a, Vector3 b, float yaw, int style, Trade job, float floorTrim = 0)
    {
        // The three named market roles use shipped adult scenes. Resolve by resource
        // because missing optional cast members change the numeric pool indices.
        string? role = job switch
        {
            Trade.Vendor => "Female_Adult_08", Trade.Buyer => "Female_Adult_03",
            Trade.Supplier => "Delivery_Male_01", _ => null
        };
        if (role != null)
        {
            int match = _cast.FindIndex(scene => scene.ResourcePath == $"res://climbers/city/{role}.gltf");
            if (match >= 0) style = match;
        }
        if (!_assigned.TryGetValue(style, out var locations)) _assigned[style] = locations = [];
        locations.Add((a + b) / 2);
        var body = new CharacterBody3D
        {
            Rotation = Vector3.Up * yaw,
            CollisionLayer = 0,
            CollisionMask = 1 | 4 | 8 | 16 | 32,
            MotionMode = CharacterBody3D.MotionModeEnum.Floating,
            Position = a.Lerp(b, _random.NextSingle()),
            Visible = false
        };
        _root.AddChild(body);
        body.AddChild(new CollisionShape3D { Position = Vector3.Up * .91f, Shape = new CapsuleShape3D { Radius = .24f, Height = 1.77f } });
        var walker = new Walker(body, style, a, b, new Resident(_people.Count, job), floorTrim);
        Bind(walker);
        // Binding may place a person at an authored stop. Resolve support there.
        body.Position = Ground(body.Position);
        _people.Add(walker);
        return walker;
    }

    private void Show(Walker p, bool active)
    {
        if (!_waiting.TryGetValue(p.Style, out var pool)) _waiting.Add(p.Style, pool = new());
        p.Body.Visible = active;
        if (p == _courier)
        {
            if (!active && p == _guest) _guest = null;
            return;
        }
        p.Body.CollisionLayer = active ? 16u : 0;
        if (!active)
        {
            p.Hands?.Restore();
            p.Hands = null;
            if (p == _guest || p == _vendor) _guest = null;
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
        p.Motion.Seek(p.Cycle + 1d / 30, true);
        p.Standing = true;
        p.Think = p.Speed = p.Chat = 0;
        p.Expression = new Face(p.Model, p.A);
        if (p == _vendor || p == _resident || p == _sweeper || p.Person.Job == Trade.Buyer
            || p.ByWall || (p.Person.Job == Trade.Visitor && p.Work.DistanceSquaredTo(Ason) < 70 * 70))
            p.Hands = new MarketPose(p.Body, p.Model);
    }

    internal void Dispose()
    {
        Contacts.Stop();
        _trafficAudio.Stop();
        foreach (var pool in _waiting.Values)
            foreach (var model in pool) model.Free();
    }

    private readonly List<BikeLine.Thing> _things = [];
    private Vector3 _carWas, _carGoing;

    // Look for a way round what stands in a bike's lane. False: something does, and there's none.
    private bool FindLine(Motor m, Vector3 viewer, Vector3 car)
    {
        var here = m.Lane(0);
        var f = here.DirectionTo(m.Lane(3));
        // Bends are ridden on the line it came in on.
        if (m.Speed > 1 && f.Dot(here.DirectionTo(m.Lane(16))) < .985f) return true;
        var right = f.Cross(Vector3.Up);
        _things.Clear();
        void Add(Vector3 at, float reach, float wide, bool standing)
        {
            var offset = at - here;
            float ahead = offset.Dot(f);
            if (ahead > -9 && ahead < 40) _things.Add(new(ahead, offset.Dot(right), reach, wide, standing));
        }
        Add(viewer, .3f, 1.1f, false);
        // The player's, left somewhere or coming the wrong way up the side of the road.
        float going = _carGoing.Dot(f);
        Add(car, 2.2f + Math.Max(0, -going), 1.2f, going < 1.5f);
        foreach (var o in _motors)
            if (o != m) Add(o.Body.Position, o.Kind.Length / 2, o.Kind.Wide / 2 + .25f, o.Speed < 1.5f);
        foreach (var p in _people)
            if (p.Body.Visible) Add(p.Body.Position, .3f, 1.1f, false);
        float? line = BikeLine.Past(_things, m.Line, m.Room, m.Speed, m.Kind.Wide / 2);
        m.Line = line ?? m.Line;
        return line != null;
    }

    // A rider stopped short of something walks the bike round it, or back a little first for the room to turn.
    private float Squeeze(Motor m)
    {
        float side = m.Kind.Wide / 2, nose = m.Kind.Length / 2;
        bool back = false, clear = true;
        foreach (var thing in _things)
        {
            float need = side + thing.Wide - .2f - MathF.Abs(thing.Right - m.Aside), room = MathF.Abs(thing.Ahead) - thing.Long - nose;
            if (need <= -.2f || room > 6) continue;
            if (thing.Ahead < 0) clear &= room > 1;
            else if (!thing.Standing && room < 2) return 0;
            else back |= need > 0 && room < .15f + need / .6f + (m.Backing ? .5f : 0);
        }
        m.Backing = back && clear;
        return m.Backing ? -.7f : back ? 0 : 1.2f;
    }

    // Move over, no faster than the bike can be steered there.
    private static void Swerve(Motor m, float dt)
    {
        if (m.Line == 0 && m.Aside == 0) return;
        float most = Math.Clamp(m.Speed * (m.Speed < 2.5f ? .7f : .5f), 0, 1.5f);
        m.Drift = Mathf.Clamp(Mathf.MoveToward(m.Drift, (m.Line - m.Aside) * 1.8f, 3.2f * dt), -most, most);
        m.Aside += m.Drift * dt;
        if (m.Line == 0 && MathF.Abs(m.Aside) < .004f && MathF.Abs(m.Drift) < .02f) m.Aside = m.Drift = 0;
    }

    private void Place(Motor m, float dt)
    {
        m.At = Mathf.PosMod(m.At + m.Speed * dt, m.Path.GetBakedLength());
        Swerve(m, dt);
        float half = m.Kind.Wheelbase / 2;
        var front = m.Ahead(half);
        m.Tail = dt <= 0 ? m.Ahead(-half) : front + front.DirectionTo(m.Tail) * m.Kind.Wheelbase;
        var pose = _grade.AxlePose(front, m.Tail, m.Kind.Track);
        pose.Origin -= pose.Basis.Z * m.Kind.Middle;
        float heading = MathF.Atan2(-pose.Basis.Z.X, -pose.Basis.Z.Z);
        if (m.Kind.Bike && dt > 0)
        {
            // Lean until weight and bend are in balance.
            float turn = Mathf.AngleDifference(m.Heading, heading) / dt;
            m.Lean = Mathf.Lerp(m.Lean, Mathf.Clamp(MathF.Atan(m.Speed * turn / 9.81f), -.55f, .55f), 1 - MathF.Exp(-6 * dt));
            pose.Basis *= new Basis(Vector3.Back, m.Lean);
        }
        m.Heading = heading;
        m.Body.Transform = pose;
        m.Motion.Step(pose, m.Speed, dt, m.Body.Visible, _grade);
    }

    private float _trafficAttenuationDb;

    internal void ListenFrom(bool inside, bool cabin)
    {
        Contacts.Listener(inside, cabin);
        _trafficAttenuationDb = inside ? 13 : cabin ? 9 : 0;
    }

    public void Step(float dt, Vector3 viewer, Vector3 car, bool cockpit = false)
    {
        _time += dt;
        _day.Advance(dt);
        Contacts.Step(dt, viewer, _day.Daylight);
        _weather.Step(dt, viewer, _day, cockpit);
        Pedestrians(dt, viewer, car);
        bool dipped = Dipped(_day);
        _fleet.Weather(_day.Rain, _day.Daylight, dipped);
        foreach (var (taxi, visual) in _rank)
        {
            bool lit = dipped && taxi == _rankTaxi;
            visual.Update(taxi.Position.DistanceSquaredTo(viewer), false, 0, lit);
            if (lit) _fleet.Lights.Add(visual.Kind, taxi.Transform, _grade, false);
        }
        _trafficAudio.Begin();
        if (dt > 0) _carGoing = (car - _carWas) / dt;
        _carWas = car;
        foreach (var m in _motors)
        {
            var here = m.Here;
            float distance = m.Body.Position.DistanceSquaredTo(viewer);
            m.Body.Visible = distance < 205 * 205;
            float goal = m.Cruise * TrafficFactor(here);
            if (distance < 155 * 155)
            {
                var f = here.DirectionTo(m.Ahead(3));
                float nose = m.Kind.Length / 2, side = m.Kind.Wide / 2;
                // With no way past, stop far enough back to steer out when there is one.
                float back = m.Kind.Bike && !FindLine(m, viewer, car) ? 1.9f : 0;
                bool Blocked(Vector3 other, float reach, float wide)
                {
                    var offset = other - here;
                    float gap = offset.Dot(f);
                    return gap > .02f && gap < nose + reach + back + m.Speed * .75f && MathF.Abs(offset.Dot(f.Cross(Vector3.Up))) < side + wide;
                }
                if (Blocked(viewer, 1.6f, 1.05f) || Blocked(car, 3.05f, 1.15f)
                    || _motors.Exists(o => o != m && Blocked(o.Body.Position, o.Kind.Length / 2 + .7f, o.Kind.Wide / 2 + .2f))
                    || _people.Exists(p => p.Body.Visible && Blocked(p.Body.Position, 1.25f, 1.05f))) goal = 0;
                else if (MathF.Abs(m.Line - m.Aside) > .25f) goal = Math.Min(5.5f, goal);
                else if (f.Dot(here.DirectionTo(m.Ahead(11))) < .97f) goal = Math.Min(4, goal);
                if (goal == 0 && m.Kind.Bike && back == 0 && MathF.Abs(m.Line - m.Aside) > .02f && m.Speed < 1.3f) goal = Squeeze(m);
                else m.Backing = false;
                QueueHorn(m, dt, goal, distance);
            }
            else m.Line = 0;
            m.Speed = Mathf.MoveToward(m.Speed, goal, (goal < 0 ? 1.2f : goal < m.Speed ? 8 : 2.4f) * dt);
            Place(m, dt);
            if (!m.Body.Visible) continue;
            if (distance < 22 * 22 && m.Speed > 1.4f)
            {
                var basis = m.Body.Basis;
                foreach (var wheel in m.Visual.Wheels)
                {
                    var point = wheel.GlobalPosition - basis.Y * m.Kind.Radius;
                    Contacts.Tyre(point, -basis.Z * m.Speed, basis.X * Math.Sign(wheel.Position.X),
                        RoadSurface.At(point), _day.Rain, dt);
                }
            }
            if (dipped) _fleet.Lights.Add(m.Kind, m.Body.Transform, _grade, m.Motion.Braking);
            m.Visual.Update(distance, m.Motion.Braking, m.Motion.TurnSignal, dipped, m.At);
            _trafficAudio.Offer(m.Body, m.Kind, distance, m.Speed, m.Motion.Braking);
        }
        _fleet.FlushProxies();
        _trafficAudio.End(dt, _trafficAttenuationDb);
    }
}
