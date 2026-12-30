using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Everest.Kathmandu.Streets;

namespace Everest.Kathmandu;

/// <summary>A motorbike or scooter left at a front wall.</summary>
internal readonly record struct ParkedBike(Transform3D At, Color Paint, bool Scooter);

/// <summary>Unoccupied vehicles on the two paved, level pads. These do not draw from
/// the street-life random stream or join the four-wheel traffic controller.</summary>
internal static class ParkedTransport
{
    private readonly record struct Bay(string Model, string Paint, Vector3 At, float Yaw, string? Name = null);

    // Stay south of the pickup walk at Z=157 and clear of the tree row at Z=170.
    // The bus's passenger door faces the walk. The rickshaw waits at the west edge of Durbar Square.
    private static readonly Bay[] Bays =
    [
        new("Bus", "117472", P(627, 163.5f), -90),
        new("Tempo", "f1f0e5", P(636, 163), 82),
        new("Freight", "a43730", P(650, 175), 7),
        new("Moto", "af3230", P(648.7f, 163), 8),
        new("Scooter", "7da7a4", P(650.15f, 163.25f), -5),
        new("Bicycle", "265361", P(651.6f, 163.1f), 3),
        new("Moto", "344d68", P(652.95f, 163.04f), -7, "Moto2"),
        new("Scooter", "e1d7bc", P(654.4f, 163.25f), 9, "Scooter2"),
        new("Rickshaw", "b22c43", P(-644, 56), -48),
        new("Scooter", "214646", P(-647, 51), 24, "SquareScooter")
    ];

    internal static void Build(Node3D root, RoadGrade grade, CityFleet fleet, Action<ShaderMaterial> register)
    {
        var row = new Node3D { Name = "ParkedTransport" };
        root.AddChild(row);
        for (int i = 0; i < Bays.Length; i++)
        {
            var bay = Bays[i];
            var body = new StaticBody3D
            {
                Name = bay.Name ?? bay.Model,
                CollisionLayer = 8,
                CollisionMask = 0,
                // Landmarks.Paving has its top face 4 mm above the shared physics surface.
                Position = bay.At + Vector3.Up * (grade.Height(bay.At) + .004f),
                RotationDegrees = Vector3.Up * bay.Yaw
            };
            row.AddChild(body);
            if (bay.Model is "Bicycle" or "Rickshaw")
            {
                var paint = FleetFinish.Cycle(new Color(bay.Paint));
                register(paint);
                Fit(body, CityFleet.Load(bay.Model), paint);
                Solid(body, bay.Model);
                continue;
            }
            Stand(body, fleet, fleet.Kind(bay.Model), new(bay.Paint), i);
            body.AddChild(fleet.Kind(bay.Model).Solid());
        }
    }

