using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using Everest.Core.Kathmandu.Animals;
using Everest.Core.Kathmandu.Traffic;
using Everest.Kathmandu.Animals;
using Godot;
using Flat = System.Numerics.Vector2;

namespace Everest.Kathmandu;

/// <summary>The dogs and cows that live in the streets. Drivers go round each <see cref="Stray"/>; whoever comes near meets a
/// <see cref="Mind"/> with a <see cref="Body"/>, drawn in fur by <see cref="Coats"/>. See docs/kathmandu-animals.md.</summary>
internal sealed class Herd
{
    /// <summary>As far as they are drawn, and as far as they live.</summary>
    private const float Sight = 300, Alive = 95;

    internal sealed class Animal : IFurred
    {
        internal readonly Mind Mind;
        internal readonly AnimatableBody3D Solid;
        internal readonly Vector4 Coat;
        private readonly BoxShape3D _box;
        private readonly CollisionShape3D _shape;
        private Stance? _stood;
        private float _owed;
        private double _lived;
        private long _beat = -2;

        /// <summary>Whether its body has just moved on, and what it is heard by is new.</summary>
        internal bool Stirred { get; private set; }
        internal Body Body => Mind.Body;
        internal Stray Self => Mind.Self;
        public Vector3 Middle => V(Body.World(new(0, Self.Cow ? .8f : .4f, 0)));
        public float Reach => (Self.Cow ? 2.2f : 1) * Body.Looks.Size;
        public Vector4 Own => Coat;
        public float Ground => Body.Root.At.Y;
        public void Write(Span<float> rows) => Body.Rig.Write(rows, Body.Root, Body.Looks.Size);

        internal Animal(Mind mind, Vector4 coat, string name)
        {
            (Mind, Coat) = (mind, coat);
            Solid = new() { Name = name, CollisionLayer = 8, CollisionMask = 0, SyncToPhysics = false };
            Solid.AddChild(_shape = new CollisionShape3D { Shape = _box = new BoxShape3D() });
        }

        internal void Step(float dt, Vector3 viewer, Neighbourhood around)
        {
            var at = Self.At;
            float far = new Vector2(at.X - viewer.X, at.Y - viewer.Z).Length();
            Solid.Visible = far < Sight;
            // Further off it moves in fewer, longer steps, each at a moment of its own, and has nothing on its mind.
            (_owed, _lived) = (_owed + dt, _lived + dt);
            Stirred = false;
            float every = far < 40 ? 0 : far < Alive ? 1 / 31f : far < Sight ? .2f : 2;
            long beat = every > 0 ? (long)(_lived / every + Coat.Y) : -1;
            if (every > 0 && beat == _beat) return;
            (dt, _owed, _beat, Stirred) = (_owed, 0, beat, true);
            if (far < Alive) Mind.Step(dt);
            else
            {
                Mind.Doze();
                if (Self.Gait == Gait.Walk || Body.Stance == Stance.Stand) Body.Settle(Self.Gait == Gait.Lie ? Stance.Lie : Stance.Stand);
                Body.Step(dt, at, Self.Heading, Self.Speed, around.Ground);
            }
            var root = Body.Root;
            var place = new Transform3D(new(new(root.X.X, root.X.Y, root.X.Z), Vector3.Up, new(root.Z.X, root.Z.Y, root.Z.Z)), V(root.At));
            if (!place.IsEqualApprox(Solid.Transform)) Solid.Transform = place;
            if (_stood == Body.Stance) return;
            // What it is bumped into as: high on its legs, or low and wide.
            _stood = Body.Stance;
            var box = Self.Cow ? _stood is Stance.Stand ? new Vector3(.6f, 1.3f, 1.9f) : new Vector3(.95f, .75f, 1.8f)
                : _stood switch { Stance.Stand => new Vector3(.24f, .55f, .8f), Stance.Sit => new(.26f, .62f, .55f), Stance.Lie => new(.32f, .36f, .8f), _ => new(.55f, .22f, .75f) };
            _box.Size = box * Body.Looks.Size;
            _shape.Position = new Vector3(0, box.Y / 2 + .02f, Self.Cow ? -.1f : -.05f) * Body.Looks.Size;
        }
    }

