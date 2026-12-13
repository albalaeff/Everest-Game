using System;
using Godot;

namespace Everest.Weather;

/// <summary>
/// One kind of snow in the air, drawn in one go (#407): so many quads, each a grain, a crystal, a
/// wisp of drift or a puff of spindrift, its own random numbers in its four corners, which its
/// shader places, moves, stretches and lights (`shaders/snowfall.gdshader`,
/// `shaders/spindrift.gdshader`). The mesh never changes; the shader puts it round the eye, so its
/// bounds are the whole world and it throws no shadow.
/// </summary>
public sealed partial class FlakeField : MeshInstance3D
{
    public ShaderMaterial Material { get; private set; } = null!;

    public int Count { get; private set; }

    /// <param name="shader">What places and lights the quads.</param>
    /// <param name="count">How many there are.</param>
    /// <param name="seed">Where their random numbers start, so each field's are its own and the
    /// same every run.</param>
    /// <param name="groups">How many groups the quads are dealt into, in turn (a puff's lip); none
    /// leaves each its own random number there.</param>
    public void Build(Shader shader, int count, int seed, int groups = 0)
    {
        Count = count;
        var random = new Random(seed);
        var vertices = new Vector3[count * 4];
        var corners = new Vector2[count * 4];
        var colours = new Color[count * 4];
        var more = new Vector2[count * 4];
        var indices = new int[count * 6];
        Vector2[] square = [new(0, -1), new(0, 1), new(1, 1), new(1, -1)];
        for (var i = 0; i < count; i++)
        {
            var position = new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle());
            // Size, speed's class, phase, and the share of the field it's in the air from.
            var own = new Color(random.NextSingle(), random.NextSingle(), random.NextSingle(), random.NextSingle());
            var group = groups > 0 ? (i % groups + 0.5f) / groups : random.NextSingle();
            var extra = new Vector2(group, random.NextSingle());
            for (var c = 0; c < 4; c++)
            {
                vertices[i * 4 + c] = position;
                corners[i * 4 + c] = square[c];
                colours[i * 4 + c] = own;
                more[i * 4 + c] = extra;
            }
            int[] quad = [0, 1, 2, 0, 2, 3];
            for (var q = 0; q < 6; q++)
            {
                indices[i * 6 + q] = i * 4 + quad[q];
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.TexUV] = corners;
        arrays[(int)Mesh.ArrayType.TexUV2] = more;
        arrays[(int)Mesh.ArrayType.Color] = colours;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        // The shader puts every quad somewhere round the eye: the mesh is everywhere.
        mesh.CustomAabb = new Aabb(new Vector3(-1e5f, -1e5f, -1e5f), new Vector3(2e5f, 2e5f, 2e5f));
        Mesh = mesh;
        Material = new ShaderMaterial { Shader = shader };
        MaterialOverride = Material;
        CastShadow = ShadowCastingSetting.Off;
        GIMode = GIModeEnum.Disabled;
    }

    public void Uniform(StringName name, Variant value) => Material.SetShaderParameter(name, value);
}
