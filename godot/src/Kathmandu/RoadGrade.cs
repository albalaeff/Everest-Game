using System;
using System.Collections.Generic;
using Godot;
using static Everest.Kathmandu.Streets;
using static Everest.Kathmandu.StreetMesh;

namespace Everest.Kathmandu;

/// <summary>One graded cross-section on Gate → Bridge. The route graph stays in plan.
/// Vertices are shared by pavement, floor support and the non-physical ground queries.</summary>
internal sealed class RoadGrade
{
    private static readonly Vector3 Along = Gate.DirectionTo(Bridge), Across = Along.Cross(Vector3.Up);
    private static readonly float Length = Gate.DistanceTo(Bridge);
    private const float Inset = 9.5f;
    internal const float Kerb = .06f;
    private const int Rows = 120;
    private static readonly float Step = (Length - 2 * Inset) / Rows;
    // From one rear lot to the other, including shallow mountable kerbs and both footways.
    private static readonly float[] Offsets = [-16.5f, -8.1f, -6.3f, -6, 6, 6.3f, 8.1f, 16.5f];
    private readonly Vector3[,] _grid = new Vector3[Rows + 1, Offsets.Length];

    internal RoadGrade(byte[] data)
    {
        // Same compressed COP30 registration as ValleyTerrain. This surface model approximates
        // broad relief only. Take the positive mean residual above the endpoint chord
        // at three stations around the rise, then ease back to both fixed junctions.
        float Sample(float t)
        {
            var p = Gate.Lerp(Bridge, t);
            float x = 108 + p.X / 33, z = 96 + p.Z / 37;
            int i = (int)z * 216 + (int)x;
            float Row(int k) => float.Lerp(BitConverter.ToInt16(data, k * 2),
                BitConverter.ToInt16(data, k * 2 + 2), x - (int)x);
            return float.Lerp(Row(i), Row(i + 216), z - (int)z);
        }
        const float peak = .375f;
        float residual = (Sample(.25f) + Sample(peak) + Sample(.5f)) / 3 - float.Lerp(Sample(0), Sample(1), peak);
        float rise = Mathf.Clamp(residual * .26f, 0, 1);
        for (int i = 0; i <= Rows; i++)
        {
            float s = Inset + i * Step;
            float grade = rise * Mathf.SmoothStep(12, Length * peak, s)
                * (1 - Mathf.SmoothStep(Length * peak, Length - 12, s));
            float lip = Kerb * Mathf.SmoothStep(0, 4, Mathf.Min(i, Rows - i) * Step);
            for (int j = 0; j < Offsets.Length; j++)
            {
                float u = Offsets[j];
                float y = Math.Abs(u) <= 6 ? grade : grade + lip;
                if (j == 0 || j == Offsets.Length - 1) y = 0;
                _grid[i, j] = Gate + Along * s + Across * u + Vector3.Up * y;
            }
        }
    }

    // Match the exact diagonal of the two rendered triangles, including across the
    // kerb and the falloff behind the frontages. Ignore the caller's current altitude.
    internal float Height(Vector3 p)
    {
        var offset = p - Gate;
        float row = (offset.Dot(Along) - Inset) / Step;
        if (row <= 0 || row >= Rows) return 0;
        float u = offset.Dot(Across);
        if (u <= Offsets[0] || u >= Offsets[^1]) return 0;
        int i = (int)row, j = 0;
        while (u > Offsets[j + 1]) j++;
        float a = row - i, b = Mathf.InverseLerp(Offsets[j], Offsets[j + 1], u);
        float low = _grid[i, j].Y, high = _grid[i + 1, j + 1].Y;
        return a > b ? low * (1 - a) + _grid[i + 1, j].Y * (a - b) + high * b
            : low * (1 - b) + _grid[i, j + 1].Y * (b - a) + high * a;
    }

    // Both models have 2.78 m wheelbases. Traffic has no suspension, so seat it
    // on its axle samples. Recovery uses this pitch before the live springs settle.
    internal Transform3D AxlePose(Vector3 centre, Vector3 forward)
    {
        float front = Height(centre + forward * 1.39f), rear = Height(centre - forward * 1.39f);
        centre.Y = (front + rear) / 2;
        forward.Y = (front - rear) / 2.78f;
        return new(Basis.LookingAt(forward), centre);
    }

