using System;
using System.Collections.Generic;
using Godot;

namespace Everest.Kathmandu;

/// <summary>The expedition's own wagon: Hero.glb, which tools/fleet/hero.py draws round the cabin, the wheels,
/// the wipers and the tailgate's pin that are the game's. Metres from the road at rest, nose towards -z.</summary>
internal sealed class ExpeditionBody
{
    /// <summary>The body's origin is the centre of mass, the model's is on the road.</summary>
    internal static readonly Vector3 Road = Vector3.Down * .67f;
    /// <summary>How far out the tyres stand.</summary>
    internal const float Track = .872f;
    private const float Wear = .3f;
    private const int Plate = 15;
    private static readonly Color Paint = new("eab354");

    private readonly CityFleet _fleet;
    private readonly Dictionary<string, CityFleet.Part> _parts = CityFleet.Load("Hero");
    private readonly List<GeometryInstance3D> _mirrors = [];
    private float _travelled;

    /// <summary>The metal, the lining and the lamps, seen from the street and from the seat.</summary>
    internal MeshInstance3D Shell { get; }
    internal Mesh Wheel => _parts["Wheel"].Mesh;
    internal ShaderMaterial Panes => _fleet.Glass;
    /// <summary>Where its lamps are on the chassis.</summary>
    internal Vector3[] Heads { get; }
    internal Vector3[] Tails { get; }
    internal ExpeditionWipers Wipers { get; }
    internal Tailgate Hatch { get; }
    internal DriverDoor Door { get; }

    internal ExpeditionBody(Node3D car, CityFleet fleet, Action<ShaderMaterial> register)
    {
        _fleet = fleet;
        Heads = Array.ConvertAll(FleetKind.Lamps(_parts, 8), lamp => lamp + Road);
        Tails = Array.ConvertAll(FleetKind.Lamps(_parts, 9), lamp => lamp + Road);
        Shell = Hang(car, "Body", Road);
        Hang(car, "Glass", Road, fleet.Glass);
        var screen = FleetFinish.Windscreen();
        register(screen);
        var windscreen = Hang(car, "WindscreenGlass", Road, screen);
        windscreen.Name = "Windscreen";
        Wipers = new ExpeditionWipers(car, windscreen, screen);
        Hatch = new Tailgate(car, this);
        Door = new DriverDoor(car, this);
    }

    /// <summary>One part of the model, in the car's finish or as a pane.</summary>
    internal MeshInstance3D Hang(Node3D parent, string name, Vector3 at, ShaderMaterial? pane = null)
    {
        var node = Model.Part(parent, _parts[name].Mesh, at);
        node.Name = name;
        node.MaterialOverride = pane ?? _fleet.Paint;
        if (pane != null) node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        CityFleet.Dress(node, Paint, Wear, Plate);
        _mirrors.Add(node);
        return node;
    }

    internal MeshInstance3D Tyre(Node3D car, Vector3 at)
    {
        var node = Model.Part(car, Wheel, at);
        node.MaterialOverride = _fleet.Paint;
        CityFleet.Dress(node, Paint, Wear, Plate);
        return node;
    }

    /// <summary>The street slides over the paint as the wagon goes by it.</summary>
    internal void Pass(float metres)
    {
        if (Mathf.Abs(metres) < .0005f) return;
        _travelled += metres;
        foreach (var part in _mirrors) part.SetInstanceShaderParameter("travelled", _travelled);
    }

    // Hard creases keep the facets of the sheet metal distinct. Godot uses clockwise faces.
    internal sealed class Panels
    {
        private readonly SurfaceTool _tool = new();
        internal Panels() => _tool.Begin(Mesh.PrimitiveType.Triangles);

        internal void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            var normal = (c - a).Cross(b - a);
            if (normal.LengthSquared() < 1e-14f) return;
            _tool.SetNormal(normal.Normalized());
            _tool.SetColor(color);
            _tool.AddVertex(a);
            _tool.AddVertex(b);
            _tool.AddVertex(c);
        }

        internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            Triangle(a, b, c, color);
            Triangle(a, c, d, color);
        }

        internal void Pair(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            static Vector3 Flip(Vector3 p) => new(-p.X, p.Y, p.Z);
            Quad(a, b, c, d, color);
            Quad(Flip(a), Flip(d), Flip(c), Flip(b), color);
        }

        internal void Bezel(Vector3 centre, float radius, Color rim, Color face, bool front = false)
        {
            var depth = (front ? Vector3.Back : Vector3.Forward) * .009f;
            Vector3 Edge(int i)
            {
                float angle = (front ? i : -i) * Mathf.Tau / 40;
                return new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
            }
            var a = Edge(0);
            for (int i = 1; i <= 40; i++)
            {
                var b = Edge(i);
                Quad(centre + a + depth, centre + b + depth, centre + b, centre + a, rim);
                Quad(centre + a, centre + b, centre + b * .949f, centre + a * .949f, rim);
                Triangle(centre + a * .949f, centre + b * .949f, centre, face);
                a = b;
            }
        }

        internal ArrayMesh Finish(float roughness, bool glass = false)
        {
            _tool.SetMaterial(new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                Roughness = roughness,
                Transparency = glass ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
                AlbedoColor = new Color(1f, 1f, 1f, glass ? .43f : 1f)
            });
            return _tool.Commit();
        }
    }
}