    /// <summary>The bikes along the streets, drawn a small block at a time. Their houses hold the collision.</summary>
    internal static void Along(Node3D root, IEnumerable<ParkedBike> bikes, CityFleet fleet, Material paint)
    {
        const float cell = 12;
        foreach (var model in bikes.GroupBy(b => b.Scooter))
        {
            var kind = fleet.Kind(model.Key ? "Scooter" : "Moto");
            var near = Levels(Whole(kind, false));
            var far = Levels(Whole(kind, true));
            // Godot measures range from the centre of the batch. Switch both rows at the same point.
            var shape = near.GetAabb().Merge(far.GetAabb());
            foreach (var block in model.GroupBy(b => (Mathf.FloorToInt(b.At.Origin.X / cell), Mathf.FloorToInt(b.At.Origin.Z / cell))))
            {
                var row = block.ToArray();
                var close = Draw(near, row.Length, 0, 26, true);
                var distant = Draw(far, row.Length, 26, 120, false);
                var bounds = new Aabb();
                float wear = .3f + .5f * (row.Length * 7 % 10) / 10f;
                for (int i = 0; i < row.Length; i++)
                {
                    var pose = row[i].At * Leaning;
                    var finish = CityFleet.BatchFinish(row[i].Paint, wear);
                    bounds = i == 0 ? pose * shape : bounds.Merge(pose * shape);
                    close.SetInstanceTransform(i, pose);
                    distant.SetInstanceTransform(i, pose);
                    close.SetInstanceCustomData(i, finish);
                    distant.SetInstanceCustomData(i, finish);
                }
                close.CustomAabb = distant.CustomAabb = bounds;
            }
        }

        // A bike is 35,000 triangles up close: let the engine thin it as it shrinks on screen.
        static Mesh Levels(Mesh mesh)
        {
            var made = new ImporterMesh();
            for (int i = 0; i < mesh.GetSurfaceCount(); i++) made.AddSurface(Mesh.PrimitiveType.Triangles, mesh.SurfaceGetArrays(i));
            made.GenerateLods(60, 0, new Godot.Collections.Array());
            return made.GetMesh();
        }

        MultiMesh Draw(Mesh mesh, int count, float from, float to, bool shadow)
        {
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = count };
            var node = new MultiMeshInstance3D
            {
                Multimesh = many, MaterialOverride = paint, VisibilityRangeBegin = from, VisibilityRangeEnd = to,
                CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
            };
            node.SetInstanceShaderParameter("plate", (float)(count % 6));
            root.AddChild(node);
            return many;
        }
    }

    // A parked bike rests on its side stand, the bars turned to the left.
    private static readonly Transform3D Leaning = new(new Basis(Vector3.Back, Mathf.DegToRad(5)), Vector3.Zero);
    private const float Lock = .45f;

    // Distance includes the straight fork, but only Proxy has its wheels baked in.
    private static ArrayMesh Whole(FleetKind kind, bool far)
    {
        using var whole = new SurfaceTool();
        whole.Begin(Mesh.PrimitiveType.Triangles);
        var turned = far ? Transform3D.Identity : kind.Turned(Lock);
        whole.AppendFrom(kind.Parts[far ? "Distance" : "Body"].Mesh, 0, Transform3D.Identity);
        if (!far)
        {
            whole.AppendFrom(kind.Parts["Stand"].Mesh, 0, Transform3D.Identity);
            whole.AppendFrom(kind.Parts["Fork"].Mesh, 0, turned);
        }
        var wheel = kind.Parts[far ? "WheelFar" : "Wheel"].Mesh;
        whole.AppendFrom(wheel, 0, turned * new Transform3D(Basis.Identity, kind.Hubs[0]));
        whole.AppendFrom(wheel, 0, new(Basis.Identity, kind.Hubs[1]));
        return whole.Commit();
    }

    // Visibility range is measured from the AABB centre. Every component gets the same body-space box,
    // so that a long bus never loses an axle before the rest switches.
    internal static void Stand(StaticBody3D body, CityFleet fleet, FleetKind kind, Color paint, int serial)
    {
        var middle = kind.Parts["Distance"].Mesh;
        var bounds = middle.GetAabb().Expand(Vector3.Zero);
        float change = kind.Long ? 66 : 38;
        void Show(Mesh mesh, Transform3D at, string name, bool near)
        {
            var node = Model.Part(body, mesh, Vector3.Zero);
            if (kind.Bike) at = Leaning * at;
            node.Transform = at;
            node.Name = name;
            node.CustomAabb = at.AffineInverse() * bounds;
            node.MaterialOverride = name.Contains("Glass") ? fleet.Glass : fleet.Paint;
            CityFleet.Dress(node, paint, .25f + .5f * (serial * 3 % 7) / 7, kind.Plate(serial));
            node.VisibilityRangeBegin = near ? 0 : change;
            node.VisibilityRangeEnd = near ? change : 205;
            if (!near || name.Contains("Glass")) node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        foreach (var (name, part) in kind.Parts)
        {
            if (name is "Distance" or "Proxy" || name.StartsWith("Wheel")) continue;
            Show(part.Mesh, name.StartsWith("Fork") ? kind.Turned(Lock) : Transform3D.Identity, name, true);
        }
        Show(middle, Transform3D.Identity, "Distance", false);
        for (int i = 0; i < kind.Hubs.Length; i++)
        {
            var at = new Transform3D(FleetKind.Facing(kind.Hubs[i]), kind.Hubs[i]);
            Show(kind.Parts["WheelFar"].Mesh, at, "WheelFar" + i, false);
            if (kind.Bike && i == 0) at = kind.Turned(Lock) * at;
            Show(kind.Parts["Wheel"].Mesh, at, "Wheel" + i, true);
        }
    }

    private static void Fit(StaticBody3D body, Dictionary<string, CityFleet.Part> parts, ShaderMaterial paint)
    {
        var bounds = new Aabb();
        foreach (var part in parts.Values)
        {
            var box = part.Mesh.GetAabb();
            bounds = bounds.Merge(new Aabb(box.Position + part.Origin, box.Size));
        }
        foreach (var (name, part) in parts)
        {
            var node = Model.Part(body, part.Mesh, part.Origin);
            node.Name = name;
            node.CustomAabb = new Aabb(bounds.Position - part.Origin, bounds.Size);
            node.MaterialOverride = paint;
            node.VisibilityRangeBegin = name == "Distance" ? 38 : 0;
            node.VisibilityRangeEnd = name == "Distance" ? 205 : 38;
            if (part.Origin != Vector3.Zero) node.SetInstanceShaderParameter("part_origin", part.Origin);
            if (name == "Distance") node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }

    private static void Solid(StaticBody3D body, string model)
    {
        // Keep the hood and the bars out of the solid footprint.
        void Box(float width, float height, float length, float z = 0) =>
            body.AddChild(new CollisionShape3D
            {
                Position = new(0, .02f + height / 2, z),
                Shape = new BoxShape3D { Size = new(width, height, length) }
            });

        if (model == "Bicycle") { Box(.35f, 1.02f, 1.75f); return; }
        Box(1.35f, 1.78f, 1.22f, .57f);
        Box(.53f, 1.02f, 1.30f, -.69f);
    }
}
