using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Everest.Core.Level;
using Godot;

namespace Everest.World;

/// <summary>
/// The glacier's ground and its towers of ice as the graphics card is handed them (#452): made when
/// the level loads from the C# core's <see cref="Icefall"/>, as today's game makes them
/// (`GlacierGround.pieces` and `SeracField` in src/rendering3d), in place of the meshes once exported
/// from it (level/ground.glb, level/seracs.glb). Each mesh carries what the ground shader reads: how
/// deep in a crevasse a point is and how far to the side of the trail (UV), what it is and how much
/// of it is stone (UV2), and the share of the sky it sees (COLOR's alpha). Each gets the levels of
/// detail and the shadow's own mesh that Godot's importer gave the exported ones, worked out on every
/// core at once.
/// </summary>
public static class Glacier
{
    /// <summary>How far apart two neighbours' normals may turn and still be merged into one when a
    /// mesh is simplified for the distance, in degrees: what Godot's importer uses.</summary>
    private const float MergeAngle = 20;

    /// <summary>The ground's pieces, a mesh each, under a node named "ground".</summary>
    public static Node3D Ground(GlacierGround ground) =>
        Node("ground", ground.Pieces.Select(piece => (Func<Surface>)(() => Surface.Of(piece))).ToList());

    /// <summary>The towers, under a node named "seracs": those of one shape, as near the trail or
    /// not, in one band of the valley, gathered into one mesh in the world's own place, as today's
    /// game draws them as one instanced mesh. <paramref name="detailed"/> cuts the towers near the
    /// trail finely; without it they're all cut as the far ones are.</summary>
    public static Node3D Seracs(IReadOnlyList<Serac> seracs, bool detailed = true)
    {
        var fine = SeracField.Shapes(Icefall.Seed, detailed ? SeracField.Fine : SeracField.Coarse);
        var coarse = SeracField.Shapes(Icefall.Seed, SeracField.Coarse);
        var groups = new List<List<Serac>>();
        var keyed = new Dictionary<(int Shape, bool Near, double Band), List<Serac>>();
        foreach (var serac in seracs)
        {
            var key = (serac.Shape, serac.Near, Math.Floor(-serac.Z / SeracField.Band));
            if (!keyed.TryGetValue(key, out var group))
            {
                keyed[key] = group = [];
                groups.Add(group);
            }
            group.Add(serac);
        }
        return Node("seracs", groups.Select(group => (Func<Surface>)(() =>
            Surface.Of(group, (group[0].Near ? fine : coarse)[group[0].Shape]))).ToList());
    }

    /// <summary>A node of meshes, one for each surface: their arrays, levels of detail and shadow
    /// meshes made on every core, then handed to the graphics card here, on the main thread.</summary>
    private static Node3D Node(string name, IReadOnlyList<Func<Surface>> surfaces)
    {
        var made = new Prepared[surfaces.Count];
        Parallel.For(0, surfaces.Count, at => made[at] = Prepared.Of(surfaces[at]()));
        var node = new Node3D { Name = name };
        for (var at = 0; at < made.Length; at++)
        {
            node.AddChild(new MeshInstance3D { Name = $"{name}-{at}", Mesh = made[at].ToMesh() });
        }
        return node;
    }

    /// <summary>One mesh's arrays as Godot takes them, its triangles wound Godot's way.</summary>
    private sealed record Surface(Vector3[] Points, Vector3[] Normals, Vector2[] Uv, Vector2[] Uv2, Color[] Colours, int[] Indices)
    {
        /// <summary>A piece of the ground: the rows of its sheet from its first to its last.</summary>
        public static Surface Of(GroundPiece piece)
        {
            var sheet = piece.Sheet;
            var columns = sheet.Columns;
            var first = piece.From * columns;
            var count = (piece.To - piece.From + 1) * columns;
            var points = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            var uv2 = new Vector2[count];
            var colours = new Color[count];
            for (var at = 0; at < count; at++)
            {
                var index = first + at;
                points[at] = new Vector3(sheet.Positions[3 * index], sheet.Positions[3 * index + 1], sheet.Positions[3 * index + 2]);
                normals[at] = new Vector3(piece.Normals[3 * index], piece.Normals[3 * index + 1], piece.Normals[3 * index + 2]);
                uv[at] = new Vector2(sheet.Depths[index], sheet.Sides[index]);
                uv2[at] = new Vector2(sheet.Kinds[index], sheet.Stones[index]);
                var open = piece.Open[index];
                colours[at] = new Color(open, open, open, open);
            }
            return new Surface(points, normals, uv, uv2, colours, Strips(piece.To - piece.From, columns));
        }

        /// <summary>The triangles of a grid of <paramref name="rows"/> squares up by
        /// <paramref name="columns"/> points across, the same two to a square as
        /// <see cref="GroundPiece.Indices"/>, wound Godot's way, and taken in strips a few squares
        /// wide, row by row up each strip: the points a row shares with the row before are still in
        /// the graphics card's memory of the points it has just worked out, as they aren't when a
        /// row is taken right across. Godot's importer put the exported meshes' triangles in such an
        /// order of its own.</summary>
        private static int[] Strips(int rows, int columns)
        {
            const int wide = 8;
            var indices = new int[rows * (columns - 1) * 6];
            var next = 0;
            for (var left = 0; left < columns - 1; left += wide)
            {
                for (var r = 0; r < rows; r++)
                {
                    for (var c = left; c < Math.Min(left + wide, columns - 1); c++)
                    {
                        var a = r * columns + c;
                        var b = a + columns;
                        (indices[next], indices[next + 1], indices[next + 2]) = (a, b, a + 1);
                        (indices[next + 3], indices[next + 4], indices[next + 5]) = (b, b + 1, a + 1);
                        next += 6;
                    }
                }
            }
            return indices;
        }

