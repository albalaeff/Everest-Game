using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Everest.Core;
using Everest.Core.Level;
using Everest.Core.Peaks;
using Everest.World;
using Godot;

namespace Everest.Peaks;

/// <summary>
/// The real walls and peaks round the glacier (#319): Nuptse, Lhotse, the West Shoulder, Pumori and
/// the rest by their own shapes, from Copernicus' 30 m elevation model (`terrain/`), a seventh their
/// size and fitted round the game's valley (<see cref="PeakFit"/>), drawn by `shaders/peaks.gdshader`.
/// The mesh is built on other threads while Main builds the rest, and put in the world before the
/// snow looks for the summits to blow its plumes off.
/// </summary>
public sealed partial class Peaks : Node3D
{
    private Task<PeakMesh.Chunk[]>? _building;

    public override void _Ready()
    {
        var started = Time.GetTicksMsec();
        var survey = Survey.Read(FileAccess.GetFileAsString("res://terrain/survey.json"), FileAccess.GetFileAsBytes("res://terrain/survey.bin"));
        var routeJson = FileAccess.GetFileAsString("res://level/route.json");
        var route = Route.Parse(routeJson);
        var span = Span(routeJson);
        var trail = new Trail(span);
        var points = route.Points.Select(point => (Up: -point.Z, Height: point.Y)).ToArray();
        var glacier = new GlacierProfile(points, PeakFit.Before, PeakFit.After);
        var valley = new Valley(IcefallFoot, IcefallLip, span, ValleySeed);
        var fit = new PeakFit(survey, valley, trail, IcefallLip, span, glacier.At);
        // The ground's meshes are still today's (level/ground.glb), cut from today's made-up walls:
        // the real ones meet them at their edge.
        _building = Task.Run(() => PeakMesh.Build(fit, valley).ToArray());
        GD.Print($"Everest Godot test: the real peaks' map read in {Time.GetTicksMsec() - started} ms");
        // Before the snow's own deferred build, which looks for the summits in these meshes.
        Callable.From(Place).CallDeferred();
    }

    /// <summary>Where the Icefall starts and ends, in metres up the valley (the route's parts), and the
    /// seed today's valley is drawn with.</summary>
    private const double IcefallFoot = 20;
    private const double IcefallLip = 220.5;
    private const double ValleySeed = 451;

    private void Place()
    {
        var started = Time.GetTicksMsec();
        var chunks = _building!.Result;
        var waited = Time.GetTicksMsec() - started;
        var options = Options.Parse(OS.GetCmdlineUserArgs());
        var material = Material();
        ShaderMaterial? depthOnly = options.Graphics.Prepass ? DepthOnly() : null;
        var triangles = 0;
        foreach (var (chunk, index) in chunks.Select((chunk, index) => (chunk, index)))
        {
            var mesh = Mesh(chunk);
            triangles += chunk.Triangles[0].Length / 3;
            AddChild(new MeshInstance3D
            {
                Name = $"peaks_{index}",
                Mesh = mesh,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
            if (depthOnly is not null)
            {
                AddChild(new MeshInstance3D
                {
                    Name = $"peaks_{index}_depth",
                    Mesh = mesh,
                    MaterialOverride = depthOnly,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
        }
        GD.Print($"Everest Godot test: the real peaks, {chunks.Length} chunks, {triangles} triangles, waited {waited} ms and placed in {Time.GetTicksMsec() - started - waited} ms");
    }

    /// <summary>A chunk's mesh, with its coarser levels for Godot to pick from by how far off it is.</summary>
    private static ArrayMesh Mesh(PeakMesh.Chunk chunk)
    {
        var count = chunk.Count;
        var vertices = new Vector3[count];
        var normals = new Vector3[count];
        var uvs = new Vector2[count];
        for (var i = 0; i < count; i++)
        {
            vertices[i] = new Vector3(chunk.Points[i * 3], chunk.Points[i * 3 + 1], chunk.Points[i * 3 + 2]);
            normals[i] = new Vector3(chunk.Normals[i * 3], chunk.Normals[i * 3 + 1], chunk.Normals[i * 3 + 2]);
            uvs[i] = new Vector2(chunk.Altitudes[i], 0);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Godot.Mesh.ArrayType.Normal] = normals;
        arrays[(int)Godot.Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Godot.Mesh.ArrayType.Index] = chunk.Triangles[0];
        // Godot picks a coarser level once the most it strays from the finest, in metres, looks
        // smaller than a few pixels (Graphics.Lod) from where the eye is.
        var lods = new Godot.Collections.Dictionary();
        for (var level = 1; level < chunk.Triangles.Length; level++)
        {
            if (chunk.Triangles[level].Length > 0)
            {
                lods[chunk.Errors[level]] = chunk.Triangles[level];
            }
        }
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays, null, lods);
        return mesh;
    }

    private static ShaderMaterial Material()
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/peaks.gdshader") };
        material.SetShaderParameter("noise", World.Noise.Make());
        material.SetShaderParameter("real", 1 / PeakFit.Scale);
        material.SetShaderParameter("cliff_albedo", GD.Load<Texture2D>("res://textures/cliff_albedo.jpg"));
        material.SetShaderParameter("cliff_normal", GD.Load<Texture2D>("res://textures/cliff_normal.jpg"));
        material.SetShaderParameter("rubble_albedo", GD.Load<Texture2D>("res://textures/rubble_albedo.jpg"));
        return material;
    }

    /// <summary>
    /// The peaks' depth drawn first, before anything else is shaded, as the ground's is (Level's
    /// prepass, #398): Godot's Mobile renderer never draws nearest first, so without it a wall
    /// would be shaded under the nearer wall that hides it.
    /// </summary>
    private static ShaderMaterial DepthOnly() => new()
    {
        Shader = new Shader
        {
            Code = "shader_type spatial;\nrender_mode unshaded, fog_disabled;\n\nvoid fragment() {\n\tALBEDO = vec3(0.0);\n}\n",
        },
        RenderPriority = (int)Godot.Material.RenderPriorityMin,
    };

    private static double Span(string routeJson)
    {
        using var document = JsonDocument.Parse(routeJson);
        return document.RootElement.TryGetProperty("span", out var span) ? span.GetDouble() : 281.0;
    }
}
