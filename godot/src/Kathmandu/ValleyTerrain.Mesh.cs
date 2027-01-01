using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

namespace Everest.Kathmandu;

internal sealed partial class ValleyTerrain
{
    private readonly ShaderMaterial _ground = new() { Shader = GD.Load<Shader>("res://shaders/valley_ground.gdshader") };
    private readonly ShaderMaterial _water = new() { Shader = GD.Load<Shader>("res://shaders/valley_river.gdshader") };

    private float _lastCloud;

    /// <summary>The river's surface, for the birds that ripple it.</summary>
    internal ShaderMaterial Water => _water;

    internal void Weather(float cloud)
    {
        if (_lastCloud == cloud) return;
        _lastCloud = cloud;
        _water.SetShaderParameter("storm", cloud);
        _ground.SetShaderParameter("storm", cloud);
    }

    private void Build(Node3D root)
    {
        var land = new Node3D { Name = "KathmanduValley" };
        root.AddChild(land);
        _ground.SetShaderParameter("cliff", GD.Load<Texture2D>("res://textures/cliff_albedo.jpg"));
        _ground.SetShaderParameter("cliff_rough", GD.Load<Texture2D>("res://textures/cliff_rough.jpg"));
        _ground.SetShaderParameter("gravel_rough", GD.Load<Texture2D>("res://textures/rubble_rough.jpg"));
        _ground.SetShaderParameter("gravel", GD.Load<Texture2D>("res://textures/rubble_albedo.jpg"));
        _ground.SetShaderParameter("normal_map", GD.Load<Texture2D>("res://textures/rubble_normal.jpg"));
        var grain = new byte[256 * 256 * 3];
        new Random(1217).NextBytes(grain);
        using var img = Image.CreateFromData(256, 256, false, Image.Format.Rgb8, grain);
        img.GenerateMipmaps();
        var texture = ImageTexture.CreateFromImage(img);
        _water.SetShaderParameter("noise_tex", texture);
        _ground.SetShaderParameter("noise_tex", texture);

        using var river = new SurfaceTool();
        using var berms = new SurfaceTool();
        river.Begin(Mesh.PrimitiveType.Triangles);
        berms.Begin(Mesh.PrimitiveType.Triangles);
        // Keep terrain and physics bounds small enough for both frustum and contact culling.
        for (int j = 0; j < Count - 1; j += 40)
            for (int i = 0; i < Count - 1; i += 40) Tile(land, i, j, river, berms);

        // Render the preserved urban reach continuously below all three crossing decks.
        for (int j = -145; j < 305; j += 2)
        {
            Vector3 a = new(467.5f, Waterline, j), b = new(486.5f, Waterline, j);
            Vector3 c = b + Vector3.Back * 2, d = a + Vector3.Back * 2;
            foreach (var p in new[] { a, b, c, a, c, d })
            {
                river.SetUV(new(p.X - 477, 1));
                river.SetUV2(Vector2.Down);
                river.SetNormal(Vector3.Up);
                river.AddVertex(p);
            }
        }
        // Share identical corners only after the bank distance and current are set.
        river.Index();
        land.AddChild(new MeshInstance3D
        {
            Name = "Bagmati", Mesh = river.Commit(), MaterialOverride = _water,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        berms.GenerateNormals();
        // Keep the original shading across the strips, including their creases.
        berms.Index();
        land.AddChild(new MeshInstance3D
        {
            Name = "RiceBunds", Mesh = berms.Commit(),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new("725735"),
                CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 1 }
        });

        var limit = new StaticBody3D { Name = "Watershed", CollisionLayer = 1 };
        foreach (int side in new[] { -1, 1 })
        {
            limit.AddChild(new CollisionShape3D { Position = new(side * 3480, 300, 0),
                Shape = new BoxShape3D { Size = new(3, 900, 7000) } });
            limit.AddChild(new CollisionShape3D { Position = new(0, 300, side * 3480),
                Shape = new BoxShape3D { Size = new(7000, 900, 3) } });
        }
        land.AddChild(limit);
    }

    private Vector3 Point(int i, int j) => new(Axis(i), _grid[j * Count + i].Y, Axis(j));

    private void Tile(Node3D land, int x, int z, SurfaceTool river, SurfaceTool berms)
    {
        const int n = 41;
        var points = new Vector3[n * n];
        var normals = new Vector3[n * n];
        var masks = new Color[n * n];
        var uv = new Vector2[n * n];
        var indices = new int[6 * (n - 1) * (n - 1)];
        var floor = new List<Vector3>(indices.Length);
        int next = 0;
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int k = j * n + i, a = x + i, b = z + j;
                var s = _grid[b * Count + a];
                points[k] = Point(a, b);
                var dx = Point(Math.Min(Count - 1, a + 1), b) - Point(Math.Max(a - 1, 0), b);
                var dz = Point(a, Math.Min(Count - 1, b + 1)) - Point(a, Math.Max(b - 1, 0));
                normals[k] = dz.Cross(dx).Normalized();
                masks[k] = new(s.Trees, s.Rice, s.Rock);
                uv[k] = new(s.Bank, s.Contour);
                if (i == 0 || j == 0) continue;
                float px = (points[k].X + points[k - 1].X) / 2;
                float pz = (points[k].Z + points[k - n].Z) / 2;
                if (Abs(px) <= CityRelief.East && Abs(pz) <= CityRelief.SouthEdge) continue;
                bool contact = Abs(px) < Edge && Abs(pz) < Edge;

                void Triangle(int l, int m, int r)
                {
                    indices[next++] = l;
                    indices[next++] = m;
                    indices[next++] = r;
                    if (contact)
                    {
                        floor.Add(points[l]);
                        floor.Add(points[m]);
                        floor.Add(points[r]);
                    }
                    if (Min(uv[l].X, Min(uv[m].X, uv[r].X)) < 18)
                    {
                        void Surface(int id)
                        {
                            var p = points[id];
                            p.Y = _grid[(z + id / n) * Count + x + id % n].Level;
                            river.SetNormal(Vector3.Up);
                            river.SetUV(new(uv[id].X, 0));
                            river.SetUV2(River(p.X, p.Z).Flow);
                            river.AddVertex(p);
                        }
                        Surface(l);
                        Surface(m);
                        Surface(r);
                    }
                    if (Min(masks[l].G, Min(masks[m].G, masks[r].G)) > .45f)
                        Bund(berms, points[l], points[m], points[r], uv[l].Y, uv[m].Y, uv[r].Y);
                }
                Triangle(k - n - 1, k - n, k);
                Triangle(k - n - 1, k, k - 1);
            }

        if (next == 0) return;
        Array.Resize(ref indices, next);
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = masks;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        // Never bridge an opening in the street mesh. The fine triangles remain
        // authoritative for physics regardless of the viewport's visual LOD.
        using var lods = new Godot.Collections.Dictionary();
        if (next == 6 * (n - 1) * (n - 1))
        {
            int previous = next;
            foreach (float tolerance in new[] { .64f, 2.8f })
            {
                var coarse = ReduceTile(n, points, masks, uv, tolerance);
                if (coarse.Length >= .9f * previous) continue;
                lods[2 * tolerance] = coarse;
                previous = coarse.Length;
            }
        }
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, lods);
        land.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = _ground,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        if (floor.Count == 0) return;
        var shape = new ConcavePolygonShape3D();
        shape.SetFaces(floor.ToArray());
        var body = new StaticBody3D { CollisionLayer = 2 };
        body.AddChild(new CollisionShape3D { Shape = shape });
        land.AddChild(body);
    }

    // Follow the contour through each ground triangle. A trapezoid, partly embedded
    // in the bank, gives each paddy its own raised earthen lip even at low sun angles.
    private static void Bund(SurfaceTool tool, Vector3 a, Vector3 b, Vector3 c, float i, float j, float k)
    {
        if (i > j) { (i, j) = (j, i); (a, b) = (b, a); }
        if (j > k) { (j, k) = (k, j); (b, c) = (c, b); }
        if (i > j) { (i, j) = (j, i); (a, b) = (b, a); }
        float h = Ceiling(i - .86f) + .86f;
        if (h >= k) return;
        var u = a.Lerp(c, (h - i) / (k - i));
        var v = h < j ? a.Lerp(b, (h - i) / (j - i)) : b.Lerp(c, (h - j) / (k - j));
        if (u.DistanceSquaredTo(v) < .0001f) return;
        var side = (u - v).Cross(Vector3.Up).Normalized();
        Vector3 l = -side * .62f - Vector3.Up * .22f, r = side * .62f - Vector3.Up * .22f;
        Vector3 top = Vector3.Up * .25f, edge = side * .21f;
        void Strip(Vector3 from, Vector3 to)
        {
            tool.AddVertex(u + from);
            tool.AddVertex(v + from);
            tool.AddVertex(v + to);
            tool.AddVertex(u + from);
            tool.AddVertex(v + to);
            tool.AddVertex(u + to);
        }
        Strip(l, top - edge);
        Strip(top - edge, top + edge);
        Strip(top + edge, r);
    }
}
