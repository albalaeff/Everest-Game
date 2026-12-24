using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu.Animals;
using Everest.Core.Kathmandu.Traffic;
using Godot;
using Flat = System.Numerics.Vector2;

namespace Everest.Kathmandu;

/// <summary>The dogs and cows that live in the streets, as they are seen: a model over each <see cref="Stray"/>
/// that drivers go round. Built by tools/animals.</summary>
internal sealed class Herd
{
    private sealed class Animal(Stray self, Beast beast, StaticBody3D body, Skeleton3D bones, int[] index, int[] parent, float size)
    {
        internal readonly Stray Self = self;
        internal readonly StaticBody3D Body = body;
        private readonly Transform3D[] _now = new Transform3D[index.Length];
        private float _owed;

        internal void Step(float dt, Vector3 viewer, RoadGrade grade)
        {
            float far = Body.Position.DistanceTo(viewer);
            Body.Visible = far < (Self.Cow ? 280 : 170);
            // Further off it moves in fewer, longer steps.
            _owed += dt;
            if (_owed < (far < 45 ? 0 : far < 110 ? 1 / 31f : .25f)) return;
            float gone = _owed;
            _owed = 0;
            Flat at = Self.At, heading = Self.Heading, eye = Streets.Plan(viewer);
            float Ground(Flat p) => grade.Height(new(p.X * size, 0, p.Y * size)) / size;
            beast.Step(gone, at / size, heading, Self.Speed / size, Self.Gait, far < (Self.Cow ? 4 : 5.5f) ? eye / size : null, Ground);
            var place = new Transform3D(new Basis(new(-heading.Y, 0, heading.X), Vector3.Up, new(-heading.X, 0, -heading.Y)), new(at.X, Ground(at / size) * size, at.Y));
            if (!place.IsEqualApprox(Body.Transform)) Body.Transform = place;
            if (!Body.Visible) return;
            for (int i = 0; i < _now.Length; i++)
            {
                var f = beast.Bones[i];
                _now[i] = new(new(f.X.X, f.X.Y, f.X.Z), new(f.Y.X, f.Y.Y, f.Y.Z), new(f.Z.X, f.Z.Y, f.Z.Z), new(f.At.X, f.At.Y, f.At.Z));
                bones.SetBonePose(index[i], parent[i] < 0 ? _now[i] : _now[parent[i]].AffineInverse() * _now[i]);
            }
        }
    }

    private readonly List<Animal> _all = [];
    private readonly RoadGrade _grade;

    // Coat, back, points, white; how strong the last three are, and how much is patched.
    private static readonly (string Coat, string Dark, string Points, string White, float Back, float Pointed, float Bleached, float Patched)[] Dogs =
    [
        ("a8713a", "5b3a1f", "2a1c14", "e4d9c6", .55f, .6f, .75f, 0),
        ("17130f", "100d0b", "8a5327", "d9cfbf", .7f, .35f, .5f, 0),
        ("b98f5c", "8d6538", "33241a", "ece4d4", .4f, .5f, .9f, .42f),
        ("6d4527", "3a2415", "1d140e", "d8ccb8", .8f, .5f, .35f, 0),
        ("ded3bf", "c9b896", "b08a5c", "efe9dc", .5f, .55f, .8f, 0),
        ("3b332c", "211c18", "16120f", "cfc4b2", .8f, .6f, .6f, .33f),
        ("c08a4c", "9a6a35", "a06c38", "efe6d6", .5f, .35f, .85f, 0)
    ];
    private static readonly (string Coat, string Dark, string Points, string White, float Back, float Pointed, float Bleached, float Patched)[] Cows =
    [
        ("8a4f2b", "57301b", "2b1a12", "d9cbb6", .6f, .6f, .35f, 0),
        ("1c1815", "110f0d", "0f0d0c", "e2dacb", .6f, .5f, .3f, 0),
        ("c9c0b0", "7e776d", "4a443e", "e6dfd1", .8f, .55f, .6f, 0),
        ("211c19", "14110f", "171412", "e8e1d3", .4f, .3f, .8f, .47f),
        ("b98a58", "8a5f38", "4a3323", "e6dac5", .6f, .55f, .7f, 0),
        ("7b4426", "5e321c", "3a2216", "ece3d2", .4f, .4f, .8f, .4f)
    ];

