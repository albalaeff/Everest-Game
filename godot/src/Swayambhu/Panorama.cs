using System;
using System.Collections.Generic;
using Everest.Core.Swayambhu;
using Godot;
using static System.MathF;

namespace Everest.Swayambhu;

/// <summary>What one sees from the platform: the valley's floor full of houses, and the wooded ridges round it.</summary>
internal sealed class Panorama
{
    private readonly ShaderMaterial _land = new() { Shader = GD.Load<Shader>("res://shaders/swayambhu_valley.gdshader") };
    private readonly ShaderMaterial _town = new() { Shader = GD.Load<Shader>("res://shaders/swayambhu_town.gdshader") };
    private readonly Basin _basin = new(FileAccess.GetFileAsBytes("res://terrain/kathmandu.bin"));
    private readonly Random _dice = new(1400);

    private float Roll(float a, float b) => a + (b - a) * _dice.NextSingle();
    private float High(float x, float z) => _basin.Joined(new(x, z), new(Grounds.HillMiddle.X, Grounds.HillMiddle.Y), Grounds.HillReach);

    internal Panorama(Node3D root)
    {
        _land.SetShaderParameter("cloudy", Finishes.Picture("cloudy.png"));
        root.AddChild(new MeshInstance3D { Name = "ValleyLand", Mesh = Land(), MaterialOverride = _land, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Town(root);
        Gardens(root);
        Landmarks(root);
    }

    // Rings round the hill, each a little wider than the last, out to the rim fifteen kilometres off.
    private ArrayMesh Land()
    {
        const int sides = 288, rings = 84;
        var points = new Vector3[(sides + 1) * (rings + 1)];
        var normals = new Vector3[points.Length];
        var index = new int[sides * rings * 6];
        int next = 0;
        for (int r = 0; r <= rings; r++)
        {
            float far = (Grounds.HillReach - 12) * Pow(15800f / (Grounds.HillReach - 12), Pow(r / (float)rings, .96f));
            for (int s = 0; s <= sides; s++)
            {
                float a = Tau * s / sides, x = Grounds.HillMiddle.X + Sin(a) * far, z = Grounds.HillMiddle.Y + Cos(a) * far, e = Max(20, far * .02f);
                // It dips under the hill's own ground where the two meet.
                points[r * (sides + 1) + s] = new(x, High(x, z) - (r == 0 ? 3 : r == 1 ? .6f : 0), z);
                normals[r * (sides + 1) + s] = new Vector3(High(x - e, z) - High(x + e, z), 2 * e, High(x, z - e) - High(x, z + e)).Normalized();
                if (r == 0 || s == 0) continue;
                int d = r * (sides + 1) + s, c = d - 1, b = d - sides - 1, o = b - 1;
                foreach (int i in new[] { o, b, d, o, d, c }) index[next++] = i;
            }
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Index] = index;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    // One box a house near by, one a small block farther off. The shader paints floors, windows and flat roofs on them.
    private void Town(Node3D root)
    {
        var sectors = new List<(Transform3D, Color, Color)>[12];
        for (int i = 0; i < 12; i++) sectors[i] = [];
        Color[] walls = [new("c9b79c"), new("b98468"), new("d6cdbd"), new("a86f58"), new("c7a98a"), new("b9b6ae"), new("d9c08d"), new("a4705c"), new("c9c4b8"), new("c59a8c")];
        void Put(float near, float far, int count, float wide, float low, float high)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Roll(0, Tau), r = Sqrt(Roll(near * near, far * far)), x = Grounds.HillMiddle.X + Sin(a) * r, z = Grounds.HillMiddle.Y + Cos(a) * r;
                float y = High(x, z), e = 60, slope = (Abs(High(x + e, z) - y) + Abs(High(x, z + e) - y)) / e;
                // The town keeps to the valley's floor and thins out up the slopes and in the river's fields.
                float field = .5f + .25f * (Sin(x * .0021f + 2 * Sin(z * .0013f)) + Sin(z * .0027f + 1.6f * Sin(x * .0017f)));
                if (slope > .22f || y > -20 || field < .16f + r * .000035f) continue;
                if (r < 560 && Abs(x - Grounds.Road) < 14) continue;
                // Lanes run one way for a few houses together.
                float turn = Floor(x / 260) * .7f + Floor(z / 210) * 1.1f + Roll(-.05f, .05f);
                float w = wide * Roll(.7f, 1.35f), d = wide * Roll(.7f, 1.5f), h = Roll(low, high) * (_dice.Next(14) == 0 ? 1.45f : 1);
                var pose = new Transform3D(new Basis(Vector3.Up, turn) * Basis.FromScale(new(w, h + 6, d)), new(x, y + h / 2 - 3, z));
                var c = walls[_dice.Next(walls.Length)];
                float tone = Roll(.8f, 1.1f);
                sectors[(int)(a / Tau * 12) % 12].Add((pose, new(c.R * tone, c.G * tone, c.B * tone), new(Roll(0, 1), w, h + 6, d)));
            }
        }
        Put(Grounds.HillReach + 8, 900, 4200, 8.6f, 8, 15);
        Put(900, 2200, 9500, 11.5f, 9, 18);
        Put(2200, 6800, 11000, 25, 9, 19);
        var box = new BoxMesh { Size = Vector3.One };
        for (int i = 0; i < 12; i++)
        {
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = box, InstanceCount = sectors[i].Count };
            for (int k = 0; k < sectors[i].Count; k++)
            {
                many.SetInstanceTransform(k, sectors[i][k].Item1);
                many.SetInstanceColor(k, sectors[i][k].Item2);
                many.SetInstanceCustomData(k, sectors[i][k].Item3);
            }
            root.AddChild(new MultiMeshInstance3D { Name = "Town" + i, Multimesh = many, MaterialOverride = _town, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }

    // Round dark crowns between the near houses and along the lanes.
    private void Gardens(Node3D root)
    {
        var places = new List<Transform3D>();
        var tints = new List<Color>();
        for (int i = 0; i < 9000; i++)
        {
            float a = Roll(0, Tau), r = Grounds.HillReach + 4 + 2600 * Pow(Roll(0, 1), 1.7f), x = Grounds.HillMiddle.X + Sin(a) * r, z = Grounds.HillMiddle.Y + Cos(a) * r;
            if (Sin(x * .011f + 2 * Sin(z * .007f)) + Sin(z * .013f + 1.6f * Sin(x * .009f)) < Roll(-.9f, .9f) || r < 560 && Abs(x - Grounds.Road) < 14) continue;
            float size = Roll(2.2f, 5.2f), tone = Roll(.7f, 1.2f);
            places.Add(new(Basis.FromScale(new(size * Roll(.8f, 1.2f), size * Roll(.8f, 1.3f), size)), new(x, High(x, z) + size * 1.1f, z)));
            tints.Add(new(.21f * tone, .27f * tone, .13f * tone));
        }
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 8, Rings = 4 }, InstanceCount = places.Count };
        for (int i = 0; i < places.Count; i++) { many.SetInstanceTransform(i, places[i]); many.SetInstanceColor(i, tints[i]); }
        root.AddChild(new MultiMeshInstance3D
        {
            Name = "Gardens", Multimesh = many, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1 }
        });
    }

