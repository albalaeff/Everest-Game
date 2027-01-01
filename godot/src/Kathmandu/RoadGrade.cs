using Godot;
using Strip = Everest.Kathmandu.RoadSurface.Strip;
using System;
using System.Collections.Generic;
using System.Linq;
using Everest.Core.Kathmandu;
using static Everest.Kathmandu.CityRelief;
using static Everest.Kathmandu.Streets;
using static System.MathF;

namespace Everest.Kathmandu;

/// <summary>Cut the street edges into the terrain triangles. Rendering, suspension rays,
/// pedestrians and traffic all use the same vertices, including the ramps at the kerbs.</summary>
internal sealed class RoadGrade
{
    private readonly record struct Face(Vector3 A, Vector3 B, Vector3 C);
    private readonly List<Face>[] _cells = new List<Face>[Nx * Nz];
    private static float Cross(Vector3 a, Vector3 b) => a.X * b.Z - a.Z * b.X;

    internal float WalkHeight(Vector3 p) => Height(p) + Shechen.Site.Raised(p);

    internal float Height(Vector3 p)
    {
        int i = (int)Floor(p.X / Step) + East / Step, j = (int)Floor(p.Z / Step) + SouthEdge / Step;
        if (i < 0 || j < 0 || i >= Nx || j >= Nz) return 0;
        // Interpolate on the drawn diagonal, including for points on a shared edge.
        foreach (var (a, b, c) in _cells[j * Nx + i])
        {
            float area = Cross(b - a, c - a);
            float u = Cross(p - a, c - a), v = Cross(b - a, p - a);
            float epsilon = Min(.0007f, area * .002f);
            if (u >= -epsilon && v >= -epsilon && u + v <= area + epsilon)
                return a.Y + ((b.Y - a.Y) * u + (c.Y - a.Y) * v) / area;
        }
        throw new InvalidOperationException($"Missing ground at {p}");
    }

    // A ray exactly on a shared edge can round outside both triangles. Sample a
    // sub-millimetre pair on either side. Require continuous support on BOTH sides,
    // so a wheel cannot acquire traction past a drop or outside its spring travel.
    internal static Godot.Collections.Dictionary Contact(PhysicsDirectSpaceState3D space,
        PhysicsRayQueryParameters3D ray)
    {
        var hit = space.IntersectRay(ray);
        if (hit.Count != 0) return hit;
        var from = ray.From;
        var to = ray.To;
        var delta = new Vector3(.0006f, 0, .0004f);
        ray.From = from - delta;
        ray.To = to - delta;
        var left = space.IntersectRay(ray);
        ray.From = from + delta;
        ray.To = to + delta;
        var right = space.IntersectRay(ray);
        ray.From = from;
        ray.To = to;
        if (left.Count == 0 || right.Count == 0) return hit;
        var a = left["position"].AsVector3();
        var b = right["position"].AsVector3();
        if (Abs(a.Y - b.Y) > .001f) return hit;
        left["position"] = (a + b) * .5f;
        left["normal"] = (left["normal"].AsVector3() + right["normal"].AsVector3()).Normalized();
        return left;
    }

    // Fit a plane to the four contact patches. A diagonal route can have both pitch and roll.
    internal Transform3D AxlePose(Vector3 centre, Vector3 forward)
    {
        var right = forward.Cross(Vector3.Up);
        var axle = forward * 1.39f;
        var track = right * .9f;
        float fl = Height(centre + axle - track), fr = Height(centre + axle + track);
        float rl = Height(centre - axle - track), rr = Height(centre - axle + track);
        centre.Y = (fl + fr + rl + rr) * .25f;
        forward.Y = (fl + fr - rl - rr) / 5.56f;
        right.Y = (fr + rr - fl - rl) / 3.6f;
        return new(Basis.LookingAt(forward, right.Cross(forward).Normalized()), centre);
    }

    /// <summary>Stand something on its two axles, or on two wheels in line where the track is nothing.
    /// The origin lies on the road between them.</summary>
    internal Transform3D AxlePose(Vector3 front, Vector3 rear, float track)
    {
        var forward = (front - rear) with { Y = 0 };
        float wheelbase = forward.Length();
        forward /= wheelbase;
        var right = forward.Cross(Vector3.Up);
        float fl = Height(front - right * track), rl = Height(rear - right * track);
        float fr = track > 0 ? Height(front + right * track) : fl, rr = track > 0 ? Height(rear + right * track) : rl;
        var centre = ((front + rear) * .5f) with { Y = (fl + fr + rl + rr) * .25f };
        forward.Y = (fl + fr - rl - rr) / (2 * wheelbase);
        if (track > 0) right.Y = (fr + rr - fl - rl) / (4 * track);
        return new(Basis.LookingAt(forward, right.Cross(forward).Normalized()), centre);
    }