    private readonly List<Animal> _all = [];
    private readonly Neighbourhood _around;
    private readonly Coats[] _coats;
    private readonly Contact _contact;
    private readonly HerdVoices _voices;
    private readonly CityDay _day;
    private readonly Node3D _root;
    private readonly Godot.Collections.Array<Rid> _solids = [];
    private Vector3 _was;

    private static Vector3 V(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    /// <summary>Which way the player looks.</summary>
    internal float Yaw { private get; set; }
    /// <summary>How far down their eyes are, for one who squats.</summary>
    internal float Low { private get; set; }
    internal IReadOnlyList<Animal> All => _all;
    /// <summary>For the checks: how many were drawn last, and of how many triangles.</summary>
    internal (int Animals, int Triangles) Drawn => (_coats.Sum(c => c.Drawn), _coats.Sum(c => c.Triangles));

    internal Herd(Node3D root, CityTraffic traffic, RoadGrade grade, CityDay day)
    {
        (_root, _day) = (root, day);
        _around = new Neighbourhood(traffic, p => grade.Height(new(p.X, 0, p.Y)));
        traffic.Open = Open;
        _coats = [.. new[] { true, false }.Select(cow =>
        {
            string kind = cow ? "cow" : "dog";
            var breed = new Breed(new Anatomy(FileAccess.GetFileAsBytes($"res://animals/{kind}.hide")), cow);
            var mine = new List<Animal>();
            foreach (var stray in traffic.Strays.Where(s => s.Cow == cow))
            {
                int n = mine.Count;
                var chance = new Random(n * 31 + (cow ? 1009 : 2003));
                var body = new Body(breed, Build(cow, stray.Size < .8f, traffic.Strays.Exists(o => o.Kin == stray), chance), chance.Next());
                Mind mind = cow ? new CowMind(stray, body, _around, chance.Next()) : new DogMind(stray, body, _around, chance.Next());
                // Neighbours never wear the same coat. A calf takes after its mother, and so do most pups.
                float coat = stray.Kin is { } kin && stray.Size < .8f && chance.NextSingle() < .7f ? _all.Concat(mine).First(a => a.Self == kin).Coat.X : cow ? n * 5 % 6 : (n * 3 + 2) % 8;
                var animal = new Animal(mind, new(coat, chance.NextSingle(), (chance.NextSingle() - .5f) * .24f, .15f + .4f * chance.NextSingle()), (cow ? "Cow" : "Dog") + n);
                root.AddChild(animal.Solid);
                _solids.Add(animal.Solid.GetRid());
                mine.Add(animal);
            }
            _all.AddRange(mine);
            return new Coats(root, kind, breed.Shape, mine, cow ? 14 : 16);
        })];
        _contact = new Contact(root, _around.Ground);
        _voices = new HerdVoices(root);
    }

    private static Looks Build(bool cow, bool young, bool milks, Random chance)
    {
        float Some(float least, float most) => least + (most - least) * chance.NextSingle();
        if (cow) return young ? new(Some(.53f, .60f), 1.18f, .94f, 1.24f, .3f, 0, 0, 0, .3f, 1) : new(Some(.92f, 1.05f), Some(.96f, 1.03f), Some(.90f, 1.08f), Some(.97f, 1.03f), Some(0, .3f), 0, Some(.55f, 1.35f), Some(0, .45f), milks ? 1.12f : Some(.55f, .95f));
        if (young) return new(Some(.42f, .50f), .80f, 1.16f, 1.42f, Some(.6f, 1), Some(.1f, .4f), 1, 0, 1, 1);
        // Most have ears that tip over a little and a tail that curls up.
        return new(Some(.88f, 1.10f), Some(.93f, 1.08f), Some(.88f, 1.08f), Some(.96f, 1.05f), chance.NextSingle() < .4f ? 0 : Some(.3f, 1), chance.NextSingle() < .25f ? .15f : Some(.45f, 1));
    }

    // Whether there is a wall, a stall or a step between two places by the road.
    private bool Open(Flat from, Flat to)
    {
        var (a, b) = (new Vector3(from.X, 0, from.Y), new Vector3(to.X, 0, to.Y));
        (a.Y, b.Y) = (_around.Ground(from) + .28f, _around.Ground(to) + .28f);
        using var ray = PhysicsRayQueryParameters3D.Create(a, b, 1 | 2 | 4, _solids);
        using var hit = _root.GetWorld3D().DirectSpaceState.IntersectRay(ray);
        return hit.Count == 0;
    }

    /// <param name="viewer">Where the player is, or the car they sit in.</param>
    internal void Step(float dt, Vector3 viewer, bool afoot)
    {
        var way = Vector3.Forward.Rotated(Vector3.Up, Yaw);
        var gone = viewer - _was;
        _was = viewer;
        // They hop now and then: from one check to the next.
        var going = dt > 0 && gone.Length() < 1 ? gone / dt : default;
        _around.Going += (new Flat(going.X, going.Z) - _around.Going) * (1 - MathF.Exp(-12 * dt));
        (_around.Eyes, _around.Gaze, _around.Afoot) = (new(viewer.X, viewer.Y + 1.6f - Low, viewer.Z), new(way.X, way.Z), afoot);
        (_around.Hour, _around.Rain) = (_day.Minute / 60f % 24, _day.Rain);
        _around.Listen();
        foreach (var a in _all) a.Step(dt, viewer, _around);
        _voices.Step(_all, viewer + Vector3.Up * (1.6f - Low));
    }

    /// <summary>What a car's doors keep out of their voices, in decibels.</summary>
    internal void Listen(float quieter) => _voices.Muffled = quieter;

    /// <summary>Draws them, for one eye.</summary>
    internal void Show(Camera3D eye)
    {
        float lens = MathF.Tan(Mathf.DegToRad(71) / 2) / MathF.Tan(Mathf.DegToRad(eye.Fov) / 2);
        var view = eye.GetFrustum();
        foreach (var coats in _coats)
        {
            coats.Wet(_day.Rain);
            coats.Show(eye.GlobalPosition, view, Math.Max(1, lens));
        }
        _contact.Show(eye.GlobalPosition, _all.Select(a => a.Body));
    }

    /// <summary>The one a hand would reach from here, if it lets itself be touched.</summary>
    internal Animal? Within(Vector3 player, float yaw)
    {
        var way = Vector3.Forward.Rotated(Vector3.Up, yaw);
        Animal? best = null;
        float least = 1.55f;
        foreach (var a in _all)
        {
            if (Self(a).DistanceTo(player) > 3 || !a.Mind.Tame) continue;
            var to = (V(a.Body.Nap(.3f).At) - player) with { Y = 0 };
            if (to.Length() < least && to.Normalized().Dot(way) > .55f) (least, best) = (to.Length(), a);
        }
        return best;
        static Vector3 Self(Animal a) => a.Solid.Position;
    }

    /// <summary>Those of a kind, "Cow" or "Dog", or of them the ones that "CowLie", "DogStand", "DogWalk", or that are at something: "Dog:follows".</summary>
    internal IEnumerable<Node3D> Seen(string kind) => _all.Where(a => (a.Self.Cow ? "Cow" : "Dog") is var k && (kind == k || kind == a.Mind.Name || kind == k + a.Self.Gait || kind == k + a.Body.Stance || kind == $"{k}:{a.Mind.Doing}")).Select(a => a.Solid);
}