    internal Herd(Node3D root, CityTraffic traffic, RoadGrade grade)
    {
        _grade = grade;
        var shader = GD.Load<Shader>("res://shaders/animal.gdshader");
        foreach (bool cow in new[] { true, false })
        {
            var scene = GD.Load<PackedScene>($"res://animals/{(cow ? "Cow" : "Dog")}.glb");
            var coats = (cow ? Cows : Dogs).Select((c, i) =>
            {
                var m = new ShaderMaterial { Shader = shader };
                m.SetShaderParameter("coat", new Color(c.Coat));
                m.SetShaderParameter("dark", new Color(c.Dark));
                m.SetShaderParameter("points", new Color(c.Points));
                m.SetShaderParameter("white", new Color(c.White));
                m.SetShaderParameter("back", c.Back);
                m.SetShaderParameter("pointed", c.Pointed);
                m.SetShaderParameter("bleached", c.Bleached);
                m.SetShaderParameter("patched", c.Patched);
                m.SetShaderParameter("birth", 3.7f + i * 1.93f);
                m.SetShaderParameter("hairs", cow ? 190f : 330f);
                m.SetShaderParameter("spots", cow ? 2.1f : 7.5f);
                return m;
            }).ToArray();
            Build? build = null;
            int n = 0;
            foreach (var stray in traffic.Strays.Where(s => s.Cow == cow))
            {
                var model = scene.Instantiate<Node3D>();
                var bones = (Skeleton3D)model.FindChildren("*", "Skeleton3D", true, false)[0];
                var skin = (MeshInstance3D)model.FindChildren("*", "MeshInstance3D", true, false)[0];
                var index = Build.Names.Select(b => bones.FindBone(b)).ToArray();
                build ??= new Build(cow, Build.Names.Zip(index).ToDictionary(p => p.First, p =>
                {
                    var at = bones.GetBoneGlobalRest(p.Second).Origin;
                    return new System.Numerics.Vector3(at.X, at.Y, at.Z);
                }));
                skin.MaterialOverride = coats[(n * 3 + (cow ? 0 : 2)) % coats.Length];
                // It bends well out of the box it stands in.
                skin.CustomAabb = cow ? new Aabb(new(-1, -.3f, -1.7f), new(2, 2.2f, 3.2f)) : new Aabb(new(-.5f, -.2f, -.9f), new(1, 1.2f, 1.7f));
                float size = 1 + ((n * 7 + 3) % 10 - 4.5f) * .018f;
                var body = new StaticBody3D { Name = (cow ? "Cow" : "Dog") + n, CollisionLayer = 8, CollisionMask = 0 };
                body.AddChild(new CollisionShape3D
                {
                    Shape = new BoxShape3D { Size = (cow ? new Vector3(.6f, 1.3f, 1.9f) : new Vector3(.24f, .55f, .8f)) * size },
                    Position = new Vector3(0, cow ? .68f : .29f, cow ? -.1f : -.05f) * size
                });
                model.Scale = Vector3.One * size;
                body.AddChild(model);
                root.AddChild(body);
                _all.Add(new(stray, new Beast(build, n + (cow ? 100 : 500)), body, bones, index,
                    index.Select(i => Array.IndexOf(index, bones.GetBoneParent(i))).ToArray(), size));
                n++;
            }
        }
    }

    internal void Step(float dt, Vector3 viewer)
    {
        foreach (var a in _all) a.Step(dt, viewer, _grade);
    }

    /// <summary>Those of a kind, "Cow" or "Dog", or of them the ones that "CowLie", "DogStand" or "DogWalk".</summary>
    internal IEnumerable<Node3D> Seen(string kind) => _all.Where(a => (a.Self.Cow ? "Cow" : "Dog") is var k && (kind == k || kind == k + a.Self.Gait)).Select(a => a.Body);
}
