using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Crowds;
using Everest.Core.Kathmandu.Traffic;
using Everest.Kathmandu.Crowds;
using Everest.Kathmandu.Police;
using static Everest.Kathmandu.Streets;
using Passer = Everest.Core.Kathmandu.Crowds.Passer;

namespace Everest.Kathmandu;

internal sealed partial class StreetLife
{
    private readonly List<(Node3D Car, FleetCar Visual)> _rank = [];
    /// <summary>Who else goes about near a place: people of the streets, dogs, a cow, and how much room each takes.</summary>
    internal IEnumerable<(Vector3 At, Vector3 Going, float Room)> Strays(Vector3 near, float within)
    {
        foreach (var p in _near)
            if (p.Body.Visible && p.Body.Position.DistanceSquaredTo(near) < within * within) yield return (p.Here, p.Going, .28f);
        foreach (var a in Animals.All)
        {
            var self = a.Self;
            var at = new Vector3(self.At.X, near.Y, self.At.Y);
            if (at.DistanceSquaredTo(near) > within * within) continue;
            var way = new Vector3(self.Heading.X, 0, self.Heading.Y);
            // A cow is as long as three people are wide.
            for (int i = -1; i < 2; i++) if (self.Cow || i == 0) yield return (at + way * (.62f * i), way * self.Speed, self.Cow ? .45f : .3f);
        }
    }
    /// <summary>Those at the stupa, who are not of the streets.</summary>
    internal Crowds.Visitors Visitors { get; set; } = null!;
    private readonly TrafficAudio _trafficAudio;
    private readonly TrafficHorns _horns;
    private Kerbside _kerbs = null!;
    private readonly Material _fruit;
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
    // Those the plan has walks for in places with a crowd of their own. Everybody after them keeps their number.
    private int _elsewhere;
    private readonly Walker? _curbWalker;
    private readonly AnimatableBody3D? _rankTaxi;
    private float _time;