    internal void Build(Node3D root, StreetMesh streets)
    {
        // Cut the entire vertical column out of the flat support. The four flat
        // trapezoids below stitch the rotated strip back to the edges of the cut.
        const float west = 497, east = 574, north = 30, south = 162;
        void Slab(float x0, float x1, float z0, float z1) =>
            streets.Wall(new((x0 + x1) / 2, -1, (z0 + z1) / 2), new(x1 - x0, 2, z1 - z0), floor: true);
        Slab(-960, west, -736, 736);
        Slab(east, 960, -736, 736);
        Slab(west, east, -736, north);
        Slab(west, east, south, 736);

        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        var faces = new List<Vector3>();
        void Triangle(Vector3 a, Vector3 b, Vector3 c, bool visible)
        {
            var normal = (c - a).Cross(b - a);
            if (normal.Y < 0) { (b, c) = (c, b); normal = -normal; }
            faces.Add(a);
            faces.Add(b);
            faces.Add(c);
            if (!visible) return;
            tool.SetNormal(normal.Normalized());
            tool.AddVertex(a);
            tool.AddVertex(b);
            tool.AddVertex(c);
        }
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool visible = false)
        {
            Triangle(a, b, c, visible);
            Triangle(a, c, d, visible);
        }
        int last = Offsets.Length - 1;
        for (int j = 0; j < last; j++)
        {
            (Color color, Finish kind) = j switch
            {
                3 => (new Color("626365"), Finish.Tar),
                2 or 4 => (new Color("99928a"), Finish.Paint),
                1 or 5 => (new Color("b7a99a"), Finish.Stone),
                _ => (new Color("96886b"), Finish.Stone)
            };
            color.A = (int)kind / 15f;
            tool.SetColor(color);
            for (int i = 0; i < Rows; i++)
                Quad(_grid[i, j], _grid[i + 1, j], _grid[i + 1, j + 1], _grid[i, j + 1], true);

            float x0 = float.Lerp(west, east, j / (float)last), x1 = float.Lerp(west, east, (j + 1f) / last);
            Quad(_grid[0, j], _grid[0, j + 1], P(x1, south), P(x0, south));
            Quad(_grid[Rows, j], _grid[Rows, j + 1], P(x1, north), P(x0, north));
        }
        for (int i = 0; i < Rows; i++)
        {
            float z0 = float.Lerp(south, north, i / (float)Rows), z1 = float.Lerp(south, north, (i + 1f) / Rows);
            Quad(_grid[i, 0], _grid[i + 1, 0], P(west, z1), P(west, z0));
            Quad(_grid[i, last], _grid[i + 1, last], P(east, z1), P(east, z0));
        }

        root.AddChild(new MeshInstance3D { Name = "GateBridgeSurface", Mesh = tool.Commit(), MaterialOverride = streets.Surface });
        var shape = new ConcavePolygonShape3D();
        shape.SetFaces(faces.ToArray());
        var floor = new StaticBody3D { Name = "GateBridgeFloor", CollisionLayer = 2 };
        floor.AddChild(new CollisionShape3D { Shape = shape });
        root.AddChild(floor);
    }

    internal void Markings(StreetMesh streets)
    {
        float apron = 12 * .36f;
        float yaw = Mathf.Atan2(Along.X, Along.Z);
        foreach (int side in new[] { -1, 1 })
        {
            var end = (side < 0 ? Gate : Bridge) + Along * (side * (apron - Inset) / 2);
            streets.Box(end - Vector3.Up * .04f, new(12, .08f, apron + Inset), new("626365"), yaw, Finish.Tar, 0);
            Stripe(8.5f, Length - 8.5f, side * 5.71f, .09f, Gold);
        }
        for (float i = 8; i < Length - 7; i += 8) Stripe(i - 1.9f, i + 1.9f, 0, .105f, White);
        for (float x = -5; x < 6; x += .85f)
            streets.Box(Gate + Along * 10 + Across * x + Vector3.Up * .018f, new(.45f, .01f, 2.6f), White, yaw);

        void Stripe(float from, float to, float u, float width, Color color)
        {
            Vector3 At(float s)
            {
                var p = Gate + Along * s + Across * u;
                return p + Vector3.Up * (Height(p) + .009f);
            }
            for (float s = from; s < to; s += 1)
                streets.Beam(At(s), At(Math.Min(s + 1, to)), width, color, 1, .01f);
        }
    }
}
