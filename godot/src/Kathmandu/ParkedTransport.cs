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

    internal static void Build(Node3D root, RoadGrade grade, Action<ShaderMaterial> register)
    {
        var row = new Node3D { Name = "ParkedTransport" };
        root.AddChild(row);
        var glass = FleetFinish.Glass(linear: true);
        register(glass);
        var models = new Dictionary<string, Dictionary<string, CityFleet.Part>>();
        foreach (var bay in Bays)
        {
            if (!models.TryGetValue(bay.Model, out var parts))
                models.Add(bay.Model, parts = CityFleet.Load(bay.Model));
            var paint = FleetFinish.Body(new Color(bay.Paint), linear: true);
            register(paint);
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
            Fit(body, parts, paint, glass);
            Contacts(body, bay.Model);
        }
    }

    /// <summary>The bikes along the streets, drawn a small block at a time. Their houses hold the collision.</summary>
    internal static void Along(Node3D root, IEnumerable<ParkedBike> bikes, Action<ShaderMaterial> register)
    {
        const float cell = 12;
        var paint = FleetFinish.Body(Colors.White, linear: true);
        paint.SetShaderParameter("proxy_instance", true);
        register(paint);
        foreach (var kind in bikes.GroupBy(b => b.Scooter))
        {
            var parts = CityFleet.Load(kind.Key ? "Scooter" : "Moto");
            using var whole = new SurfaceTool();
            foreach (var (name, part) in parts)
                if (name is not ("Distance" or "Windows" or "Driver")) whole.AppendFrom(part.Mesh, 0, new(Basis.Identity, part.Origin));
            var near = Levels(whole.Commit());
            var far = Levels(parts["Distance"].Mesh);
            foreach (var block in kind.GroupBy(b => (Mathf.FloorToInt(b.At.Origin.X / cell), Mathf.FloorToInt(b.At.Origin.Z / cell))))
            {
                Draw(near, block, 0, 26, true);
                Draw(far, block, 26, 120, false);
            }
        }

        // A bike is 34,000 triangles up close: let the engine thin it as it shrinks on screen.
        static Mesh Levels(Mesh mesh)
        {
            var made = new ImporterMesh();
            for (int i = 0; i < mesh.GetSurfaceCount(); i++) made.AddSurface(Mesh.PrimitiveType.Triangles, mesh.SurfaceGetArrays(i));
            made.GenerateLods(60, 0, new Godot.Collections.Array());
            return made.GetMesh();
        }

        void Draw(Mesh mesh, IEnumerable<ParkedBike> block, float from, float to, bool shadow)
        {
            var row = block.ToArray();
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = row.Length };
            for (int i = 0; i < row.Length; i++)
            {
                many.SetInstanceTransform(i, row[i].At);
                many.SetInstanceCustomData(i, row[i].Paint.SrgbToLinear());
            }
            root.AddChild(new MultiMeshInstance3D
            {
                Multimesh = many, MaterialOverride = paint, VisibilityRangeBegin = from, VisibilityRangeEnd = to,
                CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
            });
        }
    }

    private static void Fit(StaticBody3D body, Dictionary<string, CityFleet.Part> parts,
        ShaderMaterial paint, ShaderMaterial glass)
    {
        // Visibility range is measured from the AABB centre. Give every component the
        // same body-space box so a long bus never loses an axle before the rest switches.
        var bounds = new Aabb();
        foreach (var part in parts.Values)
        {
            var box = part.Mesh.GetAabb();
            bounds = bounds.Merge(new Aabb(box.Position + part.Origin, box.Size));
        }
        float change = bounds.Size.Z > 5 ? 66 : 38;
        foreach (var (name, part) in parts)
        {
            if (name == "Driver") continue;
            var node = Model.Part(body, part.Mesh, part.Origin);
            node.Name = name;
            node.CustomAabb = new Aabb(bounds.Position - part.Origin, bounds.Size);
            node.MaterialOverride = name == "Windows" ? glass : paint;
            node.VisibilityRangeBegin = name == "Distance" ? change : 0;
            node.VisibilityRangeEnd = name == "Distance" ? 205 : change;
            if (part.Origin != Vector3.Zero) node.SetInstanceShaderParameter("part_origin", part.Origin);
            if (name is "Distance" or "Windows") node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }

    private static void Contacts(StaticBody3D body, string model)
    {
        // Keep mirrors and fabric overhangs out of the solid footprint.
        void Box(float width, float height, float length, float z = 0) =>
            body.AddChild(new CollisionShape3D
            {
                Position = new(0, .02f + height / 2, z),
                Shape = new BoxShape3D { Size = new(width, height, length) }
            });

        switch (model)
        {
            case "Bus": Box(2.42f, 2.94f, 8.67f); break;
            case "Freight": Box(2.42f, 2.91f, 7.12f, -.087f); break;
            case "Tempo": Box(1.54f, 1.94f, 3.35f, .16f); break;
            case "Rickshaw":
                Box(1.35f, 1.78f, 1.22f, .57f);
                Box(.53f, 1.02f, 1.30f, -.69f);
                break;
            case "Moto": Box(.55f, 1.03f, 2.01f, .02f); break;
            case "Scooter": Box(.54f, 1.04f, 1.79f, .04f); break;
            case "Bicycle": Box(.35f, 1.02f, 1.75f); break;
        }
    }
}