    // Bisect convex polygons in their original winding. Passing the same intersection to
    // both halves is important at the narrow kerb and at crossings of unrelated streets.
    private static void Cut(List<List<Vector3>> pieces, Vector3 origin, Vector3 axis, float offset)
    {
        float Distance(Vector3 p) => (p - origin).Dot(axis) - offset;
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            var poly = pieces[i];
            float low = float.MaxValue, high = float.MinValue;
            foreach (var p in poly)
            {
                float d = Distance(p);
                low = Min(low, d);
                high = Max(high, d);
            }
            const float snap = .0001f;
            if (low >= -snap || high <= snap) continue;
            var left = new List<Vector3>(5);
            var right = new List<Vector3>(5);
            var a = poly[^1];
            float da = Distance(a);
            foreach (var b in poly)
            {
                float db = Distance(b);
                if (da < -snap && db > snap || db < -snap && da > snap)
                {
                    var q = da < 0 ? a.Lerp(b, da / (da - db)) : b.Lerp(a, db / (db - da));
                    left.Add(q);
                    right.Add(q);
                }
                if (db <= snap) left.Add(b);
                if (db >= -snap) right.Add(b);
                a = b;
                da = db;
            }
            pieces[i] = left;
            pieces.Add(right);
        }
    }

    private static void Slice(List<List<Vector3>> pieces, Strip r, Vector2 mid)
    {
        float apron = r.Edge * .72f;
        Cut(pieces, r.Road.A, r.Along, -apron);
        Cut(pieces, r.Road.A, r.Along, r.Length + apron);
        if (r.Length < 26) return;
        foreach (float s in new[] { 9.5f, 14, r.Length - 14, r.Length - 9.5f })
            Cut(pieces, r.Road.A, r.Along, s);

        // Only subdivide where the strip crosses the current 8 m cell. Wheel paths
        // and utility cuts need more geometry than the level pad under a house.
        if (Abs(mid.X) > r.Edge + 5.7f || mid.Y < 4 || mid.Y > r.Length - 4) return;
        Cut(pieces, r.Road.A, r.Side, 0);
        foreach (int side in new[] { -1, 1 })
            foreach (float dx in new[] { -.82f, 0, .82f })
                Cut(pieces, r.Road.A, r.Side, side * (r.Edge * .5f + dx));
        if (r.Kind is GroundKind.Gravel or GroundKind.Dirt)
            for (float y = 2 * Ceiling((mid.Y - 6) / 2); y <= mid.Y + 6; y += 2)
                Cut(pieces, r.Road.A, r.Along, y);
        if (r.Kind is GroundKind.Concrete or GroundKind.Brick or GroundKind.Dirt)
            foreach (int side in new[] { -1, 1 })
                foreach (float margin in new[] { .10f, .20f, .31f })
                    Cut(pieces, r.Road.A, r.Side, side * (r.Edge - margin));
        var (centre, type) = r.Stamp(r.Bay(mid.Y));
        if (type is < 0 or > 2 || Abs(centre.Y - mid.Y) > 8 || Abs(centre.X - mid.X) > 7) return;
        var radius = type switch { 0 => r.HollowRadius(r.Bay(mid.Y)), 1 => new(.41f,.41f), _ => new(1,2.04f) };
        foreach (float t in new[] { -1, -.56f, 0, .56f, 1 })
        {
            Cut(pieces, r.Road.A, r.Side, centre.X + t * radius.X);
            Cut(pieces, r.Road.A, r.Along, centre.Y + t * radius.Y);
        }
    }

    private static float Lip(Vector3 p, List<Strip> nearby)
    {
        float height = 0, clearance = 1;
        foreach (var r in nearby)
        {
            var uv = r.Local(p);
            float end = Min(uv.Y, r.Length - uv.Y);
            float u = Abs(uv.X) - r.Edge;
            // Cut the walk down where another road crosses it. Six centimetres to
            // the pavement, then a short bevel down to the lot behind the walk.
            clearance = Min(clearance, Max(u, -end - r.Edge * .72f) / .32f);
            float ramp = Clamp01((end - 9.5f) / 4.5f);
            height = Max(height, ramp * Clamp01((2.5f - u) / .45f));
        }
        float variation = .006f * Sin(p.X * .47f + p.Z * .29f) * Cos(p.Z * .31f);
        var pagoda = Thamel + P(-13,15);
        float threshold = Max(Abs(p.X - pagoda.X), Abs(p.Z - pagoda.Z));
        // The entire brick apron is a shared surface. Raise the road kerbs
        // only after leaving it, so they cannot cut through the paving.
        float apron = Max(Abs(p.X - Durbar.X) - 38, Abs(p.Z - Durbar.Z) - 35);
        return (.06f + variation) * height * Max(0, clearance) * Mathf.SmoothStep(6, 10, threshold)
            * Mathf.SmoothStep(1, 4, apron) * (1 - Asan.Plan.Level(p));

        static float Clamp01(float x) => Math.Clamp(x, 0, 1);
    }

    private static void Draw(List<Vector3> poly, List<Strip> nearby, List<Face> faces, SurfaceTool tool, bool stitched)
    {
        var centre = Vector3.Zero;
        foreach (var p in poly) centre += p;
        centre /= poly.Count;
        var kind = GroundKind.Soil;
        Strip? strip = null;
        bool lane = false;
        foreach (var r in nearby)
        {
            var uv = r.Local(centre);
            if (r.Covers(uv))
            {
                kind = r.Kind;
                strip = r;
                lane = true;
                break;
            }
            float margin = Abs(uv.X) - r.Edge;
            if (Min(uv.Y, r.Length - uv.Y) > 9.5f && margin < 2.05f)
            {
                kind = margin < .32f ? GroundKind.Kerb : GroundKind.Concrete;
                strip = r;
            }
        }
        bool court = StreetDetail.Inset(StreetDetail.Yard(centre)) > 0;
        if (court) kind = GroundKind.Brick;
        bool channel = kind == GroundKind.Soil && Abs(centre.X - 477) < 9.5f && Abs(centre.Z - 80) < 225;
        tool.SetUV2(lane && strip is { } road ? new(road.Edge, road.Length) : Vector2.Zero);
        if (stitched)
        {
            poly.Add(poly[0]);
            poly.Insert(0, centre);
        }
        for (int k = 0; k < poly.Count; k++)
        {
            var p = poly[k];
            p.Y += Lip(p, nearby) - StreetDetail.Drop(StreetDetail.Yard(p));
            // Shared junction vertices use the same winner on both sides of a
            // material boundary. Blend down to the common datum at intersections.
            foreach (var r in nearby)
            {
                var uv = r.Local(p);
                if (!r.Covers(uv)) continue;
                float gain = 1;
                foreach (var other in nearby)
                {
                    if (other.Road == r.Road) continue;
                    var q = other.Local(p);
                    float away = Max(Abs(q.X) - other.Edge, Max(-q.Y, q.Y - other.Length) - other.Edge * .72f);
                    gain = Min(gain, Mathf.SmoothStep(0, 3, away));
                }
                p.Y += gain * r.Shape(p, uv).Rise;
                break;
            }
            poly[k] = p;
        }
        void Vertex(Vector3 p)
        {
            var uv = court ? StreetDetail.Yard(p) : strip?.Local(p) ?? Vector2.Zero;
            var shape = lane ? strip!.Value.Shape(p, uv) : default;
            tool.SetColor(new Color((int)kind / 8f, shape.Depth * 18, shape.Mask, (strip?.Seed ?? 0) / 255f));
            tool.SetUV(uv);
            if (channel) p.Y -= .06f;
            tool.AddVertex(p);
        }
        for (int k = 2; k < poly.Count; k++)
        {
            var a = poly[0];
            var b = poly[k - 1];
            var c = poly[k];
            var normal = (c - a).Cross(b - a);
            if (normal.Y <= 0) continue;
            faces.Add(new(a, b, c));
            tool.SetNormal(normal.Normalized());
            Vertex(a);
            Vertex(b);
            Vertex(c);
        }
    }

    private readonly ShaderMaterial _surface = new() { Shader = GD.Load<Shader>("res://shaders/street_ground.gdshader") };
    /// <summary>Gives the ground its textures, and tells it where people make offerings on the square round the stupa.</summary>
    internal static void Dress(ShaderMaterial material, StreetMesh streets)
    {
        foreach (string key in new[] { "grain", "asphalt", "brick" })
            material.SetShaderParameter(key, streets.Surface.GetShaderParameter(key));
        material.SetShaderParameter("gravel", GD.Load<Texture2D>("res://textures/rubble_albedo.jpg"));
        material.SetShaderParameter("pebbles", GD.Load<Texture2D>("res://textures/rubble_normal.jpg"));
        material.SetShaderParameter("slate", GD.Load<Texture2D>("res://textures/rock_albedo.jpg"));
        material.SetShaderParameter("slate_normal", GD.Load<Texture2D>("res://textures/rock_normal.jpg"));
        material.SetShaderParameter("slate_rough", GD.Load<Texture2D>("res://textures/rock_rough.jpg"));
        material.SetShaderParameter("square_lamps", BoudhaSquare.Places.Where(p => p.Kind == PlaceKind.Lamps).Select(p => new Vector2(p.LookX, p.LookZ)).ToArray());
        material.SetShaderParameter("square_figures", BoudhaSquare.Corners.Sum(c => 1 << c));
    }
    /// <summary>Which open ground between the houses is paved, and how. Red is the paving, green its kind.</summary>
    internal void Pave(Texture2D lanes) => _surface.SetShaderParameter("lanes", lanes);

    internal void Build(Node3D root, StreetMesh streets)
    {
        var relief = new CityRelief();
        var strips = RoadSurface.Strips;
        var material = _surface;
        Dress(material, streets);
        var seams = new RoadSeams();
        var cells = new (List<List<Vector3>> Polygons, List<Strip> Nearby)[Nx * Nz];
        for (int j = 0; j < Nz; j++)
            for (int i = 0; i < Nx; i++)
            {
                var a = relief.Point(i, j);
                var b = relief.Point(i + 1, j + 1);
                var mid = ((a + b) * .5f) with { Y = 0 };
                var polygons = new List<List<Vector3>>();
                polygons.Add([a, relief.Point(i + 1, j), b]);
                polygons.Add([a, b, relief.Point(i, j + 1)]);
                var nearby = new List<Strip>();
                foreach (var r in strips)
                {
                    var uv = r.Local(mid);
                    if (Abs(uv.X) > r.Edge + 2.5f + 6 || Min(uv.Y, r.Length - uv.Y) < -r.Edge * .72f - 6) continue;
                    nearby.Add(r);
                    if (!RoadSurface.LevelCell(mid)) Slice(polygons, r, uv);
                    foreach (int side in new[] { -1, 1 })
                        foreach (float d in new[] { 0, .32f, 2.05f, 2.5f })
                            Cut(polygons, r.Road.A, r.Side, side * (r.Edge + d));
                }
                if (mid.DistanceSquaredTo(StreetDetail.Centre) < 14 * 14)
                {
                    foreach (int side in new[] { -1, 1 })
                        foreach (float d in new[] { 0, .22f, .53f, .75f, 1.35f })
                        {
                            Cut(polygons, StreetDetail.Centre, StreetDetail.Axis, side * (5.48f - d));
                            Cut(polygons, StreetDetail.Centre, StreetDetail.Across, side * (3.78f - d));
                        }
                    foreach (float d in new[] { -1.24f, -.65f, .65f, 1.24f })
                        Cut(polygons, StreetDetail.Centre, StreetDetail.Across, d);
                }
                if (Abs(mid.X - 477) <= 14 && Abs(mid.Z - 80) <= 229)
                {
                    Cut(polygons, Vector3.Zero, Vector3.Right, 467.5f);
                    Cut(polygons, Vector3.Zero, Vector3.Right, 486.5f);
                    Cut(polygons, Vector3.Zero, Vector3.Back, -145);
                    Cut(polygons, Vector3.Zero, Vector3.Back, 305);
                }
                cells[j * Nx + i] = (polygons, nearby);
                foreach (var poly in polygons) seams.Collect(poly);
            }
        var ground = new StaticBody3D { Name = "CityGround", CollisionLayer = 2 };
        root.AddChild(ground);
        // Keep the physics bounds and draw calls local to a group of city blocks.
        const int tile = 24;
        for (int z = 0; z < Nz; z += tile)
            for (int x = 0; x < Nx; x += tile)
            {
                using var tool = new SurfaceTool();
                tool.Begin(Mesh.PrimitiveType.Triangles);
                var collision = new List<Vector3>();
                for (int j = z; j < Min(z + tile, Nz); j++)
                    for (int i = x; i < Min(x + tile, Nx); i++)
                    {
                        var (polygons, nearby) = cells[j * Nx + i];
                        var faces = _cells[j * Nx + i] = new List<Face>(polygons.Count * 2);
                        foreach (var poly in polygons) Draw(poly, nearby, faces, tool, seams.Stitch(poly));
                        foreach (var face in faces)
                        {
                            collision.Add(face.A);
                            collision.Add(face.B);
                            collision.Add(face.C);
                        }
                    }
                ground.AddChild(new MeshInstance3D { Mesh = tool.Commit(), MaterialOverride = material });
                var shape = new ConcavePolygonShape3D();
                shape.SetFaces(collision.ToArray());
                ground.AddChild(new CollisionShape3D { Shape = shape });
            }
        StreetDetail.Scatter(streets, this);
    }
}