    // Two things everyone looks for: the white tower of Dharahara, and the dome of Boudhanath under the far ridge.
    private void Landmarks(Node3D root)
    {
        var white = new StandardMaterial3D { AlbedoColor = new("e9e5da"), Roughness = .85f };
        var gold = new StandardMaterial3D { AlbedoColor = new("c89a3e"), Roughness = .45f, Metallic = .6f };
        void Put(Mesh mesh, Material m, float x, float up, float z) => root.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = m, Position = new(x, High(x, z) + up, z), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Put(new CylinderMesh { TopRadius = 4.4f, BottomRadius = 6.6f, Height = 64, RadialSegments = 20 }, white, 2295, 30, 1607);
        Put(new CylinderMesh { TopRadius = .3f, BottomRadius = 3.6f, Height = 12, RadialSegments = 16 }, gold, 2295, 66, 1607);
        Put(new CylinderMesh { TopRadius = 44, BottomRadius = 50, Height = 14, RadialSegments = 24 }, white, 7050, 5, -730);
        Put(new SphereMesh { Radius = 20, Height = 36, RadialSegments = 24, Rings = 12 }, white, 7050, 14, -730);
        Put(new CylinderMesh { TopRadius = 1, BottomRadius = 5, Height = 14, RadialSegments = 8 }, gold, 7050, 38, -730);
    }

    internal void Step(float dusk)
    {
        _town.SetShaderParameter("dusk", dusk);
        _land.SetShaderParameter("dusk", dusk);
    }
}