    public StreetLife(Node3D root, Valley valley, CityFleet fleet)
    {
        _root = root;
        _fleet = fleet;
        _trafficAudio = new TrafficAudio(root);
        _horns = new TrafficHorns(root);
        Contacts = new RoadContacts(root, valley.Day);
        _grade = valley.Grade;
        _day = valley.Day;
        _weather = new StreetWeather(root, valley);
        Contacts.PlayerSplash = _weather.Splash;
        _fronts = valley.Fronts;
        _birds = valley.BoudhaBirds;
        _fruit = valley.Asan.Surface;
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
                // Round the stupa people come and go by the hour (Crowds/Visitors.cs).
                if (mid.DistanceSquaredTo(Stupa) < BoudhaPlan.Fronts * BoudhaPlan.Fronts)
                {
                    _elsewhere++;
                    NextStyle(mid);
                    _random.NextSingle();
                    continue;
                }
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
        _traffic = Traffic();
        _herd = new Herd(root, _traffic, _grade, _day);
        foreach (var v in _traffic.Vehicles) Join(v);
        Post();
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
        foreach (var (at, yaw) in _kerbs.Hawkers) Hawk(at, yaw);
        LeaveAsan();
        MarketPeople();
        Outings(valley.Walks);
        // Append new arrivals after the monastery visitors so existing residents keep their IDs.
        foreach (var (x, from, to) in new[] { (-10f, 12f, 31f), (11.5f, 26f, 15f), (7.4f, 32f, 32f) })
        {
            var a = Shechen.Site.Point(x, from);
            var visitor = Person(a, Shechen.Site.Point(x, to), Shechen.Site.Yaw + Mathf.Pi,
                NextStyle(a), Trade.Visitor);
            visitor.Place = "Shechen Monastery";
            visitor.Facing = -Shechen.Site.Axes.Z;
        }
        // Beyond the glass on either side, clear of the exit, canopy walk and zebra.
        WaitingDriver(P(663.55f, 147.1f), P(663, 150), north: true);
        WaitingDriver(P(662.85f, 153.4f), P(661, 151), north: false);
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
        public TaxiDriver? Driver;
        public readonly VendorManner? Seller = person.Job is Trade.Keeper or Trade.Vendor
            ? new VendorManner(a.X, a.Z, (int)person.Job) : null;
        public bool Welcoming;
        public bool InHall => Person.Job == Trade.Passenger && FloorTrim > 0;
        public Vector3 WaitingLook, NextStop;
        public int Stops;
        public float CoverUntil, SeekCoverAfter;
        public Vector3 Target, Facing, Home = a, Work = b, Awning, Look;
        public string Place = "the corner";
        public float Rest, Speed, Chat, Cooldown, Think, Depart;
        /// <summary>Over the road and back.</summary>
        public Outing? Over;
        /// <summary>Sells from a barrow in the road.</summary>
        public bool Hawks;
        /// <summary>How they are seen: one of the wardrobe's figures, unless they have a model of their own.</summary>
        public Figure? Shape;
        /// <summary>What the player's coming through makes of them.</summary>
        public Passer? Pass;
        /// <summary>Seen from afar, where they go on without the engine's walls; and left out for the hour while the player is about.</summary>
        public bool Afar, Absent;
        /// <summary>Which way the houses are from the middle of their pavement, if they walk on one.</summary>
        public Vector3 Wall;
        /// <summary>Whom they talk with, and whose turn it is.</summary>
        public Walker? With;
        public bool Telling;
        /// <summary>Where they stand aside to: by the wall, up to a window.</summary>
        public Vector3? Nook;
        /// <summary>Whom they are just walking round and on which side, 1 their own left; how fast they go sideways for it, and
        /// how much of their pace they keep.</summary>
        public Walker? Past;
        public int Side;
        public float Dodge, Aside, Slow = 1;
        /// <summary>Along which line of the pavement they go for so many seconds, past a step, a post or a parked bike.</summary>
        public float Line, Held;
        /// <summary>Which way they turn and how fast, how they went last, and for how long they have wanted to go on and could not.</summary>
        public float Toward, Swing, Stuck;
        public Vector3 Going;
        /// <summary>What they stand there for, and how long until something else comes to them.</summary>
        public Purpose Purpose;
        public float Whim, Glance;
        /// <summary>Looks at the player, who stands before them; talks to them; and has yet to put the palms together for it.</summary>
        public bool Heeds, Hears, Bows;
        public Vector3 Here => Pass is { } q ? Body.Position + new Vector3(q.Off.X, 0, q.Off.Y) : Body.Position;
        /// <summary>Drawn at all, near or far.</summary>
        public bool Shown => Body.Visible || Afar;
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
        var walker = new Walker(body, style, a, b, new Resident(_people.Count + _elsewhere, job), floorTrim);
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
        // The player comes past them by other rules than the engine's (Crowds/Passage.cs).
        if (_player is { } player)
        {
            if (active) { p.Body.AddCollisionExceptionWith(player); player.AddCollisionExceptionWith(p.Body); }
            else { p.Body.RemoveCollisionExceptionWith(player); player.RemoveCollisionExceptionWith(p.Body); }
        }
        if (p.Shape is not null)
        {
            // Whoever is only further off by now goes on with what they are at (Distant).
            if (active && !p.Afar) Rouse(p);
            p.Afar = !active && !Indoors(p);
            if (!active && !p.Afar) Rest(p);
            return;
        }
        p.Pass?.Reset();
        if (!active)
        {
            p.Hands?.Restore();
            p.Hands = null;
            p.Over?.Leave(p.Body);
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
        Workwear(p);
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
            || (p.Person.Job == Trade.Visitor && p.Work.DistanceSquaredTo(Ason) < 70 * 70))
            p.Hands = new MarketPose(p.Body, p.Model);
    }

    internal void Dispose()
    {
        _weather.Dispose();
        Contacts.Stop();
        _trafficAudio.Stop();
        _horns.Stop();
        foreach (var pool in _waiting.Values)
            foreach (var model in pool) model.Free();
    }

    private float _trafficAttenuationDb;

    internal void ListenFrom(bool inside, bool cabin)
    {
        Contacts.Listener(inside, cabin);
        _trafficAttenuationDb = inside ? 13 : cabin ? 9 : 0;
        _herd.Listen(_trafficAttenuationDb);
    }

    public void Step(float dt, Vector3 viewer, Vector3 car, bool cockpit = false)
    {
        _time += dt;
        _day.Advance(dt);
        Contacts.Step(dt, viewer, _day.Daylight);
        _weather.Step(dt, viewer, _day, cockpit, Hero);
        Pedestrians(dt, viewer, car);
        bool dipped = Dipped(_day);
        _fleet.Weather(_day.Rain, _day.Daylight, dipped);
        PoliceBody.Weather(_day.Rain, dipped);
        foreach (var (taxi, visual) in _rank)
        {
            float distance = taxi.Position.DistanceSquaredTo(viewer);
            if (taxi != _rankTaxi)
            {
                visual.Update(distance, false, 0, false);
                continue;
            }
            bool braking = taxi.Get("braking").AsBool();
            float signal = taxi.Get("indicating").AsBool() && _time % .72f < .36f ? -1 : 0;
            visual.Update(distance, braking, signal, dipped, taxi.Get("travelled").AsSingle());
            if (dipped) _fleet.Lights.Add(visual.Kind, taxi.Transform, _grade, braking);
        }
        Drive(dt, viewer, car, dipped);
    }
}
