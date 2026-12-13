using System;
using System.Linq;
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
/// The glacier's own ground is cut from the same walls (<see cref="Walls"/>, which the level calls
/// while it lays out the Icefall), and they meet at its edge. The mesh is built on other threads
/// while the level makes the rest, and put in the world before the snow looks for the summits to
/// blow its plumes off. The far peaks are lifted as the eye climbs (<see cref="PeakFit.Lift"/>).
/// </summary>
public sealed partial class Peaks : Node3D
{
    private Survey? _survey;
    private PeakFit? _fit;
    private Task<PeakMesh.Chunk[]>? _building;
    private ShaderMaterial? _material;
    private float _lifted = float.NaN;

    public override void _Ready()
    {
        // After the walk and the benchmark have put the eye where it goes this frame.
        ProcessPriority = 20;
        var started = Time.GetTicksMsec();
        _survey = Survey.Read(FileAccess.GetFileAsString("res://terrain/survey.json"), FileAccess.GetFileAsBytes("res://terrain/survey.bin"));
        GD.Print($"Everest Godot test: the real peaks' map read in {Time.GetTicksMsec() - started} ms");
        // After Main's _Ready, which lays out the Icefall, and before the snow's own deferred build,
        // which looks for the summits in these meshes.
        Callable.From(Place).CallDeferred();
    }

    /// <summary>The valley's walls, the real ones (<see cref="ValleyWallsMaker"/>): fitted round the
    /// valley's plan and the glacier's surface, and the mesh beyond the ground started on other
    /// threads at once.</summary>
    public IValleyWalls Walls(Valley plan, Trail trail, double lip, double span, Func<double, double> glacier)
    {
        var fit = new PeakFit(_survey!, plan, trail, lip, span, glacier);
        var ground = plan.With(fit);
        _fit = fit;
        _building = Task.Run(() => PeakMesh.Build(fit, ground).ToArray());
        return fit;
    }

    private void Place()
    {
        if (_building is null)
        {
            GD.PushWarning("The real peaks: the level never asked for its walls, so there are none");
            return;
        }
        var started = Time.GetTicksMsec();
        var chunks = _building.Result;
        var waited = Time.GetTicksMsec() - started;
        var options = Options.Parse(OS.GetCmdlineUserArgs());
        _material = Material();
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
                MaterialOverride = _material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                ExtraCullMargin = Lifting,
            });
            if (depthOnly is not null)
            {
                AddChild(new MeshInstance3D
                {
                    Name = $"peaks_{index}_depth",
                    Mesh = mesh,
                    MaterialOverride = depthOnly,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    ExtraCullMargin = Lifting,
                });
            }
        }
        GD.Print($"Everest Godot test: the real peaks, {chunks.Length} chunks, {triangles} triangles, waited {waited} ms and placed in {Time.GetTicksMsec() - started - waited} ms");
    }

    /// <summary>The most the far peaks are ever lifted, up or down, in metres: room the culling leaves.</summary>
    private const float Lifting = 80;

    public override void _Process(double delta)
    {
        if (_fit is null || _material is null || GetViewport().GetCamera3D() is not { } camera)
        {
            return;
        }
        var lift = (float)Math.Clamp(_fit.Lift(-camera.GlobalPosition.Z), -Lifting, Lifting);
        if (Math.Abs(lift - _lifted) > 0.01f)
        {
            _lifted = lift;
            _material.SetShaderParameter("lift", lift);
            _depth?.SetShaderParameter("lift", lift);
        }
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
            uvs[i] = new Vector2(chunk.Altitudes[i], chunk.FarShares[i]);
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
    /// would be shaded under the nearer wall that hides it. Lifted as the peaks are.
    /// </summary>
    private ShaderMaterial DepthOnly() => _depth = new()
    {
        Shader = new Shader
        {
            Code = "shader_type spatial;\nrender_mode unshaded, fog_disabled;\n\nuniform float lift = 0.0;\n\nvoid vertex() {\n\tVERTEX.y += lift * UV.y;\n}\n\nvoid fragment() {\n\tALBEDO = vec3(0.0);\n}\n",
        },
        RenderPriority = (int)Godot.Material.RenderPriorityMin,
    };

    private ShaderMaterial? _depth;
}