        /// <summary>Towers of one shape, each stood, turned, leant and sized where it stands.</summary>
        public static Surface Of(IReadOnlyList<Serac> group, SeracShape shape)
        {
            var count = shape.Points * group.Count;
            var points = new Vector3[count];
            var normals = new Vector3[count];
            var colours = new Color[count];
            var indices = new int[shape.Indices.Length * group.Count];
            for (var number = 0; number < group.Count; number++)
            {
                var serac = group[number];
                var m = serac.Matrix();
                // A normal is carried by the matrix's inverse transposed: each axis over its size squared.
                var (sx, sy, sz) = (serac.Width * serac.Width, serac.Height * serac.Height, serac.Depth * serac.Depth);
                var offset = number * shape.Points;
                for (var point = 0; point < shape.Points; point++)
                {
                    double x = shape.Positions[3 * point];
                    double y = shape.Positions[3 * point + 1];
                    double z = shape.Positions[3 * point + 2];
                    points[offset + point] = new Vector3(
                        (float)(m[0] * x + m[3] * y + m[6] * z + m[9]),
                        (float)(m[1] * x + m[4] * y + m[7] * z + m[10]),
                        (float)(m[2] * x + m[5] * y + m[8] * z + m[11]));
                    var nx = shape.Normals[3 * point] / sx;
                    var ny = shape.Normals[3 * point + 1] / sy;
                    var nz = shape.Normals[3 * point + 2] / sz;
                    var fx = m[0] * nx + m[3] * ny + m[6] * nz;
                    var fy = m[1] * nx + m[4] * ny + m[7] * nz;
                    var fz = m[2] * nx + m[5] * ny + m[8] * nz;
                    var length = Math.Sqrt(fx * fx + fy * fy + fz * fz);
                    normals[offset + point] = length > 0
                        ? new Vector3((float)(fx / length), (float)(fy / length), (float)(fz / length))
                        : Vector3.Up;
                    var open = shape.Open[point];
                    colours[offset + point] = new Color(open, open, open, open);
                }
                for (var at = 0; at < shape.Indices.Length; at++)
                {
                    indices[number * shape.Indices.Length + at] = offset + shape.Indices[at];
                }
            }
            // No crevasse, no trail and nothing but ice: the ground shader's numbers all naught.
            return new Surface(points, normals, new Vector2[count], new Vector2[count], colours, Turned(indices));
        }

        /// <summary>Triangles wound as three.js winds them (anticlockwise seen from the front), wound
        /// as Godot does (clockwise).</summary>
        private static int[] Turned(int[] indices)
        {
            for (var at = 0; at + 2 < indices.Length; at += 3)
            {
                (indices[at + 1], indices[at + 2]) = (indices[at + 2], indices[at + 1]);
            }
            return indices;
        }
    }

    /// <summary>A mesh made ready off the main thread: its levels of detail found, and the shadow's
    /// mesh, its points alone, each point once, with the same levels of detail.</summary>
    private sealed class Prepared(ImporterMesh drawn, ImporterMesh shadow)
    {
        /// <summary>As Godot's importer flags an exported mesh: its numbers packed small.</summary>
        private const ulong Flags = (ulong)Mesh.ArrayFormat.FlagCompressAttributes;

        public static Prepared Of(Surface surface)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = surface.Points;
            arrays[(int)Mesh.ArrayType.Normal] = surface.Normals;
            arrays[(int)Mesh.ArrayType.TexUV] = surface.Uv;
            arrays[(int)Mesh.ArrayType.TexUV2] = surface.Uv2;
            arrays[(int)Mesh.ArrayType.Color] = surface.Colours;
            arrays[(int)Mesh.ArrayType.Index] = surface.Indices;
            var drawn = new ImporterMesh();
            drawn.AddSurface(Mesh.PrimitiveType.Triangles, arrays, flags: Flags);
            drawn.GenerateLods(MergeAngle, 0, new Godot.Collections.Array());

            // The shadow's mesh (ImporterMesh.create_shadow_mesh, which C# can't call).
            var once = new Dictionary<Vector3, int>();
            var remap = new int[surface.Points.Length];
            var points = new List<Vector3>();
            for (var at = 0; at < remap.Length; at++)
            {
                if (!once.TryGetValue(surface.Points[at], out var index))
                {
                    once[surface.Points[at]] = index = points.Count;
                    points.Add(surface.Points[at]);
                }
                remap[at] = index;
            }
            int[] Remapped(int[] indices) => [.. indices.Select(index => remap[index])];
            var lods = new Godot.Collections.Dictionary();
            for (var lod = 0; lod < drawn.GetSurfaceLodCount(0); lod++)
            {
                lods[drawn.GetSurfaceLodSize(0, lod)] = Remapped(drawn.GetSurfaceLodIndices(0, lod));
            }
            var bare = new Godot.Collections.Array();
            bare.Resize((int)Mesh.ArrayType.Max);
            bare[(int)Mesh.ArrayType.Vertex] = points.ToArray();
            bare[(int)Mesh.ArrayType.Index] = Remapped(surface.Indices);
            var shadow = new ImporterMesh();
            shadow.AddSurface(Mesh.PrimitiveType.Triangles, bare, null, lods, null, "", Flags);
            return new Prepared(drawn, shadow);
        }

        /// <summary>The mesh, handed to the graphics card.</summary>
        public ArrayMesh ToMesh()
        {
            var mesh = drawn.GetMesh();
            mesh.ShadowMesh = shadow.GetMesh();
            return mesh;
        }
    }
}
