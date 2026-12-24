using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu.Traffic;
using Everest.Kathmandu.Asan;
using Godot;

namespace Everest.Kathmandu;

/// <summary>What stands in the carriageway by the kerb, as <see cref="Streets.Roadside"/> has set it out: cars left
/// there for the day, hawkers' barrows with their fruit, holes in the road behind barriers.</summary>
internal sealed class Kerbside
{
    /// <summary>Where each barrow's hawker stands, and the way they look: over the fruit.</summary>
    internal readonly List<(Vector3 At, float Yaw)> Hawkers = [];

    private const float Near = 46;
    private readonly Node3D _root = new() { Name = "Kerbside" };
    private readonly CityFleet _fleet;
    private readonly RoadGrade _grade;
    private readonly Material _fruit;
    private readonly Dictionary<string, CityFleet.Part> _works = CityFleet.Load("Works");

    internal Kerbside(Node3D root, CityFleet fleet, RoadGrade grade, Material fruit, List<(Way Way, Fixture Thing)> things)
    {
        (_fleet, _grade, _fruit) = (fleet, grade, fruit);
        root.AddChild(_root);
        for (int i = 0; i < things.Count; i++)
        {
            var (way, thing) = things[i];
            if (thing.Kind == "Works") Dig(way, thing, i);
            else if (thing.Kind == "Cart") Barrow(way, thing, i);
            else Car(way, thing, i);
        }
        GD.Print($"Kerbside: {things.Count(t => t.Thing.Kind == "Cart")} barrows, {things.Count(t => t.Thing.Kind == "Works")} roadworks, " +
            $"{things.Count(t => t.Thing.Kind is not ("Cart" or "Works"))} parked cars");
    }

    private static Vector3 On(Way way, float s, Fixture thing)
    {
        var p = way.At(s, (thing.Left + thing.Right) / 2);
        return new(p.X, 0, p.Y);
    }

    /// <summary>For pictures: everything that stands there, "Parked", "Barrow" and "Roadworks" with a number.</summary>
    internal IEnumerable<Node3D> Bodies => _root.GetChildren().OfType<Node3D>();

    private StaticBody3D Body(string name, Transform3D at)
    {
        var body = new StaticBody3D { Name = name, CollisionLayer = 8, CollisionMask = 0, Transform = at };
        _root.AddChild(body);
        return body;
    }

    private void Car(Way way, Fixture thing, int serial)
    {
        var kind = _fleet.Kind(thing.Kind);
        float axle = thing.To - Machine.Of(thing.Kind).Nose;
        var pose = _grade.AxlePose(On(way, axle, thing), On(way, axle - kind.Wheelbase, thing), kind.Track);
        pose.Origin -= pose.Basis.Z * kind.Middle;
        var body = Body("Parked" + serial, pose);
        ParkedTransport.Stand(body, _fleet, kind, kind.Paints[serial % kind.Paints.Length], serial);
        body.AddChild(kind.Solid());
    }

    // The hawker has the barrow behind and the shade over the scales, and looks back over the fruit.
    private void Barrow(Way way, Fixture thing, int serial)
    {
        var kind = _fleet.Kind("Thela");
        float middle = thing.From + 1.02f;
        var pose = _grade.AxlePose(On(way, middle - kind.Wheelbase / 2, thing), On(way, middle + kind.Wheelbase / 2, thing), kind.Track);
        var body = Body("Barrow" + serial, pose);
        ParkedTransport.Stand(body, _fleet, kind, kind.Paints[serial % kind.Paints.Length], serial);
        body.AddChild(kind.Solid());
        var random = new Random(serial);
        Good[] goods = [Good.Orange, Good.Apple, Good.Lemon, Good.Banana];
        var deck = kind.Places["Fruit"];
        for (int half = 0; half < 2; half++)
        {
            var good = goods[(serial + half) % 4];
            var fruit = Wares.Mound(random, good, .42f, .34f, .19f).ToArray();
            for (int level = 0; level < Wares.Levels; level++)
            {
                var heap = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = Wares.Mesh(good, level), InstanceCount = fruit.Length };
                for (int i = 0; i < fruit.Length; i++)
                {
                    heap.SetInstanceTransform(i, new(Basis.FromEuler(new(fruit[i].P.X * 9 % .8f, fruit[i].Around + i, fruit[i].P.Z * 9 % .8f)), fruit[i].P));
                    heap.SetInstanceColor(i, Colors.White.Darkened(i * .37f % .2f));
                }
                body.AddChild(new MultiMeshInstance3D
                {
                    Multimesh = heap, MaterialOverride = _fruit, Position = deck + new Vector3(0, 0, half * .74f - .37f),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeBegin = level == 0 ? 0 : Wares.Until[level - 1],
                    VisibilityRangeEnd = level == Wares.Levels - 1 ? 70 : Wares.Until[level]
                });
            }
        }
        var at = On(way, thing.To - .42f, thing);
        Hawkers.Add((at with { Y = _grade.Height(at) }, MathF.Atan2(way.Along.X, way.Along.Y)));
    }

    private void Dig(Way way, Fixture thing, int serial)
    {
        float middle = (thing.From + thing.To) / 2;
        var pose = _grade.AxlePose(On(way, middle + 2.6f, thing), On(way, middle - 2.6f, thing), .9f);
        var body = Body("Roadworks" + serial, pose);
        foreach (var (name, begin, end) in new[] { ("Body", 0f, Near), ("Distance", Near, 260f) })
        {
            var node = Model.Part(body, _works[name].Mesh, Vector3.Zero);
            node.Name = name;
            node.MaterialOverride = _fleet.Paint;
            CityFleet.Dress(node, Colors.White, .6f, 0);
            (node.VisibilityRangeBegin, node.VisibilityRangeEnd) = (begin, end);
            if (begin > 0) node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        // The barriers, the drums along the road and the heap by the kerb.
        foreach (var (x, y, z, w, h, d) in new[] { (0f, .5f, -3.85f, 2.4f, 1f, .5f), (0, .5f, 3.8f, 2.4f, 1, .5f), (.93f, .45f, 0, .6f, .9f, 6.6f), (-.35f, .3f, .1f, 1.5f, .6f, 5.4f) })
            body.AddChild(new CollisionShape3D { Position = new(x, y, z), Shape = new BoxShape3D { Size = new(w, h, d) } });
    }
}
